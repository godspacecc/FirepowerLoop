using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>本局表现生命周期入口；具体表现由下方独立端口负责。</summary>
    public interface ISurvivorCombatViewPort : IUtility
    {
        bool IsActive { get; }
        void Begin(int arenaNumber, float arenaHalfWidth, float arenaHalfHeight,
            IReadOnlyList<ArcadeObstacleDefinition> obstacles);
        /// <summary>由 SurvivorSystem 的唯一战斗帧显式推进所有表现模块。</summary>
        void TickPresentationFeedback(float deltaTime) { }
        void End();
    }

    /// <summary>场地、环境与可见范围表现。</summary>
    public interface ISurvivorArenaPresentationPort : IUtility
    {
        /// <summary>幸存者远近场使用完整相机地面范围；未知相机不进行角色休眠。</summary>
        bool TryGetSurvivorViewBounds(out Rect bounds){bounds=default;return false;}
        /// <summary>自动武器只锁定已进入画面的目标；端口未提供可见性时安全停火。</summary>
        bool IsArenaTargetVisible(Vector2 position) => false;
        /// <summary>出生体积完全在扩大的相机视锥外才允许生成；未知镜头时安全等待。</summary>
        bool IsArenaSpawnHidden(Vector2 position,float radius) => false;
        /// <summary>仅幸存者开局接管昼夜光照。</summary>
        void BeginSurvivorDayNight() { }
        /// <summary>只读幸存者本局有效时间，供昼夜表现投影。</summary>
        void SetSurvivorTime(double elapsedSeconds) { }
        /// <summary>投影权威昼夜权重、主角攻击半径和中心，不在表现层推进战斗。</summary>
        void SetSurvivorVisibility(float night, float radius, Vector2 center) { }
        bool IsSurvivorPointVisible(Vector2 position) => true;
        void TickSurvivorBuildingVisibility(float deltaTime) { }
        /// <summary>按权威布局准备当前轮，资源就绪后才允许规则开始活动。</summary>
        void SetRoundLayout(FirepowerLoop.Arcade.ArcadeRoundLayoutParameters layout) { }
        /// <summary>幸存者使用独立的采用环境；必须在Begin后、布局加载前配置。</summary>
        void SetSurvivorEnvironment(string address) { }
        bool IsRoundLayoutReady => true;
        string RoundLayoutLoadError => null;
        bool TryScreenToArena(Vector2 screenPosition, out Vector2 position);
        /// <summary>切关黑幕只控制可见性；地图事务须等待遮挡后才替换世界。</summary>
        void BeginRoundTransition() { }
        bool IsRoundTransitionCovered => true;
        void EndRoundTransition() { }
    }

    /// <summary>玩家角色及反馈表现。</summary>
    public interface ISurvivorPlayerPresentationPort : IUtility
    {
        bool TryGetPlayerPosition(out Vector2 position) { position = default; return false; }
        /// <summary>最近权威开火序列记录的枪口位置，仅用于弹丸首次显示过渡。</summary>
        bool TryGetLastShotMuzzle(out Vector3 position) { position = default; return false; }
        void SetPlayer(Vector2 position, Vector2 facing, bool visible, bool invulnerable);
        /// <summary>移动结算后只刷新朝向和保护状态，不再次驱动位移或清空腿部动画。</summary>
        void SetPlayerCombatState(Vector2 facing,bool invulnerable) { }
        /// <summary>只读本地幸存者有效冲刺状态，不从无敌或移速推断。</summary>
        void SetPlayerDash(Vector2 position, Vector2 direction, float remaining, bool visible) { }
        void SetPlayerWeapon(string weaponId) { }
        void SetPlayerWeapon(ArcadeWeaponDefinition weapon) => SetPlayerWeapon(weapon.Id);
        /// <summary>同步规则层开火序列；序列只用于表现去重，不参与射速或伤害判定。</summary>
        void SetPlayerFireSequence(int sequence) { }
        /// <summary>单人街机传入本次权威攻击间隔（秒），仅用于挥刀节奏；其他表现端口沿用原反馈。</summary>
        void SetPlayerFireSequence(int sequence, float attackIntervalSeconds) => SetPlayerFireSequence(sequence);
        void SetPlayerHealth(int current, int maximum);
        /// <summary>幸存者实际损伤后的水平推力，未知方向时不制造受力动作。</summary>
        void PlaySurvivorPlayerHit(Vector2 push) { }
        /// <summary>仅投影权威换弹状态，沿用主角动作与进度圈。</summary>
        void SetPlayerReload(bool active, float progress) { }
        /// <summary>幸存者弹夹快照，不改变其他模式的弹药规则。</summary>
        void SetPlayerAmmo(bool visible,int current,int capacity) { }
        /// <summary>幸存者开始/结束时切换本机角色的专属受击反馈表现。</summary>
        void SetSurvivorHitFeedbackActive(bool active) { }
        /// <summary>表现暂停不能继续播放持枪循环声；无持续音效的替身可保持空实现。</summary>
        void StopPlayerFireAudio() { }
    }

    /// <summary>幸存者敌人投影表现。</summary>
    public interface ISurvivorEnemyPresentationPort : IUtility
    {
        /// <summary>返回完整表现创建结果，失败时权威远场记录不得丢弃。</summary>
        bool TryWakeSurvivorEnemy(int id,string configId,Vector2 position,int health,int maximum,int sequence,out string error){error="表现端口未支持尸潮";return false;}
        /// <summary>仅休眠表现，不发生死亡、掉落或击杀。</summary>
        void SuspendSurvivorEnemy(int id) { }
        /// <summary>加载界面预热首批角色，不创建权威敌人。</summary>
        bool TryPrewarmSurvivorEnemy(string configId,int count,out bool complete,out string error){complete=true;error=null;return true;}
        /// <summary>完整盾装备快照，由规则决定完整或破坏，不在显示端计时。</summary>
        void SetSurvivorEnemyShield(int id,bool intact) { }
        /// <summary>附魔完整只读投影，阶段A默认无表现；不与原生盾装备共享开关。</summary>
        void SetSurvivorEnemyEnchantment(int id,SurvivorEnchantSnapshot snapshot) { }
        /// <summary>权威脉冲通知，仅供未来已确认表现使用。</summary>
        void PlaySurvivorEnchantPulse(int id,string kind,Vector2 position,float radius) { }
        /// <summary>投影特殊敌人的权威朝向、预警进度与目标；不由动画结算伤害。</summary>
        void SetSurvivorEnemySpecial(int id,string kind,Vector2 direction,bool warning,float progress,Vector2 target,float radius) { }
        /// <summary>敌人自爆独立表现预算；可以复用爆炸模板，不能挤占玩家强化爆炸实例。</summary>
        void SetSurvivorEnemyBlast(int id,Vector2 position,float radius,float progress,int capacity) { }
        void RemoveSurvivorEnemyBlast(int id) { }
        /// <summary>敌方特殊攻击弹丸只映射到 ProjectileCtrl 的地图表现实例。</summary>
        void SetSurvivorHostileProjectile(int id,Vector2 position,Vector2 direction) { }
        void RemoveSurvivorHostileProjectile(int id) { }
        /// <summary>权威抓挠进度和当前目标方向，旧端口可忽略。</summary>
        void SetEnemyMelee(int id,float duration,float remaining,float recovery,Vector2 direction) { }
        /// <summary>幸存者实例体型与攻击快照独立，不修改源Prefab。</summary>
        void SetEnemyScale(int id,Vector3 scale) { }
        /// <summary>仅投影当前幸存者敌人的元素状态。</summary>
        void SetEnemyElementState(int id,bool fire,bool frost) { }
        /// <summary>消费幸存者场内爬出进度，不在表现层推进计时。</summary>
        void SetEnemyGroundEntry(int id,SurvivorGroundEntryState state) { }
        void PlaySurvivorEnemyHit(int id,Vector2 push) { }
        void SetEnemy(int id, string configId, Vector2 position, int currentHealth, int maximumHealth,
            bool telegraph = false, int attackSequence = 0, bool persistentHealthBar = false);
        void RemoveEnemy(int id, bool playDeath = false);
    }

    /// <summary>投射物与命中特效表现。</summary>
    public interface ISurvivorProjectilePresentationPort : IUtility
    {
        /// <summary>幸存者权威爆炸的纯视觉采样；容量只限制表现，不影响伤害。</summary>
        void SetSurvivorBlast(int id,Vector2 position,float radius,float progress,int capacity) { }
        void RemoveSurvivorBlast(int id) { }
        /// <summary>投射物确实引爆时播放表现反馈，不参与范围伤害结算。</summary>
        void PlayProjectileExplosion(Vector2 position, float radius) { }
        /// <summary>无人机弹体只投影权威弹道，使用支援高度，避免从角色枪口出现。</summary>
        void SetDroneProjectile(int id,Vector2 position,Vector2 direction,string resource,float height)=>SetProjectile(id,false,position,direction,resource);
        void SetProjectile(int id, bool hostile, Vector2 position, Vector2 direction);
        void SetProjectile(int id, bool hostile, Vector2 position, Vector2 direction, string visualResourceName) =>
            SetProjectile(id, hostile, position, direction);
        /// <summary>玩家武器标记只用于可见弹丸从枪口过渡，不参与权威命中。</summary>
        void SetProjectile(int id, bool hostile, Vector2 position, Vector2 direction, string visualResourceName,
            bool fromPlayerWeapon) => SetProjectile(id, hostile, position, direction, visualResourceName);
        void RemoveProjectile(int id);
    }

    /// <summary>燃烧瓶和粘液瓶表现。</summary>
    public interface ISurvivorThrowablePresentationPort : IUtility
    {
        /// <summary>燃烧弹飞行轨迹只作视觉投影；关闭时归还当前地图的有界池。</summary>
        void SetSurvivorMolotov(int id,Vector2 position,float height,float rotation,bool active) { }
        /// <summary>粘液投掷与区域由同一权威时钟采样。</summary>
        void SetSurvivorSlimeBottle(int id,Vector2 position,float height,float rotation,bool active) { }
        void SetSurvivorSlimeZone(int id,Vector2 position,float radius,float age,bool active) { }
        /// <summary>火区半径和年龄由规则提供；表现端不裁决范围伤害。</summary>
        void SetSurvivorFireZone(int id,Vector2 position,float radius,float age,bool active) { }
        /// <summary>幸存者额外等待燃烧弹依赖；测试替身不加载资源。</summary>
        bool IsSurvivorMolotovReady => true;
        string SurvivorMolotovLoadError => null;

        /// <summary>粘液瓶模板独立就绪状态，不受燃烧瓶资源影响。</summary>
        bool IsSurvivorSlimeBottleReady => true;
        string SurvivorSlimeBottleLoadError => null;
    }

    /// <summary>无人机及支援武器表现。</summary>
    public interface ISurvivorSupportWeaponPresentationPort : IUtility
    {
        /// <summary>显示导弹预警与垂直下落；年龄由战斗系统推进。</summary>
        void SetMissileStrike(Vector2 point,float radius,float age,bool active) { }
        void BeginEffectSync() { }
        /// <summary>改装控制喷嘴显隐，喷火时才根据战斗时间推进粒子。</summary>
        void SetDroneFlame(bool upgraded,Vector2 position,Vector2 direction,bool emitting,float dt) { }
        /// <summary>只投影无人机权威阶段与强度；不参与选敌、计时或伤害。</summary>
        void SetDrone(long ownerPlayerId,ArcadePowerupDefinition definition,Vector2 position,Vector2 direction,int phase,int powerTier) { }
        /// <summary>紫级副机单独同步；旧表现端仍可显示主机。</summary>
        void SetDroneUnit(long ownerPlayerId,int unitIndex,ArcadePowerupDefinition definition,Vector2 position,Vector2 direction,int phase,int powerTier)
        {if(unitIndex==0)SetDrone(ownerPlayerId,definition,position,direction,phase,powerTier);}
        void SetPowerup(ArcadePowerupDefinition definition, Vector2 anchorPosition) { }
        void SetPowerup(long ownerPlayerId, ArcadePowerupDefinition definition, Vector2 anchorPosition) =>
            SetPowerup(definition, anchorPosition);
        /// <summary>发射方向由战斗权威提供；零方向保留既有朝向。</summary>
        void SetPowerup(ArcadePowerupDefinition definition, Vector2 anchorPosition, Vector2 shotDirection) =>
            SetPowerup(definition, anchorPosition);
        void SetPowerup(long ownerPlayerId, ArcadePowerupDefinition definition, Vector2 anchorPosition,
            Vector2 shotDirection) => SetPowerup(ownerPlayerId, definition, anchorPosition);
        /// <summary>护盾挡伤后播放短暂闪光；不改变护盾次数或伤害结算。</summary>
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
        /// <summary>只呈现经验地面模型与数量，结算由幸存者系统裁决。</summary>
        void SetExperienceDrop(int id,string visualPrefabName,Vector2 position,long experience) { }
        void RemoveDrop(int id);
        /// <summary>幸存者金币保存成功后的独立反馈，不触发闯关积分或浮动提示。</summary>
        void PlaySurvivorGoldPickup(long gold, Vector2 position) { }
    }
}
