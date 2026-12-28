using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Löschangriff, den die Trupps auf einen einzigen Befehl selbst aufbauen.</summary>
    public sealed class FireAttackTests : IncidentTestBase
    {
        private static readonly string[] Everyone = Attack.Concat(WaterSquad).Concat(HoseSquad).ToArray();

        private IncidentOperations Operations => Commands.Operations;

        [SetUp]
        public void SetUp()
        {
            Begin(IncidentCatalog.First, "road.crossing-ne", "road.apartments-01");
            Run(10);
        }

        [Test]
        public void OneCommand_WinsTheWholeIncident()
        {
            StartWith(Everyone);
            var jobs = new HashSet<(string, CrewTaskKind)>();
            RunUntil(() =>
            {
                foreach (CrewTask task in Operations.Tasks)
                    jobs.Add((task.SquadId, task.Kind));
                return Incident.Phase == IncidentPhase.Closed;
            }, 600);

            Assert.That(Incident.Report.PersonRescued, Is.True);
            Assert.That(Incident.Report.Points, Is.GreaterThan(80));
            Assert.That(jobs, Does.Contain(("squad.attack", CrewTaskKind.Explore)).And.Contain(("squad.attack", CrewTaskKind.RescueInside)));
            Assert.That(jobs, Does.Contain(("squad.water", CrewTaskKind.LayMainLine)).And.Contain(("squad.water", CrewTaskKind.ConnectHydrant)));
            Assert.That(jobs, Does.Contain(("squad.hose", CrewTaskKind.LayAttackLines)).And.Contain(("squad.hose", CrewTaskKind.AttackOutside)));
            Assert.That(Notices.Count(notice => notice == IncidentNotice.DistributorPlaced), Is.EqualTo(1));
            Assert.That(Operations.CompleteAttack, Is.Null);
            Assert.That(Water.HasHoses(Engine), Is.False, "Nach dem Einsatz ist alles abgebaut");
        }

        [Test]
        public void NobodyExtinguishes_BeforeWaterReachesTheDistributor()
        {
            StartWith(Everyone);
            RunUntil(() =>
            {
                if (Operations.Tasks.Any(task => task.UsesNozzle))
                    Assert.That(Operations.Distributor is { IsConnected: true, Lines: > 0 }, Is.True);
                return Operations.Tasks.Any(task => task.IsSpraying);
            }, 200);
            MapPoint place = Operations.Distributor.Position;
            Assert.That(place.Z, Is.LessThan(Incident.Entrance.Z));
            Assert.That(place.DistanceTo(Incident.Entrance), Is.InRange(2, 12));
        }

        [Test]
        public void HotRoom_IsFoughtFromTheDoor_UntilTheSmokeIsCool()
        {
            Run(40);
            StartWith(Everyone);
            bool wasHeld = false;
            var advanced = new HashSet<CrewTask>();
            RunUntil(() =>
            {
                foreach (CrewTask task in Operations.Tasks.Where(task => task.IsInside && task.Phase == CrewTaskPhase.Working))
                {
                    if (task.IsAtDoor)
                    {
                        wasHeld |= task.IsSpraying && task.Cell.Temperature > 500;
                        advanced.Remove(task);
                    }
                    else if (advanced.Add(task))
                    {
                        Assert.That(task.Cell.Temperature, Is.LessThanOrEqualTo(IncidentOperations.SafeSmokeTemperature));
                    }
                    else
                    {
                        Assert.That(task.Cell.Temperature, Is.LessThanOrEqualTo(IncidentOperations.SmokeTooHotToStay + 20));
                    }
                }

                return Incident.Phase == IncidentPhase.Closed;
            }, 900);
            Assert.That(wasHeld, Is.True);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void FewerSquads_DoAllJobsOneAfterAnother(int squads)
        {
            StartWith(Everyone.Take(squads * 2).ToArray());
            RunUntil(() => Incident.Phase == IncidentPhase.Closed, 900);
            Assert.That(Incident.Report.PersonRescued, Is.True);
            Assert.That(Incident.Report.Points, Is.GreaterThan(65));
        }

        [Test]
        public void SquadWithoutApparatus_FightsFireFromOutside()
        {
            StartWith(HoseSquad);
            RunUntil(() => Operations.Tasks.Any(task => task.IsSpraying), 200);
            Assert.That(Operations.TaskOf(HoseSquad[0]).Kind, Is.EqualTo(CrewTaskKind.AttackOutside));
        }

        [Test]
        public void SingleOrder_BuildsWhatIsMissing_ThenOnlyExtinguishes()
        {
            Explore();
            Select(WaterSquad);
            Commands.AttackInside();
            Assert.That(Operations.TaskOf(WaterSquad[0]).Kind, Is.EqualTo(CrewTaskKind.PlaceDistributor));
            RunUntil(() => World.Hidden.Count == 2, 100);
            Assert.That(Operations.CompleteAttack, Is.Null);
            Assert.That(Incident.Casualty.State, Is.EqualTo(CasualtyState.Located), "Die Rettung war nicht befohlen");
            Assert.That(Water.Hydrants, Is.Empty);
        }

        [Test]
        public void NewOrder_TakesSquadOutOfTheAttack()
        {
            StartWith(Everyone);
            Run(1);
            Select(WaterSquad);
            Commands.Move(new MapPoint(66, 40));
            Assert.That(Commands.Center.Roster.AttackOf("squad.water"), Is.Null);
            WalkAndWork(20);
            Assert.That(Operations.TaskOf(WaterSquad[0]), Is.Null);
            Assert.That(Operations.CompleteAttack.SquadIds, Is.EquivalentTo(new[] { "squad.attack", "squad.hose" }));
        }

        [Test]
        public void UnreachableTarget_EndsTheJob_InsteadOfRetryingForever()
        {
            StartWith(Everyone);
            Commands.CrewOrders.Cancel(HoseSquad);
            Commands.CrewOrders.Cancel(WaterSquad);
            Run(1);
            Assert.That(Commands.Center.Roster.AttackOf("squad.water"), Is.Null);
        }

        [Test]
        public void EngineCannotLeave_UntilEverythingIsPackedUp()
        {
            Select(Everyone);
            Commands.Board(Engine);
            Arrive();
            StartWith(Engine);
            Select(HoseSquad);
            Commands.Board(Engine);
            RunUntil(() => Operations.Distributor != null, 100);
            Select(Engine);
            Commands.Move(new MapPoint(-60, 80));
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.HosesConnected));

            Commands.RecallAll();
            Assert.That(Operations.Distributor, Is.Null);
            Assert.That(Operations.CompleteAttack, Is.Null);
        }

        [Test]
        public void VehicleFire_NeedsNoDistributor()
        {
            Begin(IncidentCatalog.All.Single(s => s.Id == "incident.parking-01"), "road.crossing-se", "road.crossing-ne");
            Run(10);
            StartWith(Everyone);
            RunUntil(() => Incident.Phase == IncidentPhase.Closed, 600);
            Assert.That(Notices, Does.Not.Contain(IncidentNotice.DistributorPlaced));
            Assert.That(Incident.Report.Points, Is.GreaterThan(60));
        }

        [Test]
        public void SelectedEngine_SendsItsWholeCrew()
        {
            Select(Everyone);
            Commands.Board(Engine);
            Arrive();
            StartWith(Engine);
            Assert.That(Commands.Crew.CrewOf(Engine), Is.Empty);
            Assert.That(Operations.CompleteAttack.SquadIds, Is.EquivalentTo(new[] { "squad.attack", "squad.water", "squad.hose" }));
            Assert.That(Commands.Selection.UnitIds, Is.EquivalentTo(Everyone));
        }

        [Test]
        public void EngineTooFarAway_KeepsItsCrewAboard()
        {
            Begin(IncidentCatalog.First, "road.crossing-sw", "road.crossing-nw");
            Run(10);
            Select(Everyone);
            Commands.Board(Engine);
            Arrive();
            StartWith(Engine);
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.NoPumpNearby));
            Assert.That(Commands.Crew.CrewOf(Engine).Count, Is.EqualTo(Everyone.Length));
        }

        private void StartWith(params string[] units)
        {
            Select(units);
            Commands.StartFireAttack();
        }
    }
}
