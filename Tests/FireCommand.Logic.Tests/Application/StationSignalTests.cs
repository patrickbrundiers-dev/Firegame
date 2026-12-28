using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Management;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Ampeln vor den Feuerwachen: dunkel, bis jemand ausrückt, dann hält der Verkehr.</summary>
    [Parallelizable(ParallelScope.All)]
    public sealed class StationSignalTests
    {
        private const double Step = 0.1;

        private readonly CityLayout _layout = City.Create();

        [Test]
        public void EveryFireStation_HasStopLines_InBothDirections()
        {
            IReadOnlyList<StationSignal> signals = StationSignal.CreateAll(_layout);
            Assert.That(signals.Select(signal => signal.StationId), Is.EquivalentTo(new[] { StarterDistrict.StationId, EastDistrict.StationId, VillageDistrict.StationId }));
            foreach (StationSignal signal in signals)
            {
                TestContext.Out.WriteLine($"{signal.StationId}: {string.Join(", ", signal.StopLines.Select(line => $"{line.Position.X:0.0}/{line.Position.Z:0.0} nach {line.HeadingDegrees:0}°"))}");
                Assert.That(signal.StopLines, Has.Count.EqualTo(2));
                Assert.That(System.Math.Abs(signal.StopLines[0].HeadingDegrees - signal.StopLines[1].HeadingDegrees), Is.EqualTo(180).Within(0.1));
            }
        }

        [Test]
        public void Signal_IsRedWhileLeaving_AndDarkAfterwards()
        {
            RoadTraffic traffic = Traffic(out Vehicle engine);
            StationSignal signal = StationSignal.CreateAll(_layout).Single(s => s.StationId == StarterDistrict.StationId);
            signal.Advance(traffic, Step);
            Assert.That(signal.Phase, Is.EqualTo(StationSignalPhase.Dark));

            bool isGateOpen = false;
            traffic.IsGateOpen = _ => isGateOpen;
            traffic.TryMove(engine.Id, _layout.Roads.PositionOf("road.apartments-01"));
            Run(1);
            Assert.That(signal.Phase, Is.EqualTo(StationSignalPhase.Yellow));
            Run(5);
            Assert.That(signal.Phase, Is.EqualTo(StationSignalPhase.Red), "Schon bevor das Tor offen ist");
            isGateOpen = true;
            double seconds = 0;
            for (; signal.Phase == StationSignalPhase.Red && seconds < 60; seconds += Step)
                Run(Step);
            Assert.That(seconds, Is.InRange(4, 30));
            Assert.That(traffic.PoseOf(engine.Id).Position.DistanceTo(traffic.HomeOf(engine.Id)), Is.GreaterThan(20));

            void Run(double time)
            {
                for (double t = 0; t < time - 0.001; t += Step)
                {
                    traffic.Advance(Step);
                    signal.Advance(traffic, Step);
                }
            }
        }

        [Test]
        public void Signal_StaysDark_WithoutEmergency()
        {
            RoadTraffic traffic = Traffic(out Vehicle engine);
            traffic.HasPriority = _ => false;
            StationSignal signal = StationSignal.CreateAll(_layout).Single(s => s.StationId == StarterDistrict.StationId);
            traffic.TryMove(engine.Id, _layout.Roads.PositionOf("road.apartments-01"));
            for (int i = 0; i < 200; i++)
            {
                traffic.Advance(Step);
                signal.Advance(traffic, Step);
                Assert.That(signal.Phase, Is.EqualTo(StationSignalPhase.Dark));
            }
        }

        [Test]
        public void Cars_StopAtTheLine_AndDriveOnAfterwards([Range(1, 3)] int seed)
        {
            var civil = new CivilTraffic(_layout.Roads, new RoadTraffic(_layout.Roads), 18, (ulong)seed);
            List<StopLine> lines = StationSignal.CreateAll(_layout).SelectMany(signal => signal.StopLines).ToList();
            for (int i = 0; i < 100; i++)
                civil.Advance(Step);
            civil.Holds = () => lines;
            double hardest = 0;
            for (int i = 0; i < 2400; i++)
            {
                double[] before = Enumerable.Range(0, civil.Count).Select(car => civil.MotionOf(car).Speed).ToArray();
                civil.Advance(Step);
                hardest = System.Math.Max(hardest, Waiting().Select(car => (before[car] - civil.MotionOf(car).Speed) / Step).DefaultIfEmpty(0).Max());
            }

            List<int> waiting = Waiting().Where(car => civil.MotionOf(car).Speed < 0.1).ToList();
            TestContext.Out.WriteLine($"Lauf {seed}: {waiting.Count} Autos warten an der Linie");
            Assert.That(waiting, Is.Not.Empty);
            Assert.That(hardest, Is.LessThan(7.5));

            civil.Holds = () => Enumerable.Empty<StopLine>();
            List<MapPoint> places = waiting.Select(car => civil.PoseOf(car).Position).ToList();
            for (int i = 0; i < 150; i++)
                civil.Advance(Step);
            Assert.That(waiting.Zip(places, (car, place) => civil.PoseOf(car).Position.DistanceTo(place)), Has.All.GreaterThan(5));

            // Die Front steht kurz vor der Linie, nicht darauf.
            IEnumerable<int> Waiting() => Enumerable.Range(0, civil.Count).Where(car => lines.Any(line =>
                System.Math.Abs(line.Position.DistanceTo(civil.PoseOf(car).Position) - 3) < 1
                && System.Math.Abs(RoadTraffic.AngleBetween(line.HeadingDegrees, civil.PoseOf(car).HeadingDegrees)) < 10
                && RoadTraffic.ForwardDistance(civil.PoseOf(car), line.Position) > 0));
        }

        private RoadTraffic Traffic(out Vehicle engine)
        {
            var traffic = new RoadTraffic(_layout.Roads) { HasPriority = _ => true };
            StationProfile station = StationCatalog.WithPartners.First(profile => profile.AllVehicles.Any(vehicle => vehicle.Id == StarterFleet.Engine.Id));
            engine = station.AllVehicles.First(vehicle => vehicle.Id == StarterFleet.Engine.Id);
            (StationSite site, string bay) = station.PlaceOf(engine, _layout);
            traffic.Add(engine, bay, site.BayHeading, site.HasHall);
            return traffic;
        }
    }
}
