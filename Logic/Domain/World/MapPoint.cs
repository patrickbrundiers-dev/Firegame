using System;

namespace FireCommand.Domain.World
{
    /// <summary>Punkt auf der Karte in Metern. X zeigt nach Osten, Z nach Norden.</summary>
    public readonly struct MapPoint
    {
        public MapPoint(double x, double z)
        {
            X = x;
            Z = z;
        }

        public double X { get; }

        public double Z { get; }

        public double DistanceTo(MapPoint other)
        {
            double dx = other.X - X;
            double dz = other.Z - Z;
            return Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
