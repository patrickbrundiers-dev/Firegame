using System;
using System.Collections.Generic;
using FireCommand.Domain.World;

namespace FireCommand.Application.Vehicles
{
    /// <summary>Wegpunkt einer Fahrt mit der höchsten Geschwindigkeit an dieser Stelle.</summary>
    public readonly struct DrivingPoint
    {
        public DrivingPoint(MapPoint position, double speedLimit, bool reverse, bool onGround = false, double heading = double.NaN)
        {
            Heading = heading;
            OnGround = onGround;
            Position = position;
            SpeedLimit = speedLimit;
            Reverse = reverse;
        }

        public MapPoint Position { get; }

        public double SpeedLimit { get; }

        /// <summary>Das Stück bis zu diesem Punkt wird rückwärts gefahren.</summary>
        public bool Reverse { get; }

        /// <summary>Das Stück bis zu diesem Punkt führt über Gelände neben der Straße.</summary>
        public bool OnGround { get; }

        /// <summary>Richtung des Fahrzeugs an dieser Stelle, wenn sie beim Rangieren feststeht, sonst NaN.</summary>
        public double Heading { get; }
    }

    /// <summary>
    /// Macht aus einer Strecke im Straßennetz eine Fahrlinie: Rechtsverkehr, runde Kurven,
    /// Halten am rechten Rand, Wenden in drei Zügen und rückwärts Einparken in Zufahrten.
    /// </summary>
    public static class DrivingPath
    {
        public const double LaneOffset = 1.4;
        public const double ParkingOffset = 4.4;

        private const double MergeLength = 14;
        private const double ShortestMerge = 8;
        private const double PullOverLength = 14;
        private const double StraightenLength = 3;
        private const double CornerCut = 10;
        private const double ShortestCut = 0.5;

        /// <summary>Platz, den die letzte Kurve vor dem Heranziehen an den Rand mindestens braucht.</summary>
        private const double PullOverCut = 6;

        /// <summary>Querbeschleunigung in Kurven, bei der auch ein volles Löschfahrzeug sicher steht.</summary>
        private const double SidewaysAcceleration = 3;
        private const double SlowestCorner = 2.5;
        internal const double CornerSpeed = 5;

        /// <summary>Sinus des Winkels, bis zu dem eine Biegung ohne Abbiegen durchfahren wird.</summary>
        private const double GentleBend = 0.5;
        private const double BendSpeed = 14;
        internal const double ReverseSpeed = 2.5;
        private const double BackInRadius = 6;
        private const double TurnRadius = 7;
        private const double TurnSpeed = 3;

        /// <summary>Fast Stillstand beim Wechsel zwischen vorwärts und rückwärts.</summary>
        private const double ShiftSpeed = 0.5;
        private const int CornerSteps = 6;
        private const int BendSteps = 10;

        /// <param name="headingDegrees">Blickrichtung des Fahrzeugs am Start.</param>
        /// <param name="metersBeforeTurn">Muss es wenden, fährt es vorher so weit geradeaus weiter.</param>
        /// <param name="leaveAt">Hier verlässt das Fahrzeug die Fahrspur, statt am Rand zu halten.</param>
        /// <param name="rearAxle">Abstand der Hinterachse von der Fahrzeugmitte. Beim Rangieren fährt sie die Bögen.</param>
        /// <param name="leaveSpeed">So schnell darf es dort noch sein.</param>
        /// <param name="parkForward">Am Ende vorwärts statt rückwärts in die Zufahrt fahren.</param>
        public static List<DrivingPoint> Build(
            MapPoint start, IReadOnlyList<RoadLeg> route, double headingDegrees = double.NaN, double metersBeforeTurn = 0, MapPoint? leaveAt = null,
            bool parkForward = false, double rearAxle = 0, double leaveSpeed = CornerSpeed)
        {
            List<RoadLeg> legs = JoinStraight(route);
            var result = new List<DrivingPoint> { new DrivingPoint(start, double.MaxValue, false) };
            if (legs.Count == 0)
                return result;

            if (!legs[0].IsDriveway && legs[0].IsAgainst(headingDegrees))
                legs[0] = AddTurn(result, start, legs[0], metersBeforeTurn, rearAxle);

            RoadLeg first = legs[0];
            RoadLeg last = legs[legs.Count - 1];
            bool backIn = last.IsDriveway && legs.Count > 1 && !parkForward;

            double merge = Math.Min(MergeLength, first.Length / 2);
            if (!first.IsDriveway && merge > ShortestMerge)
                AddLaneChange(result, result.Count > 1 || double.IsNaN(headingDegrees) ? first.HeadingDegrees : headingDegrees, first, merge);

            // Zum Rand ziehen und die letzten Meter gerade ausrollen, damit das Heck nicht in die Spur ragt.
            // Liegt der Halteplatz gleich hinter einer Ecke, führt schon die Kurve an den Rand.
            double pullOver = Math.Min(PullOverLength, legs.Count > 1 ? last.Length - PullOverCut - 2 * LaneOffset : last.Length);
            bool hasRoom = pullOver > 2 * StraightenLength;
            for (int i = 1; i < legs.Count; i++)
            {
                bool isLast = i == legs.Count - 1;
                AddCorner(result, legs[i - 1], legs[i], isLast && !last.IsDriveway && !hasRoom && leaveAt == null ? ParkingOffset : LaneOf(legs[i]), backIn && isLast, rearAxle);
            }

            if (leaveAt is MapPoint place)
            {
                result.Add(new DrivingPoint(place, leaveSpeed, false));
                return result;
            }

            if (!last.IsDriveway && hasRoom)
            {
                // Erst sanft aus der Spur, dann parallel zum Bordstein: ein S-Bogen statt einer schrägen Linie.
                for (int step = 0; step <= BendSteps; step++)
                {
                    double t = (double)step / BendSteps;
                    double along = pullOver + (StraightenLength - pullOver) * t;
                    result.Add(Free(Offset(last, last.To, -along, LaneOffset + (ParkingOffset - LaneOffset) * t * t * (3 - 2 * t))));
                }
            }

            MapPoint end = Offset(last, last.To, 0, last.IsDriveway ? 0 : ParkingOffset);
            result.Add(new DrivingPoint(end, 0, backIn));
            return result;
        }

        /// <summary>Schert aus der Lage am Start in die Fahrspur ein, ohne dass der Weg einen Knick hat.</summary>
        private static void AddLaneChange(List<DrivingPoint> result, double headingDegrees, RoadLeg leg, double length)
        {
            MapPoint from = result[result.Count - 1].Position;
            (double x, double z) = Direction(leg);
            MapPoint to = Offset(leg, leg.From, length, LaneOffset);
            double reach = (to.X - from.X) * x + (to.Z - from.Z) * z;
            if (reach < ShortestMerge || leg.IsAgainst(headingDegrees))
            {
                result.Add(Free(to));
                return;
            }

            double startX = Math.Sin(headingDegrees * Math.PI / 180) * reach;
            double startZ = Math.Cos(headingDegrees * Math.PI / 180) * reach;
            for (int step = 1; step <= BendSteps; step++)
            {
                double t = (double)step / BendSteps;
                double toShare = t * t * (3 - 2 * t);
                double leaving = t * (1 - t) * (1 - t);
                double arriving = t * t * (t - 1);
                result.Add(Free(new MapPoint(
                    from.X + (to.X - from.X) * toShare + startX * leaving + x * reach * arriving,
                    from.Z + (to.Z - from.Z) * toShare + startZ * leaving + z * reach * arriving)));
            }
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

        private static void AddCorner(List<DrivingPoint> result, RoadLeg before, RoadLeg after, double laneAfter, bool backIn, double rearAxle)
        {
            (double x1, double z1) = Direction(before);
            (double x2, double z2) = Direction(after);
            double cross = Cross(before, after);
            if (!backIn && Math.Abs(cross) < GentleBend && x1 * x2 + z1 * z2 > 0 && !before.IsDriveway && !after.IsDriveway)
            {
                // Sanfte Biegung: Die Spuren sind fast parallel, das Fahrzeug folgt ihnen ohne Abbiegebogen.
                double reach = Math.Min(3, Math.Min(before.Length, after.Length) / 3);
                double turn = Math.Abs(cross) / GentleBend;
                double speed = BendSpeed - (BendSpeed - CornerSpeed) * turn;
                MapPoint bend = Offset(before, before.To, -reach, LaneOf(before));
                MapPoint reached = result[result.Count - 1].Position;
                // Nach einer Wende gleich vor der Biegung ist das Fahrzeug schon an ihr vorbei.
                if ((bend.X - reached.X) * x1 + (bend.Z - reached.Z) * z1 > 0)
                    result.Add(new DrivingPoint(bend, speed, false));
                result.Add(new DrivingPoint(Offset(after, after.From, laneAfter > LaneOffset ? after.Length * 0.8 : reach, laneAfter), speed, false));
                return;
            }

            // Schnittpunkt der beiden Fahrspuren.
            MapPoint a = Offset(before, before.To, 0, LaneOf(before));
            MapPoint b = Offset(after, after.From, 0, laneAfter);
            double along = ((b.X - a.X) * z2 - (b.Z - a.Z) * x2) / cross;
            var corner = new MapPoint(a.X + x1 * along, a.Z + z1 * along);

            if (backIn)
            {
                // An der Zufahrt vorbeifahren, anhalten und im Bogen rückwärts hinein.
                for (int step = 0; step <= CornerSteps; step++)
                {
                    double angle = Math.PI / 2 * step / CornerSteps;
                    double onRoad = BackInRadius * (1 - Math.Sin(angle));
                    double inside = BackInRadius * (1 - Math.Cos(angle));
                    double aheadX = x1 * Math.Cos(angle) - x2 * Math.Sin(angle);
                    double aheadZ = z1 * Math.Cos(angle) - z2 * Math.Sin(angle);
                    result.Add(new DrivingPoint(
                        new MapPoint(corner.X + x1 * onRoad + x2 * inside + aheadX * rearAxle, corner.Z + z1 * onRoad + z2 * inside + aheadZ * rearAxle),
                        step == 0 ? ShiftSpeed : ReverseSpeed, step > 0, heading: Math.Atan2(aheadX, aheadZ) * 180 / Math.PI));
                }

                return;
            }

            // Die Kurve beginnt nie hinter dem Fahrzeug, sonst müsste es erst zurück.
            MapPoint previous = result[result.Count - 1].Position;
            double room = (corner.X - previous.X) * x1 + (corner.Z - previous.Z) * z1;
            double cut = Math.Min(CornerCut, Math.Min(Math.Min(before.Length, after.Length) / 2, Math.Max(room, ShortestCut)));
            var entry = new MapPoint(corner.X - x1 * cut, corner.Z - z1 * cut);
            var exit = new MapPoint(corner.X + x2 * cut, corner.Z + z2 * cut);
            // Engster Halbmesser des Bogens: je stumpfer die Ecke, desto schneller geht es hindurch.
            double half = Math.Acos(Math.Max(-1, Math.Min(1, x1 * x2 + z1 * z2))) / 2;
            double radius = cut * Math.Cos(half) * Math.Cos(half) / Math.Max(0.1, Math.Sin(half));
            double speedInCorner = Math.Max(SlowestCorner, Math.Min(CornerSpeed, Math.Sqrt(SidewaysAcceleration * radius)));
            for (int step = 0; step <= BendSteps; step++)
            {
                double t = (double)step / BendSteps;
                double u = 1 - t;
                result.Add(new DrivingPoint(
                    new MapPoint(
                        u * u * entry.X + 2 * u * t * corner.X + t * t * exit.X,
                        u * u * entry.Z + 2 * u * t * corner.Z + t * t * exit.Z),
                    speedInCorner, false));
            }
        }

        /// <summary>Wendet in drei Zügen: links über die Straße, rückwärts im Bogen, vorwärts in die Gegenspur.</summary>
        /// <returns>Das erste Teilstück ab der Stelle, an der gewendet wurde.</returns>
        private static RoadLeg AddTurn(List<DrivingPoint> result, MapPoint start, RoadLeg leg, double metersBefore, double rearAxle)
        {
            // Aus Sicht der neuen Fahrtrichtung steht das Fahrzeug auf der linken Seite und weiter vorn.
            (double x, double z) = Direction(leg);
            var from = new MapPoint(leg.From.X - x * metersBefore, leg.From.Z - z * metersBefore);
            var shortened = new RoadLeg(from, leg.To, leg.IsDriveway);
            double side = (start.X - leg.From.X) * z - (start.Z - leg.From.Z) * x;
            if (metersBefore > 0)
            {
                side = -LaneOffset;
                result.Add(new DrivingPoint(Offset(shortened, from, 0, side), TurnSpeed, false));
            }

            double across = Math.Clamp((LaneOffset - side) / TurnRadius, 0.1, 1.9);
            // Die Hinterachse fährt die Bögen, die Front ragt weiter voraus. Deshalb setzt das Fahrzeug etwas früher zurück.
            double early = Math.Min(rearAxle / TurnRadius, (2 + across) / 4);
            double first = Math.Acos((2 - across) / 4 + early);
            double second = Math.Acos(-(2 - across) / 4 + early);
            double ahead = -rearAxle;
            AddArc(0, first, false);
            AddArc(first, second, true);
            AddArc(second, Math.PI, false);
            return shortened;

            void AddArc(double begin, double end, bool reverse)
            {
                double aheadBefore = ahead;
                double sideBefore = side;
                for (int step = 1; step <= CornerSteps; step++)
                {
                    double angle = begin + (end - begin) * step / CornerSteps;
                    double sign = reverse ? -1 : 1;
                    ahead = aheadBefore + sign * TurnRadius * (Math.Sin(angle) - Math.Sin(begin));
                    side = sideBefore + sign * TurnRadius * (Math.Cos(begin) - Math.Cos(angle));
                    bool shifts = step == CornerSteps && end < Math.PI;
                    MapPoint center = Offset(shortened, from, -ahead - rearAxle * Math.Cos(angle), side + rearAxle * Math.Sin(angle));
                    result.Add(new DrivingPoint(center, shifts ? ShiftSpeed : TurnSpeed, reverse, heading: leg.HeadingDegrees + 180 - angle * 180 / Math.PI));
                }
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
