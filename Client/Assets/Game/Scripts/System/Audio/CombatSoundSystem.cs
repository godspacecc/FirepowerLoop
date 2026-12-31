using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>播放街机战斗中已确认的挥动和命中音效，不负责计算伤害。</summary>
    public enum CombatSoundCueKind
    {
        /// <summary>武器挥动但没有命中目标。</summary>
        Swing,
        /// <summary>近战武器命中身体。</summary>
        MeleeBody,
        /// <summary>子弹命中身体。</summary>
        BulletBody
    }

    /// <summary>街机战斗需要播放的声音通知；序号用于避免同一声音重复播放。</summary>
    public readonly struct CombatSoundCueEvent
    {
        public CombatSoundCueEvent(CombatSoundCueKind kind, int weaponItemId, Vector3 position, long sequence = 0)
        {
            Kind = kind;
            WeaponItemId = weaponItemId;
            Position = position;
            Sequence = sequence;
        }

        public CombatSoundCueKind Kind { get; }
        public int WeaponItemId { get; }
        public Vector3 Position { get; }
        public long Sequence { get; }
    }

    /// <summary>据点玩法已经发生的一次声音反馈。</summary>
    internal enum DefenseSoundCueKind
    {
        DryFire,
        FistSwing,
        MeleeHit,
        BulletHit,
        Pickup,
        WeaponSwitch
    }

    /// <summary>据点音效通知，命中位置使用地图局部坐标。</summary>
    internal readonly struct DefenseSoundCueEvent
    {
        internal DefenseSoundCueEvent(DefenseSoundCueKind kind, Vector2? hitPosition = null)
        {
            Kind = kind;
            HitPosition = hitPosition;
        }

        internal DefenseSoundCueKind Kind { get; }
        internal Vector2? HitPosition { get; }
    }

    /// <summary>战斗音效，负责根据战斗事件播放对应声音并清理地图音效。</summary>
    public sealed class CombatSoundSystem : AbstractSystem
    {
        /// <summary>子弹命中音量按玩家与命中点的距离调整，不受俯视镜头高度影响。</summary>
        private const float BulletHitGain = 0.18f;
        private const float BulletHitNearDistance = 2f;
        private const float BulletHitSilentDistance = 18f;
        /// <summary>本地图中由战斗事件触发的音效句柄。</summary>
        private readonly Queue<AudioPlaybackHandle> sounds = new Queue<AudioPlaybackHandle>();
        private readonly HashSet<(CombatSoundCueKind, Vector3)> sequenceCues = new HashSet<(CombatSoundCueKind, Vector3)>();
        /// <summary>步枪换弹通知的订阅，随系统释放。</summary>
        private IUnRegister rifleReloadSubscription;
        /// <summary>据点玩法声音的订阅和最近一次拾取声时间。</summary>
        private IUnRegister defenseSoundSubscription;
        private float lastPickupSoundTime = float.NegativeInfinity;
        private long sequence;
        private int lastSwing = -1, lastPunch = -1, lastBody = -1;
        private AudioSystem Audio => this.GetSystem<AudioSystem>();

        protected override void OnInit()
        {
            this.RegisterEvent<CombatSoundCueEvent>(OnCue);
            rifleReloadSubscription = this.RegisterEvent<SurvivorRifleReloadEvent>(OnRifleReload);
            defenseSoundSubscription = this.RegisterEvent<DefenseSoundCueEvent>(OnDefenseSound);
            this.RegisterEvent<AppStateChangedEvent>(evt =>
            {
                if (evt.Current != AppState.Playing)
                    StopSounds();
            });
            this.RegisterEvent<MapLoadingStartedEvent>(_ => ResetMap());
            this.RegisterEvent<MapCurrentReleasedEvent>(_ => ResetMap());
        }

        protected override void OnDeinit()
        {
            rifleReloadSubscription?.UnRegister();
            defenseSoundSubscription?.UnRegister();
            ResetMap();
        }

        /// <summary>仅在据点实战中取得可播放音效的本地玩家位置。</summary>
        private bool TryGetDefensePlayer(out PlayerPoseSnapshot player)
        {
            player = default;
            var defense = this.GetSystem<DefenseRunSystem>();
            if (defense?.IsActive != true || defense.Phase != DefenseRunPhase.Playing ||
                this.GetModel<AppStateModel>().CurrentState.Value != AppState.Playing)
                return false;

            var provider = this.GetUtility<IPlayerRuntimePortProvider>();
            return provider != null && provider.TryGetCurrentPlayerPose(out player, out _) &&
                   player.IsActive && player.MapInstanceId > 0 && player.UnitId == PlayerModel.LocalPlayerUnitId;
        }

        /// <summary>据点对局按本地玩家位置播放拔出或装入弹匣的声音。</summary>
        private void OnRifleReload(SurvivorRifleReloadEvent evt)
        {
            if (!TryGetDefensePlayer(out var player)) return;
            var name = evt.Completed ? "WeaponMagazineIn" : "WeaponMagazineOut";
            PlayBattleSound(name, player.Position, 18f, new SoundPlaybackOptions(0.65f, 3f, 0.2f));
        }

        /// <summary>用现有素材呈现空仓、出拳、命中、拾取和换装。</summary>
        private void OnDefenseSound(DefenseSoundCueEvent evt)
        {
            if (!TryGetDefensePlayer(out var player)) return;
            switch (evt.Kind)
            {
                case DefenseSoundCueKind.FistSwing:
                    OnCue(new CombatSoundCueEvent(CombatSoundCueKind.Swing, 0, player.Position));
                    break;
                case DefenseSoundCueKind.MeleeHit:
                case DefenseSoundCueKind.BulletHit:
                    var root = this.GetModel<MapSceneModel>()?.CurrentHandle?.Context?.DynamicObjectRoot;
                    if (root == null || !evt.HitPosition.HasValue) return;
                    var hit = evt.HitPosition.Value;
                    var kind = evt.Kind == DefenseSoundCueKind.MeleeHit ? CombatSoundCueKind.MeleeBody : CombatSoundCueKind.BulletBody;
                    OnCue(new CombatSoundCueEvent(kind, 0, root.TransformPoint(new Vector3(hit.x, 0.75f, hit.y))));
                    break;
                case DefenseSoundCueKind.Pickup:
                    var now = Time.unscaledTime;
                    if (now - lastPickupSoundTime < 0.12f) return;
                    lastPickupSoundTime = now;
                    PlayBattleSound("FoleyCollectItem", player.Position, 18f, new SoundPlaybackOptions(0.65f, 3f, 0.2f));
                    break;
                case DefenseSoundCueKind.DryFire:
                    PlayBattleSound("WeaponDryFire", player.Position, 18f, new SoundPlaybackOptions(0.65f, 3f, 0.2f));
                    break;
                case DefenseSoundCueKind.WeaponSwitch:
                    PlayBattleSound("WeaponHandling", player.Position, 18f, new SoundPlaybackOptions(0.65f, 3f, 0.2f));
                    break;
            }
        }

        /// <summary>沿用现有两段声音交替，避免连续重复同一声音。</summary>
        private static string Variant(string prefix, ref int previous)
        {
            previous = previous < 0 ? Random.Range(0, 2) : 1 - previous;
            return prefix + (previous + 1).ToString("00");
        }

        private void OnCue(CombatSoundCueEvent evt)
        {
            if (this.GetModel<AppStateModel>().CurrentState.Value != AppState.Playing)
                return;
            if (evt.Sequence > 0)
            {
                if (evt.Sequence < sequence)
                    return;
                if (evt.Sequence > sequence)
                {
                    sequence = evt.Sequence;
                    sequenceCues.Clear();
                }

                if (!sequenceCues.Add((evt.Kind, evt.Position)))
                    return;
            }

            var gain = 0.35f;
            var minDistance = 16f;
            if (evt.Kind == CombatSoundCueKind.BulletBody)
            {
                gain = CalculateBulletHitGain(evt.Position);
                if (gain <= 0f) return;
                // 与开火声使用相同的近距尺度，取消原先为相机高度补偿的 16 米放大范围。
                minDistance = 1f;
            }

            string name;
            switch (evt.Kind)
            {
                case CombatSoundCueKind.Swing:
                    name = Variant("CombatSwing", ref lastSwing);
                    break;
                case CombatSoundCueKind.MeleeBody:
                    name = Variant("CombatPunchHit", ref lastPunch);
                    break;
                case CombatSoundCueKind.BulletBody:
                    name = Variant("CombatBulletBody", ref lastBody);
                    break;
                default:
                    return;
            }

            PlayBattleSound(name, evt.Position, 36f, new SoundPlaybackOptions(gain, minDistance, 0.2f));
        }

        /// <summary>使用现有战斗音效通道，并限制同一地图保留的句柄数。</summary>
        private void PlayBattleSound(string name, Vector3 position, float maxDistance, SoundPlaybackOptions options)
        {
            while (sounds.Count >= 12)
                Audio.Stop(sounds.Dequeue());
            var handle = Audio.PlaySoundAt(name, position, maxDistance, 10, options);
            if (handle.IsValid)
                sounds.Enqueue(handle);
        }

        /// <summary>根据命中时玩家与目标的距离调整音量；玩家尚未就绪时不播放。</summary>
        private float CalculateBulletHitGain(Vector3 hitPosition)
        {
            var provider = this.GetUtility<IPlayerRuntimePortProvider>();
            if (provider == null || !provider.TryGetCurrentPlayerPose(out var player, out _) ||
                !player.IsActive || player.MapInstanceId <= 0 || player.UnitId != PlayerModel.LocalPlayerUnitId)
                return 0f;

            var distance = Vector3.Distance(player.Position, hitPosition);
            var attenuation = 1f - Mathf.InverseLerp(BulletHitNearDistance, BulletHitSilentDistance, distance);
            return BulletHitGain * attenuation * attenuation;
        }

        /// <summary>暂停或卸载时停止本系统播放的音效。</summary>
        private void StopSounds()
        {
            while (sounds.Count > 0)
                Audio.Stop(sounds.Dequeue());
        }

        private void ResetMap()
        {
            StopSounds();
            lastPickupSoundTime = float.NegativeInfinity;
            sequence = 0;
            sequenceCues.Clear();
        }
    }
}
