using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Löschangriff aus dem Korb der Drehleiter.</summary>
    public sealed class LadderAttackTests : IncidentTestBase
    {
        private static readonly string[] EngineCrew = Attack.Concat(WaterSquad).ToArray();

        protected override bool HasOpenGround => true;

        private IncidentOperations Operations => Commands.Operations;

        private LadderAttack Current => Operations.LadderAttackOf(Ladder);

        private void BeginWithCrews(string engineNode = "road.crossing-ne", string ladderNode = "road.apartments-01")
        {
            Begin(IncidentCatalog.First, engineNode, ladderNode);
            Select(HoseSquad);
            Commands.Board(Ladder);
            Arrive();
            Select(EngineCrew);
            Commands.Board(Engine);
            Arrive();
            Run(10);
        }

        [Test]
        public void OneOrder_RaisesTheLadder_LaysTheLine_AndExtinguishes()
        {
            BeginWithCrews();
            Select(Ladder);
            Commands.StartFireAttack();
            RunUntil(() => Current.IsSpraying, 60);
            Assert.That(Commands.Ladders.StateOf(Ladder), Is.EqualTo(LadderState.Raised));
            Assert.That(Commands.Crew.CrewOf(Ladder), Is.EquivalentTo(HoseSquad), "Die Besatzung bleibt am Fahrzeug");
            Assert.That(Water.HasHoses(Engine), Is.True);
            Assert.That(Current.UsesMonitor, Is.False);
            double before = Water.LitersIn(Engine);
            Run(1);
            Assert.That(Water.LitersIn(Engine), Is.LessThan(before));

            RunUntil(() => Current == null, 300);
            Assert.That(Incident.Fire.IsBurning, Is.False);
            Run(10);
            Assert.That(Commands.Ladders.StateOf(Ladder), Is.EqualTo(LadderState.Stowed));
            Assert.That(Water.HasHoses(Engine), Is.False);
        }

        [Test]
        public void EngineAndLadder_WorkTogetherOnOneOrder()
        {
            BeginWithCrews();
            Select(Engine, Ladder);
            Commands.StartFireAttack();
            Assert.That(Current, Is.Not.Null);
            Assert.That(Operations.CompleteAttack.SquadIds, Is.EquivalentTo(new[] { "squad.attack", "squad.water" }));
            RunUntil(() =>
            {
                if (Current?.IsSpraying == true)
                    Assert.That(Operations.Tasks.Any(task => task.IsInside && task.Phase == CrewTaskPhase.Working && task.Cell == Current.Cell), Is.False,
                        "Kein Wasser von außen auf den eigenen Trupp");
                return Incident.Phase == IncidentPhase.Closed;
            }, 900);
            Assert.That(Incident.Report.PersonRescued, Is.True);
            Assert.That(Incident.Report.Points, Is.GreaterThan(80));
        }

        [Test]
        public void PersonAtTheWindow_ComesBeforeTheFire()
        {
            BeginWithCrews();
            Commands.Selection.Set(Attack);
            Select(Engine);
            Commands.Leave();
            Explore();
            Select(Ladder);
            Commands.StartFireAttack();
            var stages = new List<LadderAttackStage>();
            RunUntil(() =>
            {
                if (stages.Count == 0 || stages.Last() != Current.Stage)
                    stages.Add(Current.Stage);
                return Current.IsSpraying;
            }, 120);
            Assert.That(stages, Does.Contain(LadderAttackStage.Rescuing));
            Assert.That(Incident.Casualty.State, Is.EqualTo(CasualtyState.Rescued));
        }

        [Test]
        public void WithoutEngine_TheLadderWaits_AndStartsWhenOneArrives()
        {
            BeginWithCrews("road.crossing-sw");
            Select(Ladder);
            Commands.StartFireAttack();
            RunUntil(() => Current.Stage == LadderAttackStage.WaitingForPump, 60);
            Assert.That(Notices, Does.Contain(IncidentNotice.LadderNeedsPump));
            Select(Engine);
            Commands.DriveToIncident();
            RunUntil(() => Current.IsSpraying, 200);
        }

        [Test]
        public void LadderOutOfReach_DrivesUpFirst()
        {
            BeginWithCrews("road.apartments-01", "road.crossing-nw");
            Select(Ladder);
            Commands.StartFireAttack();
            RunUntil(() => Current.IsSpraying, 200);
        }

        [Test]
        public void CrewOnFoot_ClimbsBackAboard()
        {
            Begin(IncidentCatalog.First, "road.crossing-ne", "road.apartments-01");
            Run(10);
            Select(HoseSquad);
            Commands.Board(Ladder);
            Arrive();
            Select(Ladder);
            Commands.Leave();
            Select(Ladder);
            Commands.StartFireAttack();
            RunUntil(() => Current.IsSpraying, 100);
        }

        [Test]
        public void LostBuilding_GetsTheMonitor_ButNotWithASquadInside()
        {
            BeginWithCrews();
            foreach (FireCell cell in Incident.Fire.Cells)
                Incident.Fire.Ignite(cell, 0.6);
            Select(Ladder);
            Commands.StartFireAttack();
            RunUntil(() => Current.IsSpraying && Current.UsesMonitor, 100);

            Select(Engine);
            Commands.StartFireAttack();
            bool wasInside = false;
            RunUntil(() =>
            {
                bool isInside = Operations.Tasks.Any(task => task.IsInside);
                if (isInside && wasInside && Current?.IsSpraying == true)
                    Assert.That(Current.UsesMonitor, Is.False);
                bool isDone = wasInside && isInside && Current?.IsSpraying == true;
                wasInside = isInside;
                return isDone;
            }, 200);
        }

        [Test]
        public void LoweringTheLadder_EndsTheAttack()
        {
            BeginWithCrews();
            Select(Ladder);
            Commands.StartFireAttack();
            RunUntil(() => Current.IsSpraying, 60);
            Commands.ToggleLadderAttack();
            Assert.That(Current, Is.Null);
            Run(10);
            Assert.That(Commands.Ladders.StateOf(Ladder), Is.EqualTo(LadderState.Stowed));
            Commands.Move(new MapPoint(-60, 80));
            Assert.That(Commands.Traffic.IsMoving(Ladder) || Refusals.Count == 0, Is.True);
        }

        [Test]
        public void Recall_PacksUpTheLadderLine()
        {
            BeginWithCrews();
            Select(Engine, Ladder);
            Commands.StartFireAttack();
            RunUntil(() => Current.IsSpraying, 100);
            Commands.RecallAll();
            Assert.That(Current, Is.Null);
        }
    }
}
