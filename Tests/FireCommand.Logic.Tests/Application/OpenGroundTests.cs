using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Orders;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Fahrten über Höfe und Wiesen bis nah an ein Gebäude.</summary>
    public sealed class OpenGroundTests
    {
        private const string Engine = "vehicle.hlf-01";
        private const string Ladder = "vehicle.dlk-01";
        private static readonly MapArea Tree = new MapArea(new MapPoint(84, 44), 0.4, 0.4);

        private CityLayout _layout;
        private RoadTraffic _traffic;
        private TrafficWatch _watch;

        [SetUp]
        public void SetUp()
        {
            _layout = City.Create();
            _traffic = new RoadTraffic(_layout.Roads) { Ground = new OpenGround(_layout, new[] { Tree }) };
            _traffic.Add(StarterFleet.Engine, StarterDistrict.Bay1, _layout.Stations[0].BayHeading);
            _traffic.Add(StarterFleet.Ladder, StarterDistrict.Bay2, _layout.Stations[0].BayHeading);
            _watch = new TrafficWatch(_traffic);
        }

        [TestCase(100, 46)]
        [TestCase(85, 50)]
        [TestCase(95, 85)]
        [TestCase(-25, 52)]
        [TestCase(-5, -42)]
        [TestCase(295, 50)]
        [TestCase(440, 40)]
        public void Vehicle_ReachesPlaceBesideTheRoad_AndDrivesHomeAgain(double x, double z)
        {
            var target = new MapPoint(x, z);
            Assert.That(_traffic.TryMove(Engine, target), Is.True);
            Run(Engine);
            Assert.That(_traffic.PoseOf(Engine).Position.DistanceTo(target), Is.LessThan(8));
            Assert.That(_traffic.IsOnGround(Engine), Is.True);

            Assert.That(_traffic.TryMove(Engine, _traffic.HomeOf(Engine)), Is.True);
            Run(Engine);
            Assert.That(_traffic.IsAtStation(Engine), Is.True);
            Assert.That(_traffic.IsOnGround(Engine), Is.False);
            Assert.That(_watch.SecondsSliding, Is.LessThan(1), string.Join("; ", _watch.Findings));
        }

        [Test]
        public void TwoVehicles_FindPlacesSideBySide()
        {
            var target = new MapPoint(95, 46);
            Assert.That(_traffic.TryMove(Ladder, target), Is.True);
            Assert.That(_traffic.TryMove(Engine, target), Is.True);
            Run(Ladder, Engine);
            Assert.That(_watch.SecondsTouching, Is.Zero, string.Join("; ", _watch.Findings));
            Assert.That(_traffic.IsOnGround(Engine) && _traffic.IsOnGround(Ladder), Is.True);
        }

        [Test]
        public void MovingOn_FromOnePlaceToTheNext_StaysOffTheRoad()
        {
            _traffic.TryMove(Engine, new MapPoint(80, 48));
            Run(Engine);
            Assert.That(_traffic.TryMove(Engine, new MapPoint(108, 48)), Is.True);
            double furthest = 0;
            Run(() => furthest = Math.Max(furthest, 48 - _traffic.PoseOf(Engine).Position.Z), Engine);
            Assert.That(furthest, Is.LessThan(22), "bleibt auf der Wiese");
            Assert.That(_traffic.PoseOf(Engine).Position.DistanceTo(new MapPoint(108, 48)), Is.LessThan(8));
        }

        [Test]
        public void Stop_HoldsOnTheMeadow()
        {
            _traffic.TryMove(Engine, new MapPoint(95, 48));
            for (int i = 0; i < 3000 && !_traffic.IsOnGround(Engine); i++)
                Tick();
            for (int i = 0; i < 20; i++)
                Tick();
            _traffic.Stop(Engine);
            Assert.That(_traffic.IsMoving(Engine), Is.False);
            Assert.That(_traffic.TryMove(Engine, new MapPoint(95, 48)), Is.True, "und kann danach weiterfahren");
            Run(Engine);
        }

        [Test]
        public void TargetOnTheRoad_KeepsTheVehicleAtTheRoadside()
        {
            _traffic.TryMove(Engine, new MapPoint(54, 60));
            Run(Engine);
            Assert.That(_traffic.IsOnGround(Engine), Is.False);
        }

        [Test]
        public void TargetInsideABuilding_IsNotDrivenInto()
        {
            _traffic.TryMove(Engine, new MapPoint(-5, -17));
            Run(Engine);
            Assert.That(_traffic.IsOnGround(Engine), Is.False);
        }

        private void Run(params string[] vehicles) => Run(null, vehicles);

        private void Run(Action each, params string[] vehicles)
        {
            for (int i = 0; i < 4000 && vehicles.Any(_traffic.IsMoving); i++)
            {
                Tick();
                each?.Invoke();
            }

            Assert.That(vehicles.Where(_traffic.IsMoving), Is.Empty, "nicht angekommen");
        }

        private void Tick()
        {
            _traffic.Advance(0.1);
            _watch.Tick(0.1);
            foreach (Vehicle vehicle in _traffic.Vehicles)
            {
                foreach (MapPoint corner in CornersOf(vehicle))
                {
                    Assert.That(_layout.Buildings.Where(b => b.Kind != BuildingKind.FireStation && b.Kind != BuildingKind.VehicleHall).Any(b => IsIn(b.Area, corner)),
                        Is.False, $"{vehicle.Id} im Gebäude bei {corner.X:0}/{corner.Z:0}");
                }

                Assert.That(_traffic.PoseOf(vehicle.Id).Position.DistanceTo(Tree.Center), Is.GreaterThan(1.3), "fährt gegen den Baum");
            }
        }

        private IEnumerable<MapPoint> CornersOf(Vehicle vehicle) =>
            from front in new[] { -1, 1 }
            from side in new[] { -1, 1 }
            select _traffic.PoseOf(vehicle.Id).Local(front * vehicle.Type.Length / 2, side * vehicle.Type.Width / 2);

        private static bool IsIn(MapArea area, MapPoint point) =>
            point.X > area.West && point.X < area.East && point.Z > area.South && point.Z < area.North;
    }
}
