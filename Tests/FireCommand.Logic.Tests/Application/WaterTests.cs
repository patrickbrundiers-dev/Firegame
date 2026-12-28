using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Lange Hydrantenleitungen, Einspeisung aus dem Tankwagen und Pendelverkehr.</summary>
    public sealed class WaterTests
    {
        private const double Step = 0.1;
        private static readonly string Engine = StarterFleet.Engine.Id;
        private static readonly string Tanker = StarterFleet.Tanker.Id;
        private static readonly CityLayout Layout = City.Create();

        private RoadTraffic _traffic;
        private TacticalCommands _commands;
        private TestWorld _world;
        private List<RefusalReason> _refusals;

        private ControlCenter Center => _commands.Center;
        private IncidentOperations Operations => Center.All[0];
        private WaterSupply Water => Center.Water;

        [SetUp]
        public void SetUp() => Begin(Layout);

        private void Begin(CityLayout layout)
        {
            StationProfile station = StationCatalog.Main;
            _world = new TestWorld();
            _traffic = new RoadTraffic(layout.Roads);
            foreach (Vehicle vehicle in station.AllVehicles)
            {
                (StationSite site, string bay) = station.PlaceOf(vehicle, layout);
                _traffic.Add(vehicle, bay, site.BayHeading, site.HasHall);
            }

            _refusals = new List<RefusalReason>();
            var feedback = new CommandFeedback();
            feedback.Refused += (_, reason) => _refusals.Add(reason);
            var crewOrders = new OrderService(_world);
            var vehicleOrders = new OrderService(_traffic);
            var crew = new CrewService(crewOrders, _traffic, _world, feedback);
            var ladders = new LadderService(layout, _traffic, crew, feedback);
            List<Firefighter> units = StarterCrew.Members.Append(station.Leader).ToList();
            List<Vehicle> fleet = station.AllVehicles.ToList();
            var calls = new[] { new PlannedCall(1, IncidentCatalog.All.Single(scenario => scenario.Id == "incident.apartments-01")) };
            var center = new ControlCenter(
                layout, new Deployment(units, fleet, 1, calls), crewOrders, vehicleOrders, _world, _traffic, crew, ladders, feedback);
            _commands = new TacticalCommands(
                new UnitSelection(units.Select(unit => unit.Id).Concat(fleet.Select(vehicle => vehicle.Id))), crewOrders, vehicleOrders,
                _traffic, crew, ladders, center, feedback);
            RunUntil(() => Operations.Incident.Phase == IncidentPhase.Active, 5);
            Center.Answer(Operations);
        }

        [TestCase(40, 13)]
        [TestCase(200, 13)]
        [TestCase(290, 12.4)]
        public void LongHydrantLine_CarriesLessWater(double meters, double litersPerSecond)
        {
            MapPoint place = _traffic.PoseOf(Engine).Position;
            Water.ConnectHydrant(Engine, new Hydrant("hydrant.test", new MapPoint(place.X + meters, place.Z)));
            Assert.That(Water.FlowFromHydrant(Engine), Is.EqualTo(litersPerSecond).Within(0.05));

            Water.Draw(Engine, 1000);
            double before = Water.LitersIn(Engine);
            Water.Tick(10);
            Assert.That(Water.LitersIn(Engine) - before, Is.EqualTo(litersPerSecond * 10).Within(0.5));
        }

        [Test]
        public void HydrantLine_EndsAt300Meters()
        {
            MapPoint place = _traffic.PoseOf(Engine).Position;
            Assert.That(Water.ReachesHydrant(Engine, new Hydrant("hydrant.test", new MapPoint(place.X + 295, place.Z))), Is.True);
            Assert.That(Water.ReachesHydrant(Engine, new Hydrant("hydrant.test", new MapPoint(place.X + 305, place.Z))), Is.False);
        }

        [Test]
        public void Tanker_FeedsTheEngine_ThatHasNoHydrant()
        {
            BringBoth();
            Water.PlaceDistributor(Engine, Operations.Incident.Entrance);
            Water.Draw(Engine, 1500);
            RunUntil(() => Water.Feeds.ContainsKey(Tanker), 10);
            Assert.That(Water.IsFed(Engine), Is.True);
            RunUntil(() => Water.PumpOf(Tanker) == PumpStage.Running, 10);
            double both = Water.LitersIn(Engine) + Water.LitersIn(Tanker);
            double before = Water.LitersIn(Engine);
            RunFor(20);
            Assert.That(Water.LitersIn(Engine) - before, Is.EqualTo(260).Within(5));
            Assert.That(Water.LitersIn(Engine) + Water.LitersIn(Tanker), Is.EqualTo(both).Within(1), "Wasser geht nicht verloren");

            Water.ConnectHydrant(Engine, Layout.Hydrants[0]);
            RunFor(1);
            Assert.That(Water.Feeds, Is.Empty, "Mit Hydrant schont der Tankwagen seinen Vorrat");
        }

        [Test]
        public void Shuttle_FillsAtTheHydrant_AndComesBack()
        {
            BringBoth();
            Water.Draw(Tanker, 4000);
            MapPoint scene = _traffic.PoseOf(Tanker).Position;
            _commands.Selection.Set(new[] { Tanker });
            _commands.FetchWater();
            Assert.That(_refusals, Is.Empty);
            Assert.That(Center.MissionOf(Tanker), Is.EqualTo(VehicleMission.Shuttle));
            RunUntil(() => Center.ShuttleStepOf(Tanker) == ShuttleStep.Filling, 200);
            Assert.That(Layout.Hydrants.Min(hydrant => hydrant.Position.DistanceTo(_traffic.PoseOf(Tanker).Position)), Is.LessThan(25));
            RunFor(30);
            Assert.That(Water.LitersIn(Tanker), Is.InRange(400, 800), "Das Füllen braucht Zeit");
            RunUntil(() => Center.MissionOf(Tanker) == VehicleMission.OnScene, 400);
            Assert.That(Water.LitersIn(Tanker), Is.EqualTo(StarterFleet.Tanker.Type.TankLiters));
            Assert.That(_traffic.PoseOf(Tanker).Position.DistanceTo(scene), Is.LessThan(40));
        }

        [Test]
        public void EmptyTanker_FetchesWaterByItself_WhenNoHydrantCanBeReached()
        {
            BringBoth();
            Water.PlaceDistributor(Engine, Operations.Incident.Entrance);
            Water.Draw(Tanker, 4000);
            RunFor(10);
            Assert.That(Center.MissionOf(Tanker), Is.EqualTo(VehicleMission.OnScene), "Ein Hydrant in Reichweite macht die Fahrt unnötig");

            var dry = new CityLayout(new[] { StarterDistrict.CreateModule(), EastDistrict.CreateModule() })
            {
                Hydrants = Layout.Hydrants.Where(hydrant => hydrant.Position.DistanceTo(Operations.Incident.Entrance) > 330).ToList()
            };
            Begin(dry);
            BringBoth();
            Water.PlaceDistributor(Engine, Operations.Incident.Entrance);
            Water.Draw(Tanker, 4000);
            RunUntil(() => Center.MissionOf(Tanker) == VehicleMission.Shuttle, 10);
            RunUntil(() => Water.LitersIn(Tanker) > 3900 && Center.MissionOf(Tanker) == VehicleMission.OnScene, 900);
            Water.Draw(Engine, 1000);
            RunUntil(() => Water.IsFed(Engine), 10);
        }

        [Test]
        public void OnlyTankers_FetchWater()
        {
            Center.FetchWater(new[] { Engine });
            Assert.That(_refusals.Single(), Is.EqualTo(RefusalReason.NoTanker));
        }

        private void BringBoth()
        {
            Center.Dispatch(new[] { Engine, Tanker }, Operations);
            RunUntil(() => new[] { Engine, Tanker }.All(id => Center.MissionOf(id) == VehicleMission.OnScene), 400);
        }

        private void RunFor(double seconds)
        {
            for (double t = 0; t < seconds; t += Step)
                Tick(t);
        }

        private void RunUntil(Func<bool> condition, double maxSeconds)
        {
            for (double t = 0; t < maxSeconds && !condition(); t += Step)
                Tick(t);
            Assert.That(condition(), Is.True, $"Nach {maxSeconds} Sekunden nicht erfüllt: Tankwagen {Center.MissionOf(Tanker)}, {Center.ShuttleStepOf(Tanker)}, {Water.LitersIn(Tanker):0} l");
        }

        private void Tick(double time)
        {
            if (time % 5 < Step)
                _world.ArriveAll();
            _commands.Tick(Step);
        }
    }
}
