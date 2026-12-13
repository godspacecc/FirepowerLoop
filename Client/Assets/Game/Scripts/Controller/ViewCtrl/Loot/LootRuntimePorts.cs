using QFramework;
using UnityEngine;
namespace Game
{
    /// <summary>街机掉落物的显示接口，不负责拾取和奖励计算。</summary>
    public interface ILootPresentationPort : IUtility
    {
        bool TrySetDrop(int runtimeId, Vector3 position, string displayName, int amount, out string error);
        /// <summary>同步街机掉落，并把配置提供的可加载 Prefab 地址交给表现控制器。</summary>
        bool TrySetDrop(
            int runtimeId,
            Vector3 position,
            string displayName,
            int amount,
            string visualPrefabAddress,
            out string error)
        {
            return TrySetDrop(runtimeId, position, displayName, amount, out error);
        }

        /// <summary>根据掉落物剩余时间更新透明度；旧接口可以不显示渐隐。</summary>
        void SetDropOpacity(int runtimeId, float opacity) { }

        /// <summary>奖励房校准当前实例的视觉尺寸与底面；不改变掉落根、拾取范围或资源本体。</summary>
        void FitDropVisual(int runtimeId, float maxSize) { }

        /// <summary>普通掉落按可见实体底部贴地，地面高度由地图表现提供。</summary>
        void GroundDrop(int runtimeId, float groundY) { }

        void RemoveDrop(int runtimeId);
        /// <summary>地图空投只按已同步的阶段控制箱子、名称和武器显隐。</summary>
        void SetDropDelivery(int runtimeId,bool airdrop,float remaining,float duration) { }
        void ClearArcadeDrops();
    }
}
