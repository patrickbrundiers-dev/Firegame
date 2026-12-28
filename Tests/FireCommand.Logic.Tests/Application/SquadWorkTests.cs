using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Arbeitsteilung im Trupp beim Aufbau des Löschangriffs.</summary>
    public sealed class SquadWorkTests : IncidentTestBase
    {
        private IncidentOperations Operations => Commands.Operations;

        [SetUp]
        public void SetUp()
        {
            Begin(IncidentCatalog.First, "road.crossing-ne", "road.apartments-01");
            Run(10);
        }

        private CrewTask Next(CrewTaskKind kind)
        {
            CrewTask task = null;
            RunUntil(() => (task = Operations.Tasks.FirstOrDefault(other => other.Kind == kind && other.Phase == CrewTaskPhase.Working)) != null, 200);
            return task;
        }

        private MapPoint PlaceOf(string unitId) => Commands.CrewOrders.LatestOrderOf(unitId).Target;

        [Test]
        public void Explorers_LookAtDifferentSides()
        {
            Select(Attack);
            Commands.Explore();
            CrewTask task = Next(CrewTaskKind.Explore);
            Assert.That(PlaceOf(task.UnitIds[0]).DistanceTo(Incident.Entrance), Is.LessThan(2));
            Assert.That(PlaceOf(task.UnitIds[1]).DistanceTo(PlaceOf(task.UnitIds[0])), Is.GreaterThan(4));
        }

        [Test]
        public void MainLine_ComesAlongWithTheDistributor()
        {
            Select(Attack.Concat(WaterSquad).Concat(HoseSquad).ToArray());
            Commands.StartFireAttack();
            CrewTask placing = Next(CrewTaskKind.PlaceDistributor);
            Assert.That(placing.HasEquipment, Is.True);
            Assert.That(placing.HoseCarrierId, Is.EqualTo(placing.UnitIds[1]), "Der erste trägt den Verteiler, der zweite zieht die Leitung");
            CrewTask coupling = Next(CrewTaskKind.LayMainLine);
            Assert.That(coupling.SquadId, Is.EqualTo(placing.SquadId));
            Assert.That(coupling.HasEquipment, Is.True, "Kein zweiter Weg zum Fahrzeug");
            RunUntil(() => Operations.Distributor.IsConnected, 10);
        }

        [Test]
        public void AttackLines_AreCoupledByOne_AndLaidOutByTheOther()
        {
            Select(Attack.Concat(WaterSquad).Concat(HoseSquad).ToArray());
            Commands.StartFireAttack();
            CrewTask task = Next(CrewTaskKind.LayAttackLines);
            MapPoint distributor = Operations.Distributor.Position;
            Assert.That(task.HasEquipment, Is.True, "Die Schläuche kommen vom Fahrzeug");
            Assert.That(PlaceOf(task.UnitIds[0]).DistanceTo(distributor), Is.LessThan(2));
            Assert.That(PlaceOf(task.UnitIds[1]).DistanceTo(Incident.Entrance), Is.LessThan(distributor.DistanceTo(Incident.Entrance) - 2));
        }
    }
}
