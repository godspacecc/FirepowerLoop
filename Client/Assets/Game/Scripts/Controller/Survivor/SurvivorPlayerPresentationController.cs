using System;
using Cysharp.Threading.Tasks;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者玩家表现控制器，负责显示玩家模型、动作、冲刺和开火反馈。</summary>
    public sealed class SurvivorPlayerPresentationController : ISurvivorPlayerPresentationPort, IDisposable
    {
        /// <summary>街机平面角色每帧向地面保持的小幅接触距离，由角色控制器阻挡。</summary>
        private const float PlayerGroundContactDistance = 0.1f;
        private const string SharedVisualAddress = "Prefabs/SceneObjects/Arcade/ArcadeObstacleVisualSet";

        private Transform combatRoot;
        private Transform mapRoot;
        private ICharacterMotorPort playerMotor;
        private SurvivorDashPresentation dashPresentation;
        private bool pendingRegionPosition;
        private bool hasPlayerHealthBaseline;
        private bool hasPlayerAliveBaseline;
        private int lastPlayerHealth;
        private bool hasPlayerFireSequence;
        private int lastPlayerFireSequence;
        private string currentWeaponId;
        private float currentWeaponFireIntervalSeconds;
        private bool currentWeaponIsMelee;
        private float lastFireSoundTime = float.NegativeInfinity;
        private Vector3 lastShotMuzzle;
        private bool hasLastShotMuzzle;
        private bool survivorHitFeedbackActive;
        private int dashTemplateGeneration;
        private DashTemplateLoad dashTemplateLoad;

        /// <summary>喷火声归属本地玩家；一次点火与一条循环成对释放，不随每发叠加。</summary>
        private AudioPlaybackHandle flameIgnitionSound, flameLoopSound;
        /// <summary>保留句柄所属音频系统，离场时不再访问架构创建新系统。</summary>
        private AudioSystem flameAudioOwner;
        /// <summary>由幸存者唯一战斗帧推进的停火余量。</summary>
        private float flameSoundRemaining;
        private float FlameSoundReleaseSeconds => Mathf.Max(0f, currentWeaponFireIntervalSeconds) + .06f;

        /// <summary>冲刺表现资源加载状态，负责保存模板加载结果和等待操作。</summary>
        private sealed class DashTemplateLoad
        {
            public int Generation;
            public bool Released;
            public ResourceLoadHandle Handle;
        }

        /// <summary>为测试夹具和组合入口绑定明确的根节点与正式玩家端口。</summary>
        internal void Bind(Transform combatRoot, Transform mapRoot, ICharacterMotorPort playerMotor)
        {
            if (this.combatRoot == combatRoot && this.mapRoot == mapRoot && this.playerMotor == playerMotor)
                return;

            StopFlamethrowerAudio();
            ClearDashVisuals();
            this.combatRoot = combatRoot;
            this.mapRoot = mapRoot;
            this.playerMotor = playerMotor;
            ResetRunState();
        }

        /// <summary>启用正式玩家的幸存者移动与受击表现。</summary>
        public void Begin(Transform combatRoot, Transform mapRoot, ICharacterMotorPort playerMotor)
        {
            End();
            Bind(combatRoot, mapRoot, playerMotor);
            pendingRegionPosition = true;
            playerMotor?.SetArcadePresentationActive(true);
            LoadDashTemplateAsync().Forget();
        }

        /// <summary>释放本模块持有的音效、冲刺对象和玩家 HUD 状态。</summary>
        public void End()
        {
            StopFlamethrowerAudio();
            SetSurvivorHitFeedbackActive(false);
            ClearDashVisuals();
            dashTemplateGeneration++;
            ReleaseDashTemplate(dashTemplateLoad);
            dashTemplateLoad = null;
            if (playerMotor != null)
            {
                playerMotor.HideActionProgress();
                playerMotor.SetAmmoHud(false, 0, 0);
                playerMotor.SetArcadeWeaponPresentation((string)null);
                playerMotor.SetArcadePresentationActive(false);
            }
            combatRoot = null;
            mapRoot = null;
            playerMotor = null;
            ResetRunState();
        }

        /// <summary>记录冲刺模板；模板由 Content 的独立加载句柄管理。</summary>
        internal void BindTemplates(Transform dashTemplate)
        {
            ClearDashVisuals();
            if (combatRoot != null && dashTemplate != null)
                dashPresentation = new SurvivorDashPresentation(combatRoot, dashTemplate);
        }

        /// <summary>冲刺只需要可选表现模板；独立持有地址句柄，不依赖其他模块加载成功。</summary>
        private async UniTaskVoid LoadDashTemplateAsync()
        {
            var state = new DashTemplateLoad { Generation = ++dashTemplateGeneration };
            dashTemplateLoad = state;
            bool retain = false;
            var expectedRoot = combatRoot;
            var completion = new UniTaskCompletionSource<GameObject>();
            try
            {
                state.Handle = ResourceLoader.LoadAssetAsync<GameObject>(SharedVisualAddress,
                    prefab => completion.TrySetResult(prefab));
                var prefab = await completion.Task;
                if (!IsCurrentDashLoad(state, expectedRoot)) return;
                var template = prefab != null ? prefab.transform.Find("Content/Dash") : null;
                if (template == null)
                {
                    Log.Error("[SurvivorPlayerPresentationController] 冲刺视觉模板缺失：" + SharedVisualAddress);
                    return;
                }
                BindTemplates(template);
                retain = true;
            }
            catch (Exception exception)
            {
                if (IsCurrentDashLoad(state, expectedRoot))
                    Log.Error("[SurvivorPlayerPresentationController] 冲刺视觉加载失败：" + exception.Message);
            }
            finally
            {
                if (!retain)
                {
                    ReleaseDashTemplate(state);
                    if (ReferenceEquals(dashTemplateLoad, state)) dashTemplateLoad = null;
                }
                else if (!ReferenceEquals(dashTemplateLoad, state)) ReleaseDashTemplate(state);
            }
        }

        private bool IsCurrentDashLoad(DashTemplateLoad state, Transform expectedRoot) =>
            !state.Released && state.Generation == dashTemplateGeneration &&
            ReferenceEquals(dashTemplateLoad, state) && combatRoot != null && combatRoot == expectedRoot;

        private static void ReleaseDashTemplate(DashTemplateLoad state)
        {
            if (state == null || state.Released) return;
            state.Released = true;
            if (state.Handle.IsValid) ResourceLoader.Release(state.Handle);
            state.Handle = ResourceLoadHandle.Empty;
        }

        /// <summary>只把已有基线上的可见生命下降解释为受击。</summary>
        internal static int CalculateHealthLoss(bool hasBaseline, int previous, int current, bool visible = true)
            => hasBaseline && visible ? Mathf.Max(0, previous - current) : 0;

        /// <summary>按权威位置、朝向与存活状态投影正式玩家。</summary>
        public void SetPlayer(Vector2 position, Vector2 facing, bool visible, bool invulnerable)
        {
            if (!visible) StopFlamethrowerAudio();
            dashPresentation?.Move(position, visible);
            if (playerMotor == null || !playerMotor.IsValid || mapRoot == null) return;

            bool playTransition = hasPlayerAliveBaseline;
            hasPlayerAliveBaseline = true;
            playerMotor.SetAlivePresentation(visible, playTransition);
            playerMotor.SetArcadeProtectionActive(visible && invulnerable);
            if (!visible)
            {
                if (!playTransition)
                {
                    // 首帧已倒地仍投影权威位置；后续死亡停留在最后显示地点。
                    playerMotor.SetArcadeRegionPosition(mapRoot.TransformPoint(new Vector3(position.x, 0, position.y)));
                    if (facing.sqrMagnitude > .001f)
                        playerMotor.FaceDirection(mapRoot.TransformDirection(new Vector3(facing.x, 0, facing.y)));
                    pendingRegionPosition = false;
                }
                hasPlayerHealthBaseline = false;
                return;
            }

            var target = mapRoot.TransformPoint(new Vector3(position.x, 0f, position.y));
            if (pendingRegionPosition)
            {
                // 先留出碰撞皮肤间隙，再通过 Move 落地，避免出生或传送后悬空。
                playerMotor.SetArcadeRegionPosition(target + mapRoot.up * PlayerGroundContactDistance);
                pendingRegionPosition = false;
            }
            playerMotor.Move(target - playerMotor.Position - mapRoot.up * PlayerGroundContactDistance);
            if (facing.sqrMagnitude > .001f)
                playerMotor.FaceDirection(mapRoot.TransformDirection(new Vector3(facing.x, 0f, facing.y)));
        }

        /// <summary>只更新朝向与保护状态，不再次驱动位移或重置腿部动画。</summary>
        public void SetPlayerCombatState(Vector2 facing, bool invulnerable)
        {
            if (playerMotor == null || !playerMotor.IsValid || mapRoot == null) return;
            playerMotor.SetArcadeProtectionActive(invulnerable);
            if (facing.sqrMagnitude > .001f)
                playerMotor.FaceDirection(mapRoot.TransformDirection(new Vector3(facing.x, 0, facing.y)));
        }

        /// <summary>投影幸存者当前有效冲刺快照，不从无敌状态推断冲刺。</summary>
        public void SetPlayerDash(Vector2 position, Vector2 direction, float remaining, bool visible)
            => dashPresentation?.Set(position, direction, remaining, visible);

        /// <summary>只显示当前换弹进度，实际计时归弹匣系统。</summary>
        public void SetPlayerReload(bool active, float progress)
        {
            if (playerMotor == null || !playerMotor.IsValid) return;
            if (active) playerMotor.ShowActionProgress(progress, null);
            else playerMotor.HideActionProgress();
        }

        /// <summary>更新角色 HUD 中的弹匣快照。</summary>
        public void SetPlayerAmmo(bool visible, int current, int capacity)
            => playerMotor?.SetAmmoHud(visible, current, capacity);

        /// <summary>控制本地角色专属受击反馈，避免把它应用到普通玩法角色。</summary>
        public void SetSurvivorHitFeedbackActive(bool active)
        {
            survivorHitFeedbackActive = active;
            playerMotor?.SetSurvivorHitFeedbackActive(active);
        }

        /// <summary>按正式武器定义设置外观并记录后续动作/音效所需参数。</summary>
        public void SetPlayerWeapon(string weaponId)
        {
            RememberWeaponForAudio(weaponId);
            playerMotor?.SetArcadeWeaponPresentation(weaponId);
        }

        /// <summary>武器 ID、射速间隔和近战类型来自同一权威定义。</summary>
        public void SetPlayerWeapon(ArcadeWeaponDefinition weapon)
        {
            RememberWeaponForAudio(weapon.Id);
            currentWeaponFireIntervalSeconds = weapon.FireIntervalSeconds;
            currentWeaponIsMelee = weapon.Behavior == global::ArcadeWeaponBehavior.Melee;
            playerMotor?.SetArcadeWeaponPresentation(weapon);
        }

        /// <summary>新武器重置持枪声的连续状态和限频时钟。</summary>
        private void RememberWeaponForAudio(string weaponId)
        {
            if (string.Equals(currentWeaponId, weaponId, StringComparison.Ordinal)) return;
            StopFlamethrowerAudio();
            currentWeaponId = weaponId;
            currentWeaponFireIntervalSeconds = 0f;
            lastFireSoundTime = float.NegativeInfinity;
        }

        /// <summary>只在权威攻击序列变化时播放一次角色动作及开火声音。</summary>
        public void SetPlayerFireSequence(int sequence) => SetPlayerFireSequence(sequence, 0f);

        /// <summary>攻击间隔只影响近战动作节奏，不参与射速或伤害计算。</summary>
        public void SetPlayerFireSequence(int sequence, float attackIntervalSeconds)
        {
            if (hasPlayerFireSequence ? sequence != lastPlayerFireSequence : sequence > 0)
            {
                hasLastShotMuzzle = playerMotor != null && playerMotor.IsValid &&
                                    playerMotor.TryGetProjectileOrigin(Vector3.forward, out lastShotMuzzle);
                if (currentWeaponIsMelee)
                {
                    playerMotor?.PlayWeaponSwingFeedback(attackIntervalSeconds);
                    if (playerMotor != null && playerMotor.IsValid)
                        Game.Interface.SendEvent(new CombatSoundCueEvent(CombatSoundCueKind.Swing, 0, playerMotor.Position));
                }
                else playerMotor?.PlayProjectileFireFeedback();
                PlayFireSound();
            }
            lastPlayerFireSequence = sequence;
            hasPlayerFireSequence = true;
        }

        /// <summary>返回最近一次权威开火快照记录的枪口位置。</summary>
        public bool TryGetLastShotMuzzle(out Vector3 position)
        {
            position = lastShotMuzzle;
            return hasLastShotMuzzle;
        }

        /// <summary>把地图局部玩家位置反馈给拾取适配器和镜头相关表现。</summary>
        public bool TryGetPlayerPosition(out Vector2 position)
        {
            position = default;
            if (playerMotor == null || !playerMotor.IsValid || mapRoot == null) return false;
            var local = mapRoot.InverseTransformPoint(playerMotor.Position);
            position = new Vector2(local.x, local.z);
            return true;
        }

        /// <summary>幸存者权威受伤后才触发正式角色的推力反馈。</summary>
        public void PlaySurvivorPlayerHit(Vector2 push)
        {
            if (mapRoot != null && survivorHitFeedbackActive)
                playerMotor?.PlaySurvivorHurtFeedback(mapRoot.TransformDirection(new Vector3(push.x, 0, push.y)));
        }

        /// <summary>生命快照差值只用于既有受击动作与伤害飘字；首次同步建立基线。</summary>
        public void SetPlayerHealth(int current, int maximum)
        {
            var damage = CalculateHealthLoss(hasPlayerHealthBaseline, lastPlayerHealth, current);
            if (damage > 0)
            {
                playerMotor?.PlayHurtFeedback();
                playerMotor?.ShowDamage(damage);
            }
            lastPlayerHealth = current;
            hasPlayerHealthBaseline = true;
        }

        /// <summary>幸存者唯一战斗帧只推进本玩家控制器所拥有的短反馈。</summary>
        public void TickPlayerFeedback(float deltaTime)
        {
            TickFlamethrowerAudio(deltaTime);
            dashPresentation?.Tick(deltaTime);
            playerMotor?.TickCombatFeedback(deltaTime);
        }

        /// <summary>暂停或换枪时幂等停止本地持枪循环声。</summary>
        public void StopPlayerFireAudio() => StopFlamethrowerAudio();

        /// <summary>未识别的武器保持静音。</summary>
        private static string ResolveFireSoundName(string weaponId)
        {
            switch (weaponId)
            {
                case "arcade.weapon.basic": return "ArcadeFireBasic";
                case "arcade.weapon.rapid": return "ArcadeFireRapid";
                case "arcade.weapon.piercing": return "ArcadeFirePiercing";
                case "arcade.weapon.rocket":
                case "arcade.weapon.grenade": return "ArcadeFireLauncher";
                default: return null;
            }
        }

        /// <summary>按已导入音频的尾音长度限制高速武器音效；规则层仍逐发结算。</summary>
        private static bool CanPlayFireSound(string weaponId, float elapsed)
        {
            switch (weaponId)
            {
                case "arcade.weapon.rapid": return elapsed >= 0.18f;
                default: return true;
            }
        }

        /// <summary>仅单人战场播放武器声音；音频由地图卸载过程清理。</summary>
        private void PlayFireSound()
        {
            if (combatRoot == null || mapRoot == null || playerMotor == null || !playerMotor.IsValid) return;
            if (currentWeaponId == "arcade.weapon.flamethrower")
            {
                PlayFlamethrowerSound(Game.Interface.GetSystem<AudioSystem>(),
                    hasLastShotMuzzle ? lastShotMuzzle : playerMotor.Position);
                return;
            }
            var soundName = ResolveFireSoundName(currentWeaponId);
            if (soundName == null) return;
            var now = Time.unscaledTime;
            if (!CanPlayFireSound(currentWeaponId, now - lastFireSoundTime)) return;
            var origin = hasLastShotMuzzle ? lastShotMuzzle : playerMotor.Position;
            Game.Interface.GetSystem<AudioSystem>()?.PlaySoundAt(soundName, origin, 18f, 10);
            lastFireSoundTime = now;
        }

        /// <summary>按攻击序列续期循环喷火声，异步加载失败后下一次攻击可重试。</summary>
        private void PlayFlamethrowerSound(AudioSystem audio, Vector3 position)
        {
            if (audio == null) return;
            if (flameAudioOwner != audio || !audio.IsSoundActive(flameLoopSound))
            {
                StopFlamethrowerAudio();
                flameAudioOwner = audio;
                flameIgnitionSound = audio.PlaySoundAt("ArcadeFireFlameStart", position, 18f, 10,
                    new SoundPlaybackOptions(.65f, 3f, FlameSoundReleaseSeconds));
                flameLoopSound = audio.PlayLoopAt("ArcadeFireFlameLoop", position, 18f, 10,
                    new SoundPlaybackOptions(.65f, 3f, 0f));
            }
            flameSoundRemaining = FlameSoundReleaseSeconds;
            audio.SetSoundPosition(flameIgnitionSound, position);
            audio.SetSoundPosition(flameLoopSound, position);
        }

        /// <summary>停火余量只在幸存者战斗表现帧推进。</summary>
        private void TickFlamethrowerAudio(float deltaTime)
        {
            if (flameAudioOwner == null) return;
            flameSoundRemaining -= Mathf.Max(0f, deltaTime);
            if (flameSoundRemaining <= 0f) { StopFlamethrowerAudio(); return; }
            if (playerMotor == null || !playerMotor.IsValid) return;
            var position = playerMotor.TryGetProjectileOrigin(Vector3.forward, out var muzzle) ? muzzle : playerMotor.Position;
            flameAudioOwner.SetSoundPosition(flameIgnitionSound, position);
            flameAudioOwner.SetSoundPosition(flameLoopSound, position);
        }

        /// <summary>离场、倒地、换枪和停火共用幂等释放。</summary>
        private void StopFlamethrowerAudio()
        {
            flameAudioOwner?.Stop(flameIgnitionSound);
            flameAudioOwner?.Stop(flameLoopSound);
            flameIgnitionSound = flameLoopSound = AudioPlaybackHandle.Empty;
            flameAudioOwner = null;
            flameSoundRemaining = 0f;
        }

        /// <summary>释放独立冲刺视觉对象。</summary>
        internal void ClearDashVisuals()
        {
            dashPresentation?.Dispose();
            dashPresentation = null;
        }

        /// <summary>每局清空表现基线与声音限频，不影响权威玩家数据。</summary>
        private void ResetRunState()
        {
            pendingRegionPosition = false;
            hasPlayerHealthBaseline = false;
            hasPlayerAliveBaseline = false;
            lastPlayerHealth = 0;
            hasPlayerFireSequence = false;
            lastPlayerFireSequence = 0;
            currentWeaponId = null;
            currentWeaponFireIntervalSeconds = 0f;
            currentWeaponIsMelee = false;
            lastFireSoundTime = float.NegativeInfinity;
            lastShotMuzzle = default;
            hasLastShotMuzzle = false;
            survivorHitFeedbackActive = false;
        }

        /// <summary>统一释放本控制器持有的玩家表现对象。</summary>
        public void Dispose() => End();
    }
}
