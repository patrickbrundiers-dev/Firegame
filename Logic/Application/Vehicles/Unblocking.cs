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
        private const double SecondsUntilStuck = 20;
        private const double SecondsUntilGivingUp = 4;
        private const double BackingMeters = 7;

        /// <summary>Hat ein kurzes Stück nicht gereicht, setzt es beim nächsten Mal weiter zurück.</summary>
        private const double MoreMetersEachTime = 3;
        private const int MostAttempts = 5;
        private const double BackingSpeed = 2;
        private const double FreeSpeed = 5;
        private const double LongestTrail = 40;
        private const double TrailSpacing = 0.25;
        private const double MostSecondsHolding = 10;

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
                bool stands = driver.Pose.Position.DistanceTo(driver.PreviousPose.Position) < 0.001;
                driver.SecondsStanding = stands ? driver.SecondsStanding + seconds : 0;
                if (driver.Speed > FreeSpeed)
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
                        break;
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
