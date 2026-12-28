using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Application.Units;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Raumordnung an der Einsatzstelle, Regeln in Docs/FAHRZEUGAUFSTELLUNG.md.</summary>
    public sealed class ScenePlanTests
    {
        private const double Step = 0.1;
        private const string FirstEngine = "vehicle.hlf-01";
        private const string SecondEngine = "vehicle.tlf-01";
        private const string LadderTruck = "vehicle.dlk-01";
        private const string Ambulance = "vehicle.rtw-01";
        private const string Patrol = "vehicle.streife-01";

        private static readonly CityLayout Layout = City.Create();
        private static readonly IReadOnlyList<Vehicle> Fleet =
            StationCatalog.Main.AllVehicles.Concat(RescueService.Station.AllVehicles).Concat(PoliceService.Station.AllVehicles)
                .Concat(CommandService.Station.AllVehicles).ToList();
        private static readonly IReadOnlyList<Firefighter> Crew = StarterCrew.Members.Concat(RescueService.Crew).Concat(PoliceService.Crew).ToList();
        private static IEnumerable<string> Scenarios => IncidentCatalog.All.Concat(IncidentCatalog.Medical).Select(scenario => scenario.Id);

        private RoadTraffic _traffic;
        private TacticalCommands _commands;
        private TestWorld _world;

        private ControlCenter Center => _commands.Center;
        private IncidentOperations Operations => Center.All[0];

        [TestCaseSource(nameof(Scenarios))]
        public void EveryVehicle_HasItsOwnPlace_OnTheRoad(string scenarioId)
        {
            Begin(scenarioId);
            string[] order = { FirstEngine, Ambulance, LadderTruck, SecondEngine, Patrol, CommandService.CommandCar.Id };
            List<(Vehicle Vehicle, MapPoint Place)> places = order.Select(id => (Fleet.Single(v => v.Id == id), Center.StopFor(id, Operations))).ToList();
            TestContext.Out.WriteLine(string.Join(", ", places.Select(p => $"{p.Vehicle.Id} {p.Place.X:0}/{p.Place.Z:0}")));
            foreach ((Vehicle vehicle, MapPoint place) in places)
            {
                // Zu Notfällen fährt der Rettungswagen bis vor die Tür.
                if (Operations.Incident.Scenario.IsMedical && vehicle.Type.IsMedical)
                    continue;
                MapPoint road = Layout.Roads.PointAt(Layout.Roads.NearestTo(place));
                Assert.That(road.DistanceTo(place), Is.LessThan(1), vehicle.Id);
                foreach ((Vehicle other, MapPoint otherPlace) in places.Where(entry => entry.Vehicle != vehicle))
                    Assert.That(place.DistanceTo(otherPlace), Is.GreaterThan((vehicle.Type.Length + other.Type.Length) / 2), $"{vehicle.Id} und {other.Id}");
            }
        }

        [Test]
        public void HouseFire_LeavesTheFrontToTheLadder()
        {
            Begin("incident.townhouse-01");
            MapArea house = Operations.Incident.Area;
            MapPoint first = Center.StopFor(FirstEngine, Operations);
            MapPoint second = Center.StopFor(SecondEngine, Operations);
            MapPoint ladder = Center.StopFor(LadderTruck, Operations);

            Assert.That(System.Math.Abs(ladder.X - Operations.Incident.Entrance.X), Is.LessThan(1), "Drehleiter vor dem Eingang");
            Assert.That(OutsideOf(house, first), Is.GreaterThanOrEqualTo(ScenePlan.BesideBuilding));
            Assert.That(OutsideOf(house, second), Is.GreaterThanOrEqualTo(ScenePlan.BesideBuilding));
            Assert.That((first.X - house.Center.X) * (second.X - house.Center.X), Is.LessThan(0), "Ein Löschfahrzeug auf jeder Seite");
        }

        [Test]
        public void Vehicles_StopAtTheirPlaces_AndStayWhereThePlayerPutsThem()
        {
            Begin("incident.apartments-01");
            string[] sent = { FirstEngine, LadderTruck, Ambulance };
            Center.Dispatch(sent, Operations);
            RunUntil(() => sent.All(id => Center.MissionOf(id) == VehicleMission.OnScene), 300);
            // Einmündungen bleiben frei, deshalb darf ein Fahrzeug ein Stück neben seinem Platz halten.
            foreach (string id in sent)
            {
                Assert.That(_traffic.PoseOf(id).Position.DistanceTo(Center.StopFor(id, Operations)), Is.LessThan(16), id);
                Assert.That(System.Math.Abs(System.Math.Sin(_traffic.PoseOf(id).HeadingDegrees * System.Math.PI / 180)), Is.LessThan(0.35), $"{id} steht längs der Straße");
            }

            MapPoint planned = Center.StopFor(LadderTruck, Operations);
            MapPoint wanted = new MapPoint(planned.X, planned.Z + 60);
            _commands.Selection.Set(new[] { LadderTruck });
            _commands.Move(wanted);
            RunUntil(() => _traffic.IsMoving(LadderTruck), 20);
            RunUntil(() => !_traffic.IsMoving(LadderTruck), 120);
            MapPoint placed = _traffic.PoseOf(LadderTruck).Position;
            Assert.That(placed.DistanceTo(planned), Is.GreaterThan(20));

            RunFor(60);
            Assert.That(_traffic.PoseOf(LadderTruck).Position.DistanceTo(placed), Is.LessThan(0.5), "Die Automatik fährt das umgestellte Fahrzeug nicht zurück");
        }

        [Test]
        public void VehicleStoppedOnTheWay_StaysThere()
        {
            Begin("incident.apartments-01");
            Center.Dispatch(new[] { FirstEngine }, Operations);
            RunUntil(() => Center.MissionOf(FirstEngine) == VehicleMission.Driving && _traffic.IsMoving(FirstEngine), 120);
            RunFor(4);
            _commands.Selection.Set(new[] { FirstEngine });
            _commands.Cancel();
            // Aus der Halle fährt es noch ganz heraus, dann bleibt es stehen.
            RunUntil(() => !_traffic.IsMoving(FirstEngine), 20);
            MapPoint placed = _traffic.PoseOf(FirstEngine).Position;
            RunFor(30);
            Assert.That(_traffic.PoseOf(FirstEngine).Position.DistanceTo(placed), Is.LessThan(0.5));
        }

        /// <summary>Abstand entlang der Straße zur nächsten Gebäudeecke.</summary>
        private static double OutsideOf(MapArea house, MapPoint place) => System.Math.Max(house.West - place.X, place.X - house.East);

        private void Begin(string scenarioId)
        {
            _world = new TestWorld();
            _traffic = new RoadTraffic(Layout.Roads);
            foreach (Vehicle vehicle in Fleet)
            {
                (StationSite site, string bay) = StationCatalog.OfVehicle(vehicle.Id).PlaceOf(vehicle, Layout);
                _traffic.Add(vehicle, bay, site.BayHeading, site.HasHall);
            }

            var feedback = new CommandFeedback();
            var crewOrders = new OrderService(_world);
            var vehicleOrders = new OrderService(_traffic);
            var crew = new CrewService(crewOrders, _traffic, _world, feedback);
            var ladders = new LadderService(Layout, _traffic, crew, feedback);
            var calls = new[] { new PlannedCall(1, IncidentCatalog.All.Concat(IncidentCatalog.Medical).Single(scenario => scenario.Id == scenarioId)) };
            var center = new ControlCenter(
                Layout, new Deployment(Crew, Fleet, 1, calls), crewOrders, vehicleOrders, _world, _traffic, crew, ladders, feedback);
            _commands = new TacticalCommands(
                new UnitSelection(Crew.Select(unit => unit.Id).Concat(Fleet.Select(vehicle => vehicle.Id))), crewOrders, vehicleOrders,
                _traffic, crew, ladders, center, feedback);
            RunUntil(() => Operations.Incident.Phase == IncidentPhase.Active, 5);
            Center.Answer(Operations);
        }

        private void RunFor(double seconds)
        {
            for (double t = 0; t < seconds; t += Step)
                Tick(t);
        }

        private void RunUntil(System.Func<bool> condition, double maxSeconds)
        {
            for (double t = 0; t < maxSeconds && !condition(); t += Step)
                Tick(t);
            Assert.That(condition(), Is.True, $"Nach {maxSeconds} Sekunden nicht erfüllt: "
                + string.Join(", ", Center.VehiclesAt(Operations).Select(vehicle => $"{vehicle.Id} {Center.MissionOf(vehicle.Id)} {_traffic.PoseOf(vehicle.Id).Position}")));
        }

        private void Tick(double time)
        {
            if (time % 5 < Step)
                _world.ArriveAll();
            _commands.Tick(Step);
        }
    }
}
