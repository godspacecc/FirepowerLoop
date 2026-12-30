using UnityEngine;

namespace FirepowerLoop.MapData
{
    /// <summary>地图预设的驻守敌人和世界 XZ 出生位置，供编辑器与运行时共用。</summary>
    public readonly struct MapGuardSpawnPoint
    {
        public readonly Vector2 Position;
        public readonly string EnemyId;

        public MapGuardSpawnPoint(Vector2 position, string enemyId)
        {
            Position = position;
            EnemyId = enemyId;
        }
    }
}
