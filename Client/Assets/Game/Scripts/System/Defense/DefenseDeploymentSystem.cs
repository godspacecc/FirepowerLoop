using System.Linq;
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
            var presets = config.Gameplay?.Facilities;
            if (presets?.Length > 0)
            {
                if (!this.GetUtility<IRuntimeConfigProvider>().TryGetArcadeCatalog(out var catalog, out var error))
                    throw new System.InvalidOperationException(error);
                float radius = catalog.Rule.PlayerRadius;
                bool IsClear(Vector2 position)
                {
                    foreach (var preset in presets)
                    {
                        var extent = DefenseFacilitySystem.GetHalfExtents(preset.FacilityId, preset.QuarterTurns);
                        var delta = position - preset.Position;
                        if (Mathf.Abs(delta.x) < extent.x + radius && Mathf.Abs(delta.y) < extent.y + radius)
                            return false;
                    }
                    return true;
                }
                if (cells?.Length > 0)
                {
                    var available = cells.Where(IsClear).ToArray();
                    if (available.Length > 0)
                        return available[Random.Range(0, available.Length)];
                    throw new System.InvalidOperationException("预设路障占用了地图安全区的所有投放点");
                }
                var deployment = config.DeploymentZone;
                for (int attempt = 0; attempt < 64; attempt++)
                {
                    var position = new Vector2(Random.Range(deployment.xMin, deployment.xMax),
                        Random.Range(deployment.yMin, deployment.yMax));
                    if (IsClear(position)) return position;
                }
                throw new System.InvalidOperationException("据点投放区找不到避开预设路障的投放点");
            }
            if (cells?.Length > 0)
                return cells[Random.Range(0, cells.Length)];
            var zone = config.DeploymentZone;
            return new Vector2(Random.Range(zone.xMin, zone.xMax), Random.Range(zone.yMin, zone.yMax));
        }
    }
}
