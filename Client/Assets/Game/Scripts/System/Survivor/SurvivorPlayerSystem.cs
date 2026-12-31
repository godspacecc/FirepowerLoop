using System;
using System.Collections.Generic;
using System.Linq;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者玩家战斗，负责更新移动和生命状态，并处理受伤与治疗。</summary>
    public sealed class SurvivorPlayerSystem : AbstractSystem
    {
        /// <summary>本局玩家数值配置。</summary>
        private SurvivorConfiguration config;
        /// <summary>提供场地和玩家碰撞规则的街机目录。</summary>
        private ArcadeConfigCatalogDefinition catalog;
        /// <summary>本局出生点及场地配置。</summary>
        private ArcadeRoundLayoutParameters layout;
        /// <summary>本局用于检查玩家移动的障碍物。</summary>
        private IReadOnlyList<ArcadeObstacleDefinition> obstacles = Array.Empty<ArcadeObstacleDefinition>();
        /// <summary>负责显示玩家移动和战斗状态的接口。</summary>
        private ISurvivorPlayerPresentationPort view;
        /// <summary>昼夜视距查询使用的本局经过时间。</summary>
        private double elapsedSeconds;
        /// <summary>当前地图的半场地尺寸。</summary>
        private float arenaHalfWidth;
        /// <summary>当前地图的半场地高度。</summary>
        private float arenaHalfHeight;

        /// <summary>玩家战斗状态的唯一 Model 所有者。</summary>
        private SurvivorPlayerModel Model => this.GetModel<SurvivorPlayerModel>();
        private SurvivorUpgradeSystem Upgrades => this.GetSystem<SurvivorUpgradeSystem>();

        /// <summary>查询玩家当前位置，不向调用方暴露可变 Model。</summary>
        public Vector2 Position => Model.Position;
        /// <summary>查询玩家当前朝向。</summary>
        public Vector2 Facing => Model.Facing;
        /// <summary>查询玩家当前生命。</summary>
        public int Health => Model.Health;
        /// <summary>查询玩家最大生命。</summary>
        public int MaximumHealth => Model.MaximumHealth;
        /// <summary>按昼夜计算的当前索敌视距。</summary>
        public float CurrentAimRange => config == null ? 0 :
            SurvivorDayNightRules.Range(config.AimRange, config.NightAimRange, elapsedSeconds);
        /// <summary>查询玩家是否仍处于受击保护期。</summary>
        public bool IsInvulnerable => Model.HurtClock > 0;
        /// <summary>本帧玩家输入或实际位移是否触发移动恢复限制。</summary>
        public bool MovedForRecovery { get; private set; }

        /// <summary>玩家系统没有单独帧回调，由幸存者协调系统显式推进。</summary>
        protected override void OnInit() { }
        protected override void OnDeinit() => Stop();

        /// <summary>设置本局场地、昼夜范围和玩家显示接口。</summary>
        public void Configure(SurvivorConfiguration survivor, ArcadeConfigCatalogDefinition arcade,
            ArcadeRoundLayoutParameters round, IReadOnlyList<ArcadeObstacleDefinition> arenaObstacles,
            ISurvivorPlayerPresentationPort combatView, Vector2? authoredHalfSize = null)
        {
            config = survivor ?? throw new ArgumentNullException(nameof(survivor));
            catalog = arcade ?? throw new ArgumentNullException(nameof(arcade));
            layout = round ?? throw new ArgumentNullException(nameof(round));
            obstacles = arenaObstacles ?? Array.Empty<ArcadeObstacleDefinition>();
            view = combatView ?? throw new ArgumentNullException(nameof(combatView));
            if (authoredHalfSize.HasValue)
            {
                arenaHalfWidth = authoredHalfSize.Value.x;
                arenaHalfHeight = authoredHalfSize.Value.y;
                return;
            }
            arenaHalfWidth = catalog.Rule.ArenaHalfWidth;
            arenaHalfHeight = catalog.Rule.ArenaHalfHeight;
            for (int i = 0; i < catalog.EarlyStages.Count; i++)
                if (catalog.EarlyStages[i].ArenaConfigNumber == layout.ArenaConfigNumber)
                {
                    arenaHalfWidth = catalog.EarlyStages[i].HalfWidth;
                    arenaHalfHeight = catalog.EarlyStages[i].HalfHeight;
                    break;
                }
        }

        /// <summary>地图制作改变固定障碍后，更换玩家所用的场景障碍。</summary>
        internal void ReplaceArenaObstacles(IReadOnlyList<ArcadeObstacleDefinition> current) => obstacles = current;

        /// <summary>波次刷新点作为玩家移动与建造额外使用的障碍。</summary>
        internal void AddWaveSpawnObstacles(Vector2[] points, float halfExtent)
        {
            if (points == null || points.Length == 0) return;
            obstacles = obstacles.Concat(points.Select(point =>
                new ArcadeObstacleDefinition(point.x, point.y, halfExtent, halfExtent, blocksProjectiles: false))).ToArray();
        }

        /// <summary>开始新局，按当前场地和障碍约束出生位置。</summary>
        public void BeginRun(Vector2 spawnPosition, int maximumHealth)
        {
            elapsedSeconds = 0;
            MovedForRecovery = false;
            Model.BeginRun(Resolve(spawnPosition, catalog.Rule.PlayerRadius), maximumHealth);
        }

        /// <summary>停止玩家行为时清除易跨局残留的受击时钟。</summary>
        public void Stop()
        {
            MovedForRecovery = false;
            Model.SetHurtClock(0);
        }

        /// <summary>显式同步本局时间，供昼夜视距与武器索敌共用。</summary>
        public void SetElapsedSeconds(double seconds) => elapsedSeconds = Math.Max(0, seconds);

        /// <summary>按现有移动速度、敌人接触减速和场地碰撞规则推进玩家。</summary>
        public void Advance(float deltaTime, Vector2 moveInput, float contactMoveMultiplier)
        {
            MovedForRecovery = moveInput.sqrMagnitude > .0001f;
            if (deltaTime <= 0) return;

            Vector2 previousPosition = Position;
            Vector2 movement = moveInput * (float)(config.PlayerMoveSpeed * (1 + Upgrades.Bonus("MoveSpeed"))) * deltaTime;
            if (movement.sqrMagnitude > 0)
                Model.SetPosition(ResolveMovement(Position + movement * contactMoveMultiplier));

            view?.SetPlayer(Position, Facing, true, IsInvulnerable);
            SyncPositionFromView();
            MovedForRecovery |= (Position - previousPosition).sqrMagnitude > .000001f;
        }

        /// <summary>按战斗帧时间推进玩家受击保护时钟。</summary>
        public void AdvanceHurtClock(float deltaTime) => Model.AdvanceHurtClock(deltaTime);

        /// <summary>敌人接触与敌方能力共用无敌门、生命结算及实际受伤通知。</summary>
        public bool TryApplyDamage(int damage, Vector2? source)
        {
            if (IsInvulnerable) return false;
            ApplyDamage(damage, source);
            Model.SetHurtClock(catalog.Rule.ContactInvulnerabilitySeconds);
            return true;
        }

        /// <summary>受伤时扣除实际生命、播放命中反馈并通知其他系统。</summary>
        private void ApplyDamage(int damage, Vector2? source)
        {
            if (damage <= 0 || Health <= 0) return;
            Model.ApplyDamage(damage);
            if (source.HasValue) view?.PlaySurvivorPlayerHit(Position - source.Value);
            this.SendEvent(new SurvivorPlayerHurtEvent());
        }

        /// <summary>每到整点恢复生命；不会复活已死亡玩家，并返回实际恢复量。</summary>
        public int TryHeal(int amount) => Model.ApplyHealing(amount);

        /// <summary>应用生命强化，并保留最大生命差额也恢复当前生命的旧规则。</summary>
        public void ApplyHealthUpgrade()
        {
            if (config == null) return;
            int maximum = config.PlayerMaxHealth + (int)Upgrades.Bonus("Health");
            Model.ApplyMaximumHealth(maximum);
        }

        /// <summary>由武器系统更新玩家朝向。</summary>
        public void SetFacing(Vector2 facing) => Model.SetFacing(facing);

        /// <summary>读取表现端校正后的玩家位置，并再次应用战场边界约束。</summary>
        public void SyncPositionFromView()
        {
            if (view != null && view.TryGetPlayerPosition(out var actualPosition))
                Model.SetPosition(ResolveMovement(actualPosition));
        }

        /// <summary>在原玩家表现阶段同步朝向、无敌闪烁和生命条。</summary>
        public void PresentCombatState()
        {
            view?.SetPlayerCombatState(Facing, IsInvulnerable);
            view?.SetPlayerHealth(Health, MaximumHealth);
        }

        /// <summary>统一处理玩家灯光半径内的目标可见性。</summary>
        public bool IsInsideVisibility(Vector2 position)
            => (position - Position).sqrMagnitude <= CurrentAimRange * CurrentAimRange;

        /// <summary>将玩家中心限制在场地内，并沿最短方向推出矩形障碍。</summary>
        private Vector2 Resolve(Vector2 position, float radius)
            => ResolvePosition(position, radius, arenaHalfWidth, arenaHalfHeight, obstacles);

        /// <summary>先处理地图障碍，再在据点防守中考虑当前的完工建筑。</summary>
        private Vector2 ResolveMovement(Vector2 destination)
        {
            float radius = catalog.Rule.PlayerRadius;
            destination = Resolve(destination, radius);
            if (this.GetModel<DefenseRunModel>()?.Active != true) return destination;
            return this.GetSystem<DefenseFacilitySystem>().ResolvePlayerMovement(Position, destination, radius);
        }

        /// <summary>检查完整建筑占地是否位于战场内，并与场地障碍和玩家身体分离。</summary>
        internal bool HasBuildingClearance(Vector2 position, Vector2 halfExtents)
        {
            if (catalog == null || float.IsNaN(position.x) || float.IsNaN(position.y) ||
                Mathf.Abs(position.x) + halfExtents.x > arenaHalfWidth ||
                Mathf.Abs(position.y) + halfExtents.y > arenaHalfHeight) return false;
            var playerOffset = Position - position;
            var playerRadius = catalog.Rule.PlayerRadius;
            var closest = new Vector2(Mathf.Clamp(playerOffset.x, -halfExtents.x, halfExtents.x),
                Mathf.Clamp(playerOffset.y, -halfExtents.y, halfExtents.y));
            if ((playerOffset - closest).sqrMagnitude < playerRadius * playerRadius) return false;
            var footprint = new Rect(position - halfExtents, halfExtents * 2f);
            foreach (var obstacle in obstacles)
                if (footprint.Overlaps(new Rect(obstacle.Center - obstacle.HalfExtents, obstacle.HalfExtents * 2f)))
                    return false;
            return true;
        }

        /// <summary>在边界和障碍内解析圆形玩家碰撞体的位置。</summary>
        internal static Vector2 ResolvePosition(Vector2 position, float radius, float halfWidth, float halfHeight,
            System.Collections.Generic.IReadOnlyList<ArcadeObstacleDefinition> arenaObstacles)
        {
            float horizontal = halfWidth - radius;
            float vertical = halfHeight - radius;
            Vector2 Clamp(Vector2 point) => new Vector2(
                Mathf.Clamp(point.x, -horizontal, horizontal),
                Mathf.Clamp(point.y, -vertical, vertical));

            var result = Clamp(position);
            if (arenaObstacles == null) return result;
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var obstacle in arenaObstacles)
                {
                    var half = obstacle.HalfExtents + Vector2.one * radius;
                    var local = result - obstacle.Center;
                    if (Mathf.Abs(local.x) >= half.x || Mathf.Abs(local.y) >= half.y) continue;
                    float pushX = half.x - Mathf.Abs(local.x);
                    float pushY = half.y - Mathf.Abs(local.y);
                    if (pushX <= pushY)
                        result.x = obstacle.Center.x + (local.x < 0f ? -half.x : half.x);
                    else
                        result.y = obstacle.Center.y + (local.y < 0f ? -half.y : half.y);
                    result = Clamp(result);
                }
            }
            return result;
        }
    }
}
