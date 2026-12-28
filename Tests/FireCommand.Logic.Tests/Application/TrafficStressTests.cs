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
    /// <summary>
    /// Viele Fahrzeuge auf engem Raum mit ständig neuen Zielen, wie wenn ein Spieler sie unterwegs umlenkt:
    /// Sie fahren nie ineinander und bleiben nicht stecken.
    /// </summary>
    [Parallelizable(ParallelScope.All)]
    public sealed class TrafficStressTests
    {
        private const double Step = 0.1;
        private const double SecondsOfOrders = 300;
        private const double LongestWait = 60;

        private readonly CityLayout _layout = City.Create();

        /// <summary>Früher blieb der Rüstwagen in der Halle, wenn der Einsatz gleich nebenan war, und niemand kam an sein Gerät.</summary>
        [Test]
        public void Vehicles_LeaveTheHall_ForAnIncidentNextDoor()
        {
            foreach (StationProfile station in StationCatalog.WithPartners)
            {
                foreach (Vehicle vehicle in station.AllVehicles)
                {
                    var traffic = new RoadTraffic(_layout.Roads);
                    (StationSite site, string bay) = station.PlaceOf(vehicle, _layout);
                    traffic.Add(vehicle, bay, site.BayHeading, site.HasHall);
                    MapPoint home = _layout.Roads.PositionOf(bay);
                    MapPoint street = _layout.Roads.PointAt(_layout.Roads.NearestTo(home, skipDriveways: true));
                    if (!site.HasHall || street.DistanceTo(home) < 10)
                        continue;

                    Assert.That(traffic.TryMove(vehicle.Id, street), Is.True, vehicle.Id);
                    Assert.That(traffic.IsMoving(vehicle.Id), Is.True, vehicle.Id);
                    Assert.That(traffic.RemainingPath(vehicle.Id).Last().DistanceTo(home), Is.GreaterThan(5), vehicle.Id); // Am Rand der Straße, nicht in der Halle
                    Assert.That(traffic.TryMove(vehicle.Id, home), Is.True, vehicle.Id + " nach Hause");
                }
            }
        }

        [Test]
        public void ManyVehicles_OnFewStreets_NeverOverlap_NorGetStuck([Range(1, 16)] int seed)
        {
            var random = new Random(seed);
            var traffic = new RoadTraffic(_layout.Roads);
            foreach (StationProfile station in StationCatalog.WithPartners)
            {
                foreach (Vehicle vehicle in station.AllVehicles)
                {
                    (StationSite site, string bay) = station.PlaceOf(vehicle, _layout);
                    traffic.Add(vehicle, bay, site.BayHeading, site.HasHall);
                }
            }

            List<string> ids = traffic.Vehicles.Select(vehicle => vehicle.Id).OrderBy(_ => random.Next()).Take(9).ToList();
            List<MapPoint> crossings = _layout.Roads.Segments.Where(road => !road.IsDriveway).SelectMany(road => new[] { road.FromId, road.ToId })
                .GroupBy(id => id).Where(group => group.Count() > 2).Select(group => _layout.Roads.PositionOf(group.Key)).ToList();
            MapPoint middle = crossings[random.Next(crossings.Count)];
            MapPoint Target() => new MapPoint(middle.X + random.Next(-70, 70), middle.Z + random.Next(-70, 70));

            var watch = new TrafficWatch(traffic);
            var still = ids.ToDictionary(id => id, _ => 0.0);
            double longest = 0;
            string stuck = null;
            for (double t = 0; t < SecondsOfOrders + LongestWait; t += Step)
            {
                foreach (string id in ids.Where(_ => t < SecondsOfOrders && random.NextDouble() < Step / 25))
                    traffic.TryMove(id, Target());
                traffic.Advance(Step);
                watch.Tick(Step);
                foreach (string id in ids)
                {
                    still[id] = traffic.IsMoving(id) && traffic.PoseOf(id).Position.DistanceTo(traffic.PreviousPoseOf(id).Position) < 0.001 ? still[id] + Step : 0;
                    if (still[id] <= longest)
                        continue;
                    longest = still[id];
                    stuck = $"{id} bei {traffic.PoseOf(id).Position.X:0}/{traffic.PoseOf(id).Position.Z:0} nach {t:0} s";
                }
            }

            TestContext.Out.WriteLine($"Lauf seed {seed}: längster Halt {longest:0} s, {stuck}");
            Assert.That(watch.SecondsTouching, Is.Zero, string.Join("; ", watch.Findings.Take(12)));
            Assert.That(longest, Is.LessThan(LongestWait), stuck);
        }
    }
}
