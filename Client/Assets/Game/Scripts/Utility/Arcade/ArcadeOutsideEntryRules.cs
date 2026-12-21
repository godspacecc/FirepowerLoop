using System;
using FirepowerLoop.MapGeometry;

namespace FirepowerLoop.Arcade
{
    /// <summary>记录敌人沿场外路线接近入口的状态；不决定免伤或攻击资格。</summary>
    public struct ArcadeOutsideEntryState
    {
        /// <summary>是否仍在接近入口。</summary>
        public bool Active;
        /// <summary>场外起点坐标。</summary>
        public float StartX, StartZ;
        /// <summary>场内交接点坐标。</summary>
        public float TargetX, TargetZ;
        /// <summary>已移动距离及线段总长，单位米。</summary>
        public float DistanceMoved, Distance;
    }

    /// <summary>客户端和服务端共用的入场移动计算；敌人沿给定路线前进，不会被拉回地图边界。</summary>
    public static class ArcadeOutsideEntryRules
    {
        /// <summary>检查路线长度有效且不为零；调用方负责确认地图通道可以通过。</summary>
        public static bool TryStart(float startX, float startZ, float targetX, float targetZ, out ArcadeOutsideEntryState state)
        {
            state = default;
            if (!Finite(startX) || !Finite(startZ) || !Finite(targetX) || !Finite(targetZ)) return false;
            double dx = (double)targetX - startX, dz = (double)targetZ - startZ;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            if (distance <= 0 || distance > float.MaxValue || (float)distance <= 0) return false;
            state = new ArcadeOutsideEntryState { Active = true, StartX = startX, StartZ = startZ,
                TargetX = targetX, TargetZ = targetZ, Distance = (float)distance };
            return true;
        }

        /// <summary>返回这帧是否仍在入场；刚到终点的这一帧仍算入场，下一帧才开始正常追击。</summary>
        public static bool Advance(ref ArcadeOutsideEntryState state, float seconds, float speed, out MapPoint2D position)
        {
            position = Position(state);
            if (!state.Active) return false;
            // 无效时间或速度拒绝推进，仍由入场状态持有本帧，避免交给场内逻辑瞬移。
            if (!Finite(seconds) || !Finite(speed) || seconds <= 0 || speed <= 0) return true;
            state.DistanceMoved = (float)Math.Min(state.Distance, state.DistanceMoved + (double)seconds * speed);
            if (state.DistanceMoved >= state.Distance) state.Active = false;
            position = Position(state);
            return true;
        }

        /// <summary>用双精度计算移动位置并精确返回终点，避免长帧一步越过入口。</summary>
        private static MapPoint2D Position(ArcadeOutsideEntryState state)
        {
            if (state.Distance <= 0 || state.DistanceMoved >= state.Distance)
                return new MapPoint2D(state.TargetX, state.TargetZ);
            double t = state.DistanceMoved / (double)state.Distance;
            return new MapPoint2D((float)(state.StartX + ((double)state.TargetX - state.StartX) * t),
                (float)(state.StartZ + ((double)state.TargetZ - state.StartZ) * t));
        }

        /// <summary>兼容 Unity 与服务器运行时的有限数判断。</summary>
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
