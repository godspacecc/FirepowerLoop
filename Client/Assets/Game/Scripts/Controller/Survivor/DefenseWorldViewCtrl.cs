using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>将当前地图内防守对象的状态投影为首版占位模型。</summary>
    internal sealed class DefenseWorldViewCtrl
    {
        private readonly Dictionary<string, Transform> objects = new();
        private readonly HashSet<string> wanted = new();
        private readonly List<string> retired = new();
        private Transform root;

        /// <summary>在当前地图的动态根下建立表现容器。</summary>
        internal void Begin(Transform mapRoot)
        {
            Stop();
            root = new GameObject("DefenseWorld").transform;
            root.SetParent(mapRoot, false);
        }

        /// <summary>按稳定身份同步据点、固定点、设施和剩余物资。</summary>
        internal void Sync(DefenseRunModel run, DefenseFacilityModel facilities, DefenseSupplyModel supplies)
        {
            if (root == null) return;
            wanted.Clear();
            if (run.BaseHealth > 0)
                Display("base", Vector2.zero, new Vector3(2.3f, 1.35f, 2.3f), new Color(.32f, .64f, .50f), PrimitiveType.Cube);
            foreach (var point in facilities.BuildPoints.Values)
            {
                Display("point." + point.PointId, point.Position, new Vector3(1.7f, .08f, 1.7f), new Color(.27f, .46f, .39f), PrimitiveType.Cube);
                if (point.FacilityInstanceId == null || !facilities.Facilities.TryGetValue(point.FacilityInstanceId, out var facility)) continue;
                bool turret = facility.FacilityId == "turret";
                Display("facility." + facility.InstanceId, point.Position,
                    turret ? new Vector3(.8f, .9f, .8f) : new Vector3(
                        DefenseFacilitySystem.BarricadeHalfExtents.x * 2f, 1.05f,
                        DefenseFacilitySystem.BarricadeHalfExtents.y * 2f),
                    turret ? new Color(.81f, .63f, .28f) : new Color(.56f, .37f, .22f),
                    turret ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            }
            foreach (var pickup in supplies.PickupPositions)
                Display("pickup." + pickup.Key, pickup.Value, new Vector3(.48f, .42f, .48f), new Color(.94f, .73f, .26f), PrimitiveType.Cube);

            retired.Clear();
            foreach (var item in objects)
                if (!wanted.Contains(item.Key)) retired.Add(item.Key);
            foreach (var key in retired)
            {
                objects[key].gameObject.SetActive(false);
                Object.Destroy(objects[key].gameObject);
                objects.Remove(key);
            }
        }

        /// <summary>结束本局时释放表现对象。</summary>
        internal void Stop()
        {
            if (root != null) Object.Destroy(root.gameObject);
            root = null;
            objects.Clear();
        }

        private void Display(string id, Vector2 position, Vector3 scale, Color color, PrimitiveType shape)
        {
            wanted.Add(id);
            if (objects.ContainsKey(id)) return;
            var go = GameObject.CreatePrimitive(shape);
            go.name = id;
            var collider = go.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            var transform = go.transform;
            transform.SetParent(root, false);
            transform.localScale = scale;
            transform.localPosition = new Vector3(position.x, shape == PrimitiveType.Cylinder ? scale.y : scale.y * .5f, position.y);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            go.GetComponent<Renderer>().SetPropertyBlock(block);
            objects.Add(id, transform);
        }
    }
}
