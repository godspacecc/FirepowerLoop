using System;

namespace FirepowerLoop.Arcade
{
    /// <summary>三维空间中的一个点，Y 轴表示高度。</summary>
    public readonly struct ArcadeHitPoint
    {
        /// <summary>点在三维空间中的 X、Y、Z 坐标。</summary>
        public readonly double X, Y, Z;
        /// <summary>创建一个空间坐标点。</summary>
        public ArcadeHitPoint(double x, double y, double z) { X = x; Y = y; Z = z; }
    }

    /// <summary>用一条线段和半径表示的身体碰撞范围；两端都是圆弧端头。</summary>
    public readonly struct ArcadeHitCapsule
    {
        /// <summary>身体碰撞范围的两端位置。</summary>
        public readonly ArcadeHitPoint A, B;
        /// <summary>身体碰撞范围向线段两侧延伸的距离。</summary>
        public readonly double Radius;
        /// <summary>创建身体碰撞范围；两端重合时范围为一个球。</summary>
        public ArcadeHitCapsule(ArcadeHitPoint a, ArcadeHitPoint b, double radius) { A = a; B = b; Radius = radius; }
    }

    /// <summary>计算球体与身体碰撞范围是否重叠，以及移动中的球何时碰到身体。</summary>
    public static class ArcadeHitGeometry
    {
        /// <summary>检查球体是否碰到身体碰撞范围；位置或半径无效时返回 false。</summary>
        public static bool OverlapsSphere(ArcadeHitPoint center, double radius, ArcadeHitCapsule capsule)
        {
            if (!Valid(center) || !Valid(capsule.A) || !Valid(capsule.B) || !RadiusValid(radius) || !RadiusValid(capsule.Radius)) return false;
            var axis = Sub(capsule.B, capsule.A);
            double length = Length(axis), combined = radius + capsule.Radius;
            if (!Finite(length) || !Finite(combined)) return false;
            var offset = Sub(center, capsule.A);
            if (length > 0) { var unit = Scale(axis, 1 / length); offset = Sub(offset, Scale(unit, Math.Max(0, Math.Min(length, Dot(offset, unit))))); }
            return Length(offset) <= combined;
        }

        /// <summary>检查球体从起点移动到终点时是否碰到身体，并返回首次碰撞在整段移动中的比例。</summary>
        public static bool TrySweepSphere(ArcadeHitPoint from, ArcadeHitPoint to, double radius, ArcadeHitCapsule capsule, out double fraction)
        {
            fraction = 0;
            if (!Valid(from) || !Valid(to) || !Valid(capsule.A) || !Valid(capsule.B) || !RadiusValid(radius) || !RadiusValid(capsule.Radius)) return false;
            double combined = radius + capsule.Radius;
            if (!Finite(combined)) return false;
            if (OverlapsSphere(from, radius, capsule)) return true;
            var delta = Sub(to, from);
            double travel = Length(delta);
            if (!(travel > 0) || !Finite(travel)) return false;
            var direction = Scale(delta, 1 / travel);
            var axis = Sub(capsule.B, capsule.A);
            double height = Length(axis), first = double.PositiveInfinity;
            if (!Finite(height)) return false;
            // 身体范围由中间的直段和两端的圆头组成，分别找出最早碰撞位置。
            SphereEntry(from, direction, capsule.A, combined, travel, ref first);
            SphereEntry(from, direction, capsule.B, combined, travel, ref first);
            if (height > 0)
            {
                var unit = Scale(axis, 1 / height);
                var offset = Sub(from, capsule.A);
                double along = Dot(offset, unit), slope = Dot(direction, unit);
                var radial = Sub(offset, Scale(unit, along));
                var radialVelocity = Sub(direction, Scale(unit, slope));
                double speed = Length(radialVelocity);
                if (speed > 0)
                {
                    var radialDirection = Scale(radialVelocity, 1 / speed);
                    double closest = -Dot(radial, radialDirection);
                    double distance = Length(Add(radial, Scale(radialDirection, closest)));
                    if (distance <= combined)
                    {
                        double half = Math.Sqrt(Math.Max(0, (combined - distance) * (combined + distance)));
                        double entry = (closest - half) / speed;
                        double axial = along + entry * slope;
                        if (entry >= 0 && entry <= travel && axial >= 0 && axial <= height) first = Math.Min(first, entry);
                    }
                }
            }
            if (!Finite(first)) return false;
            fraction = Math.Max(0, Math.Min(1, first / travel));
            return true;
        }

        /// <summary>计算移动球体与一个圆形端头最早相交的位置。</summary>
        private static void SphereEntry(ArcadeHitPoint from, ArcadeHitPoint direction, ArcadeHitPoint center, double radius, double travel, ref double first)
        {
            var offset = Sub(from, center);
            double closest = -Dot(offset, direction);
            double distance = Length(Add(offset, Scale(direction, closest)));
            if (distance > radius) return;
            double entry = closest - Math.Sqrt(Math.Max(0, (radius - distance) * (radius + distance)));
            if (entry >= 0 && entry <= travel) first = Math.Min(first, entry);
        }
        private static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        private static bool RadiusValid(double v) => Finite(v) && v >= 0;
        private static bool Valid(ArcadeHitPoint p) => Finite(p.X) && Finite(p.Y) && Finite(p.Z);
        private static ArcadeHitPoint Sub(ArcadeHitPoint a, ArcadeHitPoint b) => new ArcadeHitPoint(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
        private static ArcadeHitPoint Add(ArcadeHitPoint a, ArcadeHitPoint b) => new ArcadeHitPoint(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
        private static ArcadeHitPoint Scale(ArcadeHitPoint a, double k) => new ArcadeHitPoint(a.X*k,a.Y*k,a.Z*k);
        private static double Dot(ArcadeHitPoint a, ArcadeHitPoint b) => a.X*b.X+a.Y*b.Y+a.Z*b.Z;
        private static double Length(ArcadeHitPoint a) => Math.Sqrt(Dot(a,a));
    }
}
