using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Application.Units;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Gruppenführer auf dem Löschfahrzeug und Einsatzleiter mit Führungsstelle am ELW.</summary>
    public sealed class CommandTests
    {
        private const double Step = 0.1;
        private const string Apartments = "incident.apartments-01";
        private static readonly string Engine = StarterFleet.Engine.Id;
        private static readonly string Ladder = StarterFleet.Ladder.Id;
        private static readonly string CommandCar = CommandService.CommandCar.Id;
        private static readonly string Leader = StationCatalog.Main.Leader.Id;
        private static readonly CityLayout Layout = City.Create();

        private RoadTraffic _traffic;
        private TacticalCommands _commands;
        private TestWorld _world;
        private List<IncidentNotice> _notices;
        private List<RefusalReason> _refusals;

        private ControlCenter Center => _commands.Center;
        private IncidentOperations Operations => Center.All[0];

        [Test]
        public void GroupLeader_ExploresOnArrival_ThenLeads()
        {
            Begin(Apartments);
            Center.Dispatch(new[] { Engine }, Operations);
            RunUntil(() => Operations.TaskOf(Leader)?.Kind == CrewTaskKind.Explore, 200);
            Assert.That(_commands.Crew.CrewOf(Engine), Has.Count.EqualTo(4), "Die Trupps warten im Fahrzeug auf den Befehl");
            RunUntil(() => Operations.Incident.IsExplored, 60);
            RunUntil(() => Operations.CommandLevel == CommandLevel.GroupLeader, 60);
        }

        [Test]
        public void SquadsStartWithTheSetup_WhileTheLeaderExplores()
        {
            Begin(Apartments);
            Center.Dispatch(new[] { Engine }, Operations);
            RunUntil(() => Center.MissionOf(Engine) == VehicleMission.OnScene, 200);
            _commands.Selection.Set(new[] { Engine });
            _commands.StartFireAttack();
            RunUntil(() => Operations.Tasks.Any(task => task.Kind == CrewTaskKind.PlaceDistributor), 5);
            RunUntil(() => Operations.Incident.IsExplored, 60);
            Assert.That(Operations.CompleteAttack.SquadIds, Has.No.Member($"squad.{Leader}"));
            RunUntil(() => !Operations.Incident.Fire.IsBurning, 900);
        }

        [Test]
        public void CommandPost_IsSetUpAtTheCommandCar_AndEndsWhenItLeaves()
        {
            Begin(Apartments);
            Center.Dispatch(new[] { Engine, CommandCar }, Operations);
            RunUntil(() => Operations.HasCommandPost, 300);
            Assert.That(Operations.CommandPost, Is.EqualTo(CommandCar));
            Assert.That(_notices, Does.Contain(IncidentNotice.CommandPostReady));
            Assert.That(Operations.CommandLevel, Is.EqualTo(CommandLevel.CommandPost));
            RunFor(20);
            Assert.That(CommandService.Crew.All(unit => Operations.TaskOf(unit.Id)?.Kind == CrewTaskKind.Lead), Is.True);

            Center.SendHome(new[] { CommandCar });
            RunUntil(() => _traffic.IsMoving(CommandCar), 60);
            Assert.That(Operations.HasCommandPost, Is.False);
            RunUntil(() => _traffic.IsAtStation(CommandCar) && Center.MissionOf(CommandCar) == VehicleMission.None, 300);
        }

        [Test]
        public void CommandCar_ExploresWhenItIsFirst()
        {
            Begin(Apartments);
            Center.Dispatch(new[] { CommandCar }, Operations);
            RunUntil(() => Operations.Incident.IsExplored, 200);
            RunUntil(() => Operations.HasCommandPost, 60);
        }

        [Test]
        public void Leadership_MakesTheSetupFaster()
        {
            double alone = SecondsToReadyLine(Engine);
            double led = SecondsToReadyLine(Engine, CommandCar);
            TestContext.Out.WriteLine($"Leitung bereit: Gruppenführer {alone:0.0} s, mit Führungsstelle {led:0.0} s");
            Assert.That(led, Is.LessThan(alone));
        }

        [Test]
        public void Leaders_DoNotFightTheFire()
        {
            Begin(Apartments);
            Center.Dispatch(new[] { Engine }, Operations);
            RunUntil(() => Operations.CommandLevel == CommandLevel.GroupLeader, 300);
            _commands.Selection.Set(new[] { Leader });
            _commands.AttackOutside();
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.LeaderDoesNotWork));
        }

        [Test]
        public void PlayerMovesTheLeader_HeStaysUntilToldToLead()
        {
            Begin(Apartments);
            Center.Dispatch(new[] { Engine }, Operations);
            RunUntil(() => Operations.CommandLevel == CommandLevel.GroupLeader, 300);
            _commands.Selection.Set(new[] { Leader });
            _commands.Move(new MapPoint(Operations.Incident.Entrance.X + 12, Operations.Incident.Entrance.Z - 14));
            RunFor(30);
            Assert.That(Operations.TaskOf(Leader), Is.Null);
            _commands.Lead();
            RunUntil(() => Operations.CommandLevel == CommandLevel.GroupLeader, 30);
        }

        [Test]
        public void RecallAll_BringsTheLeadersBackAboard()
        {
            Begin(Apartments);
            Center.Dispatch(new[] { Engine, CommandCar }, Operations);
            RunUntil(() => Operations.HasCommandPost, 300);
            _commands.RecallAll();
            RunFor(40);
            Assert.That(_commands.Crew.VehicleOf(Leader), Is.EqualTo(Engine));
            Assert.That(_commands.Crew.CrewOf(CommandCar), Has.Count.EqualTo(2));
        }

        [Test]
        public void SituationReport_IsExactOnlyWithALeader()
        {
            Begin(Apartments);
            Operations.Incident.Explore();
            Assert.That(SituationReport.Of(Operations).IsExact, Is.False);
            Center.Dispatch(new[] { Engine }, Operations);
            RunUntil(() => Operations.CommandLevel == CommandLevel.GroupLeader, 300);
            Assert.That(SituationReport.Of(Operations).IsExact, Is.True);
        }

        [Test]
        public void GroupLeaderAlone_DoesNotManAVehicle()
        {
            Begin(Apartments);
            // Alle Trupps wechseln auf die Reserve, übrig bleibt der Gruppenführer.
            Center.Dispatch(StationCatalog.Main.Reserve.Select(vehicle => vehicle.Id), Operations);
            Assert.That(Center.MembersOf(Engine), Is.EquivalentTo(new[] { Leader }));
            Assert.That(Center.IsFree(Engine), Is.False);
            Assert.That(StationCatalog.Main.Reserve.All(vehicle => !Center.MembersOf(vehicle.Id).Contains(Leader)), Is.True);
        }

        [Test]
        public void Advice_SendsTheCommandCarToBuildingFires_NotToMedicalCalls()
        {
            Begin(Apartments);
            Assert.That(DispatchAdvice.For(Operations.Incident.Scenario, Center), Does.Contain(CommandCar));
            Begin(IncidentCatalog.Medical[0].Id);
            Assert.That(DispatchAdvice.For(Operations.Incident.Scenario, Center), Does.Not.Contain(CommandCar));
        }

        [Test]
        public void FourSquadsWithCommandPost_FormASecondSection()
        {
            Begin(Apartments, StationCatalog.East);
            string[] vehicles = { Engine, Ladder, CommandCar, StarterFleet.EastEngine.Id };
            Center.Dispatch(vehicles, Operations);
            RunUntil(() => Operations.HasCommandPost && vehicles.All(id => Center.MissionOf(id) == VehicleMission.OnScene), 400);
            _commands.Selection.Set(vehicles.Where(id => id != CommandCar));
            _commands.StartFireAttack();
            RunUntil(() => Operations.Tasks.Any(task => task.Kind == CrewTaskKind.Shield)
                && Operations.Tasks.Any(task => task.Kind == CrewTaskKind.AttackInside), 200);
            Assert.That(Operations.IsDefensive, Is.False);
        }

        [Test]
        public void Shift_WithEveryone_EndsAtTheStation()
        {
            Begin(Apartments, StationCatalog.East);
            string[] vehicles = { Engine, Ladder, CommandCar, StarterFleet.EastEngine.Id };
            Center.Dispatch(vehicles, Operations);
            RunUntil(() => vehicles.All(id => Center.MissionOf(id) == VehicleMission.OnScene), 400);
            _commands.Selection.Set(new[] { Engine, Ladder, StarterFleet.EastEngine.Id });
            _commands.StartFireAttack();
            RunUntil(() => !Operations.Incident.Fire.IsBurning && !Operations.Incident.Fire.HasEmbers, 1200);
            Operations.Incident.Patient?.Deliver();
            RunUntil(() => Operations.Incident.Phase == IncidentPhase.Closed, 300);
            RunUntil(() => vehicles.All(id => _traffic.IsAtStation(id) && Center.MissionOf(id) == VehicleMission.None), 600);
            Assert.That(Operations.Tasks, Is.Empty);
        }

        [Test]
        public void Monitor_FightsTheFireFromTheTanker_ButRestsWhileCrewsAreInside()
        {
            Begin(Apartments);
            string tanker = StarterFleet.Tanker.Id;
            Center.Dispatch(new[] { Engine, tanker }, Operations);
            RunUntil(() => Center.MissionOf(tanker) == VehicleMission.OnScene && Center.MissionOf(Engine) == VehicleMission.OnScene, 400);
            _commands.Selection.Set(new[] { tanker });
            _commands.DriveCloser();
            RunFor(2);
            RunUntil(() => !_traffic.IsMoving(tanker), 90);
            _commands.ToggleMonitor();
            RunFor(8);
            double before = Operations.Water.LitersIn(tanker);
            RunFor(5);
            Assert.That(Operations.Monitors.Single().IsSpraying, Is.True, string.Join(", ", _refusals));
            Assert.That(before - Operations.Water.LitersIn(tanker), Is.EqualTo(100).Within(5));

            _commands.Selection.Set(new[] { Engine });
            _commands.StartFireAttack();
            RunUntil(() => Operations.Tasks.Any(task => task.IsInside) || !Operations.Incident.Fire.IsBurning, 300);
            RunFor(1);
            Assert.That(Operations.Monitors.All(monitor => !monitor.IsSpraying), Is.True);
        }

        [Test]
        public void Monitor_NeedsATanker()
        {
            Begin(Apartments);
            Operations.ToggleMonitor(Engine);
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.NoMonitor));
        }

        private double SecondsToReadyLine(params string[] vehicles)
        {
            Begin(Apartments);
            Center.Dispatch(vehicles, Operations);
            RunUntil(() => Operations.CommandLevel == (vehicles.Length > 1 ? CommandLevel.CommandPost : CommandLevel.GroupLeader), 400);
            _commands.Selection.Set(new[] { Engine });
            _commands.StartFireAttack();
            double start = Operations.Incident.Seconds;
            RunUntil(() => Operations.Distributor?.Lines > 1, 200);
            return Operations.Incident.Seconds - start;
        }

        private void Begin(string scenarioId, params StationProfile[] furtherStations)
        {
            StationProfile[] stations = furtherStations.Prepend(StationCatalog.Main).ToArray();
            List<Vehicle> fleet = stations.SelectMany(station => station.AllVehicles).Concat(CommandService.Station.Vehicles).ToList();
            List<Firefighter> units = StarterCrew.Members.Concat(furtherStations.SelectMany(station => station.Squads).SelectMany(squad => new[]
                {
                    new Firefighter($"{squad.Id}-1", "Eins", squad.Id, true), new Firefighter($"{squad.Id}-2", "Zwei", squad.Id, true)
                }))
                .Concat(stations.Select(station => station.Leader)).Concat(CommandService.Crew).ToList();
            _world = new TestWorld();
            _traffic = new RoadTraffic(Layout.Roads);
            foreach (Vehicle vehicle in fleet)
            {
                (StationSite site, string bay) = StationCatalog.OfVehicle(vehicle.Id).PlaceOf(vehicle, Layout);
                _traffic.Add(vehicle, bay, site.BayHeading, site.HasHall);
            }

            _refusals = new List<RefusalReason>();
            var feedback = new CommandFeedback();
            feedback.Refused += (_, reason) => _refusals.Add(reason);
            var crewOrders = new OrderService(_world);
            var vehicleOrders = new OrderService(_traffic);
            var crew = new CrewService(crewOrders, _traffic, _world, feedback);
            var ladders = new LadderService(Layout, _traffic, crew, feedback);
            var calls = new[] { new PlannedCall(1, IncidentCatalog.All.Concat(IncidentCatalog.Medical).Single(scenario => scenario.Id == scenarioId)) };
            var center = new ControlCenter(
                Layout, new Deployment(units, fleet, 1, calls), crewOrders, vehicleOrders, _world, _traffic, crew, ladders, feedback);
            _notices = new List<IncidentNotice>();
            center.Notified += (_, notice, _) => _notices.Add(notice);
            _commands = new TacticalCommands(
                new UnitSelection(units.Select(unit => unit.Id).Concat(fleet.Select(vehicle => vehicle.Id))), crewOrders, vehicleOrders,
                _traffic, crew, ladders, center, feedback);
            RunUntil(() => Operations.Incident.Phase == IncidentPhase.Active, 5);
            Center.Answer(Operations);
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
            Assert.That(condition(), Is.True, $"Nach {maxSeconds} Sekunden nicht erfüllt: "
                + string.Join(", ", Center.VehiclesAt(Operations).Select(vehicle => $"{vehicle.Id} {Center.MissionOf(vehicle.Id)}"))
                + " | " + string.Join(", ", Operations.Tasks.Select(task => $"{task.SquadId} {task.Kind} {task.Phase}")));
        }

        private void Tick(double time)
        {
            if (time % 5 < Step)
                _world.ArriveAll();
            _commands.Tick(Step);
        }
    }
}
