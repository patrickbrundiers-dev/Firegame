using System;
using System.Collections.Generic;
using FireCommand.Domain.World;

namespace FireCommand.Application.Vehicles
{
    /// <summary>Wegpunkt einer Fahrt mit der höchsten Geschwindigkeit an dieser Stelle.</summary>
    public readonly struct DrivingPoint
    {
        public DrivingPoint(MapPoint position, double speedLimit, bool reverse)
        {
            Position = position;
            SpeedLimit = speedLimit;
            Reverse = reverse;
        }

        public MapPoint Position { get; }

        public double SpeedLimit { get; }

        /// <summary>Das Stück bis zu diesem Punkt wird rückwärts gefahren.</summary>
        public bool Reverse { get; }
    }

    /// <summary>
    /// Macht aus einer Strecke im Straßennetz eine Fahrlinie: Rechtsverkehr, runde Kurven,
    /// Halten am rechten Rand und rückwärts Einparken in Zufahrten.
    /// </summary>
    public static class DrivingPath
    {
        public const double LaneOffset = 1.4;
        public const double ParkingOffset = 4.4;

        private const double MergeLength = 12;
        private const double PullOverLength = 14;
        private const double StraightenLength = 4;
        private const double CornerCut = 6;
        private const double CornerSpeed = 5;
        private const double ReverseSpeed = 2.5;
        private const int CornerSteps = 6;

        public static List<DrivingPoint> Build(MapPoint start, IReadOnlyList<RoadLeg> route)
        {
            List<RoadLeg> legs = JoinStraight(route);
            var result = new List<DrivingPoint> { new DrivingPoint(start, double.MaxValue, false) };
            if (legs.Count == 0)
                return result;

            RoadLeg first = legs[0];
            RoadLeg last = legs[legs.Count - 1];
            bool backIn = last.IsDriveway && legs.Count > 1;

            if (!first.IsDriveway && first.Length > 2 * MergeLength)
                result.Add(Free(Offset(first, first.From, MergeLength, LaneOffset)));

            for (int i = 1; i < legs.Count; i++)
                AddCorner(result, legs[i - 1], legs[i], backIn && i == legs.Count - 1);

            // Zum Rand ziehen und die letzten Meter gerade ausrollen, damit das Heck nicht in die Spur ragt.
            if (!last.IsDriveway && last.Length > PullOverLength)
            {
                result.Add(Free(Offset(last, last.To, -PullOverLength, LaneOffset)));
                result.Add(Free(Offset(last, last.To, -StraightenLength, ParkingOffset)));
            }

            MapPoint end = Offset(last, last.To, 0, last.IsDriveway ? 0 : ParkingOffset);
            result.Add(new DrivingPoint(end, backIn ? ReverseSpeed : 0, backIn));
            return result;
        }

        /// <summary>Fasst Teilstücke ohne Richtungswechsel zusammen, damit Zwischenknoten die Fahrlinie nicht stören.</summary>
        private static List<RoadLeg> JoinStraight(IReadOnlyList<RoadLeg> route)
        {
            var joined = new List<RoadLeg>();
            foreach (RoadLeg leg in route)
            {
                if (joined.Count > 0 && joined[joined.Count - 1].IsDriveway == leg.IsDriveway
                    && Math.Abs(Cross(joined[joined.Count - 1], leg)) < 0.01)
                {
                    joined[joined.Count - 1] = new RoadLeg(joined[joined.Count - 1].From, leg.To, leg.IsDriveway);
                }
                else
                {
                    joined.Add(leg);
                }
            }

            return joined;
        }

        private static double Cross(RoadLeg a, RoadLeg b)
        {
            (double x1, double z1) = Direction(a);
            (double x2, double z2) = Direction(b);
            return x1 * z2 - z1 * x2;
        }

        private static void AddCorner(List<DrivingPoint> result, RoadLeg before, RoadLeg after, bool backIn)
        {
            (double x1, double z1) = Direction(before);
            (double x2, double z2) = Direction(after);
            double cross = Cross(before, after);
            // Schnittpunkt der beiden Fahrspuren.
            MapPoint a = Offset(before, before.To, 0, LaneOf(before));
            MapPoint b = Offset(after, after.From, 0, LaneOf(after));
            double along = ((b.X - a.X) * z2 - (b.Z - a.Z) * x2) / cross;
            var corner = new MapPoint(a.X + x1 * along, a.Z + z1 * along);

            if (backIn)
            {
                // An der Zufahrt anhalten und dann rückwärts hinein.
                result.Add(new DrivingPoint(corner, ReverseSpeed, false));
                return;
            }

            double cut = Math.Min(CornerCut, Math.Min(before.Length, after.Length) / 2);
            var entry = new MapPoint(corner.X - x1 * cut, corner.Z - z1 * cut);
            var exit = new MapPoint(corner.X + x2 * cut, corner.Z + z2 * cut);
            for (int step = 0; step <= CornerSteps; step++)
            {
                double t = (double)step / CornerSteps;
                double u = 1 - t;
                result.Add(new DrivingPoint(
                    new MapPoint(
                        u * u * entry.X + 2 * u * t * corner.X + t * t * exit.X,
                        u * u * entry.Z + 2 * u * t * corner.Z + t * t * exit.Z),
                    CornerSpeed, false));
            }
        }

        private static DrivingPoint Free(MapPoint position) => new DrivingPoint(position, double.MaxValue, false);

        private static double LaneOf(RoadLeg leg) => leg.IsDriveway ? 0 : LaneOffset;

        private static (double X, double Z) Direction(RoadLeg leg)
        {
            return ((leg.To.X - leg.From.X) / leg.Length, (leg.To.Z - leg.From.Z) / leg.Length);
        }

        private static MapPoint Offset(RoadLeg leg, MapPoint origin, double forward, double right)
        {
            (double x, double z) = Direction(leg);
            return new MapPoint(origin.X + x * forward + z * right, origin.Z + z * forward - x * right);
        }
    }
}
