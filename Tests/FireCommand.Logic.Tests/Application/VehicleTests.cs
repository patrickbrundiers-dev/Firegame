using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Application.Vehicles;
using FireCommand.Core;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    public sealed class VehicleTests
    {
        private const double Step = 0.1;
        private const string Engine = "vehicle.hlf-01";
        private const string Ladder = "vehicle.dlk-01";

        private static readonly MapPoint Incident = new MapPoint(50, 67);

        private CityLayout _layout;
        private RoadTraffic _traffic;
        private bool _gatesOpen;
        private TestWorld _world;
        private TacticalCommands _commands;
        private List<(string Id, RefusalReason Reason)> _refusals;

        [SetUp]
        public void SetUp()
        {
            _layout = StarterDistrict.Create();
            _gatesOpen = true;
            _traffic = new RoadTraffic(_layout.Roads) { IsGateOpen = _ => _gatesOpen };
            _traffic.Add(StarterFleet.Engine, StarterDistrict.Bay1, _layout.Stations[0].BayHeading, inHall: true);
            _traffic.Add(StarterFleet.Ladder, StarterDistrict.Bay2, _layout.Stations[0].BayHeading, inHall: true);
            _world = new TestWorld();
            _refusals = new List<(string, RefusalReason)>();
            var feedback = new CommandFeedback();
            feedback.Refused += (id, reason) => _refusals.Add((id, reason));

            string[] units = { "a", "b", "c", "d", "e", "f" };
            var crewOrders = new OrderService(_world);
            var crew = new CrewService(crewOrders, _traffic, _world, feedback);
            var ladders = new LadderService(_layout, _traffic, crew, feedback);
            var vehicleOrders = new OrderService(_traffic);
            var deployment = new Deployment(new Firefighter[0], new[] { StarterFleet.Engine, StarterFleet.Ladder }, 1, IncidentCatalog.First);
            var center = new ControlCenter(_layout, deployment, crewOrders, vehicleOrders, _world, _traffic, crew, ladders, feedback);
            _commands = new TacticalCommands(
                new UnitSelection(units.Append(Engine).Append(Ladder)), crewOrders, vehicleOrders,
                _traffic, crew, ladders, center, feedback);
        }

        [Test]
        public void RadioStatus_FollowsTheVehicle()
        {
            var incident = _commands.Operations.Incident;
            RadioStatus Status() => RadioStatusReport.Of(Engine, _traffic, _commands.Center);
            Board(Engine, "a");
            Assert.That(Status(), Is.EqualTo(RadioStatus.ReadyAtStation));

            incident.RaiseAlarm();
            Send(Engine, Incident);
            Run(2);
            Assert.That(Status(), Is.EqualTo(RadioStatus.OnTheWay));

            Run(120);
            Assert.That(Status(), Is.EqualTo(RadioStatus.AtIncident));
        }

        [Test]
        public void Vehicle_DrivesToIncident_StaysOnRoad_AndParksAtTheEdge()
        {
            Board(Engine, "a");
            Send(Engine, Incident);

            double longestStep = 0;
            RunUntilArrived(Engine, () =>
            {
                MapPoint position = _traffic.PoseOf(Engine).Position;
                Assert.That(DistanceToRoad(position), Is.LessThanOrEqualTo(_layout.RoadWidth / 2), "auf der Straße");
                longestStep = Math.Max(longestStep, position.DistanceTo(_traffic.PreviousPoseOf(Engine).Position));
            });

            Assert.That(_traffic.PoseOf(Engine).Position.DistanceTo(Incident), Is.LessThan(8));
            Assert.That(DistanceToRoad(_traffic.PoseOf(Engine).Position), Is.EqualTo(DrivingPath.ParkingOffset).Within(0.1));
            Assert.That(longestStep, Is.LessThanOrEqualTo(StarterFleet.Engine.Type.MaxSpeed * Step + 0.001));
        }

        [Test]
        public void Vehicle_DrivesOnTheRight()
        {
            Board(Engine, "a");
            Send(Engine, Incident);
            bool checkedLane = false;
            RunUntilArrived(Engine, () =>
            {
                MapPoint position = _traffic.PoseOf(Engine).Position;
                if (position.X > -30 && position.X < 20)
                {
                    // Auf der Nordstraße (Z = 22) nach Osten: rechts ist südlich.
                    Assert.That(position.Z, Is.EqualTo(22 - DrivingPath.LaneOffset).Within(0.2));
                    checkedLane = true;
                }
            });
            Assert.That(checkedLane, Is.True);
        }

        [TestCase(50, 67)]
        [TestCase(50, -17)]
        [TestCase(-5, 22)]
        [TestCase(-120, -56)]
        [TestCase(-60, 80)]
        public void TwoVehicles_ToSameTarget_ParkApart_AndNeverOverlap(double x, double z)
        {
            Board(Engine, "a");
            Board(Ladder, "b");
            _commands.Selection.Set(new[] { Engine, Ladder });
            _commands.Move(new MapPoint(x, z));

            for (int i = 0; i < 1200; i++)
            {
                _commands.Tick(Step);
                Assert.That(Overlap(Engine, Ladder), Is.False, $"Schritt {i}: {Describe(Engine)} / {Describe(Ladder)}");
            }

            Assert.That(Status(Engine), Is.EqualTo(OrderStatus.Completed));
            Assert.That(Status(Ladder), Is.EqualTo(OrderStatus.Completed));
            double distance = _traffic.PoseOf(Engine).Position.DistanceTo(_traffic.PoseOf(Ladder).Position);
            Assert.That(distance, Is.GreaterThan(12));
        }

        [Test]
        public void Vehicle_ReturnsToBay_BackwardsReadyToLeave()
        {
            Board(Engine, "a");
            Send(Engine, Incident);
            RunUntilArrived(Engine);
            MapPoint bay = _layout.Roads.PositionOf(StarterDistrict.Bay1);
            Send(Engine, bay);
            RunUntilArrived(Engine);

            Assert.That(_traffic.PoseOf(Engine).Position.DistanceTo(bay), Is.LessThan(0.1));
            Assert.That(_traffic.PoseOf(Engine).HeadingDegrees, Is.EqualTo(90).Within(5));
        }

        [Test]
        public void Vehicle_WaitsInHall_UntilItsGateIsOpen()
        {
            Board(Engine, "a");
            _gatesOpen = false;
            Send(Engine, Incident);
            Run(5);
            Assert.That(_traffic.IsMoving(Engine), Is.True);
            Assert.That(_traffic.IsInHall(Engine), Is.True);

            _gatesOpen = true;
            RunUntilArrived(Engine);
            Assert.That(_traffic.IsInHall(Engine), Is.False);
            Assert.That(_traffic.PoseOf(Engine).Position.DistanceTo(Incident), Is.LessThan(8));
        }

        [Test]
        public void Crew_LeavesVehicleInHall_InFrontOfTheGate()
        {
            Board(Engine, "a", "b");
            _commands.Selection.Set(new[] { Engine });
            _commands.Leave();

            MapArea hall = _layout.Buildings.Single(building => building.Id == _layout.Stations[0].BuildingId).Area;
            Assert.That(IsInside(hall, _world.Shown["a"]), Is.False);
            Assert.That(IsInside(hall, _world.Shown["b"]), Is.False);
            Assert.That(_world.Shown["a"].DistanceTo(_world.Shown["b"]), Is.GreaterThan(1));
        }

        [Test]
        public void CancelledVehicle_PullsOverAhead()
        {
            Board(Engine, "a");
            Send(Engine, Incident);
            Run(9);
            Assert.That(_traffic.IsMoving(Engine), Is.True);
            MapPoint cancelledAt = _traffic.PoseOf(Engine).Position;
            _commands.Cancel();
            Run(20);

            Assert.That(Status(Engine), Is.EqualTo(OrderStatus.Cancelled));
            Assert.That(_traffic.IsMoving(Engine), Is.False);
            Assert.That(_traffic.PoseOf(Engine).Position.DistanceTo(cancelledAt), Is.LessThan(80));
            Assert.That(_traffic.PoseOf(Engine).Position.DistanceTo(Incident), Is.GreaterThan(20));
        }

        [Test]
        public void VehicleCommands_ExplainWhyTheyAreRefused()
        {
            _commands.Selection.Set(new[] { Engine });
            _commands.Move(Incident);
            Assert.That(LastRefusal, Is.EqualTo(RefusalReason.NoCrew));

            Board(Engine, "a");
            Send(Engine, new MapPoint(-5, -86 - 200));
            Assert.That(LastRefusal, Is.EqualTo(RefusalReason.NoRoadNearby));

            _commands.ToggleLadder();
            Assert.That(LastRefusal, Is.EqualTo(RefusalReason.NoLadder));

            Send(Engine, Incident);
            Run(2);
            _commands.Leave();
            Assert.That(LastRefusal, Is.EqualTo(RefusalReason.VehicleMoving));
            Assert.That(_commands.Crew.CrewOf(Engine), Is.EqualTo(new[] { "a" }));
        }

        [Test]
        public void Boarding_RespectsSeats()
        {
            _commands.Selection.Set(new[] { "a", "b", "c", "d" });
            _commands.Board(Ladder);
            _world.ArriveAll();
            Run(1);

            Assert.That(_commands.Crew.CrewOf(Ladder), Is.EqualTo(new[] { "a", "b", "c" }));
            Assert.That(LastRefusal, Is.EqualTo(RefusalReason.VehicleFull));
            Assert.That(_world.Hidden, Is.EquivalentTo(new[] { "a", "b", "c" }));
            Assert.That(_commands.Selection.UnitIds, Is.EqualTo(new[] { "d" }));
        }

        [Test]
        public void Boarding_IsDropped_WhenVehicleLeftOrOrderChanged()
        {
            Board(Engine, "a");
            _commands.Selection.Set(new[] { "b" });
            _commands.Board(Engine);
            Send(Engine, Incident);
            Run(3);
            _world.ArriveAll();
            Run(1);
            Assert.That(_commands.Crew.VehicleOf("b"), Is.Null);
            Assert.That(LastRefusal, Is.EqualTo(RefusalReason.VehicleLeft));

            _commands.Selection.Set(new[] { "c" });
            _commands.Board(Ladder);
            _commands.Move(new MapPoint(0, 0));
            _world.ArriveAll();
            Run(1);
            Assert.That(_commands.Crew.VehicleOf("c"), Is.Null);
        }

        [Test]
        public void Crew_LeavesBesideVehicle_AndIsSelected()
        {
            Board(Engine, "a", "b");
            Send(Engine, Incident);
            RunUntilArrived(Engine);
            _commands.Leave();

            Assert.That(_world.Hidden, Is.Empty);
            Assert.That(_commands.Selection.UnitIds, Is.EqualTo(new[] { "a", "b" }));
            Assert.That(_world.Shown["a"].DistanceTo(_world.Shown["b"]), Is.GreaterThan(1));
            Assert.That(_world.Shown["a"].DistanceTo(_traffic.PoseOf(Engine).Position), Is.LessThan(6));
        }

        [Test]
        public void Ladder_RisesAtBuilding_BlocksDriving_AndIsStowedAgain()
        {
            Board(Ladder, "a");
            Send(Ladder, Incident);
            RunUntilArrived(Ladder);
            _commands.ToggleLadder();
            Run(LadderService.SecondsToRaise + 1);
            Assert.That(_commands.Ladders.StateOf(Ladder), Is.EqualTo(LadderState.Raised));

            Send(Ladder, new MapPoint(-60, -90));
            Assert.That(LastRefusal, Is.EqualTo(RefusalReason.LadderRaised));

            _commands.ToggleLadder();
            Run(LadderService.SecondsToRaise + 1);
            Assert.That(_commands.Ladders.StateOf(Ladder), Is.EqualTo(LadderState.Stowed));
        }

        [Test]
        public void Ladder_NeedsBuildingInReach()
        {
            Board(Ladder, "a");
            Send(Ladder, new MapPoint(-150, -56));
            RunUntilArrived(Ladder);
            _commands.ToggleLadder();
            Assert.That(LastRefusal, Is.EqualTo(RefusalReason.NoBuildingInReach));
        }

        private static bool IsInside(MapArea area, MapPoint point) =>
            point.X > area.West && point.X < area.East && point.Z > area.South && point.Z < area.North;

        private RefusalReason LastRefusal => _refusals[_refusals.Count - 1].Reason;

        private OrderStatus Status(string vehicleId) => _commands.VehicleOrders.LatestOrderOf(vehicleId).Status;

        private string Describe(string id)
        {
            VehiclePose pose = _traffic.PoseOf(id);
            return $"({pose.Position.X:0.0}, {pose.Position.Z:0.0}, {pose.HeadingDegrees:0}°)";
        }

        /// <summary>Prüft die gedrehten Grundflächen mit dem Trennachsenverfahren.</summary>
        private bool Overlap(string a, string b)
        {
            List<MapPoint> first = Corners(a);
            List<MapPoint> second = Corners(b);
            foreach (string id in new[] { a, b })
            {
                foreach (double angle in new[] { 0.0, 90.0 })
                {
                    double radians = (_traffic.PoseOf(id).HeadingDegrees + angle) * Math.PI / 180;
                    double Project(MapPoint p) => p.X * Math.Sin(radians) + p.Z * Math.Cos(radians);
                    if (first.Max(Project) <= second.Min(Project) || second.Max(Project) <= first.Min(Project))
                        return false;
                }
            }

            return true;
        }

        private List<MapPoint> Corners(string id)
        {
            VehicleType type = _traffic.VehicleOf(id).Type;
            VehiclePose pose = _traffic.PoseOf(id);
            return new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) }
                .Select(c => pose.Local(c.Item1 * type.Length / 2, c.Item2 * type.Width / 2)).ToList();
        }

        private double DistanceToRoad(MapPoint point)
        {
            return _layout.Roads.PointAt(_layout.Roads.NearestTo(point)).DistanceTo(point);
        }

        private void Board(string vehicleId, params string[] units)
        {
            _commands.Selection.Set(units);
            _commands.Board(vehicleId);
            _world.ArriveAll();
            _commands.Tick(Step);
            Assert.That(_commands.Crew.CrewOf(vehicleId), Is.SupersetOf(units));
        }

        private void Send(string vehicleId, MapPoint target)
        {
            _commands.Selection.Set(new[] { vehicleId });
            _commands.Move(target);
        }

        private void Run(double seconds)
        {
            for (double t = 0; t < seconds; t += Step)
                _commands.Tick(Step);
        }

        private void RunUntilArrived(string vehicleId, Action afterStep = null)
        {
            for (int i = 0; i < 1200 && Status(vehicleId) == OrderStatus.Executing; i++)
            {
                _commands.Tick(Step);
                afterStep?.Invoke();
            }

            Assert.That(Status(vehicleId), Is.EqualTo(OrderStatus.Completed));
        }
    }
}
