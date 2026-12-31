using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>地图场景上下文，负责保存地图内容和动态对象的根节点。</summary>
    public sealed class MapContext : MonoBehaviour
    {
        /// <summary>地图编辑器生成的移动障碍根，弹丸可以越过其下的碰撞。</summary>
        public const string MovementOnlyRootName = "MapMovementOnly";

        [SerializeField]
        private GameObject mapContentRoot;

        [SerializeField]
        private Transform dynamicObjectRoot;

        /// <summary>地图编辑器导出时写入的固定建筑层信息，普通地图可留空。</summary>
        [SerializeField] private string buildingLayoutRevision;
        [SerializeField] private MapSceneBuilding[] sceneBuildings = Array.Empty<MapSceneBuilding>();

        public GameObject MapContentRoot => mapContentRoot;
        public Transform DynamicObjectRoot => dynamicObjectRoot;
        public string BuildingLayoutRevision => buildingLayoutRevision;
        public IReadOnlyList<MapSceneBuilding> SceneBuildings => sceneBuildings;

#if UNITY_EDITOR
        /// <summary>将可编辑建筑与场景实例绑定，避免运行时按对象名猜测用途。</summary>
        public void SetAuthoredBuildings(string revision, MapSceneBuilding[] buildings)
        {
            buildingLayoutRevision = revision;
            sceneBuildings = buildings;
        }
#endif

        public void SetMapContentActive(bool active)
        {
            if (mapContentRoot != null && mapContentRoot.activeSelf != active)
            {
                mapContentRoot.SetActive(active);
            }
        }

        public bool Validate(out string error)
        {
            if (mapContentRoot == null)
            {
                error = "地图缺少 MapContentRoot";
                return false;
            }

            if (dynamicObjectRoot == null)
            {
                error = "地图缺少 DynamicObjectRoot";
                return false;
            }

            if (!dynamicObjectRoot.IsChildOf(mapContentRoot.transform))
            {
                error = "地图 DynamicObjectRoot 必须位于 MapContentRoot 下";
                return false;
            }

            error = null;
            return true;
        }
    }

    /// <summary>正式场景里的固定建筑实例及其原始预制体标识。</summary>
    [Serializable]
    public struct MapSceneBuilding
    {
        [SerializeField] private string prefabGuid;
        [SerializeField] private Transform instance;
        [SerializeField] private bool isDestructible;
        [SerializeField] private bool doesNotBlockMovement;
        [SerializeField] private int initialDurability;

        public string PrefabGuid => prefabGuid;
        public Transform Instance => instance;
        public bool IsDestructible => isDestructible;
        public bool BlocksMovement => !doesNotBlockMovement;
        public int InitialDurability => initialDurability;

        public MapSceneBuilding(string prefabGuid, Transform instance, bool isDestructible = false,
            bool blocksMovement = true, int initialDurability = 0)
        {
            this.prefabGuid = prefabGuid;
            this.instance = instance;
            this.isDestructible = isDestructible;
            doesNotBlockMovement = !blocksMovement;
            this.initialDurability = initialDurability;
        }
    }
}
