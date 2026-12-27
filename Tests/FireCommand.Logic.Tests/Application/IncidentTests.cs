using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    public sealed class IncidentTests : IncidentTestBase
    {
        [SetUp]
        public void SetUp() => Begin(IncidentCatalog.First, "road.crossing-ne", "road.apartments-01");

        [Test]
        public void Alarm_IsRaisedByItself_AndCommandsBeforeAreRefused()
        {
            Select(Attack);
            Commands.Explore();
            Assert.That(Refusals, Is.EqualTo(new[] { RefusalReason.NoIncident }));

            Run(10);
            Assert.That(Incident.Phase, Is.EqualTo(IncidentPhase.Active));
            Assert.That(Notices, Is.EqualTo(new[] { IncidentNotice.Alarm }));
        }

        [Test]
        public void InsideWork_NeedsExploration_Apparatus_AndWholeSquad()
        {
            Run(10);
            Select(Attack);
            Commands.RescueInside();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.NotExplored));

            Explore();
            Select(HoseSquad);
            Commands.AttackInside();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.NoBreathingApparatus));

            Select("unit.01");
            Commands.RescueInside();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.SquadIncomplete));
            Assert.That(Commands.Operations.Tasks, Is.Empty);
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
            Commands.RescueInside();
            Select(WaterSquad);
            Commands.AttackInside();
            Select(HoseSquad);
            Commands.ToggleHydrant(Hydrant("hydrant.02"));
            RunUntil(() => Incident.Phase == IncidentPhase.Closed, 400);
            Assert.That(Incident.Report.PersonRescued, Is.True);
            Assert.That(Incident.EmergencyRetreats, Is.Zero);
            Assert.That(Incident.Report.Points, Is.GreaterThan(80));
            Assert.That(World.Hidden, Is.Empty);
            Assert.That(Notices, Does.Contain(IncidentNotice.HydrantConnected).And.Contain(IncidentNotice.FireOut));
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
            Commands.Board(Ladder);
            Arrive();
            Select(Ladder);
            Commands.RescueWithLadder();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.LadderNotReady));

            Assert.That(Commands.Operations.LadderAtCasualty, Is.Null, "Ohne Leiter steht niemand am Fenster");
            Commands.ToggleLadder();
            Run(LadderService.SecondsToRaise + 1);
            Assert.That(Commands.Operations.LadderAtCasualty, Is.EqualTo(Ladder));
            Commands.RescueWithLadder();
            Assert.That(Commands.Operations.LadderAtCasualty, Is.Null, "Die Person ist schon im Korb");
            Commands.ToggleLadder();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.LadderBusy));
            Run(20);
            Assert.That(Incident.Casualty.State, Is.EqualTo(CasualtyState.Rescued));
        }

        [Test]
        public void RecallAll_PacksUpAndReturnsEveryoneToTheirVehicle()
        {
            Select(HoseSquad);
            Commands.Board(Engine);
            Arrive();
            Select(Engine);
            Commands.Leave();
            Run(10);
            Commands.ToggleHydrant(Hydrant("hydrant.02"));
            WalkAndWork(15);
            Assert.That(Water.HasHoses(Engine), Is.True);

            Commands.RecallAll();
            Arrive();
            Assert.That(Water.HasHoses(Engine), Is.False);
            Assert.That(Commands.Crew.CrewOf(Engine), Is.EquivalentTo(HoseSquad));
            Assert.That(Commands.Crew.VehicleOf(Attack[0]), Is.Null);
        }

        [Test]
        public void EmptyTank_IsReported_AndHydrantRefillsIt()
        {
            Run(10);
            Select(Attack);
            Commands.AttackOutside();
            RunUntil(() => Commands.Operations.TaskOf("unit.01")?.IsSpraying == true, 60);
            Water.Draw(Engine, Water.LitersIn(Engine) - 5);
            Run(5);
            Assert.That(Notices.Count(n => n == IncidentNotice.TankEmpty), Is.EqualTo(1));
            Assert.That(Commands.Operations.TaskOf("unit.01").IsSpraying, Is.False);

            Select(HoseSquad);
            Commands.ToggleHydrant(Hydrant("hydrant.02"));
            WalkAndWork(15);
            Assert.That(Commands.Operations.TaskOf("unit.01").IsSpraying, Is.True);
            Assert.That(Water.LitersIn(Engine), Is.GreaterThan(0));
        }

        [Test]
        public void ConnectedHoses_BlockDriving_UntilRemoved()
        {
            Run(10);
            Select(HoseSquad);
            Commands.Board(Engine);
            Arrive();
            Select(Attack);
            Commands.ToggleHydrant(Hydrant("hydrant.02"));
            WalkAndWork(12);

            Select(Engine);
            Commands.Move(new MapPoint(-60, 80));
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.HosesConnected));

            Select(Attack);
            Commands.ToggleHydrant(Hydrant("hydrant.02"));
            Select(Engine);
            Commands.Move(new MapPoint(-60, 80));
            Run(1);
            Assert.That(Commands.Traffic.IsMoving(Engine), Is.True);
        }

        [Test]
        public void SquadInside_LeavesFirst_WhenGivenNewOrder()
        {
            Run(10);
            Explore();
            Select(Attack);
            Commands.AttackInside();
            RunUntil(() => World.Hidden.Count == Attack.Length, 60);
            Assert.That(World.Hidden, Is.EquivalentTo(Attack));

            Commands.Move(new MapPoint(66, 62));
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.UnitInside));
            Run(20);
            Assert.That(World.Hidden, Is.Empty);
            Assert.That(Commands.Operations.Tasks, Is.Empty);
            Assert.That(Water.HasHoses(Engine), Is.True, "Der Verteiler bleibt stehen, bis abgebaut wird");
        }

        [Test]
        public void SquadWithoutWater_RetreatsFromHeat()
        {
            Run(10);
            Explore();
            Run(100);
            Select(Attack);
            Commands.AttackInside();
            RunUntil(() => World.Hidden.Count == Attack.Length, 60);
            Water.Draw(Engine, 2000);
            Run(40);

            Assert.That(Notices, Does.Contain(IncidentNotice.RetreatHeat));
            Assert.That(Incident.EmergencyRetreats, Is.EqualTo(1));
            Assert.That(World.Hidden, Is.Empty);
        }

        [Test]
        public void LowAir_ForcesRetreat_AndIsRefilledOutside()
        {
            Run(10);
            Explore();
            Select(Attack);
            Commands.AttackInside();
            Arrive();
            // Immer neue Brände halten den Trupp im Gebäude, bis die Luft knapp wird.
            RunUntil(() =>
            {
                FireCell cell = Incident.Fire.Cells.FirstOrDefault(c => c.State == FireCellState.Burning);
                if (cell != null && cell.Intensity < 0.5)
                    Incident.Fire.ApplyWater(cell, -23);
                Water.ConnectHydrant(Engine, Hydrant("hydrant.02"));
                return Notices.Contains(IncidentNotice.RetreatLowAir);
            }, 600);

            Run(20);
            Assert.That(World.Hidden, Is.Empty);
            Run(40);
            Assert.That(Commands.Operations.AirOf("unit.01"), Is.EqualTo(1));
        }
    }
}
