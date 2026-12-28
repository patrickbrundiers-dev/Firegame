using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Innenangriff bei mehreren brennenden Wohnungen: jede wird abgelöscht, bei starkem Brand von zwei Trupps.</summary>
    public sealed class EveryFlatTests : IncidentTestBase
    {
        private IncidentOperations Operations => Commands.Operations;

        private void BeginLargeFire(IReadOnlyList<Firefighter> members = null)
        {
            Begin(IncidentCatalog.First, "road.crossing-ne", "road.apartments-01", members: members);
            Run(10);
            foreach ((int floor, int column) in new[] { (0, 1), (1, 2), (0, 3) })
                Incident.Fire.Ignite(Incident.Fire.CellAt(floor, column), 0.4);
        }

        [Test]
        public void InsideOrder_LastsUntilEveryFlatIsOut()
        {
            BeginLargeFire();
            Explore();
            Select(Attack);
            Commands.AttackInside();
            var visited = new HashSet<FireCell>();
            RunUntil(() =>
            {
                foreach (CrewTask task in Operations.Tasks.Where(task => task.IsInside && task.Phase == CrewTaskPhase.Working))
                    visited.Add(task.Cell);
                return Commands.Center.Roster.AttackOf("squad.attack") == null;
            }, 1500);
            Assert.That(visited.Count, Is.GreaterThanOrEqualTo(3));
            if (!Incident.IsUnsafe)
                Assert.That(Incident.Fire.IsBurning || Incident.Fire.HasEmbers, Is.False);
        }

        [Test]
        public void SecondSquad_OnlyEnters_WithASafetySquadAtTheDoor()
        {
            // Auch der Schlauchtrupp trägt hier Atemschutz, so wie nach dem Eintreffen des zweiten Löschfahrzeugs.
            BeginLargeFire(StarterCrew.Members.Select(unit => new Firefighter(unit.Id, unit.Name, unit.SquadId, true)).ToList());
            Select(Attack.Concat(WaterSquad).Concat(HoseSquad).ToArray());
            Commands.StartFireAttack();
            bool wereTwoInside = false;
            RunUntil(() =>
            {
                List<CrewTask> inside = Operations.Tasks.Where(task => task.Kind == CrewTaskKind.AttackInside && task.IsInside).ToList();
                if (inside.Count > 1 && !wereTwoInside)
                {
                    wereTwoInside = true;
                    Assert.That(Operations.HasSafetySquad, Is.True);
                    Assert.That(inside[0].Cell, Is.Not.EqualTo(inside[1].Cell), "Jeder Trupp nimmt sich eine eigene Wohnung vor");
                }

                return wereTwoInside;
            }, 300);
            Assert.That(Notices, Does.Contain(IncidentNotice.SecondSquadEnters));
            RunUntil(() => Incident.Phase == IncidentPhase.Closed, 1200);
        }

        [Test]
        public void TwoSquadsWithApparatus_KeepOneOutside_AndAskForMore()
        {
            BeginLargeFire();
            Select(Attack.Concat(WaterSquad).Concat(HoseSquad).ToArray());
            Commands.StartFireAttack();
            RunUntil(() =>
            {
                Assert.That(Operations.Tasks.Count(task => task.Kind == CrewTaskKind.AttackInside && task.IsInside), Is.LessThan(2));
                return Notices.Contains(IncidentNotice.SecondSquadMissing);
            }, 300);
        }
    }
}
