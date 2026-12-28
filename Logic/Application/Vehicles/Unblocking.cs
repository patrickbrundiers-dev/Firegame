using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;
using Driver = FireCommand.Application.Vehicles.RoadTraffic.Driver;

namespace FireCommand.Application.Vehicles
{
    /// <summary>
    /// Sorgt dafür, dass nie zwei Fahrzeuge ineinander fahren: Ein Schritt, der ein anderes berühren würde, findet nicht statt.
    /// Stehen sich dadurch zwei im Weg, setzt einer auf seiner eigenen Spur zurück und lässt den anderen vorbei.
    /// </summary>
    internal static class Unblocking
    {
        private const double Clearance = 0.05;
        private const double SecondsUntilBacking = 1.5;
        private const double MetersOfCreeping = 0.3;
        private const double SecondsUntilStuck = 20;
        private const double SecondsUntilGivingUp = 4;
        private const double BackingMeters = 7;

        /// <summary>Hat ein kurzes Stück nicht gereicht, setzt es beim nächsten Mal weiter zurück.</summary>
        private const double MoreMetersEachTime = 3;
        private const int MostAttempts = 5;
        private const double BackingSpeed = 2;

        /// <summary>Erst so weit weg von der engen Stelle gilt sie als geschafft.</summary>
        private const double MetersUntilFree = 20;
        private const double LongestTrail = 40;
        private const double TrailSpacing = 0.25;
        private const double MostSecondsHolding = 10;
        private const double SwingRamp = 9;
        private const double ShortRamp = 5;
        private const double SwingSpacing = 1;

        /// <summary>Schräger soll ein Fahrzeug am Ende nicht am Rand stehen.</summary>
        private const double MostAskew = 6;
        private static readonly int[] MetersPastGoal = { 0, 3, 6, 9 };
        private static readonly double[] MetersLonger = { 0, 12, 24 };

        /// <summary>Erst nach links über die Fahrbahn, dann nach rechts zum Randstein.</summary>
        private static readonly double[] SwingWidths = { 1, 1.5, 2, 2.5, 3, 4, -1, -2 };

        /// <summary>Fahrzeug, das der nächste Schritt berühren würde, null bei freier Bahn.</summary>
        public static Driver BlockerOf(Driver driver, VehiclePose next, IEnumerable<Driver> all)
        {
            foreach (Driver other in all)
            {
                if (other == driver || other.Pose.Position.DistanceTo(next.Position) > (driver.Vehicle.Type.Length + other.Vehicle.Type.Length) / 2 + 3)
                    continue;
                if (!RightOfWay.Overlap(driver, next, other, other.Pose, Clearance))
                    continue;

                // Wer schon dicht an dicht steht, darf sich noch lösen, aber nicht näher heran.
                bool isLeaving = RightOfWay.Overlap(driver, driver.Pose, other, other.Pose, Clearance)
                    && next.Position.DistanceTo(other.Pose.Position) > driver.Pose.Position.DistanceTo(other.Pose.Position)
                    && !RightOfWay.Overlap(driver, next, other, other.Pose, 0);
                if (!isLeaving)
                    return other;
            }

            return null;
        }

        /// <summary>Merkt sich die gefahrene Spur, auf der das Fahrzeug notfalls zurücksetzen kann.</summary>
        public static void Remember(Driver driver, VehiclePose before, DrivingPoint towards)
        {
            List<TrailPoint> trail = driver.Trail;
            if (trail.Count > 0 && trail[trail.Count - 1].Pose.Position.DistanceTo(driver.Pose.Position) < TrailSpacing)
                return;
            trail.Add(new TrailPoint(before, towards.Reverse, towards.OnGround));
            if (trail.Count > LongestTrail / TrailSpacing)
                trail.RemoveAt(0);
        }

        /// <summary>Entscheidet, wer zurücksetzt, wenn es für zwei nicht mehr weitergeht.</summary>
        public static void Resolve(IReadOnlyList<Driver> driving, IReadOnlyCollection<Driver> all, Func<string, bool> hasPriority, double seconds)
        {
            foreach (Driver driver in driving)
            {
                driver.SecondsStanding += seconds;
                if (driver.Pose.Position.DistanceTo(driver.StoodAt) > MetersOfCreeping)
                {
                    driver.StoodAt = driver.Pose.Position;
                    driver.SecondsStanding = 0;
                }

                if (driver.TimesBacked > 0 && driver.Pose.Position.DistanceTo(driver.BackedAt) > MetersUntilFree)
                    driver.TimesBacked = 0;
                if (driver.HoldsFor != null)
                {
                    driver.SecondsHolding += seconds;
                    if (!driver.IsBacking && (driver.SecondsHolding > MostSecondsHolding || !driver.HoldsFor.IsMoving || HasPassed(driver, driver.HoldsFor)))
                        driver.HoldsFor = null;
                }
            }

            foreach (Driver driver in driving)
            {
                Driver blocker = driver.BlockedBy;
                if (blocker == null)
                {
                    if (driver.SecondsStanding > SecondsUntilStuck && driver.HoldsFor == null)
                        BackUp(driver, driver.YieldsTo);
                    continue;
                }

                if (driver.SecondsStanding < SecondsUntilBacking)
                    continue;
                if (driver.IsBacking)
                {
                    // Hinter dem Zurücksetzenden steht noch jemand, der ebenfalls Platz machen muss.
                    if (blocker.IsMoving && !blocker.IsBacking && blocker.SecondsStanding >= SecondsUntilBacking && driver.SecondsStanding < SecondsUntilGivingUp)
                        BackUp(blocker, driver);
                    else if (driver.SecondsStanding >= SecondsUntilGivingUp && (!blocker.IsBacking || blocker.SecondsStanding <= driver.SecondsStanding))
                        GiveUpBacking(driver);
                }
                else if (!blocker.IsMoving)
                {
                    driver.Obstacle = blocker;
                    BackUp(driver, null);
                }
                else if (blocker.SecondsStanding >= SecondsUntilBacking && !blocker.IsBacking && blocker.HoldsFor != driver)
                {
                    Driver backing = Choose(driver, blocker, all, hasPriority);
                    BackUp(backing, backing == driver ? blocker : driver);
                }
            }
        }

        /// <summary>Ein Schritt rückwärts auf der eigenen Spur. Das Stück wird danach noch einmal vorwärts gefahren.</summary>
        public static void StepBack(Driver driver, IEnumerable<Driver> all, double seconds)
        {
            double remaining = BackingSpeed * seconds;
            while (remaining > 0 && driver.IsBacking)
            {
                if (driver.Trail.Count == 0)
                {
                    driver.MetersToBack = 0;
                    break;
                }

                TrailPoint last = driver.Trail[driver.Trail.Count - 1];
                double distance = driver.Pose.Position.DistanceTo(last.Pose.Position);
                double share = distance <= remaining ? 1 : remaining / distance;
                var next = new VehiclePose(
                    new MapPoint(
                        driver.Pose.Position.X + (last.Pose.Position.X - driver.Pose.Position.X) * share,
                        driver.Pose.Position.Z + (last.Pose.Position.Z - driver.Pose.Position.Z) * share),
                    driver.Pose.HeadingDegrees + RoadTraffic.AngleBetween(driver.Pose.HeadingDegrees, last.Pose.HeadingDegrees) * share);
                driver.BlockedBy = BlockerOf(driver, next, all);
                if (driver.BlockedBy != null)
                {
                    // Dicht an dicht schwenkt beim Zurückdrehen die Front ins andere Fahrzeug. Gerade zurück geht es oft trotzdem.
                    next = new VehiclePose(next.Position, driver.Pose.HeadingDegrees);
                    if (BlockerOf(driver, next, all) != null)
                    {
                        RollStraightBack(driver, all, remaining);
                        break;
                    }

                    driver.BlockedBy = null;
                }

                if (!driver.IsRetracing)
                {
                    driver.IsRetracing = true;
                    driver.Path.Insert(driver.NextPoint, new DrivingPoint(driver.Pose.Position, DrivingPath.CornerSpeed, last.Reverse, last.OnGround));
                }

                driver.Pose = next;
                remaining -= distance * share;
                driver.MetersToBack -= distance * share;
                if (share < 1)
                    break;
                driver.Trail.RemoveAt(driver.Trail.Count - 1);
                driver.IsRetracing = false;
            }

            if (!driver.IsBacking)
                driver.IsRetracing = false;
        }

        /// <summary>Auch der eigenen Spur nach geht es nicht: Dann rollt das Fahrzeug mit gerader Lenkung aus der Enge.</summary>
        private static void RollStraightBack(Driver driver, IEnumerable<Driver> all, double meters)
        {
            var straight = new VehiclePose(driver.Pose.Local(-meters, 0), driver.Pose.HeadingDegrees);
            if (BlockerOf(driver, straight, all) != null)
                return;
            driver.BlockedBy = null;
            driver.Pose = straight;
            driver.MetersToBack -= meters;
            driver.Trail.RemoveAll(point => RoadTraffic.ForwardDistance(straight, point.Pose.Position) > 0);
        }

        /// <summary>
        /// Schert nach dem Zurücksetzen aus und fährt an einem stehenden Fahrzeug vorbei. Ohne das käme es auf derselben Spur
        /// immer wieder an derselben Stelle an.
        /// </summary>
        public static void PassObstacle(Driver driver, IReadOnlyCollection<Driver> all)
        {
            Driver obstacle = driver.Obstacle;
            driver.Obstacle = null;
            if (obstacle.IsMoving)
                return;

            // Nach einem missglückten Versuch zählt wieder der ursprüngliche Weg, sonst baut ein Bogen auf dem anderen auf.
            if (driver.SwungPath == driver.Path && driver.SwungFrom != null)
            {
                driver.Path = WayAheadOf(driver.SwungFrom, driver.Pose.Position);
                driver.NextPoint = 0;
            }

            double length = driver.Pose.Position.DistanceTo(obstacle.Pose.Position)
                + (driver.Vehicle.Type.Length + obstacle.Vehicle.Type.Length) / 2 + 2 * SwingRamp;
            // Am liebsten schert es erst kurz vor dem Hindernis aus. Steht dort schon jemand daneben, gleich von hier aus.
            int late = Math.Max(0, (int)((length - 3 * SwingRamp - driver.Vehicle.Type.Length - obstacle.Vehicle.Type.Length) / SwingSpacing));
            var ways = new List<Swing>();
            var askew = new List<Swing>();
            var tight = new List<Swing>();
            // Steht dahinter gleich das nächste Fahrzeug, bleibt es länger ausgeschert.
            foreach (double longer in MetersLonger)
            {
                List<VehiclePose> line = LineAhead(driver, length + longer, out int next);
                if (line == null)
                    break;
                bool endsHere = next >= driver.Path.Count && line.Count > 0;
                // Liegt das Ziel gleich hinter dem Hindernis, stünde es dort quer. Dann rollt es ein Stück weiter, bis es gerade steht.
                foreach (int further in endsHere && !driver.GoalOnDriveway ? MetersPastGoal : MetersPastGoal.Take(1))
                {
                    VehiclePose last = line.Count > 0 ? line[line.Count - 1] : driver.Pose;
                    List<VehiclePose> whole = line.Concat(Enumerable.Range(1, further).Select(meters => new VehiclePose(last.Local(meters, 0), last.HeadingDegrees))).ToList();
                    foreach ((double width, int start, double rampOut, double rampIn) in SwingShapes(late))
                    {
                        List<MapPoint> points = whole.Select((pose, i) => pose.Local(
                            0, -width * Math.Max(0, Math.Min(1, Math.Min((i + 1 - start) * SwingSpacing / rampOut, (line.Count - 1 - i) * SwingSpacing / rampIn))))).ToList();
                        var swing = new Swing(points, next, endsHere);
                        if (!IsClear(driver, points, all, out double heading))
                        {
                            if (longer == 0 && IsClearOnRails(driver, points, all))
                                tight.Add(swing);
                            continue;
                        }

                        bool endsAskew = endsHere && Math.Abs(RoadTraffic.AngleBetween(last.HeadingDegrees, heading)) > MostAskew;
                        (endsAskew ? askew : ways).Add(swing);
                    }

                    if (ways.Count > 0)
                        break;
                }

                if (ways.Count > 0 || endsHere)
                    break;
            }

            ways = ways.Count > 0 ? ways : askew.Count > 0 ? askew : tight;

            // Hat der erste Weg nicht gereicht, kommt der nächste dran.
            if (ways.Count > 0)
            {
                Swing swing = ways[driver.TimesSwung++ % ways.Count];
                bool onGround = driver.Path[driver.NextPoint].OnGround;
                driver.SwungFrom = driver.Path.Skip(driver.NextPoint).Prepend(new DrivingPoint(driver.Pose.Position, DrivingPath.CornerSpeed, false, onGround)).ToList();
                driver.Path = driver.SwungPath = swing.Points.Select(point => new DrivingPoint(point, DrivingPath.CornerSpeed, false, onGround))
                    .Concat(driver.Path.Skip(swing.Next + 1)).ToList();
                driver.NextPoint = 0;
                if (swing.EndsHere)
                    driver.Goal = swing.Points[swing.Points.Count - 1];
                return;
            }

            // Das Ziel liegt gleich dahinter und es gibt keinen Weg vorbei: Dann hält es eben davor.
            if (LineAhead(driver, length, out int after) == null || after < driver.Path.Count)
                return;
            driver.Goal = driver.Pose.Position;
            driver.Path = new List<DrivingPoint> { new DrivingPoint(driver.Pose.Position, DrivingPath.CornerSpeed, false, driver.IsOnGround) };
            driver.NextPoint = 0;
        }

        /// <summary>Der Rest des Weges ab der Stelle, die dem Ort am nächsten liegt.</summary>
        private static List<DrivingPoint> WayAheadOf(List<DrivingPoint> path, MapPoint place)
        {
            int nearest = path.Count - 1;
            double least = double.MaxValue;
            for (int i = 1; i < path.Count; i++)
            {
                MapPoint from = path[i - 1].Position;
                MapPoint to = path[i].Position;
                double length = Math.Max(0.01, from.DistanceTo(to));
                double along = Math.Max(0, Math.Min(1, ((place.X - from.X) * (to.X - from.X) + (place.Z - from.Z) * (to.Z - from.Z)) / (length * length)));
                double distance = place.DistanceTo(new MapPoint(from.X + (to.X - from.X) * along, from.Z + (to.Z - from.Z) * along));
                if (distance >= least)
                    continue;
                least = distance;
                nearest = i;
            }

            return path.Skip(nearest).ToList();
        }

        /// <summary>Punkte im festen Abstand entlang des Weges. null, wenn ein Stück davon rückwärts führt.</summary>
        /// <param name="next">Wegpunkt, an dem das Stück endet.</param>
        private static List<VehiclePose> LineAhead(Driver driver, double length, out int next)
        {
            var line = new List<VehiclePose>();
            next = driver.NextPoint;
            MapPoint position = driver.Pose.Position;
            double driven = 0;
            while (driven < length && next < driver.Path.Count)
            {
                if (driver.Path[next].Reverse)
                    return null;
                MapPoint target = driver.Path[next].Position;
                double distance = position.DistanceTo(target);
                double heading = RoadTraffic.Course(position, target);
                for (double at = SwingSpacing; at < distance && driven + at < length; at += SwingSpacing)
                    line.Add(new VehiclePose(new VehiclePose(position, heading).Local(at, 0), heading));
                if (distance > SwingSpacing / 2)
                    line.Add(new VehiclePose(target, heading));
                driven += distance;
                if (driven < length)
                    next++;
                position = target;
            }

            return line;
        }

        /// <summary>Verschieden weite und verschieden scharfe Bögen, die sanftesten zuerst.</summary>
        private static IEnumerable<(double Width, int Start, double RampOut, double RampIn)> SwingShapes(int late) =>
            from width in SwingWidths
            from shape in new[] { (late, SwingRamp, SwingRamp), (0, SwingRamp, SwingRamp), (0, ShortRamp, SwingRamp), (0, SwingRamp, ShortRamp), (0, ShortRamp, ShortRamp) }
            select (width, shape.Item1, shape.Item2, shape.Item3);

        /// <summary>Geprüft wird die gefahrene Lage: Der Aufbau folgt der Lenkung verzögert.</summary>
        private static bool IsClear(Driver driver, IReadOnlyList<MapPoint> swing, IReadOnlyCollection<Driver> all, out double heading)
        {
            heading = driver.Pose.HeadingDegrees;
            MapPoint before = driver.Pose.Position;
            foreach (MapPoint place in swing)
            {
                heading = VehicleMotion.HeadingAfter(heading, RoadTraffic.Course(before, place), before.DistanceTo(place), driver.Vehicle.Type);
                if (!IsClear(driver, new VehiclePose(place, heading), all))
                    return false;
                before = place;
            }

            return true;
        }

        /// <summary>Gröbere Prüfung, als läge das Fahrzeug immer genau in Fahrtrichtung. Beim Versuch kommt es oft doch vorbei.</summary>
        private static bool IsClearOnRails(Driver driver, IReadOnlyList<MapPoint> swing, IReadOnlyCollection<Driver> all)
        {
            for (int i = 1; i < swing.Count; i++)
            {
                if (!IsClear(driver, new VehiclePose(swing[i], RoadTraffic.Course(swing[i - 1], swing[i])), all))
                    return false;
            }

            return true;
        }

        private static bool IsClear(Driver driver, VehiclePose pose, IReadOnlyCollection<Driver> all) =>
            all.All(other => other == driver || other.IsMoving || !RightOfWay.Overlap(driver, pose, other, other.Pose, 4 * Clearance));

        /// <summary>Hinten geht es auch nicht weiter, dann eben wieder nach vorn.</summary>
        private static void GiveUpBacking(Driver driver)
        {
            driver.MetersToBack = 0;
            driver.HoldsFor = null;
            driver.IsRetracing = false;
            driver.BlockedBy = null;
            driver.SecondsStanding = 0;
        }

        private static void BackUp(Driver driver, Driver other)
        {
            if (driver.IsBacking || !driver.IsMoving)
                return;
            driver.MetersToBack = BackingMeters + MoreMetersEachTime * driver.TimesBacked;
            if (driver.TimesBacked == 0)
                driver.BackedAt = driver.Pose.Position;
            driver.TimesBacked = Math.Min(MostAttempts, driver.TimesBacked + 1);
            driver.HoldsFor = other;
            driver.SecondsHolding = 0;
            driver.SecondsStanding = 0;
        }

        /// <summary>Zurück setzt, wer Platz hinter sich hat, sonst wer keine Vorfahrt hat.</summary>
        private static Driver Choose(Driver a, Driver b, IReadOnlyCollection<Driver> all, Func<string, bool> hasPriority)
        {
            if (a.HoldsFor == b)
                return a;
            bool roomA = HasRoomBehind(a, all);
            bool roomB = HasRoomBehind(b, all);
            if (roomA != roomB)
                return roomA ? a : b;
            if (a.TimesBacked != b.TimesBacked)
                return a.TimesBacked < b.TimesBacked ? a : b;
            bool priorityA = hasPriority(a.Vehicle.Id);
            if (priorityA != hasPriority(b.Vehicle.Id))
                return priorityA ? b : a;
            return string.CompareOrdinal(a.Vehicle.Id, b.Vehicle.Id) > 0 ? a : b;
        }

        private static bool HasRoomBehind(Driver driver, IReadOnlyCollection<Driver> all) =>
            driver.Trail.Count * TrailSpacing >= BackingMeters / 2
            && driver.Trail.Skip(Math.Max(0, driver.Trail.Count - (int)(BackingMeters / TrailSpacing)))
                .Where(point => point.Pose.Position.DistanceTo(driver.Pose.Position) > 1)
                .All(point => all.All(other => other == driver || !RightOfWay.Overlap(driver, point.Pose, other, other.Pose, 0)));

        private static bool HasPassed(Driver driver, Driver other) =>
            driver.Pose.Position.DistanceTo(other.Pose.Position) > (driver.Vehicle.Type.Length + other.Vehicle.Type.Length) / 2 + BackingMeters + 4;
    }

    /// <summary>Bogen um ein Hindernis.</summary>
    internal readonly struct Swing
    {
        public Swing(List<MapPoint> points, int next, bool endsHere)
        {
            Points = points;
            Next = next;
            EndsHere = endsHere;
        }

        public List<MapPoint> Points { get; }

        /// <summary>Wegpunkt des ursprünglichen Weges, an dem der Bogen endet.</summary>
        public int Next { get; }

        /// <summary>Mit dem Bogen ist auch die Fahrt zu Ende.</summary>
        public bool EndsHere { get; }
    }

    /// <summary>Lage, die ein Fahrzeug vor Kurzem hatte, und wie es von dort weiterfuhr.</summary>
    internal readonly struct TrailPoint
    {
        public TrailPoint(VehiclePose pose, bool reverse, bool onGround)
        {
            Pose = pose;
            Reverse = reverse;
            OnGround = onGround;
        }

        public VehiclePose Pose { get; }
        public bool Reverse { get; }
        public bool OnGround { get; }
    }
}
