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
    /// <summary>Freiwillige Feuerwehr im Dorf: vom Melder über das eigene Auto bis zum Ausrücken und wieder nach Hause.</summary>
    public sealed class VolunteerTests
    {
        private const double Step = 0.1;
        private const double SecondsPerWalk = 5;

        private readonly CityLayout _layout = City.Create();
        private TestWorld _world;
        private RoadTraffic _traffic;
        private TrafficWatch _watch;
        private TacticalCommands _commands;
        private double _seconds;

        private ControlCenter Center => _commands.Center;
        private VolunteerTurnout Volunteers => Center.Volunteers;
        private static string Engine => VolunteerService.Engine.Id;
        private static string SmallEngine => VolunteerService.SmallEngine.Id;
        private IncidentOperations Fire => Center.All[0];

        [Test]
        public void Volunteers_StartAtHome_AndCannotBeCommanded()
        {
            Begin(1);
            Assert.That(VolunteerService.Crew.All(unit => Volunteers.StateOf(unit.Id) == VolunteerState.Home), Is.True);
            Assert.That(_world.Hidden, Is.SupersetOf(VolunteerService.Crew.Select(unit => unit.Id)));
            Assert.That(Center.IsFree(Engine), Is.True);
            _commands.Selection.Set(VolunteerService.Crew.Select(unit => unit.Id).ToList());
            _commands.Move(new MapPoint(0, 0));
            Assert.That(_commands.CrewOrders.LatestOrderOf(VolunteerService.Crew[0].Id), Is.Null);
        }

        [TestCase(1ul)]
        [TestCase(2ul)]
        [TestCase(3ul)]
        [TestCase(4ul)]
        public void Alarm_BringsCrewByCar_ThenEnginesLeave_AndEveryoneGoesHomeAgain(ulong seed)
        {
            Begin(seed);
            string first = VolunteerService.Crew[0].Id;
            Alarm(Engine, SmallEngine);
            var states = new List<VolunteerState?>();
            var leftAt = new Dictionary<string, double>();
            double alarm = _seconds;
            RunUntil(() =>
            {
                if (states.LastOrDefault() != Volunteers.StateOf(first))
                    states.Add(Volunteers.StateOf(first));
                foreach (string id in new[] { Engine, SmallEngine }.Where(id => !leftAt.ContainsKey(id) && Center.MissionOf(id) == VehicleMission.Driving))
                    leftAt[id] = _seconds - alarm;
                return leftAt.Count == 2;
            }, 150);

            TestContext.Out.WriteLine(string.Join(", ", leftAt.Select(entry => $"{entry.Key} nach {entry.Value:0} s mit {_commands.Crew.CrewOf(entry.Key).Count}")));
            Assert.That(states, Is.EqualTo(new VolunteerState?[]
            {
                VolunteerState.Alerted, VolunteerState.DrivingToStation, VolunteerState.WalkingToStation, VolunteerState.Changing, VolunteerState.OnDuty
            }));
            Assert.That(leftAt.Values, Is.All.InRange(35, 100));
            Assert.That(new[] { Engine, SmallEngine }.Select(id => _commands.Crew.CrewOf(id).Count), Is.All.InRange(4, 6));

            RunUntil(() => Center.MissionOf(Engine) == VehicleMission.OnScene, 120);
            Center.SendHome(new[] { Engine, SmallEngine });
            RunUntil(() => VolunteerService.Crew.All(unit => Volunteers.StateOf(unit.Id) == VolunteerState.Home), 400);
            foreach (Firefighter unit in VolunteerService.Crew.Take(12))
                Assert.That(_world.Hidden, Does.Contain(unit.Id));
            Assert.That(CarsAtHome, Is.True);
            Assert.That(_watch.SecondsTouching, Is.LessThan(0.5), string.Join("; ", _watch.Findings));
            Assert.That(_watch.SecondsSliding, Is.LessThan(0.5), string.Join("; ", _watch.Findings));
        }

        [Test]
        public void SecondAlarm_WhileGoingHome_BringsCrewBack()
        {
            Begin(1);
            Alarm(Engine);
            RunUntil(() => Center.MissionOf(Engine) == VehicleMission.OnScene, 200);
            Center.SendHome(new[] { Engine });
            RunUntil(() => Volunteers.StateOf(VolunteerService.Crew[0].Id) == VolunteerState.DrivingHome, 200);
            Alarm(Engine);
            RunUntil(() => Center.MissionOf(Engine) == VehicleMission.Driving, 200);
            Assert.That(_commands.Crew.CrewOf(Engine).Count, Is.InRange(4, 6));
        }

        [Test]
        public void ReserveVehicle_IsMannedByVolunteers()
        {
            Begin(1);
            string truck = VolunteerService.Logistics.Id;
            Assert.That(Center.IsFree(truck), Is.True);
            Alarm(truck);
            RunUntil(() => Center.MissionOf(truck) == VehicleMission.Driving, 200);
            Assert.That(_commands.Crew.CrewOf(truck).Count, Is.EqualTo(2));
        }

        [Test]
        public void VillageFire_IsSentToTheVillageEngine()
        {
            Begin(1);
            Assert.That(DispatchAdvice.For(Fire.Incident.Scenario, Center), Does.Contain(Engine).And.Not.Contain(StarterFleet.Engine.Id));
        }

        private bool CarsAtHome => _traffic.PrivateCars.All(car =>
            VillageDistrict.CarPlaces(_layout).Any(place => place.Position.DistanceTo(_traffic.PoseOf(car.Id).Position) < 0.5));

        private void Begin(ulong seed)
        {
            _seconds = 0;
            _world = new TestWorld();
            _traffic = new RoadTraffic(_layout.Roads);
            _watch = new TrafficWatch(_traffic);
            List<Vehicle> vehicles = StationCatalog.Main.AllVehicles.Concat(VolunteerService.Station.AllVehicles).ToList();
            List<Firefighter> units = StarterCrew.Members.Concat(VolunteerService.Crew).ToList();
            foreach (Vehicle vehicle in vehicles)
            {
                (StationSite site, string bay) = StationCatalog.OfVehicle(vehicle.Id).PlaceOf(vehicle, _layout);
                _traffic.Add(vehicle, bay, site.BayHeading, site.HasHall);
            }

            var feedback = new CommandFeedback();
            var crewOrders = new OrderService(_world);
            var vehicleOrders = new OrderService(_traffic);
            var crew = new CrewService(crewOrders, _traffic, _world, feedback);
            var ladders = new LadderService(_layout, _traffic, crew, feedback);
            var calls = new[] { new PlannedCall(1, IncidentCatalog.All.Single(scenario => scenario.Id == "incident.house-03")) };
            var center = new ControlCenter(
                _layout, new Deployment(units, vehicles, seed, calls), crewOrders, vehicleOrders, _world, _traffic, crew, ladders, feedback);
            _commands = new TacticalCommands(
                new UnitSelection(units.Select(unit => unit.Id).Concat(vehicles.Select(vehicle => vehicle.Id))), crewOrders, vehicleOrders,
                _traffic, crew, ladders, center, feedback);
            RunUntil(() => Fire.Incident.Phase == IncidentPhase.Active, 5);
            Center.Answer(Fire);
        }

        private void Alarm(params string[] vehicleIds) => Center.Dispatch(vehicleIds, Fire);

        private void RunUntil(System.Func<bool> condition, double maxSeconds)
        {
            for (double t = 0; t < maxSeconds && !condition(); t += Step)
            {
                if (_seconds % SecondsPerWalk < Step)
                    _world.ArriveAll();
                _commands.Tick(Step);
                _watch.Tick(Step);
                _seconds += Step;
            }

            Assert.That(condition(), Is.True, $"Nach {maxSeconds} Sekunden nicht erfüllt: "
                + string.Join(", ", VolunteerService.Crew.Select(unit => $"{unit.Name} {Volunteers.StateOf(unit.Id)}"))
                + "; " + string.Join(", ", new[] { Engine, SmallEngine }.Select(id => $"{id} {Center.MissionOf(id)}"))
                + "; " + string.Join(", ", _traffic.PrivateCars.Where(car => _traffic.IsMoving(car.Id)).Select(car => $"{car.Id} bei {_traffic.PoseOf(car.Id).Position.X:0}/{_traffic.PoseOf(car.Id).Position.Z:0}, noch {_traffic.RemainingPath(car.Id).Count()} Punkte")));
        }
    }
}
