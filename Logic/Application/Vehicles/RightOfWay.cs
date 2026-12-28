using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using Driver = FireCommand.Application.Vehicles.RoadTraffic.Driver;

namespace FireCommand.Application.Vehicles
{
    /// <summary>
    /// Regelt, wer an Kreuzungen, Ausfahrten und beim Rangieren wartet. Beide Wege werden ein Stück vorausgedacht;
    /// kommen sich zwei Fahrzeuge zur selben Zeit in die Quere, hält eines davor an.
    /// </summary>
    internal static class RightOfWay
    {
        private const double SampleMeters = 1.5;
        private const double LookAhead = 24;
        private const double SecondsApart = 2.5;
        private const double SideMargin = 0.25;
        private const double StopMargin = 2.5;
        private const double ReverseMargin = 4;
        private const double LaneWidth = 3;
        private const double MergeDegrees = 20;

        /// <summary>Danach fährt auch der Wartende weiter, damit sich nie zwei Fahrzeuge für immer blockieren.</summary>
        private const double MaxSecondsYielding = 15;

        /// <summary>Setzt für jedes fahrende Fahrzeug, wie schnell es mit Rücksicht auf die anderen fahren darf.</summary>
        public static void Settle(IReadOnlyList<Driver> driving, Func<string, bool> hasPriority, double seconds)
        {
            foreach (Driver driver in driving)
                driver.YieldSpeed = double.MaxValue;

            var plans = driving.ToDictionary(driver => driver, Plan);
            var stillYielding = new HashSet<Driver>();
            for (int i = 0; i < driving.Count; i++)
            {
                for (int j = i + 1; j < driving.Count; j++)
                {
                    Driver a = driving[i];
                    Driver b = driving[j];
                    // Wer zurücksetzt oder den anderen vorbeilässt, hat sich schon mit ihm geeinigt.
                    if (a.HoldsFor == b || b.HoldsFor == a)
                        continue;
                    double? gapToB = GapTo(a, plans[a], b);
                    double? gapToA = GapTo(b, plans[b], a);
                    bool aFollows = gapToB != null && gapToA == null;
                    bool bFollows = gapToA != null && gapToB == null;
                    if (gapToA != null && gapToB != null)
                    {
                        // Dicht beieinander beim Einfädeln: Wer weiter vorn ist, fährt zuerst weg.
                        bool isBAhead = RoadTraffic.ForwardDistance(a.Pose, b.Pose.Position) > 0;
                        bool isAAhead = RoadTraffic.ForwardDistance(b.Pose, a.Pose.Position) > 0;
                        aFollows = isBAhead && !isAAhead;
                        bFollows = isAAhead && !isBAhead;
                    }

                    if (aFollows)
                        KeepDistance(a, b, gapToB.Value);
                    if (bFollows)
                        KeepDistance(b, a, gapToA.Value);
                    if (!aFollows && !bFollows)
                    {
                        aFollows = WillReverseAhead(a, b, plans[b]);
                        bFollows = !aFollows && WillReverseAhead(b, a, plans[a]);
                    }

                    // Wer hinterherfährt, muss nur noch auf ein Zurücksetzen des Vorausfahrenden achten.
                    if (!(FindConflict(a, plans[a], b, plans[b], aFollows || bFollows) is Conflict conflict))
                        continue;

                    bool aYields = aFollows || (!bFollows
                        && MustYield(a, plans[a], b, plans[b], conflict, hasPriority));
                    Driver waiting = aYields ? a : b;
                    if (waiting.SecondsYielding > MaxSecondsYielding)
                        continue;

                    double room = Math.Max(0, (aYields ? conflict.MetersA : conflict.MetersB) - (aFollows || bFollows ? ReverseMargin : StopMargin));
                    waiting.YieldSpeed = Math.Min(waiting.YieldSpeed, Math.Sqrt(2 * RoadTraffic.Acceleration * room));
                    waiting.YieldsTo = aYields ? b : a;
                    stillYielding.Add(waiting);
                }
            }

            foreach (Driver driver in driving)
            {
                if (stillYielding.Contains(driver))
                {
                    if (driver.Speed == 0)
                        driver.SecondsYielding += seconds;
                    continue;
                }

                driver.YieldsTo = null;
                if (driver.Speed > 2)
                    driver.SecondsYielding = 0;
            }
        }

        /// <summary>Freie Strecke bis zu einem Fahrzeug, das gerade in ähnlicher Richtung auf dem eigenen Weg fährt.</summary>
        private static double? GapTo(Driver driver, List<Sample> plan, Driver other)
        {
            foreach (Sample sample in plan)
            {
                double angle = (sample.Pose.HeadingDegrees - other.Pose.HeadingDegrees) * Math.PI / 180;
                if (!sample.Reverse && Math.Cos(angle) > 0.25 && Overlap(driver, sample.Pose, other, other.Pose))
                    return sample.Meters;
            }

            return null;
        }

        /// <summary>
        /// Fährt ein anderes voraus und setzt gleich zurück? Dann hält der Nachfolgende so weit hinten,
        /// dass der Bogen frei bleibt, auch wenn der eigene Weg vorher endet.
        /// </summary>
        private static bool WillReverseAhead(Driver driver, Driver ahead, List<Sample> planAhead)
        {
            VehiclePose own = driver.Pose;
            double angle = own.HeadingDegrees * Math.PI / 180;
            double x = ahead.Pose.Position.X - own.Position.X;
            double z = ahead.Pose.Position.Z - own.Position.Z;
            return x * Math.Sin(angle) + z * Math.Cos(angle) > 0
                && Math.Abs(x * Math.Cos(angle) - z * Math.Sin(angle)) < LaneWidth
                && Math.Cos(angle - ahead.Pose.HeadingDegrees * Math.PI / 180) > 0.25
                && planAhead.Any(sample => sample.Reverse);
        }

        private static void KeepDistance(Driver driver, Driver ahead, double gap)
        {
            double room = Math.Max(0, gap - StopMargin - 1);
            // Beim Einfädeln von der Seite hilft es nicht, gleich schnell zu fahren: erst vorbeilassen, dann dahinter.
            bool isMerging = Math.Abs(RoadTraffic.AngleBetween(driver.Pose.HeadingDegrees, ahead.Pose.HeadingDegrees)) > MergeDegrees;
            double carry = isMerging ? 0 : ahead.Speed * ahead.Speed * 0.6;
            driver.YieldSpeed = Math.Min(
                driver.YieldSpeed, Math.Sqrt(carry + 2 * RoadTraffic.Acceleration * room));
        }

        private static bool MustYield(Driver a, List<Sample> planA, Driver b, List<Sample> planB, Conflict conflict, Func<string, bool> hasPriority)
        {
            double metersA = conflict.MetersA;
            double metersB = conflict.MetersB;
            // Wer schon in der Engstelle steht oder nicht mehr halten kann, räumt sie.
            bool canStopA = metersA > 0 && metersA >= BrakingDistance(a);
            bool canStopB = metersB > 0 && metersB >= BrakingDistance(b);

            // Halb in der Kreuzung zu halten, versperrt sie auch einem Einsatzfahrzeug. Dann lieber zügig weiter.
            bool blocksA = canStopA && metersB > 0 && BlocksWhenStopped(a, planA, metersA, b, planB);
            bool blocksB = canStopB && metersA > 0 && BlocksWhenStopped(b, planB, metersB, a, planA);
            if (blocksA != blocksB)
                return !blocksA;
            if (canStopA != canStopB)
                return canStopA;
            // Können beide nicht mehr halten, fährt weiter, wer schon in der Engstelle steht. Der andere bremst, so gut es geht.
            if (metersA > 0 != metersB > 0)
                return metersA > 0;

            bool priorityA = hasPriority(a.Vehicle.Id);
            if (priorityA != hasPriority(b.Vehicle.Id))
                return !priorityA;
            if (a.YieldsTo == b)
                return true;
            if (b.YieldsTo == a)
                return false;
            return conflict.SecondsA > conflict.SecondsB;
        }

        /// <summary>Stünde das Fahrzeug dem anderen auch dann im Weg, wenn es vor der Engstelle hielte?</summary>
        private static bool BlocksWhenStopped(Driver driver, List<Sample> plan, double meters, Driver other, List<Sample> planOther)
        {
            double stop = Math.Max(BrakingDistance(driver), meters - StopMargin);
            VehiclePose pose = plan.Last(sample => sample.Meters <= stop).Pose;
            return planOther.Any(sample => Overlap(driver, pose, other, sample.Pose));
        }

        private static double BrakingDistance(Driver driver) => driver.Speed * driver.Speed / (2 * RoadTraffic.Acceleration);

        private static Conflict? FindConflict(Driver a, List<Sample> planA, Driver b, List<Sample> planB, bool onlyReversing)
        {
            if (a.Pose.Position.DistanceTo(b.Pose.Position) > planA[planA.Count - 1].Meters + planB[planB.Count - 1].Meters + 12)
                return null;

            Sample? firstA = null;
            Sample? firstB = null;
            foreach (Sample sampleA in planA)
            {
                foreach (Sample sampleB in planB)
                {
                    // Wer hinterherfährt, lässt dem Vorausfahrenden von Anfang an Platz zum Zurücksetzen.
                    bool sameTime = onlyReversing || Math.Abs(sampleA.Seconds - sampleB.Seconds) < SecondsApart
                        || (sampleA.Meters == 0 && a.Speed < 0.3) || (sampleB.Meters == 0 && b.Speed < 0.3);
                    if (!sameTime || (onlyReversing && !sampleA.Reverse && !sampleB.Reverse) || !Overlap(a, sampleA.Pose, b, sampleB.Pose))
                        continue;

                    firstA ??= sampleA;
                    if (firstB == null || sampleB.Meters < firstB.Value.Meters)
                        firstB = sampleB;
                }
            }

            if (firstA == null)
                return null;
            return new Conflict(firstA.Value, firstB.Value);
        }

        /// <summary>Lagen entlang des Weges mit der voraussichtlichen Zeit bis dorthin.</summary>
        private static List<Sample> Plan(Driver driver)
        {
            double range = BrakingDistance(driver) + LookAhead;
            double speed = driver.Speed;
            double meters = 0;
            double seconds = 0;
            MapPoint position = driver.Pose.Position;
            var samples = new List<Sample> { new Sample(driver.Pose, 0, 0, false) };
            for (int i = driver.NextPoint; i < driver.Path.Count && meters < range; i++)
            {
                DrivingPoint next = driver.Path[i];
                double length = position.DistanceTo(next.Position);
                if (length < 0.01)
                    continue;

                double heading = double.IsNaN(next.Heading) ? RoadTraffic.Course(position, next.Position) + (next.Reverse ? 180 : 0) : next.Heading;
                double limit = Math.Max(1, Math.Min(next.Reverse ? Math.Max(next.SpeedLimit, 1) : driver.Vehicle.Type.MaxSpeed, driver.Vehicle.Type.MaxSpeed));
                int steps = Math.Max(1, (int)Math.Ceiling(length / SampleMeters));
                MapPoint from = position;
                for (int step = 1; step <= steps && meters < range; step++)
                {
                    double part = length / steps;
                    speed = Math.Min(limit, Math.Sqrt(speed * speed + 2 * RoadTraffic.Acceleration * part));
                    meters += part;
                    seconds += part / speed;
                    double share = (double)step / steps;
                    position = new MapPoint(from.X + (next.Position.X - from.X) * share, from.Z + (next.Position.Z - from.Z) * share);
                    samples.Add(new Sample(new VehiclePose(position, heading), meters, seconds, next.Reverse));
                }

                speed = Math.Min(speed, Math.Max(1, next.SpeedLimit));
            }

            return samples;
        }

        /// <param name="margin">Zusätzlicher Abstand rund um das erste Fahrzeug.</param>
        internal static bool Overlap(Driver a, VehiclePose poseA, Driver b, VehiclePose poseB, double margin = SideMargin) =>
            Overlap(a.Vehicle.Type, poseA, b.Vehicle.Type, poseB, margin);

        internal static bool Overlap(VehicleType a, VehiclePose poseA, VehicleType b, VehiclePose poseB, double margin)
        {
            double lengthA = a.Length / 2 + margin;
            double widthA = a.Width / 2 + margin;
            double lengthB = b.Length / 2;
            double widthB = b.Width / 2;
            double x = poseB.Position.X - poseA.Position.X;
            double z = poseB.Position.Z - poseA.Position.Z;
            // Die meisten Paare liegen weit auseinander. Der Vergleich der Umkreise spart ihnen die Winkelrechnung.
            double reach = lengthA + widthA + lengthB + widthB;
            if (x * x + z * z > reach * reach)
                return false;

            double angleA = poseA.HeadingDegrees * Math.PI / 180;
            double angleB = poseB.HeadingDegrees * Math.PI / 180;
            double cos = Math.Abs(Math.Cos(angleA - angleB));
            double sin = Math.Abs(Math.Sin(angleA - angleB));
            return Math.Abs(x * Math.Sin(angleA) + z * Math.Cos(angleA)) < lengthA + lengthB * cos + widthB * sin
                && Math.Abs(x * Math.Cos(angleA) - z * Math.Sin(angleA)) < widthA + lengthB * sin + widthB * cos
                && Math.Abs(x * Math.Sin(angleB) + z * Math.Cos(angleB)) < lengthB + lengthA * cos + widthA * sin
                && Math.Abs(x * Math.Cos(angleB) - z * Math.Sin(angleB)) < widthB + lengthA * sin + widthA * cos;
        }

        private readonly struct Sample
        {
            public Sample(VehiclePose pose, double meters, double seconds, bool reverse)
            {
                Reverse = reverse;
                Pose = pose;
                Meters = meters;
                Seconds = seconds;
            }

            public VehiclePose Pose { get; }
            public bool Reverse { get; }
            public double Meters { get; }
            public double Seconds { get; }
        }

        private readonly struct Conflict
        {
            public Conflict(Sample a, Sample b)
            {
                MetersA = a.Meters;
                SecondsA = a.Seconds;
                MetersB = b.Meters;
                SecondsB = b.Seconds;
            }

            public double MetersA { get; }
            public double SecondsA { get; }
            public double MetersB { get; }
            public double SecondsB { get; }
        }
    }
}
