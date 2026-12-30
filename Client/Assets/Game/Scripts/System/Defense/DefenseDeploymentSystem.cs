using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>按当前据点地图的配置为玩家选择投放坐标。</summary>
    public sealed class DefenseDeploymentSystem : AbstractSystem
    {
        protected override void OnInit() { }

        /// <summary>在已校验的投放矩形内均匀抽取坐标。</summary>
        public Vector2 PickPlayerSpawn(DefenseConfigCatalogDefinition config)
        {
            var cells = config.Gameplay?.SafetyCells;
            if (cells?.Length > 0)
                return cells[Random.Range(0, cells.Length)];
            var zone = config.DeploymentZone;
            return new Vector2(Random.Range(zone.xMin, zone.xMax), Random.Range(zone.yMin, zone.yMax));
        }
    }
}
