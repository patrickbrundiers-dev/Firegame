using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Application.Vehicles;
using FireCommand.Core;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    public sealed class IncidentTests
    {
        private const double Step = 0.1;
        private static readonly string Engine = StarterFleet.Engine.Id;
        private static readonly string Ladder = StarterFleet.Ladder.Id;
        private static readonly string[] Attack = { "unit.01", "unit.02" };
        private static readonly string[] WaterSquad = { "unit.03", "unit.04" };
        private static readonly string[] HoseSquad = { "unit.05", "unit.06" };

        private CityLayout _layout;
        private TestWorld _world;
        private TacticalCommands _commands;
        private List<RefusalReason> _refusals;
        private List<IncidentNotice> _notices;

        private Incident Incident => _commands.Operations.Incident;
        private WaterSupply Water => _commands.Operations.Water;

        [SetUp]
        public void SetUp()
        {
            _layout = StarterDistrict.Create();
            _world = new TestWorld();
            var traffic = new RoadTraffic(_layout.Roads);
            traffic.Add(StarterFleet.Engine, "road.crossing-ne", 0);
            traffic.Add(StarterFleet.Ladder, "road.apartments-01", 0);
            var feedback = new CommandFeedback();
            var orders = new OrderService(_world);
            var crew = new CrewService(orders, traffic, _world, feedback);
            var ladders = new LadderService(_layout, traffic, crew, feedback);
            Building building = _layout.Buildings.Single(b => b.Id == "building.apartments-01");
            var operations = new IncidentOperations(
                new Incident("incident.test", building, new SeededRandom(1)), StarterCrew.Members,
                orders, _world, traffic, crew, ladders, feedback);
            _commands = new TacticalCommands(
                new UnitSelection(StarterCrew.Members.Select(m => m.Id).Append(Engine).Append(Ladder)), orders,
                new OrderService(traffic), traffic, crew, ladders, operations, feedback);

            _refusals = new List<RefusalReason>();
            feedback.Refused += (_, reason) => _refusals.Add(reason);
            _notices = new List<IncidentNotice>();
            operations.Notified += (notice, _) => _notices.Add(notice);
        }

        [Test]
        public void Alarm_IsRaisedByItself_AndCommandsBeforeAreRefused()
        {
            Select(Attack);
            _commands.Explore();
            Assert.That(_refusals, Is.EqualTo(new[] { RefusalReason.NoIncident }));

            Run(10);
            Assert.That(Incident.Phase, Is.EqualTo(IncidentPhase.Active));
            Assert.That(_notices, Is.EqualTo(new[] { IncidentNotice.Alarm }));
        }

        [Test]
        public void InsideWork_NeedsExploration_Apparatus_AndWholeSquad()
        {
            Run(10);
            Select(Attack);
            _commands.RescueInside();
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.NotExplored));

            Explore();
            Select(HoseSquad);
            _commands.AttackInside();
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.NoBreathingApparatus));

            Select("unit.01");
            _commands.RescueInside();
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.SquadIncomplete));
            Assert.That(_commands.Operations.Tasks, Is.Empty);
        }

        [Test]
        public void CompleteIncident_CanBeWon()
        {
            Run(10);
            // Anfahrt und Absitzen dauern im Spiel ungefähr eine Minute.
            Run(60);
            Explore();
            Assert.That(Incident.Casualty.State, Is.EqualTo(CasualtyState.Located));

            Select(Attack);
            _commands.RescueInside();
            Select(WaterSquad);
            _commands.AttackInside();
            Select(HoseSquad);
            _commands.ToggleHydrant(Hydrant("hydrant.02"));
            RunUntil(() => Incident.Phase == IncidentPhase.Closed, 400);
            Assert.That(Incident.Report.PersonRescued, Is.True);
            Assert.That(Incident.EmergencyRetreats, Is.Zero);
            Assert.That(Incident.Report.Points, Is.GreaterThan(80));
            Assert.That(_world.Hidden, Is.Empty);
            Assert.That(_notices, Does.Contain(IncidentNotice.HydrantConnected).And.Contain(IncidentNotice.FireOut));
            Assert.That(Water.HasHoses(Engine), Is.False);
        }

        [Test]
        public void WithoutHelp_PersonIsLost_ButNotTooSoon()
        {
            Run(10);
            RunUntil(() => Incident.Casualty.State == CasualtyState.Lost, 1000);
            Assert.That(Incident.Seconds, Is.InRange(240, 480));

            RunUntil(() => Incident.Phase == IncidentPhase.Closed, 5000);
            Assert.That(Incident.Report.PersonRescued, Is.False);
            Assert.That(Incident.Report.Points, Is.LessThan(30));
        }

        [Test]
        public void Ladder_RescuesPersonAtGable()
        {
            Run(10);
            Explore();
            Select(HoseSquad);
            _commands.Board(Ladder);
            Arrive();
            Select(Ladder);
            _commands.RescueWithLadder();
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.LadderNotReady));

            _commands.ToggleLadder();
            Run(LadderService.SecondsToRaise + 1);
            _commands.RescueWithLadder();
            _commands.ToggleLadder();
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.LadderBusy));
            Run(20);
            Assert.That(Incident.Casualty.State, Is.EqualTo(CasualtyState.Rescued));
        }

        [Test]
        public void EmptyTank_IsReported_AndHydrantRefillsIt()
        {
            Run(10);
            Water.Draw(Engine, 1990);
            Select(Attack);
            _commands.AttackOutside();
            Arrive();
            Run(5);
            Assert.That(_notices.Count(n => n == IncidentNotice.TankEmpty), Is.EqualTo(1));
            Assert.That(_commands.Operations.TaskOf("unit.01").IsSpraying, Is.False);

            Select(HoseSquad);
            _commands.ToggleHydrant(Hydrant("hydrant.02"));
            Arrive();
            Run(15);
            Assert.That(_commands.Operations.TaskOf("unit.01").IsSpraying, Is.True);
            Assert.That(Water.LitersIn(Engine), Is.GreaterThan(0));
        }

        [Test]
        public void ConnectedHoses_BlockDriving_UntilRemoved()
        {
            Run(10);
            Select(HoseSquad);
            _commands.Board(Engine);
            Arrive();
            Select(Attack);
            _commands.ToggleHydrant(Hydrant("hydrant.02"));
            Arrive();
            Run(10);

            Select(Engine);
            _commands.Move(new MapPoint(-60, 80));
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.HosesConnected));

            Select(Attack);
            _commands.ToggleHydrant(Hydrant("hydrant.02"));
            Select(Engine);
            _commands.Move(new MapPoint(-60, 80));
            Run(1);
            Assert.That(_commands.Traffic.IsMoving(Engine), Is.True);
        }

        [Test]
        public void SquadInside_LeavesFirst_WhenGivenNewOrder()
        {
            Run(10);
            Explore();
            Select(Attack);
            _commands.AttackInside();
            Arrive();
            Run(3);
            Assert.That(_world.Hidden, Is.EquivalentTo(Attack));

            _commands.Move(new MapPoint(66, 62));
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.UnitInside));
            Run(20);
            Assert.That(_world.Hidden, Is.Empty);
            Assert.That(_commands.Operations.Tasks, Is.Empty);
            Assert.That(Water.HasHoses(Engine), Is.False);
        }

        [Test]
        public void SquadWithoutWater_RetreatsFromHeat()
        {
            Run(10);
            Explore();
            Run(100);
            Water.Draw(Engine, 2000);
            Select(Attack);
            _commands.AttackInside();
            Arrive();
            Run(40);

            Assert.That(_notices, Does.Contain(IncidentNotice.RetreatHeat));
            Assert.That(Incident.EmergencyRetreats, Is.EqualTo(1));
            Assert.That(_world.Hidden, Is.Empty);
        }

        [Test]
        public void LowAir_ForcesRetreat_AndIsRefilledOutside()
        {
            Run(10);
            Explore();
            Select(Attack);
            _commands.AttackInside();
            Arrive();
            // Immer neue Brände halten den Trupp im Gebäude, bis die Luft knapp wird.
            RunUntil(() =>
            {
                FireCell cell = Incident.Fire.Cells.FirstOrDefault(c => c.State == FireCellState.Burning);
                if (cell != null && cell.Intensity < 0.5)
                    Incident.Fire.ApplyWater(cell, -60);
                Water.ConnectHydrant(Engine, Hydrant("hydrant.02"));
                return _notices.Contains(IncidentNotice.RetreatLowAir);
            }, 600);

            Run(20);
            Assert.That(_world.Hidden, Is.Empty);
            Run(40);
            Assert.That(_commands.Operations.AirOf("unit.01"), Is.EqualTo(1));
        }

        private Hydrant Hydrant(string id) => _layout.Hydrants.Single(h => h.Id == id);

        private void Select(params string[] ids) => _commands.Selection.Set(ids);

        private void Explore()
        {
            Select(Attack);
            _commands.Explore();
            Arrive();
            Run(10);
        }

        private void Arrive()
        {
            _world.ArriveAll();
            _commands.Tick(Step);
        }

        private void Run(double seconds)
        {
            for (double t = 0; t < seconds; t += Step)
                _commands.Tick(Step);
        }

        private void RunUntil(Func<bool> condition, double maxSeconds)
        {
            for (double t = 0; t < maxSeconds; t += Step)
            {
                if (condition())
                    return;
                _world.ArriveAll();
                _commands.Tick(Step);
            }

            Assert.Fail($"Bedingung nach {maxSeconds} Sekunden nicht erfüllt.");
        }
    }
}
