using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using UnityEngine;

namespace Game
{
    /// <summary>检查子弹或范围攻击的直线路径是否被障碍挡住。</summary>
    public static class SurvivorCombatGeometryUtility
    {
        /// <summary>寻找最先被玩家武器击中的可摧毁物件，实体障碍仍会截住武器。</summary>
        internal static bool TryHitDestructibleObject(Vector2 from, Vector2 to,
            IReadOnlyList<ArcadeObstacleDefinition> obstacles, IReadOnlyList<ArcadeObstacleDefinition> hitOnlyShapes,
            out int objectId, out float fraction)
        {
            int nearestId = 0;
            float nearestFraction = 1f;
            bool foundBlocker = false;
            FindNearest(obstacles);
            FindNearest(hitOnlyShapes);
            objectId = nearestId;
            fraction = nearestFraction;
            return objectId != 0;

            void FindNearest(IReadOnlyList<ArcadeObstacleDefinition> candidates)
            {
                foreach (var obstacle in candidates)
                {
                    if (!obstacle.BlocksProjectiles) continue;
                    var wall = new ArcadeLayoutObstacle(obstacle.Center.x, obstacle.Center.y,
                        obstacle.HalfExtents.x, obstacle.HalfExtents.y);
                    if (!ArcadeOutsideRouteRules.TryIntersect(from.x, from.y, to.x, to.y, wall, 0f, out var entry,
                            includeTouch: true) || entry > nearestFraction ||
                        (foundBlocker && entry == nearestFraction && obstacle.DestructibleObjectId != 0))
                        continue;

                    foundBlocker = true;
                    nearestFraction = entry;
                    nearestId = obstacle.DestructibleObjectId;
                }
            }
        }

        /// <summary>检查攻击路径是否穿过可挡子弹的障碍。</summary>
        public static bool IsSegmentBlocked(Vector2 from,Vector2 to,IReadOnlyList<ArcadeObstacleDefinition> obstacles)
        {
            foreach(var obstacle in obstacles??Array.Empty<ArcadeObstacleDefinition>())
            {
                if(!obstacle.BlocksProjectiles)continue;
                var wall=new ArcadeLayoutObstacle(obstacle.Center.x,obstacle.Center.y,obstacle.HalfExtents.x,obstacle.HalfExtents.y);
                if(ArcadeOutsideRouteRules.Intersects(from.x,from.y,to.x,to.y,wall,0))return true;
            }
            return false;
        }

        /// <summary>按固定间隔检查路径上的点是否落在障碍内。</summary>
        public static bool IsBlocked(Vector2 from,Vector2 to,IReadOnlyList<ArcadeObstacleDefinition> obstacles)
        {
            int steps=Math.Max(1,Mathf.CeilToInt(Vector2.Distance(from,to)/.1f));
            var sampledEnd=Vector2.Lerp(from,to,1f);
            float minX=Mathf.Min(from.x,Mathf.Min(to.x,sampledEnd.x));
            float maxX=Mathf.Max(from.x,Mathf.Max(to.x,sampledEnd.x));
            float minY=Mathf.Min(from.y,Mathf.Min(to.y,sampledEnd.y));
            float maxY=Mathf.Max(from.y,Mathf.Max(to.y,sampledEnd.y));
            foreach(var obstacle in obstacles??Array.Empty<ArcadeObstacleDefinition>())
            {
                if(!obstacle.BlocksProjectiles)continue;
                if((minX>obstacle.Center.x&&Mathf.Abs(minX-obstacle.Center.x)>obstacle.HalfExtents.x)||
                    (maxX<obstacle.Center.x&&Mathf.Abs(maxX-obstacle.Center.x)>obstacle.HalfExtents.x)||
                    (minY>obstacle.Center.y&&Mathf.Abs(minY-obstacle.Center.y)>obstacle.HalfExtents.y)||
                    (maxY<obstacle.Center.y&&Mathf.Abs(maxY-obstacle.Center.y)>obstacle.HalfExtents.y))continue;
                for(int i=0;i<=steps;i++)
                {
                    var point=Vector2.Lerp(from,to,(float)i/steps);
                    if(Mathf.Abs(point.x-obstacle.Center.x)<=obstacle.HalfExtents.x&&
                        Mathf.Abs(point.y-obstacle.Center.y)<=obstacle.HalfExtents.y)return true;
                }
            }
            return false;
        }
    }
}
