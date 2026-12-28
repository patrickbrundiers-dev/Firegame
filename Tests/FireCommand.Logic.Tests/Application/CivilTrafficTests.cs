using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Management;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Autos der Anwohner: Sie fahren flüssig, nie ineinander und machen Einsatzfahrzeugen Platz.</summary>
    [Parallelizable(ParallelScope.All)]
    public sealed class CivilTrafficTests
    {
        private const double Step = 0.1;
        private static readonly VehicleType Car = new VehicleType("PKW", 5, 17, 4.4, 1.8);

        private readonly CityLayout _layout = City.Create();

        [Test]
        public void Cars_KeepDriving_AndNeverTouch([Range(1, 4)] int seed)
        {
            var civil = new CivilTraffic(_layout.Roads, new RoadTraffic(_layout.Roads), 16, (ulong)seed);
            Assert.That(civil.Count, Is.EqualTo(16));
            double touching = 0, driven = 0;
            const double seconds = 400;
            for (double t = 0; t < seconds; t += Step)
            {
                civil.Advance(Step);
                for (int i = 0; i < civil.Count; i++)
                {
                    driven += civil.MotionOf(i).Speed * Step;
                    for (int j = i + 1; j < civil.Count; j++)
                        touching += RightOfWay.Overlap(Car, civil.PoseOf(i), Car, civil.PoseOf(j), 0) ? Step : 0;
                }
            }

            TestContext.Out.WriteLine($"Lauf {seed}: Schnitt {driven / seconds / civil.Count:0.0} m/s, berührt {touching:0.0} s");
            Assert.That(touching, Is.Zero);
            Assert.That(driven / seconds / civil.Count, Is.GreaterThan(4));
        }

        [Test]
        public void Cars_MakeWay_ForManyEmergencyVehicles([Range(1, 6)] int seed, [Values] bool hasSiren)
        {
            double alone = Emergency(seed, hasSiren, 0, out _, out _);
            double withCars = Emergency(seed, hasSiren, 16, out double touching, out int madeWay);
            TestContext.Out.WriteLine($"Lauf {seed} {hasSiren}: Ankunft nach {alone:0} s ohne, {withCars:0} s mit Autos, berührt {touching:0.0} s, {madeWay} machten Platz");
            Assert.That(touching, Is.LessThan(5), "Sekunden, in denen sich ein Auto und ein Einsatzfahrzeug berühren");
            Assert.That(withCars, Is.LessThan(alone * 1.25));
        }

        [Test]
        public void Cars_StayOutOfTheClosedArea_AndQueueInFrontOfIt()
        {
            var civil = new CivilTraffic(_layout.Roads, new RoadTraffic(_layout.Roads), 18, 3);
            MapPoint site = _layout.Roads.PositionOf(_layout.IncidentSites[0].RoadNodeId);
            civil.Close(new[] { site });
            bool hasQueue = false;
            for (double t = 0; t < 300; t += Step)
            {
                civil.Advance(Step);
                for (int i = 0; i < civil.Count; i++)
                {
                    Assert.That(civil.PoseOf(i).Position.DistanceTo(site), Is.GreaterThan(CivilTraffic.ClosedRadius - 3), $"Auto {i} nach {t:0} s");
                    hasQueue |= civil.IsQueuing(i);
                }
            }

            Assert.That(hasQueue, Is.True);
        }

        [Test]
        public void Cars_StopForPeopleOnTheRoad()
        {
            CivilTraffic civil;
            MapPoint person;
            ulong seed = 5;
            do
            {
                // Nur auf gerader Strecke steht die Person 20 Meter weiter vorn auch wirklich auf der Straße.
                civil = new CivilTraffic(_layout.Roads, new RoadTraffic(_layout.Roads), 1, seed++);
                for (int i = 0; i < 50; i++)
                    civil.Advance(Step);
                person = civil.PoseOf(0).Local(20, 0);
            }
            while (_layout.Roads.PointAt(_layout.Roads.NearestTo(person)).DistanceTo(person) > 3);

            civil.People = () => new[] { person };
            for (int i = 0; i < 200; i++)
            {
                civil.Advance(Step);
                Assert.That(civil.PoseOf(0).Position.DistanceTo(person), Is.GreaterThan(Car.Length / 2 + 0.5));
            }

            Assert.That(civil.MotionOf(0).Speed, Is.Zero);
        }

        [Test]
        public void Cars_WaitAtRedLights()
        {
            var civil = new CivilTraffic(_layout.Roads, new RoadTraffic(_layout.Roads), 12, 2) { MayEnter = (node, heading) => false };
            for (int i = 0; i < 900; i++)
                civil.Advance(Step);
            Assert.That(Enumerable.Range(0, civil.Count).Count(i => civil.MotionOf(i).Speed < 0.1), Is.GreaterThanOrEqualTo(9));
        }

        private double Emergency(int seed, bool hasSiren, int cars, out double touching, out int madeWay)
        {
            var random = new Random(seed);
            var traffic = new RoadTraffic(_layout.Roads) { HasPriority = _ => hasSiren };
            foreach (StationProfile station in StationCatalog.WithPartners)
            {
                foreach (Vehicle vehicle in station.AllVehicles)
                {
                    (StationSite site, string bay) = station.PlaceOf(vehicle, _layout);
                    traffic.Add(vehicle, bay, site.BayHeading, site.HasHall);
                }
            }

            var civil = new CivilTraffic(_layout.Roads, traffic, cars, (ulong)seed);
            traffic.SpeedLimitOf = civil.SpeedBehindCars;
            List<string> ids = traffic.Vehicles.Select(vehicle => vehicle.Id).OrderBy(_ => random.Next()).Take(5).ToList();
            var ways = new HashSet<int>();
            touching = 0;
            double driving = 0;
            for (int trip = 0; trip < 6; trip++)
            {
                MapLocation goal = _layout.IncidentSites[random.Next(_layout.IncidentSites.Count)];
                MapPoint place = goal.RoadNodeId != null ? _layout.Roads.PositionOf(goal.RoadNodeId) : goal.Area.Center;
                civil.Close(new[] { place });
                foreach (string id in ids)
                    traffic.TryMove(id, place);
                for (double t = 0; t < 200 && ids.Any(traffic.IsMoving); t += Step)
                {
                    traffic.Advance(Step);
                    civil.Advance(Step);
                    driving += ids.Count(traffic.IsMoving) * Step;
                    for (int i = 0; i < civil.Count; i++)
                    {
                        if (civil.IsMakingWay(i))
                            ways.Add(i);
                        foreach (Vehicle vehicle in traffic.Vehicles)
                        {
                            if (RightOfWay.Overlap(Car, civil.PoseOf(i), vehicle.Type, traffic.PoseOf(vehicle.Id), 0))
                                touching += Step;
                        }
                    }
                }
            }

            madeWay = ways.Count;
            return driving;
        }
    }
}
