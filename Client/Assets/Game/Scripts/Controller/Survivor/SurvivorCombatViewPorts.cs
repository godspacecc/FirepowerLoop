using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>负责启动、更新和结束本局画面效果的接口。</summary>
    public interface ISurvivorCombatViewPort : IUtility
    {
        bool IsActive { get; }
        void Begin(int arenaNumber, float arenaHalfWidth, float arenaHalfHeight,
            IReadOnlyList<ArcadeObstacleDefinition> obstacles);
        /// <summary>每帧更新本局画面效果。</summary>
        void TickPresentationFeedback(float deltaTime) { }
        void End();
    }

    /// <summary>场地、环境与可见范围表现。</summary>
    public interface ISurvivorArenaPresentationPort : IUtility
    {
        /// <summary>返回镜头当前能看到的地面范围；没有可用镜头时返回 false。</summary>
        bool TryGetSurvivorViewBounds(out Rect bounds){bounds=default;return false;}
        /// <summary>检查目标是否在画面中；无法检查时默认不攻击。</summary>
        bool IsArenaTargetVisible(Vector2 position) => false;
        /// <summary>只有整个敌人都在镜头外时才允许生成；没有可用镜头时暂不生成。</summary>
        bool IsArenaSpawnHidden(Vector2 position,float radius) => false;
        /// <summary>仅幸存者开局接管昼夜光照。</summary>
        void BeginSurvivorDayNight() { }
        /// <summary>设置昼夜效果使用的本局时间。</summary>
        void SetSurvivorTime(double elapsedSeconds) { }
        /// <summary>更新夜晚程度和灯光范围；画面效果不会推进对局时间。</summary>
        void SetSurvivorVisibility(float night, float radius, Vector2 center) { }
        bool IsSurvivorPointVisible(Vector2 position) => true;
        void TickSurvivorBuildingVisibility(float deltaTime) { }
        /// <summary>按当前地图布局准备场地；准备完成后才能开始战斗。</summary>
        void SetRoundLayout(FirepowerLoop.Arcade.ArcadeRoundLayoutParameters layout) { }
        /// <summary>设置幸存者模式使用的环境效果；需在加载地图布局前调用。</summary>
        void SetSurvivorEnvironment(string address) { }
        /// <summary>指定本局环境必须包含天气表现。</summary>
        void SetWeatherRequired(bool required) { }
        /// <summary>呈现当前天气与落雷事件，时间由对局提供。</summary>
        void RenderWeather(SurvivorWeatherModel state, Vector2 player, float radius, double elapsed, float seconds) { }
        /// <summary>暂停推进或清除当前天气表现。</summary>
        void SuspendWeather() { }
        void ClearWeather() { }
        /// <summary>使用已经加载的正式地图场景。</summary>
        void UseAuthoredMap(Transform mapContent, IReadOnlyList<Bounds> blockers) { }
        /// <summary>刷新固定建筑遮挡，保留对局中已登记的设施遮挡。</summary>
        void RefreshAuthoredMapBlockers(Transform mapContent, IReadOnlyList<Bounds> blockers) { }
        /// <summary>更新完工建筑对当前视野的遮挡。</summary>
        void SetDefenseBuildingVisibility(IReadOnlyList<SurvivorBuildingSurface> surfaces, bool present) { }
        bool IsRoundLayoutReady => true;
        string RoundLayoutLoadError => null;
        bool TryScreenToArena(Vector2 screenPosition, out Vector2 position);
        /// <summary>开始地图切换遮罩；遮罩完全显示后才能替换场景。</summary>
        void BeginRoundTransition() { }
        bool IsRoundTransitionCovered => true;
        void EndRoundTransition() { }
    }

    /// <summary>玩家角色及反馈表现。</summary>
    public interface ISurvivorPlayerPresentationPort : IUtility
    {
        bool TryGetPlayerPosition(out Vector2 position) { position = default; return false; }
        /// <summary>返回最近一次射击的位置，供弹丸从枪口出现时使用。</summary>
        bool TryGetLastShotMuzzle(out Vector3 position) { position = default; return false; }
        void SetPlayer(Vector2 position, Vector2 facing, bool visible, bool invulnerable);
        /// <summary>更新玩家朝向和保护状态，不会再次移动角色或重置腿部动作。</summary>
        void SetPlayerCombatState(Vector2 facing,bool invulnerable) { }
        /// <summary>设置玩家当前的冲刺状态，不根据无敌或移动速度来猜测。</summary>
        void SetPlayerDash(Vector2 position, Vector2 direction, float remaining, bool visible) { }
        void SetPlayerWeapon(string weaponId) { }
        void SetPlayerWeapon(ArcadeWeaponDefinition weapon) => SetPlayerWeapon(weapon.Id);
        /// <summary>记录已发生的射击，供画面播放效果并避免重复；不用于计算射速或伤害。</summary>
        void SetPlayerFireSequence(int sequence) { }
        /// <summary>设置本次挥刀间隔，供街机角色播放挥刀动作。</summary>
        void SetPlayerFireSequence(int sequence, float attackIntervalSeconds) => SetPlayerFireSequence(sequence);
        /// <summary>播放据点空手出拳，不改变攻击判定。</summary>
        void PlayDefenseFistPunch(float attackIntervalSeconds) { }
        void SetPlayerHealth(int current, int maximum);
        /// <summary>玩家受伤后按受力方向播放击退动作；方向未知时不播放。</summary>
        void PlaySurvivorPlayerHit(Vector2 push) { }
        /// <summary>更新玩家的换弹动作和进度圈。</summary>
        void SetPlayerReload(bool active, float progress) { }
        /// <summary>更新幸存者模式的弹药显示，不改变其他模式的弹药规则。</summary>
        void SetPlayerAmmo(bool visible,int current,int capacity) { }
        /// <summary>幸存者开始/结束时切换本机角色的专属受击反馈表现。</summary>
        void SetSurvivorHitFeedbackActive(bool active) { }
        /// <summary>暂停时停止玩家持枪的循环音效。</summary>
        void StopPlayerFireAudio() { }
    }

    /// <summary>负责显示幸存者模式中的敌人。</summary>
    public interface ISurvivorEnemyPresentationPort : IUtility
    {
        /// <summary>显示或唤醒敌人；失败时保留敌人的游戏状态。</summary>
        bool TryWakeSurvivorEnemy(int id,string configId,Vector2 position,int health,int maximum,int sequence,out string error){error="表现端口未支持尸潮";return false;}
        /// <summary>暂时隐藏敌人，不算作死亡或发放奖励。</summary>
        void SuspendSurvivorEnemy(int id) { }
        /// <summary>在加载界面提前加载首批敌人外观，不实际生成敌人。</summary>
        bool TryPrewarmSurvivorEnemy(string configId,int count,out bool complete,out string error){complete=true;error=null;return true;}
        /// <summary>显示敌人护盾是否完整；护盾状态由游戏规则决定。</summary>
        void SetSurvivorEnemyShield(int id,bool intact) { }
        /// <summary>更新敌人附魔状态，不改变敌人原有护盾。</summary>
        void SetSurvivorEnemyEnchantment(int id,SurvivorEnchantSnapshot snapshot) { }
        /// <summary>收到附魔脉冲时播放提示效果。</summary>
        void PlaySurvivorEnchantPulse(int id,string kind,Vector2 position,float radius) { }
        /// <summary>显示特殊敌人的朝向、攻击预警和目标位置；伤害仍由游戏规则处理。</summary>
        void SetSurvivorEnemySpecial(int id,string kind,Vector2 direction,bool warning,float progress,Vector2 target,float radius) { }
        /// <summary>显示敌人爆炸；显示数量受限时不会影响爆炸伤害。</summary>
        void SetSurvivorEnemyBlast(int id,Vector2 position,float radius,float progress,int capacity) { }
        void RemoveSurvivorEnemyBlast(int id) { }
        /// <summary>显示敌方特殊攻击弹丸，复用地图中的弹丸对象。</summary>
        void SetSurvivorHostileProjectile(int id,Vector2 position,Vector2 direction) { }
        void RemoveSurvivorHostileProjectile(int id) { }
        /// <summary>更新敌人的攻击前摇、收招和朝向。</summary>
        void SetEnemyMelee(int id,float duration,float remaining,float recovery,Vector2 direction) { }
        /// <summary>设置本局敌人的显示大小，不修改原始敌人资源。</summary>
        void SetEnemyScale(int id,Vector3 scale) { }
        /// <summary>更新当前敌人的火焰和冰冻效果。</summary>
        void SetEnemyElementState(int id,bool fire,bool frost) { }
        /// <summary>更新敌人从地面出现的动作，不在画面端自行计时。</summary>
        void SetEnemyGroundEntry(int id,SurvivorGroundEntryState state) { }
        void PlaySurvivorEnemyHit(int id,Vector2 push) { }
        /// <summary>绑定本局已预加载的据点武器资源。</summary>
        void BindDefenseWeaponPrefabs(System.Func<string, Transform> resolvePrefab) { }
        /// <summary>在持械敌人进入视野时挂接其本局武器。</summary>
        bool TryShowDefenseCarriedWeapon(int id, string weaponId) => true;
        /// <summary>更新敌人表现，玩法可提供与进攻目标一致的地图方向。</summary>
        void SetEnemy(int id, string configId, Vector2 position, int currentHealth, int maximumHealth,
            bool telegraph = false, int attackSequence = 0, bool persistentHealthBar = false, Vector2? facing = null);
        void RemoveEnemy(int id, bool playDeath = false);
    }

    /// <summary>投射物与命中特效表现。</summary>
    public interface ISurvivorProjectilePresentationPort : IUtility
    {
        /// <summary>显示幸存者模式中的爆炸；显示数量受限时不影响伤害。</summary>
        void SetSurvivorBlast(int id,Vector2 position,float radius,float progress,int capacity) { }
        void RemoveSurvivorBlast(int id) { }
        /// <summary>投射物爆炸时播放画面效果，不负责计算范围伤害。</summary>
        void PlayProjectileExplosion(Vector2 position, float radius) { }
        /// <summary>显示无人机发射的弹丸；弹丸从支援武器位置出现，不从角色枪口出现。</summary>
        void SetDroneProjectile(int id,Vector2 position,Vector2 direction,string resource,float height)=>SetProjectile(id,false,position,direction,resource);
        void SetProjectile(int id, bool hostile, Vector2 position, Vector2 direction);
        void SetProjectile(int id, bool hostile, Vector2 position, Vector2 direction, string visualResourceName) =>
            SetProjectile(id, hostile, position, direction);
        /// <summary>让玩家武器发出的弹丸从枪口出现；命中仍由游戏规则处理。</summary>
        void SetProjectile(int id, bool hostile, Vector2 position, Vector2 direction, string visualResourceName,
            bool fromPlayerWeapon) => SetProjectile(id, hostile, position, direction, visualResourceName);
        void RemoveProjectile(int id);
    }

    /// <summary>燃烧瓶和粘液瓶表现。</summary>
    public interface ISurvivorThrowablePresentationPort : IUtility
    {
        /// <summary>显示燃烧瓶飞行轨迹；效果结束后回收当前地图的特效对象。</summary>
        void SetSurvivorMolotov(int id,Vector2 position,float height,float rotation,bool active) { }
        /// <summary>同步显示粘液瓶投掷和粘液区域，时间由游戏规则提供。</summary>
        void SetSurvivorSlimeBottle(int id,Vector2 position,float height,float rotation,bool active) { }
        void SetSurvivorSlimeZone(int id,Vector2 position,float radius,float age,bool active) { }
        /// <summary>显示火焰范围和持续时间；伤害范围由游戏规则决定。</summary>
        void SetSurvivorFireZone(int id,Vector2 position,float radius,float age,bool active) { }
        /// <summary>检查幸存者模式所需的燃烧瓶资源是否加载完成。</summary>
        bool IsSurvivorMolotovReady => true;
        string SurvivorMolotovLoadError => null;

        /// <summary>检查粘液瓶资源是否加载完成，与燃烧瓶资源分开处理。</summary>
        bool IsSurvivorSlimeBottleReady => true;
        string SurvivorSlimeBottleLoadError => null;
    }

    /// <summary>无人机及支援武器表现。</summary>
    public interface ISurvivorSupportWeaponPresentationPort : IUtility
    {
        /// <summary>显示导弹预警和下落过程；进度由战斗系统更新。</summary>
        void SetMissileStrike(Vector2 point,float radius,float age,bool active) { }
        void BeginEffectSync() { }
        /// <summary>显示无人机喷火效果；只有喷火时才播放火焰。</summary>
        void SetDroneFlame(bool upgraded,Vector2 position,Vector2 direction,bool emitting,float dt) { }
        /// <summary>更新无人机状态和强度；选敌、计时和伤害由游戏规则处理。</summary>
        void SetDrone(long ownerPlayerId,ArcadePowerupDefinition definition,Vector2 position,Vector2 direction,int phase,int powerTier) { }
        /// <summary>更新单架无人机；旧版画面接口只显示主机。</summary>
        void SetDroneUnit(long ownerPlayerId,int unitIndex,ArcadePowerupDefinition definition,Vector2 position,Vector2 direction,int phase,int powerTier)
        {if(unitIndex==0)SetDrone(ownerPlayerId,definition,position,direction,phase,powerTier);}
        void SetPowerup(ArcadePowerupDefinition definition, Vector2 anchorPosition) { }
        void SetPowerup(long ownerPlayerId, ArcadePowerupDefinition definition, Vector2 anchorPosition) =>
            SetPowerup(definition, anchorPosition);
        /// <summary>设置武器发射方向；没有新方向时保留原朝向。</summary>
        void SetPowerup(ArcadePowerupDefinition definition, Vector2 anchorPosition, Vector2 shotDirection) =>
            SetPowerup(definition, anchorPosition);
        void SetPowerup(long ownerPlayerId, ArcadePowerupDefinition definition, Vector2 anchorPosition,
            Vector2 shotDirection) => SetPowerup(ownerPlayerId, definition, anchorPosition);
        /// <summary>护盾挡住攻击时播放闪光，不改变剩余护盾次数或伤害。</summary>
        void PlayShieldBlock(long ownerPlayerId, Vector2 anchorPosition) { }
        void SetSupport(ArcadeSupportVisualDefinition definition, Vector2 playerPosition) { }
        void SetSupport(long ownerPlayerId, ArcadeSupportVisualDefinition definition, Vector2 playerPosition) =>
            SetSupport(definition, playerPosition);
        void EndEffectSync() { }
    }

    /// <summary>掉落物与拾取反馈表现。</summary>
    public interface ISurvivorPickupFeedbackPresentationPort : IUtility
    {
        void SetDrop(int id, ArcadeDropDefinition definition, Vector2 position);
        /// <summary>显示地面经验和数量；经验结算由幸存者系统处理。</summary>
        void SetExperienceDrop(int id,string visualPrefabName,Vector2 position,long experience) { }
        void RemoveDrop(int id);
        /// <summary>金币保存成功后播放拾取反馈，不改变闯关积分或弹窗提示。</summary>
        void PlaySurvivorGoldPickup(long gold, Vector2 position) { }
    }
}
