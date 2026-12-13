using QFramework;
using UnityEngine;
namespace Game
{
    /// <summary>街机弹丸的显示接口，不计算碰撞或伤害。</summary>
    public interface IProjectilePresentationPort : IUtility
    {
        bool TrySetProjectile(int runtimeId, Vector3 position, Vector3 direction, out string error);
        bool TrySetProjectile(int runtimeId, Vector3 position, Vector3 direction, string visualResourceName, bool hostile,
            out string error) => TrySetProjectile(runtimeId, position, direction, out error);
        /// <summary>设置弹丸的显示大小；旧接口不支持缩放时可以忽略。</summary>
        bool TrySetProjectile(int runtimeId, Vector3 position, Vector3 direction, string visualResourceName, bool hostile,
            float visualScale, out string error) => TrySetProjectile(runtimeId, position, direction, visualResourceName, hostile, out error);
        /// <summary>显示幸存者模式的爆炸效果；旧接口可以忽略特效。</summary>
        void SetSurvivorBlast(int id,Vector3 position,float radius,float progress,int capacity) { }
        void RemoveSurvivorBlast(int id) { }
        /// <summary>敌弹与敌爆具有独立实例及容量，不占用玩家强化表现池。</summary>
        void SetSurvivorHostileProjectile(int id,Vector3 position,Vector3 direction) { }
        void RemoveSurvivorHostileProjectile(int id) { }
        void SetSurvivorEnemyBlast(int id,Vector3 position,float radius,float progress,int capacity) { }
        void RemoveSurvivorEnemyBlast(int id) { }
        void RemoveProjectile(int runtimeId);
        void ClearArcadeProjectiles();
    }

}
