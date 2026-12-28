using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Dispatch;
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
    /// <summary>Aufenthalt, Umziehen und Ausrücken in den Wachen.</summary>
    public sealed class StationLifeTests
    {
        private const double Step = 0.1;

        private CityLayout _layout;
        private TestWorld _world;
        private TacticalCommands _commands;
        private double _seconds;

        private ControlCenter Center => _commands.Center;
        private StationLife Life => Center.Life;
        private static string Engine => StarterFleet.Engine.Id;

        [SetUp]
        public void Begin()
        {
            _seconds = 0;
            _layout = City.Create();
            _world = new TestWorld();
            var traffic = new RoadTraffic(_layout.Roads);
            var vehicles = StationCatalog.Main.AllVehicles.Concat(RescueService.Station.Vehicles).Concat(PoliceService.Station.Vehicles).ToList();
            List<Firefighter> units = StarterCrew.Members.Concat(RescueService.Crew).Concat(PoliceService.Crew).ToList();
            foreach (Vehicle vehicle in vehicles)
            {
                (StationSite site, string bay) = StationCatalog.OfVehicle(vehicle.Id).PlaceOf(vehicle, _layout);
                traffic.Add(vehicle, bay, site.BayHeading, site.HasHall);
            }

            var feedback = new CommandFeedback();
            var crewOrders = new OrderService(_world);
            var vehicleOrders = new OrderService(traffic);
            var crew = new CrewService(crewOrders, traffic, _world, feedback);
            var ladders = new LadderService(_layout, traffic, crew, feedback);
            var calls = new[]
            {
                new PlannedCall(1, IncidentCatalog.First), new PlannedCall(4000, IncidentCatalog.Medical[0])
            };
            var center = new ControlCenter(
                _layout, new Deployment(units, vehicles, 1, calls), crewOrders, vehicleOrders, _world, traffic, crew, ladders, feedback);
            _commands = new TacticalCommands(
                new UnitSelection(units.Select(u => u.Id).Concat(vehicles.Select(v => v.Id))), crewOrders, vehicleOrders,
                traffic, crew, ladders, center, feedback);
        }

        [Test]
        public void Quarters_LieInsideTheirBuildings_AndHaveRoomForEveryone()
        {
            // Die Freiwilligen sind zu Hause, ihr Gerätehaus hat keine Aufenthaltsräume.
            foreach (StationProfile station in StationCatalog.WithPartners.Where(station => station != VolunteerService.Station))
            {
                StationQuarters quarters = StationQuarters.Of(_layout.Stations.Single(site => site.Id == station.Id), _layout);
                Building building = _layout.Buildings.Single(b => b.Id == quarters.BuildingId);
                bool IsInside(MapPoint point) =>
                    Math.Abs(point.X - building.Center.X) < building.Width / 2 - 0.3 && Math.Abs(point.Z - building.Center.Z) < building.Depth / 2 - 0.3;

                Assert.That(quarters.Spots.SelectMany(spot => spot.Way).Concat(quarters.Lockers).All(IsInside), Is.True, station.Name);
                Assert.That(IsInside(quarters.Exit[^1]), Is.False, "Der Ausgang endet draußen");
                Assert.That(quarters.Spots.Select(spot => spot.Place).Distinct().Count(), Is.EqualTo(quarters.Spots.Count));
                Assert.That(quarters.Spots.Count, Is.GreaterThan(Math.Max(station.Capacity, station.Squads.Count * 2)));
            }
        }

        [Test]
        public void OffDuty_PeopleMoveBetweenTheRooms()
        {
            string[] people = Life.Inside.ToArray();
            Assert.That(people, Has.Length.EqualTo(StarterCrew.Members.Count + RescueService.Crew.Count + PoliceService.Crew.Count));
            Dictionary<string, MapPoint> before = people.ToDictionary(id => id, Life.PlaceOf);
            var pastimes = new HashSet<StationPastime?>();
            Run(200, () =>
            {
                foreach (string id in people)
                    pastimes.Add(Life.PastimeOf(id));
            });
            Assert.That(people.Count(id => Life.PlaceOf(id).DistanceTo(before[id]) > 0.5), Is.GreaterThan(people.Length / 2));
            Assert.That(pastimes, Has.Count.GreaterThan(3));
            Assert.That(people.Any(Life.IsDressed), Is.False);
        }

        [Test]
        public void Engine_LeavesOnlyAfterItsCrewHasChanged()
        {
            string[] crew = Center.MembersOf(Engine).ToArray();
            Run(2);
            double alarm = _seconds;
            Center.Dispatch(new[] { Engine }, Center.Reported.Single());
            var seen = crew.ToDictionary(id => id, _ => new List<StationActivity>());
            RunUntil(() => _commands.Traffic.IsMoving(Engine), 90, () =>
            {
                foreach (string id in crew.Where(Life.IsInside))
                {
                    if (seen[id].LastOrDefault() != Life.ActivityOf(id) || seen[id].Count == 0)
                        seen[id].Add(Life.ActivityOf(id));
                    if (_commands.Crew.VehicleOf(id) != null)
                        Assert.That(Life.IsDressed(id), Is.True);
                }
            });

            double turnout = _seconds - alarm;
            Assert.That(turnout, Is.InRange(StationLife.SecondsToDress(StarterCrew.Members[0]) + 4, 50));
            foreach (List<StationActivity> steps in seen.Values)
            {
                Assert.That(steps.IndexOf(StationActivity.RunningToLocker), Is.LessThan(steps.IndexOf(StationActivity.Dressing)));
                Assert.That(steps.IndexOf(StationActivity.Dressing), Is.LessThan(steps.IndexOf(StationActivity.RunningOut)));
            }

            Assert.That(_commands.Crew.CrewOf(Engine), Is.EquivalentTo(crew));
            Assert.That(crew.Any(Life.IsInside), Is.False);
            TestContext.Out.WriteLine($"BALANCE Ausrücken HLF nach {turnout:0} s");
        }

        [Test]
        public void ReserveVehicle_InAnotherHall_IsReachedThroughTheDoor()
        {
            string tanker = StarterFleet.Tanker.Id;
            Run(2);
            Center.Dispatch(new[] { tanker }, Center.Reported.Single());
            string[] crew = Center.MembersOf(tanker).ToArray();
            RunUntil(() => crew.All(id => !Life.IsInside(id)), 60);
            MapPoint door = StationQuarters.Of(_layout.Stations[0], _layout).Exit[^1];
            Assert.That(crew.All(id => _world.Shown[id].DistanceTo(door) < 0.1), Is.True);
            Assert.That(_commands.Crew.IsBoarding(tanker), Is.True);
            RunUntil(() => _commands.Traffic.IsMoving(tanker), 30);
        }

        [Test]
        public void AfterTheMission_CrewChangesBack_AndRests()
        {
            Run(2);
            Center.Dispatch(new[] { Engine }, Center.Reported.Single());
            RunUntil(() => Center.MissionOf(Engine) == VehicleMission.OnScene, 200);
            string[] crew = Center.MembersOf(Engine).ToArray();
            Center.SendHome(new[] { Engine });
            RunUntil(() => crew.All(Life.IsInside), 300);
            Assert.That(crew.All(Life.IsDressed), Is.True);
            RunUntil(() => crew.All(id => Life.ActivityOf(id) == StationActivity.Resting), 90);
            Assert.That(crew.Any(Life.IsDressed), Is.False);
        }

        [Test]
        public void NewAlarm_WhileUndressing_OnlyPutsBackOnWhatIsOff()
        {
            Run(2);
            Center.Dispatch(new[] { Engine }, Center.Reported.Single());
            RunUntil(() => Center.MissionOf(Engine) == VehicleMission.Driving, 90);
            string[] crew = Center.MembersOf(Engine).ToArray();
            Center.SendHome(new[] { Engine });
            RunUntil(() => crew.Any(id => Life.IsInside(id) && Life.ActivityOf(id) == StationActivity.Undressing), 300);
            string first = crew.First(id => Life.ActivityOf(id) == StationActivity.Undressing);
            Run(2);
            Center.Dispatch(new[] { Engine }, Center.Reported.Single());
            RunUntil(() => Life.ActivityOf(first) == StationActivity.Dressing, 10);
            Assert.That(Life.SecondsToChange(first), Is.LessThan(5));
            RunUntil(() => _commands.Traffic.IsMoving(Engine), 60);
        }

        [Test]
        public void StoodDown_CrewReturnsToItsRooms()
        {
            string[] crew = Center.MembersOf(Engine).ToArray();
            Run(2);
            Center.Dispatch(new[] { Engine }, Center.Reported.Single());
            Run(8);
            Center.SendHome(new[] { Engine });
            Run(60);
            Assert.That(crew.All(id => Life.IsInside(id) && !Life.IsDressed(id)), Is.True);
            Assert.That(_commands.Traffic.IsAtStation(Engine), Is.True);
            Assert.That(_commands.Crew.IsBoarding(Engine), Is.False);
        }

        [Test]
        public void ManualOrder_ReachesTheSquad_OnceItIsOutside()
        {
            string[] squad = Center.MembersOf(StarterFleet.Ladder.Id).ToArray();
            Run(2);
            _commands.Selection.Set(squad);
            _commands.Move(new MapPoint(-60, -17));
            Assert.That(squad.All(id => _commands.CrewOrders.LatestOrderOf(id) == null), Is.True);
            RunUntil(() => squad.All(id => _commands.CrewOrders.LatestOrderOf(id) != null), 60);
            Assert.That(squad.Any(Life.IsInside), Is.False);
        }

        [Test]
        public void Volunteers_DoNotLiveInTheirStation()
        {
            var traffic = new RoadTraffic(_layout.Roads);
            var orders = new OrderService(_world);
            var crew = new CrewService(orders, traffic, _world, new CommandFeedback());
            var deployment = new Deployment(StarterCrew.Members.Concat(PoliceService.Crew).ToList(), Array.Empty<Vehicle>(), 1, Array.Empty<PlannedCall>());
            var life = new StationLife(_layout, deployment, orders, traffic, crew, _world, new[] { StarterDistrict.StationId });
            Assert.That(life.Inside, Is.EquivalentTo(PoliceService.Crew.Select(unit => unit.Id)));
        }

        private void Run(double seconds, Action each = null)
        {
            for (double t = 0; t < seconds; t += Step)
            {
                if (_seconds % 8 < Step)
                    _world.ArriveAll();
                _commands.Tick(Step);
                _seconds += Step;
                each?.Invoke();
            }
        }

        private void RunUntil(Func<bool> condition, double limit, Action each = null)
        {
            double end = _seconds + limit;
            while (!condition())
            {
                Assert.That(_seconds, Is.LessThan(end), "Zeit überschritten");
                Run(Step, each);
            }
        }
    }
}
