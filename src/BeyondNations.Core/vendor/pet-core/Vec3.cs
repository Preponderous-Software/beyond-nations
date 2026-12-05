using System;

namespace PetCore
{
    /// <summary>
    /// A small 3D vector in double precision. Y is up. The follow rules measure most distances on
    /// the ground plane (X and Z) and use the full distance only for "too far behind".
    /// </summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    readonly struct Vec3
    {
        public readonly double X, Y, Z;

        public Vec3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static readonly Vec3 Zero = new Vec3(0, 0, 0);

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator *(Vec3 a, double k) => new Vec3(a.X * k, a.Y * k, a.Z * k);

        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

        /// <summary>Length on the ground plane (ignores Y).</summary>
        public double FlatLength => Math.Sqrt(X * X + Z * Z);

        public static double Distance(Vec3 a, Vec3 b) => (a - b).Length;

        public static double FlatDistance(Vec3 a, Vec3 b) => (a - b).FlatLength;

        /// <summary>This vector on the ground plane with unit length, or zero when it has no ground length (below 1e-5).</summary>
        public Vec3 FlatNormalized()
        {
            double l = FlatLength;
            return l < 1e-5 ? Zero : new Vec3(X / l, 0, Z / l);
        }

        public bool IsFinite(double limit) =>
            Finite(X, limit) && Finite(Y, limit) && Finite(Z, limit);

        internal static bool Finite(double d, double limit) => !double.IsNaN(d) && !double.IsInfinity(d) && Math.Abs(d) < limit;

        public override string ToString() => $"({X:0.##}, {Y:0.##}, {Z:0.##})";
    }
}
