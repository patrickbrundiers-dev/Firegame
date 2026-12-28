using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Maschinist an der Pumpe, leerer Tank, wartende Trupps und verschlossene Garagen.</summary>
    public sealed class PumpAndGateTests : IncidentTestBase
    {
        private static readonly string[] Everyone = Attack.Concat(WaterSquad).Concat(HoseSquad).ToArray();

        private IncidentOperations Operations => Commands.Operations;

        private void BeginAtGarages() =>
            Begin(IncidentCatalog.Technical.Single(scenario => scenario.HasGates), "road.apartments-01", "road.crossing-ne");

        private void BeginAtHouse()
        {
            Begin(IncidentCatalog.First, "road.crossing-ne", "road.apartments-01");
            Run(10);
        }

        [Test]
        public void Water_FlowsOnlyOnceThePumpRuns()
        {
            BeginAtGarages();
            Run(10);
            Assert.That(Water.PumpOf(Engine), Is.EqualTo(PumpStage.Off));
            Select(WaterSquad);
            Commands.AttackOutside();
            Assert.That(Water.PumpOf(Engine), Is.EqualTo(PumpStage.Starting));
            double full = Water.LitersIn(Engine);
            WalkAndWork(3);
            Assert.That(Water.LitersIn(Engine), Is.EqualTo(full), "Der Maschinist ist noch auf dem Weg zum Pumpenstand");
            RunUntil(() => Water.PumpOf(Engine) == PumpStage.Running, 10);
            WalkAndWork(8);
            Assert.That(Water.LitersIn(Engine), Is.LessThan(full));
            Assert.That(Notices, Does.Not.Contain(IncidentNotice.TankEmpty), "Eine anlaufende Pumpe ist kein leerer Tank");
        }

        [Test]
        public void Pump_StopsWithoutHoses()
        {
            BeginAtGarages();
            Run(10);
            Water.ConnectNozzle(Engine);
            Run(9);
            Assert.That(Water.HasPressure(Engine), Is.True);
            Water.DisconnectNozzle(Engine);
            Run(8);
            Assert.That(Water.PumpOf(Engine), Is.EqualTo(PumpStage.Off));
        }

        [Test]
        public void EmptyTank_StopsTheJet_AndTheHydrantBringsItBack()
        {
            BeginAtGarages();
            Run(10);
            Select(WaterSquad);
            Commands.AttackOutside();
            RunUntil(() => Operations.Tasks.Any(task => task.IsSpraying), 60);
            Water.Draw(Engine, Water.LitersIn(Engine) - 350);
            Arrive();
            Assert.That(Notices.Count(notice => notice == IncidentNotice.TankLow), Is.EqualTo(1));
            Water.Draw(Engine, 5000);
            WalkAndWork(1);
            CrewTask task = Operations.Tasks.Single(other => other.UsesNozzle);
            Assert.That(task.IsSpraying, Is.False);
            Assert.That(task.IsWithoutWater, Is.True);
            Assert.That(Water.HasPressure(Engine), Is.False);
            Assert.That(Notices.Count(notice => notice == IncidentNotice.TankEmpty), Is.EqualTo(1));

            Water.ConnectHydrant(Engine, City.Create().Hydrants.OrderBy(hydrant => hydrant.Position.DistanceTo(Incident.Entrance)).First());
            Water.Tick(5);
            WalkAndWork(1);
            Assert.That(Operations.Tasks.Single(other => other.UsesNozzle).IsSpraying, Is.True, "Ohne neuen Befehl geht es weiter");
        }

        [Test]
        public void SquadInside_ComesOut_WhenTheWaterFails()
        {
            BeginAtHouse();
            Explore();
            Select(Attack);
            Commands.AttackInside();
            RunUntil(() => Operations.Tasks.Any(task => task.Kind == CrewTaskKind.AttackInside && task.IsSpraying), 200);
            for (int i = 0; i < 90; i++)
            {
                Water.Draw(Engine, 5000);
                Arrive();
            }

            Assert.That(Notices, Does.Contain(IncidentNotice.TankEmpty));
            CrewTask task = Operations.Tasks.SingleOrDefault(other => other.Kind == CrewTaskKind.AttackInside);
            Assert.That(task == null || task.Phase == CrewTaskPhase.Leaving, Is.True, string.Join(", ", Notices) + $" {task?.Phase} {task?.NozzleUse} {task?.IsSpraying} {task?.IsWithoutWater} {Water.PumpOf(Engine)}");
        }

        [Test]
        public void SquadsWithoutDuty_WaitAtTheEngine()
        {
            BeginAtGarages();
            Run(10);
            Select(Everyone);
            Commands.StartFireAttack();
            RunUntil(() => Water.Hydrants.Count > 0, 200);
            WalkAndWork(6);
            string idle = Everyone.First(id => Operations.TaskOf(id) == null);
            Assert.That(Commands.CrewOrders.LatestOrderOf(idle).Target.DistanceTo(Commands.Traffic.PoseOf(Engine).Position), Is.LessThan(8));
        }

        [Test]
        public void LockedGarage_CanOnlyBeCooled()
        {
            BeginAtGarages();
            Run(40);
            Select(WaterSquad);
            Commands.AttackOutside();
            RunUntil(() => Operations.Tasks.Any(task => task.IsSpraying), 60);
            FireCell cell = Operations.GateToOpen;
            double hot = cell.Temperature;
            WalkAndWork(30);
            Assert.That(cell.State, Is.EqualTo(FireCellState.Burning), "Durch das Tor kommt kein Wasser an den Brandherd");
            Assert.That(cell.Temperature, Is.LessThan(hot));
        }

        [Test]
        public void OneCommand_OpensTheGateOnlyBehindAReadyNozzle()
        {
            BeginAtGarages();
            Run(40);
            Select(Everyone);
            Commands.StartFireAttack();
            RunUntil(() => Operations.Tasks.Any(task => task.Kind == CrewTaskKind.OpenGate && task.Phase == CrewTaskPhase.Working), 200);
            CrewTask opening = Operations.Tasks.Single(task => task.Kind == CrewTaskKind.OpenGate);
            Assert.That(opening.HasEquipment, Is.True, "Der Trennschleifer kommt aus dem Fahrzeug");
            Assert.That(Operations.HaveApparatus(opening.UnitIds), Is.True);
            Assert.That(Operations.Tasks.Any(task => task.Kind == CrewTaskKind.AttackOutside && task.IsSpraying), Is.True);
            RunUntil(() => Incident.Phase == IncidentPhase.Closed, 500);
            Assert.That(Notices, Does.Not.Contain(IncidentNotice.GateFlashUnprotected));
            Assert.That(Incident.EmergencyRetreats, Is.Zero);
        }

        [Test]
        public void HastyOpening_IsDangerous()
        {
            BeginAtGarages();
            Run(60);
            Explore();
            Select(Attack);
            Commands.OpenGate();
            RunUntil(() => Incident.Fire.Cells.Any(cell => !cell.HasLockedGate), 100);
            Assert.That(Notices, Does.Contain(IncidentNotice.GateFlashUnprotected));
            Assert.That(Incident.EmergencyRetreats, Is.EqualTo(1));
        }

        [Test]
        public void OpenGate_IsRefused_WithoutAReason()
        {
            BeginAtGarages();
            Run(10);
            Select(Attack);
            Commands.OpenGate();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.NotExplored));
            BeginAtHouse();
            Explore();
            Select(Attack);
            Commands.OpenGate();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.NothingToDo));
        }
    }
}
