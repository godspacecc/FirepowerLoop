using System.Linq;
using UnityEngine;

namespace Game
{
    /// <summary>保证固定建筑使用和地图编辑器相同的实体碰撞体。</summary>
    public static class MapBuildingCollision
    {
        /// <summary>固定障碍保留实体碰撞，非阻挡可摧毁物件只保留受击形状。</summary>
        public static bool Configure(GameObject instance, bool blocksMovement, bool isDestructible)
        {
            if (blocksMovement) return Ensure(instance);

            var colliders = instance.GetComponentsInChildren<Collider>(true);
            if (isDestructible && !colliders.Any(collider => collider.enabled &&
                    IsActiveBelowRoot(collider.transform, instance.transform)))
            {
                if (!Ensure(instance)) return false;
                colliders = instance.GetComponentsInChildren<Collider>(true);
            }
            foreach (var collider in colliders)
            {
                if (isDestructible) collider.isTrigger = true;
                else collider.enabled = false;
            }
            return true;
        }

        public static bool Ensure(GameObject instance)
        {
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
                if (collider.enabled && !collider.isTrigger && IsActiveBelowRoot(collider.transform, instance.transform))
                    return true;

            bool added = false;
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!renderer.enabled || !IsActiveBelowRoot(renderer.transform, instance.transform)) continue;
                Bounds bounds = renderer.localBounds;
                if (bounds.size.x <= 0 || bounds.size.z <= 0) continue;
                var collider = renderer.gameObject.AddComponent<BoxCollider>();
                collider.center = bounds.center;
                collider.size = new Vector3(bounds.size.x, Mathf.Max(.05f, bounds.size.y), bounds.size.z);
                added = true;
            }
            return added;
        }

        private static bool IsActiveBelowRoot(Transform item, Transform root)
        {
            for (; item != root; item = item.parent)
                if (!item.gameObject.activeSelf) return false;
            return true;
        }
    }
}
