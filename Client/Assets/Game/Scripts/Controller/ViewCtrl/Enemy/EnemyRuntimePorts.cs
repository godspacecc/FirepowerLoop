using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 提供敌人寻路、追击和攻击距离判断需要的位置、朝向和导航操作。
    /// </summary>
    public interface IEnemyNavigationPort
    {
        int UnitId { get; }
        long MapInstanceId { get; }
        bool IsValid { get; }
        Vector3 Position { get; }
        Quaternion Rotation { get; }
        bool IsOnNavigableSurface(float sampleRadius);
        bool TryGetProjectileOrigin(Vector3 direction, out Vector3 origin);
        bool TrySetRetreatDestination(Vector3 requestedPosition, float sampleRadius, out Vector3 destination);
        void PlayAttackAnimation();
        void SetTelegraphVisible(bool visible);
        void SetDestination(Vector3 position);
        void Stop();
    }

    /// <summary>街机复用现有敌人外观；敌人的生命、移动和死亡仍由街机系统管理。</summary>
    public interface IEnemyPresentationPort : IUtility
    {
        /// <summary>显示敌人的附魔层数和效果，不修改强化规则。</summary>
        void SetSurvivorEnchantment(int id,SurvivorEnchantSnapshot snapshot) { }
        void PlaySurvivorEnchantPulse(int id,string kind,Vector3 position,float radius) { }
        /// <summary>设置本局敌人的显示大小；回收时恢复原大小。</summary>
        void SetPresentationScale(int runtimeId,Vector3 scale) { }
        /// <summary>更新敌人的火焰和冰冻效果；没有对应资源时不创建替代效果。</summary>
        void SetElementState(int runtimeId,bool fire,bool frost) { }
        /// <summary>返回当前地图中存活敌人的显示对象，供地图上的附属物挂接。</summary>
        bool TryGetEnemyPresentationRoot(int runtimeId,out Transform root){root=null;return false;}
        bool TrySetEnemy(int runtimeId, string configId, Vector3 position, Vector3 facing,
            int currentHealth, int maximumHealth, out string error, bool telegraph = false,
            int attackSequence = 0, bool persistentHealthBar = false);
        void RemoveEnemy(int runtimeId, bool playDeath = false);
        /// <summary>幸存者远场休眠仅归还表现实例，不通知死亡或释放预加载配置。</summary>
        void SuspendEnemy(int runtimeId) { }
        /// <summary>加载阶段每次最多预热一个闲置角色；不注册战斗实体。</summary>
        bool TryPrewarmEnemy(string configId,int desired,out bool complete,out string error){complete=true;error=null;return true;}
        /// <summary>提供死亡方向和爆炸类型；旧接口仍可播放基础死亡动作。</summary>
        void RemoveEnemy(int runtimeId, bool playDeath, Vector3 direction, bool explosive) => RemoveEnemy(runtimeId, playDeath);
        void SetEnemyBurning(int runtimeId,float remainingSeconds) { }
        /// <summary>更新攻击前摇和收招动作；画面不计算是否命中。</summary>
        void SetMeleeAttack(int runtimeId,float duration,float remaining,float recovery,Vector3 direction) { }
        /// <summary>根据当前牛撞状态显示敌人姿势，不从画面位置推算战斗位移。</summary>
        void SetHerdImpact(int runtimeId,FirepowerLoop.Arcade.ArcadeHerdImpactState state,Vector3 direction) { }
        /// <summary>同一地图中采样海中靠近/抓边/登台，方向由地图局部轴转换。</summary>
        void SetDockSeaEntry(int runtimeId,FirepowerLoop.Arcade.ArcadeDockSeaEntryState state,Vector3 forward,Vector3 up) { }
        /// <summary>幸存者独立爬出状态，仍由现有地图敌人池管理实例。</summary>
        void SetGroundEntry(int runtimeId,SurvivorGroundEntryState state,Vector3 forward,Vector3 up) { }
        /// <summary>联机断线等待时冻结牛撞尸体的表现时钟。</summary>
        void SetHerdActivityPaused(bool paused) { }
        /// <summary>专属轮廓复用已预载敌人中的纯粒子模板，克隆由请求方地图根持有。</summary>
        bool TryCreateFlameFeedback(Transform parent,out EnemyFlameFeedback feedback){feedback=null;return false;}
        /// <summary>把外部敌人的死亡画面交给敌人控制器；成功后由控制器销毁，失败时调用方仍需处理。</summary>
        bool TryPlayExternalEnemyDeath(int runtimeId,EnemyView view,Vector3 direction,bool explosive,bool flameKill,int impactKind)=>false;
        void RemoveEnemy(int runtimeId,bool playDeath,Vector3 direction,bool explosive,bool flameKill)=>RemoveEnemy(runtimeId,playDeath,direction,explosive);
        /// <summary>表现分层由最终伤害确定，旧实现仍可回退到既有死亡入口。</summary>
        void RemoveEnemy(int runtimeId,bool playDeath,Vector3 direction,bool explosive,bool flameKill,int impactKind)=>RemoveEnemy(runtimeId,playDeath,direction,explosive,flameKill);
        /// <summary>更新特殊敌人的攻击画面，不负责攻击规则。</summary>
        /// <summary>更新敌人护盾显示；敌人重新出现时也会重新设置。</summary>
        void SetSurvivorShield(int id,bool intact) { }
        void SetSurvivorSpecial(int id,string kind,Vector3 direction,bool warning,float progress,float radius) { }
        void ClearArcadeEnemies();
    }
}
