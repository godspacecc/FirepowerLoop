using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者武器管理，负责提升武器、发起攻击并更新投射物。</summary>
    public sealed class SurvivorWeaponSystem : AbstractSystem
    {
        private SurvivorConfiguration config;
        private ArcadeConfigCatalogDefinition catalog;
        private ArcadeWeaponDefinition weapon;
        /// <summary>据点当前的武器或拳头配置，空值表示使用共用步枪。</summary>
        private ArcadeWeaponDefinition? defenseWeapon;
        /// <summary>由本图玩家配置提供的徒手近战参数，空标识表示没有实际装备。</summary>
        private ArcadeWeaponDefinition? defenseFists;
        /// <summary>记录本次按住攻击的状态，空仓时一次按键只响一次。</summary>
        private bool defenseAttackHeld;
        /// <summary>本次弩射击的装填周期，仅用于表现进度。</summary>
        private float crossbowCycleSeconds;
        private const string CrossbowId = "weapon.crossbow";
        private const float CrossbowRecoilFraction = .12f;
        internal ArcadeWeaponDefinition EquippedPrimary => defenseWeapon ?? weapon;
        internal bool HasRifleEquipped => defenseWeapon == null;
        internal bool IsDefenseUnarmed => defenseWeapon.HasValue && string.IsNullOrEmpty(defenseWeapon.Value.Id);
        private ArcadePowerupDefinition droneVisual;
        private IReadOnlyList<ArcadeObstacleDefinition> obstacles;
        private ISurvivorProjectilePresentationPort projectileView;
        private ISurvivorPlayerPresentationPort playerView;
        private ISurvivorArenaPresentationPort arenaView;

        private SurvivorModel Model=>this.GetModel<SurvivorModel>();
        private SurvivorPlayerSystem Player=>this.GetSystem<SurvivorPlayerSystem>();
        private SurvivorWeaponUpgradeSystem Upgrades=>this.GetSystem<SurvivorWeaponUpgradeSystem>();
        private SurvivorWeaponModel State=>this.GetModel<SurvivorWeaponModel>();
        private SurvivorMagazineSystem Magazine=>this.GetSystem<SurvivorMagazineSystem>();
        private SurvivorEnemySystem EnemyOwner=>this.GetSystem<SurvivorEnemySystem>();
        private SurvivorWeaponModifierSystem Modifiers=>this.GetSystem<SurvivorWeaponModifierSystem>();
        internal ArcadeWeaponDefinition PrimaryWeapon=>weapon;
        internal int ProjectileCount=>bullets.Count;
        private Dictionary<int,ArcadeProjectileRuntime> bullets=>State.bullets;
        private List<int> expiredBullets=>State.expiredBullets;
        private List<int> targetCandidates=>State.targetCandidates;
        private List<int> segmentCandidates=>State.segmentCandidates;
        private float fireClock {get=>State.fireClock;set=>State.fireClock=value;}
        private int fireSequence {get=>State.fireSequence;set=>State.fireSequence=value;}
        private int rifleFacingTarget {get=>State.rifleFacingTarget;set=>State.rifleFacingTarget=value;}
        private Vector2 player=>Player.Position;
        private Vector2 facing {get=>Player.Facing;set=>Player.SetFacing(value);}

        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        /// <summary>设置本局武器、障碍物和显示接口；由幸存者系统逐帧更新武器。</summary>
        public void Configure(SurvivorConfiguration survivor,ArcadeConfigCatalogDefinition arcade,
            ArcadeWeaponDefinition primaryWeapon,ArcadePowerupDefinition dronePresentation,
            IReadOnlyList<ArcadeObstacleDefinition> arenaObstacles,ISurvivorProjectilePresentationPort projectilePresentation,
            ISurvivorPlayerPresentationPort playerPresentation,ISurvivorArenaPresentationPort arenaPresentation,
            PlayerConfigDefinition? defensePlayer = null)
        {
            config=survivor;
            catalog=arcade;
            weapon=primaryWeapon;
            droneVisual=dronePresentation;
            obstacles=arenaObstacles??System.Array.Empty<ArcadeObstacleDefinition>();
            projectileView=projectilePresentation??throw new ArgumentNullException(nameof(projectilePresentation));
            playerView=playerPresentation??throw new ArgumentNullException(nameof(playerPresentation));
            arenaView=arenaPresentation??throw new ArgumentNullException(nameof(arenaPresentation));
            defenseFists = null;
            if (defensePlayer is PlayerConfigDefinition fighter)
                defenseFists = new ArcadeWeaponDefinition(null, null, null, false, Vector3.zero,
                    fighter.UnarmedAttackDamage, fighter.UnarmedAttackCooldownSeconds, 0f, 0f, 0, 0f,
                    global::ArcadeWeaponBehavior.Melee, 1, 0f, fighter.UnarmedAttackRange, fighter.UnarmedMeleeArcDegrees);
        }

        /// <summary>新局由武器系统建立槽位集合，初始主武器占用第一槽。</summary>
        public void BeginRun(int capacity)=>State.Loadout=new SurvivorLoadout(capacity,"Rifle");

        /// <summary>角色准备好后，据点防守从拳头起步，街机幸存者显示初始步枪。</summary>
        internal void EquipStartingWeapon()
        {
            if (defenseFists.HasValue)
                TryEquipDefenseFists();
            else
                playerView.SetPlayerWeapon(weapon);
        }

        /// <summary>读取武器槽中某类武器的等级。</summary>
        public int WeaponLevel(string kind)=>State.Loadout?.LevelOf(kind)??0;
        public int WeaponSlotCapacity=>State.Loadout?.Capacity??0;
        public int UsedWeaponSlots=>State.Loadout?.UsedSlots??0;
        public string[] EquippedWeapons=>State.Loadout?.Weapons??Array.Empty<string>();

        /// <summary>询问槽位和等级上限是否允许获取或升级该武器。</summary>
        internal bool CanUpgradeWeapon(string kind)
            =>config!=null&&State.Loadout!=null&&State.Loadout.CanUpgrade(kind,config.MaximumWeaponLevel(kind));

        /// <summary>选择强化卡后提升对应武器等级；已有武器不会占用新的武器栏。</summary>
        internal bool TryUpgradeWeapon(string kind)
            =>CanUpgradeWeapon(kind)&&State.Loadout.TryUpgrade(kind,config.MaximumWeaponLevel(kind));

        /// <summary>武器卡读取当前与下一级效果，配置仍从统一 Survivor 配置读取。</summary>
        public bool TryGetUpgradeDetails(int id,out int level,out double currentBonus,out double nextBonus,out bool percentage)
        {
            level=0;currentBonus=nextBonus=0;percentage=false;
            if(config==null||Model.State==null||id<1||id>config.Upgrades.Count||!config.Upgrades[id-1].IsWeaponUpgrade)return false;
            var definition=config.Upgrades[id-1];level=Upgrades.LevelOf(id);
            currentBonus=definition.BonusAtLevel(level);nextBonus=definition.BonusAtLevel(level+1);
            percentage=definition.Kind=="Damage"||definition.Kind=="FireRate"||definition.Kind=="MoveSpeed";
            return true;
        }

        /// <summary>读取武器当前和下一级的效果；未拥有该武器时当前效果为空。</summary>
        public bool TryGetWeaponUpgrade(int id,out string kind,out int level,out SurvivorWeaponLevelDefinition current,out SurvivorWeaponLevelDefinition next)
        {
            kind=null;level=0;current=next=null;
            if(config==null||State.Loadout==null||id<1||id>config.Upgrades.Count||!config.Upgrades[id-1].IsWeapon)return false;
            kind=config.Upgrades[id-1].Kind;level=State.Loadout.LevelOf(kind);
            if(!State.Loadout.CanUpgrade(kind,config.MaximumWeaponLevel(kind)))return false;
            current=level>0?config.WeaponLevel(kind,level):null;
            next=config.WeaponLevel(kind,level+1);
            return true;
        }

        /// <summary>退出本局时清除核心步枪弹丸状态。</summary>
        public void Stop()
        {
            defenseWeapon = null;
            defenseAttackHeld = false;
            crossbowCycleSeconds = 0f;
            State.Stop();
        }

        /// <summary>步枪射线攻击范围随昼夜切换，和玩家照明共用同一规则。</summary>
        private float CurrentAimRange=>Player.CurrentAimRange;

        /// <summary>唯一战斗帧在既有时钟位置推进步枪冷却。</summary>
        internal void AdvanceFrameClock(float deltaTime)=>fireClock-=deltaTime;

        /// <summary>街机幸存者步枪继续按原规则自动索敌。</summary>
        internal void TickPrimaryWeapon(Vector2 moveInput) => Fire(moveInput);

        /// <summary>据点手持武器朝玩家指定的方向攻击，冷却期间仍可转动瞄准。</summary>
        internal void TickDefensePrimaryWeapon(Vector2 moveInput, Vector2? aimPoint, bool attackHeld)
        {
            bool pressed = attackHeld && !defenseAttackHeld;
            defenseAttackHeld = attackHeld;
            if (!aimPoint.HasValue)
            {
                FaceMovementWhenNotFiring(moveInput);
                return;
            }

            var direction = aimPoint.Value - player;
            if (direction.sqrMagnitude <= .0001f) return;
            facing = direction.normalized;
            if (pressed && HasRifleEquipped && Magazine.Rounds == 0 && !Magazine.IsReloading)
                this.SendEvent(new DefenseSoundCueEvent(DefenseSoundCueKind.DryFire));
            if (!attackHeld || fireClock > 0f) return;

            if (defenseWeapon is ArcadeWeaponDefinition equipped)
            {
                if (equipped.Behavior == global::ArcadeWeaponBehavior.Melee)
                    SwingDefenseWeapon(equipped);
                else
                    ShootDefenseArrow(equipped);
            }
            else if (Magazine.CanFire && TryFirePrimary() &&
                     FireRifle(config.WeaponLevel("Rifle", State.Loadout.LevelOf("Rifle"))))
                this.GetSystem<DefenseGroundWeaponSystem>()?.WearHeldWeapon();
        }

        /// <summary>武器在同一视野内，且与角色之间没有墙体。</summary>
        internal bool CanReachGroundWeapon(Vector2 position) => arenaView != null &&
            arenaView.IsSurvivorPointVisible(position) && !Blocked(player, position);

        /// <summary>手持表现切换时保持步枪弹匣和当前攻击冷却。</summary>
        internal bool TryEquipDefenseWeapon(string id)
        {
            if (!TryResolveDefenseWeapon(id, out var replacement)) return false;
            if (EquippedPrimary.Id != id) crossbowCycleSeconds = 0f;
            defenseWeapon = replacement;
            rifleFacingTarget = 0;
            playerView.SetPlayerWeapon(EquippedPrimary);
            return true;
        }

        /// <summary>收起手持武器并切换到拳头，保留弹药和攻击冷却。</summary>
        internal bool TryEquipDefenseFists()
        {
            if (!defenseFists.HasValue || IsDefenseUnarmed) return false;
            crossbowCycleSeconds = 0f;
            defenseWeapon = defenseFists;
            rifleFacingTarget = 0;
            playerView.SetPlayerWeapon((string)null);
            return true;
        }

        /// <summary>拾取前确认武器可以作为据点手持武器。</summary>
        internal bool CanEquipDefenseWeapon(string id) => TryResolveDefenseWeapon(id, out _);

        private bool TryResolveDefenseWeapon(string id, out ArcadeWeaponDefinition? replacement)
        {
            replacement = null;
            if (string.IsNullOrEmpty(id) || catalog == null) return false;
            if (id == weapon.Id) return true;
            foreach (var candidate in catalog.Weapons)
            {
                if (candidate.Id != id) continue;
                if (candidate.Behavior != global::ArcadeWeaponBehavior.Melee &&
                    (candidate.Behavior != global::ArcadeWeaponBehavior.Direct || candidate.MuzzleFlash ||
                     candidate.ProjectileSpeed <= 0f || candidate.ProjectileLifetimeSeconds <= 0f ||
                     string.IsNullOrEmpty(candidate.ProjectileVisualResourceName))) return false;
                replacement = candidate;
                return true;
            }
            return false;
        }

        /// <summary>弓弩沿瞄准方向发射单箭，共用弹丸预算与命中结算。</summary>
        private void ShootDefenseArrow(ArcadeWeaponDefinition equipped)
        {
            if (!TryFirePrimary()) return;
            var arrow = new ArcadeProjectileRuntime
            {
                Id = Model.NextEntityId(),
                Position = player,
                Velocity = facing * equipped.ProjectileSpeed,
                Damage = (int)Math.Min(int.MaxValue, equipped.Damage * (1 + Bonus("Damage"))),
                RemainingSeconds = equipped.ProjectileLifetimeSeconds,
                SourceWeaponId = equipped.Id,
                ProjectileVisualResourceName = equipped.ProjectileVisualResourceName
            };
            bullets.Add(arrow.Id, arrow);
            fireClock = equipped.FireIntervalSeconds / (float)(1 + Bonus("FireRate"));
            if (equipped.Id == CrossbowId) crossbowCycleSeconds = fireClock;
            playerView.SetPlayerFireSequence(++fireSequence, fireClock);
            this.GetSystem<DefenseGroundWeaponSystem>()?.WearHeldWeapon();
        }

        /// <summary>先播短促发射反馈，再用剩余攻击冷却推进弩的装填动作。</summary>
        internal bool TryGetCrossbowReloadProgress(out float progress)
        {
            progress = 0f;
            if (crossbowCycleSeconds <= 0f || fireClock <= 0f) return false;
            float reloadSeconds = crossbowCycleSeconds * (1f - CrossbowRecoilFraction);
            if (fireClock > reloadSeconds) return false;
            progress = 1f - fireClock / reloadSeconds;
            return true;
        }

        /// <summary>沿当前朝向挥击，伤害扇形内未被遮挡的可见目标。</summary>
        private void SwingDefenseWeapon(ArcadeWeaponDefinition blade)
        {
            float range = blade.MeleeRange;
            fireClock = blade.FireIntervalSeconds;
            if (IsDefenseUnarmed)
            {
                playerView.PlayDefenseFistPunch(fireClock);
                this.SendEvent(new DefenseSoundCueEvent(DefenseSoundCueKind.FistSwing));
            }
            else playerView.SetPlayerFireSequence(++fireSequence, fireClock);
            float minimumDot = Mathf.Cos(blade.MeleeArcDegrees * .5f * Mathf.Deg2Rad);
            bool effectiveHit = false;
            EnemyOwner.QueryTargets(player, range, targetCandidates);
            foreach (var id in targetCandidates)
            {
                if (!TryGetMeleeTarget(id, out var enemy)) continue;
                var offset = enemy.Position - player;
                if (offset.sqrMagnitude > range * range ||
                    (offset.sqrMagnitude > .0001f && Vector2.Dot(facing, offset.normalized) < minimumDot)) continue;
                effectiveHit |= blade.Damage > 0;
                EnemyOwner.ApplyDamage(id, blade.Damage, player);
                this.SendEvent(new DefenseSoundCueEvent(DefenseSoundCueKind.MeleeHit, enemy.Position));
            }
            var mapBuild = this.GetSystem<MapBuildSystem>();
            int closestObject = 0;
            float closestDistance = range;
            if (mapBuild?.HasDestructibleObjects == true)
            {
                FindMeleeObject(obstacles);
                FindMeleeObject(mapBuild.HitOnlyShapes);
                if (closestObject != 0)
                    effectiveHit |= mapBuild.ApplyObjectDamage(closestObject, blade.Damage);
            }

            if (effectiveHit && !IsDefenseUnarmed)
                this.GetSystem<DefenseGroundWeaponSystem>()?.WearHeldWeapon();

            void FindMeleeObject(IReadOnlyList<ArcadeObstacleDefinition> candidates)
            {
                foreach (var obstacle in candidates)
                {
                    if (obstacle.DestructibleObjectId == 0) continue;
                    Vector2 offset = obstacle.Center - player;
                    if (offset.sqrMagnitude > .0001f && Vector2.Dot(facing, offset.normalized) < minimumDot) continue;
                    if (!SurvivorCombatGeometryUtility.TryHitDestructibleObject(player, obstacle.Center, obstacles,
                            mapBuild.HitOnlyShapes, out int objectId, out float fraction) ||
                        objectId != obstacle.DestructibleObjectId)
                        continue;

                    float distance = offset.magnitude * fraction;
                    if (distance > closestDistance) continue;
                    closestObject = objectId;
                    closestDistance = distance;
                }
            }
        }

        /// <summary>沿用现有地面可攻击判定，避免击中尚未进入地面的敌人。</summary>
        private bool TryGetMeleeTarget(int id, out SurvivorEnemySnapshot enemy) =>
            EnemyOwner.TryGetTarget(id, out enemy) && enemy.Health > 0 && CanSeeTarget(enemy.Position) &&
            !Blocked(player, enemy.Position) && EnemyOwner.CanAimGroundBody(id, player, .75f);
        /// <summary>由幸存者帧编排者推进共享弹丸集合。</summary>
        internal void AdvanceProjectileFrame(float deltaTime)=>AdvanceBullets(deltaTime);

        /// <summary>无人机复用核心武器的弹丸数量、伤害和改装规则。</summary>
        internal bool TryShootDrone(Vector2 origin,Vector2 direction,SurvivorWeaponLevelDefinition level,out float cooldown)
        {
            cooldown=0;if(!TryFirePrimary())return false;
            int shots=ShootWeaponVolley(origin,direction,level,"Drone",config.MaxProjectiles-bullets.Count);
            if(shots<=0)return false;
            cooldown=level.FireIntervalSeconds/(float)(1+Bonus("FireRate"));return true;
        }

        /// <summary>把本帧弹丸状态发送给画面接口；规则数据保留在武器模型中。</summary>
        internal void PresentProjectiles()
        {
            foreach(var bullet in bullets.Values)
            {
                if(bullet.SourceWeaponId=="survivor.drone")
                    projectileView.SetDroneProjectile(bullet.Id,bullet.Position,bullet.Velocity.normalized,weapon.ProjectileVisualResourceName,droneVisual.VisualOffset.y);
                else projectileView.SetProjectile(bullet.Id,false,bullet.Position,bullet.Velocity.normalized,
                    bullet.ProjectileVisualResourceName ?? weapon.ProjectileVisualResourceName,!Modifiers.IsSplitProjectile(bullet.Id));
            }
        }

        /// <summary>计算当前强化总加成，供武器发射时冻结实际数值。</summary>
        private double Bonus(string kind)
        {
            double value=0;
            foreach(var upgrade in config.WeaponUpgrades)
                if(upgrade.Kind==kind)value+=upgrade.BonusAtLevel(Upgrades.LevelOf(upgrade.CardId));
            return value;
        }

        /// <summary>敌人可见且无遮挡时步枪才自动发射，沿用最近目标和编号打平规则。</summary>
        private void Fire(Vector2 moveInput)
        {
            if(fireClock>0){UpdateFacingBetweenRifleShots(moveInput);return;}
            var level=config.WeaponLevel("Rifle",State.Loadout.LevelOf("Rifle"));
            float range=Mathf.Min(CurrentAimRange,level.Range);
            EnemyOwner.QueryTargets(player,range,targetCandidates);
            int target=0;float nearest=range*range;
            foreach(int id in targetCandidates)
            {
                if(!EnemyOwner.TryGetTarget(id,out var enemy)||enemy.Health<=0)continue;
                float distance=(enemy.Position-player).sqrMagnitude;
                if(distance>nearest||!CanSeeTarget(enemy.Position)||Blocked(player,enemy.Position)||!EnemyOwner.CanAimGroundBody(id,player,.75f))continue;
                if(distance==nearest&&target!=0&&id>target)continue;
                target=id;nearest=distance;
            }
            if(target==0||!Magazine.CanFire||!TryFirePrimary())
            {FaceMovementWhenNotFiring(moveInput);return;}
            rifleFacingTarget=target;
            if(!EnemyOwner.TryGetTarget(target,out var selected))return;
            var aim=selected.Position-player;
            if(aim.sqrMagnitude>.0001f)facing=aim.normalized;
            FireRifle(level);
        }

        /// <summary>手动与自动步枪共用齐射、冷却和开火表现。</summary>
        private bool FireRifle(SurvivorWeaponLevelDefinition level)
        {
            fireClock=level.FireIntervalSeconds/(float)(1+Bonus("FireRate"));
            int fired = ShootRifleVolley(level);
            playerView.SetPlayerFireSequence(++fireSequence, fireClock);
            return fired > 0;
        }

        /// <summary>冷却中只检查上次目标；失效后立即恢复移动朝向。</summary>
        private void UpdateFacingBetweenRifleShots(Vector2 moveInput)
        {
            if(rifleFacingTarget!=0&&Magazine.CanFire&&
                EnemyOwner.TryGetTarget(rifleFacingTarget,out var enemy)&&enemy.Health>0)
            {
                float range=Mathf.Min(CurrentAimRange,config.WeaponLevel("Rifle",State.Loadout.LevelOf("Rifle")).Range);
                var direction=enemy.Position-player;
                if(direction.sqrMagnitude<=range*range&&CanSeeTarget(enemy.Position)&&!Blocked(player,enemy.Position)&&
                    EnemyOwner.CanAimGroundBody(rifleFacingTarget,player,.75f))
                {
                    if(direction.sqrMagnitude>.0001f)facing=direction.normalized;
                    return;
                }
            }
            FaceMovementWhenNotFiring(moveInput);
        }

        /// <summary>无有效射击时跟随移动输入，松开后保留最后朝向。</summary>
        private void FaceMovementWhenNotFiring(Vector2 moveInput)
        {
            rifleFacingTarget=0;
            if(moveInput.sqrMagnitude>.0001f)facing=moveInput.normalized;
        }

        /// <summary>步枪齐射逐颗扣弹，余弹和共用弹丸预算共同限制条数。</summary>
        private int ShootRifleVolley(SurvivorWeaponLevelDefinition level)
        {
            return ShootWeaponVolley(player,facing,level,"Rifle",Math.Min(Magazine.Rounds,config.MaxProjectiles-bullets.Count));
        }

        /// <summary>齐射强化只作用于选中的武器；后续弹丸效果沿用发射时的武器设置。</summary>
        private int ShootWeaponVolley(Vector2 origin,Vector2 baseDirection,SurvivorWeaponLevelDefinition level,string owner,int budget)
        {
            int count=1;float spacing=0;
            foreach(var upgrade in config.WeaponUpgrades)
            {
                if(upgrade.TargetWeapon!=owner||upgrade.ModifierKind!="Multishot")continue;
                count+=Upgrades.LevelOf(upgrade.CardId)>0?upgrade.EffectCount(Upgrades.LevelOf(upgrade.CardId)):0;
                spacing=upgrade.EffectAngleDegrees;break;
            }
            count=Math.Min(count,Math.Max(0,budget));
            int fired=0;
            for(int i=0;i<count;i++)
            {
                if(owner=="Rifle"&&!Magazine.TryConsumeRound())break;
                float angle=(i-(count-1)*.5f)*spacing*Mathf.Deg2Rad;
                var direction=new Vector2(baseDirection.x*Mathf.Cos(angle)-baseDirection.y*Mathf.Sin(angle),baseDirection.x*Mathf.Sin(angle)+baseDirection.y*Mathf.Cos(angle));
                Shoot(origin,direction,level,owner);
                fired++;
            }
            return fired;
        }

        /// <summary>全部武器共享弹丸预算，伤害、寿命和来源在发射时冻结。</summary>
        private void Shoot(Vector2 origin,Vector2 direction,SurvivorWeaponLevelDefinition level,string kind)
        {
            var bullet=new ArcadeProjectileRuntime
            {
                Id=Model.NextEntityId(),Position=origin,Velocity=direction*level.ProjectileSpeed,
                Damage=(int)Math.Min(int.MaxValue,level.Damage*(1+Bonus("Damage"))),
                RemainingSeconds=level.ProjectileLifetimeSeconds,
                SourceWeaponId=kind=="Drone"?"survivor.drone":config.WeaponId
            };
            bullets.Add(bullet.Id,bullet);Modifiers.SnapshotProjectile(bullet,kind);
        }

        /// <summary>弹丸达到预算时先回收最早的分裂弹，保证主武器仍可发射。</summary>
        private bool TryFirePrimary()
        {
            if(bullets.Count<config.MaxProjectiles)return true;
            if(!Modifiers.TryGetOldestSplitProjectile(out int oldest))return false;
            RemoveProjectile(oldest);return true;
        }

        private void RemoveProjectile(int id)
        {
            if(!bullets.Remove(id))return;
            Modifiers.OnProjectileRemoved(id);projectileView?.RemoveProjectile(id);
        }

        /// <summary>沿用既有逐点扫描与包含端点的墙体阻挡规则。</summary>
        private bool Blocked(Vector2 from,Vector2 to)=>SurvivorCombatGeometryUtility.IsBlocked(from,to,obstacles);

        /// <summary>自动索敌需同时满足视锥与人物视线可达。</summary>
        private bool CanSeeTarget(Vector2 position)=>arenaView.IsArenaTargetVisible(position)&&arenaView.IsSurvivorPointVisible(position);
        /// <summary>敌人和在途弹丸需留在玩家当前亮区。</summary>
        private bool InsidePlayerVisibility(Vector2 position)=>Player.IsInsideVisibility(position);
        /// <summary>更新飞行中的弹丸并处理武器改装效果。</summary>
        private void AdvanceBullets(float dt)
        {
            EnemyOwner.EnsureHordeSpatial();expiredBullets.Clear();Modifiers.ClearPendingChildren();
            var mapBuild = this.GetSystem<MapBuildSystem>();
            bool defending = this.GetSystem<DefenseRunSystem>()?.IsActive == true;
            foreach(var bullet in bullets.Values)
            {
                var old=bullet.Position;bool limited=bullet.SourceWeaponId!="survivor.drone";
                if(limited&&!InsidePlayerVisibility(old)){expiredBullets.Add(bullet.Id);continue;}
                float step=Mathf.Min(dt,Mathf.Max(0,bullet.RemainingSeconds));var next=old+bullet.Velocity*step;bullet.RemainingSeconds-=dt;
                State.segmentHits.Clear();EnemyOwner.QueryTargets(old,next,EnemyOwner.MaximumEnemyRadius,segmentCandidates);
                var segment=next-old;float length=segment.magnitude;
                foreach(int id in segmentCandidates)
                {
                    if(bullet.HitEnemyIds.Contains(id)||!EnemyOwner.TryGetTarget(id,out var enemy))continue;
                    if(limited&&!InsidePlayerVisibility(enemy.Position))continue;
                    float fraction;
                    if(enemy.GroundEntryActive)
                    {
                        float height=bullet.SourceWeaponId=="survivor.drone"?droneVisual.VisualOffset.y:.75f;
                        if(!EnemyOwner.TryGroundBodySweep(id,old,next,height,out fraction))continue;
                    }
                    else
                    {
                        float projection=length<=.000001f?0:Vector2.Dot(enemy.Position-old,segment/length);
                        var closest=old+(length<=.000001f?Vector2.zero:segment/length)*Mathf.Clamp(projection,0,length);
                        float radius=enemy.BodyRadius;if((enemy.Position-closest).sqrMagnitude>radius*radius)continue;
                        float perpendicular=Mathf.Max(0,(enemy.Position-old).sqrMagnitude-projection*projection);
                        fraction=length<=.000001f?0:Mathf.Clamp01((projection-Mathf.Sqrt(Mathf.Max(0,radius*radius-perpendicular)))/length);
                    }
                    State.segmentHits.Add((id,fraction));
                }
                State.segmentHits.Sort((a,b)=>{int order=a.Fraction.CompareTo(b.Fraction);return order!=0?order:a.Id.CompareTo(b.Id);});
                int objectId = 0;
                float objectFraction = 1f;
                bool hitsObject = limited && mapBuild?.HasDestructibleObjects == true &&
                    SurvivorCombatGeometryUtility.TryHitDestructibleObject(old, next, obstacles,
                        mapBuild.HitOnlyShapes, out objectId, out objectFraction);
                bool remove=false;
                foreach(var hit in State.segmentHits)
                {
                    if (hitsObject && hit.Fraction >= objectFraction) break;
                    if(!EnemyOwner.TryGetTarget(hit.Id,out var enemy))continue;
                    var point=Vector2.Lerp(old,next,hit.Fraction);if(Blocked(old,point)){remove=true;break;}
                    bullet.HitEnemyIds.Add(hit.Id);EnemyOwner.ApplyDamage(enemy.Id,bullet.Damage,enemy.Position-bullet.Velocity);
                    if (limited && defending && bullet.ProjectileVisualResourceName == null)
                        this.SendEvent(new DefenseSoundCueEvent(DefenseSoundCueKind.BulletHit, point));
                    Modifiers.OnProjectileHit(bullet,hit.Id,point);
                    bullet.RemainingHits=Math.Max(1,bullet.RemainingHits)-1;
                    if(bullet.RemainingHits==0){remove=true;break;}
                }
                if (!remove && hitsObject)
                {
                    mapBuild.ApplyObjectDamage(objectId, bullet.Damage);
                    remove = true;
                }
                bullet.Position=next;
                if(remove||bullet.RemainingSeconds<=0||Blocked(old,next)||(limited&&!InsidePlayerVisibility(next)))expiredBullets.Add(bullet.Id);
            }
            foreach(int id in expiredBullets)RemoveProjectile(id);
            foreach(var child in Modifiers.PendingChildren){bullets.Add(child.Id,child);Modifiers.RegisterSplitProjectile(child.Id);}
            Modifiers.ClearPendingChildren();EnemyOwner.InvalidateSpatialFrame();
        }
    }
}
