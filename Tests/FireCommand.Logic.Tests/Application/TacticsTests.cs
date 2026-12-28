using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Core;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Rückzug, Riegelstellung, Rettung durch das Fenster, Abluftöffnung und Lagebeurteilung.</summary>
    public sealed class TacticsTests : IncidentTestBase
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
        public void Retreat_BringsEveryoneOut_WithoutCountingAsEmergency()
        {
            StartAttackUntilInside();
            Commands.OrderRetreat();
            Assert.That(Operations.IsDefensive, Is.True);
            RunUntil(() => World.Hidden.Count == 0, 40);
            Assert.That(Incident.EmergencyRetreats, Is.Zero);
            Assert.That(Notices, Does.Contain(IncidentNotice.RetreatOrdered));
        }

        [Test]
        public void AfterRetreat_TheAttackGoesOnFromOutside_AndNobodyEnters()
        {
            StartAttackUntilInside();
            Commands.OrderRetreat();
            RunUntil(() => Operations.Tasks.Any(task => task.Kind == CrewTaskKind.AttackOutside && task.IsSpraying), 120);
            for (double t = 0; t < 60 && Operations.IsDefensive; t += Step)
            {
                Arrive();
                Assert.That(Operations.Tasks.Any(task => task.IsInside), Is.False);
            }

            Select(Attack);
            Commands.AttackInside();
            if (Operations.IsDefensive)
                Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.RetreatOrdered));
        }

        [Test]
        public void AllowEntry_SendsSquadsBackInside()
        {
            StartAttackUntilInside();
            Commands.OrderRetreat();
            RunUntil(() => World.Hidden.Count == 0, 40);
            Commands.AllowEntry();
            Assert.That(Operations.IsDefensive, Is.False);
            RunUntil(() => World.Hidden.Count > 0, 120);
        }

        [Test]
        public void Retreat_EndsWithTheFire()
        {
            StartAttackUntilInside();
            Commands.OrderRetreat();
            RunUntil(() => World.Hidden.Count == 0, 40);
            PutOut();
            Run(1);
            Assert.That(Operations.IsDefensive, Is.False);
            Assert.That(Notices, Does.Contain(IncidentNotice.EntryAllowed));
        }

        [Test]
        public void Shield_KeepsTheFireFromSpreading()
        {
            int unprotected = BurningAfter(shield: false);
            int shielded = BurningAfter(shield: true);
            Assert.That(shielded, Is.LessThan(unprotected));
        }

        [Test]
        public void Shield_SoaksOnlyIntactCells()
        {
            var fire = new BuildingFire(1, 3, new SeededRandom(1), isEnclosed: true);
            fire.Ignite(fire.CellAt(0, 0), 1);
            fire.Protect(fire.CellAt(0, 0), 50);
            Assert.That(fire.CellAt(0, 0).Moisture, Is.Zero);
            fire.Tick(1);
            double dry = fire.SecondsToSpread(fire.CellAt(0, 1));
            fire.Protect(fire.CellAt(0, 1), 50);
            Assert.That(fire.SecondsToSpread(fire.CellAt(0, 1)), Is.GreaterThan(dry * 5));
            Assert.That(fire.SecondsToSpread(fire.CellAt(0, 2)), Is.EqualTo(double.PositiveInfinity), "Neben ihr brennt noch nichts");
        }

        [Test]
        public void Shield_CoolsCarsBesideABurningOne()
        {
            Begin(IncidentCatalog.All.Single(s => s.Id == "incident.parking-01"), "road.crossing-se", "road.crossing-ne");
            Run(10);
            Select(Attack);
            Commands.Shield();
            RunUntil(() => Incident.Fire.Cells.Any(cell => cell.Moisture > 0.5), 60);
            CrewTask task = Operations.Tasks.Single();
            Assert.That(task.Kind, Is.EqualTo(CrewTaskKind.Shield));
            Assert.That(task.Cell.State, Is.EqualTo(FireCellState.Intact), "Das Wasser trifft das Auto daneben, nicht das brennende");
        }

        [Test]
        public void Ladder_BringsThePersonDown_AndFourAreFasterThanTwo()
        {
            double two = SecondsToRescue(Attack, byLadder: true);
            double four = SecondsToRescue(Attack.Concat(WaterSquad).ToArray(), byLadder: true);
            Assert.That(four, Is.LessThan(two - 5));
        }

        [Test]
        public void Cushion_IsFastest_ButHurts()
        {
            double ladder = SecondsToRescue(Attack, byLadder: true);
            double afterLadder = Incident.Casualty.Health;
            double cushion = SecondsToRescue(Attack, byLadder: false);
            Assert.That(cushion, Is.LessThan(ladder));
            Assert.That(Incident.Casualty.Health, Is.LessThan(afterLadder));
            Assert.That(Incident.Casualty.Health, Is.GreaterThan(0));
        }

        [Test]
        public void WindowRescue_NeedsNoBreathingApparatus_ButAPersonWhoCanClimb()
        {
            Explore();
            Incident.Casualty.Hurt(0.8);
            Select(HoseSquad);
            Commands.RescueByLadder();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.PersonTooWeak));
            Commands.RescueByCushion();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.PersonTooWeak));
            Assert.That(Operations.Tasks, Is.Empty);
        }

        [Test]
        public void NobodyLetsGoOfTheLadder_WhileThePersonComesDown()
        {
            Explore();
            Select(HoseSquad);
            Commands.RescueByLadder();
            RunUntil(() => Incident.Casualty.State == CasualtyState.BeingRescued, 90);
            Commands.Cancel();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.LadderBusy));
            RunUntil(() => Incident.Casualty.State == CasualtyState.Rescued, 30);
            Assert.That(Operations.Tasks, Is.Empty);
        }

        [Test]
        public void ThirdFloor_NeedsFourForTheLongLadder()
        {
            Begin(IncidentCatalog.All.Single(s => s.Id == "incident.townhouse-01"), "road.townhouse-01", "road.crossing-ne");
            Run(10);
            Explore();
            Select(Attack);
            Commands.RescueByLadder();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.LadderNeedsFour));
            Select(Attack.Concat(WaterSquad).ToArray());
            Commands.RescueByLadder();
            Assert.That(Operations.Tasks.Single().UnitIds, Has.Count.EqualTo(4));
        }

        [Test]
        public void SquadInTheAttack_DoesNotEnterForAPersonOnTheLadder()
        {
            Explore();
            Select(HoseSquad);
            Commands.RescueByLadder();
            Select(Attack.Concat(WaterSquad).ToArray());
            Commands.StartFireAttack();
            RunUntil(() =>
            {
                Assert.That(Operations.Tasks.Any(task => task.Kind == CrewTaskKind.RescueInside), Is.False);
                return Incident.Casualty.State == CasualtyState.Rescued;
            }, 90);
        }

        [Test]
        public void Fan_OpensAWindowFirst_AndWarnsWithoutWater()
        {
            Explore();
            Run(30);
            Assert.That(Incident.Fire.HasExhaust, Is.False);
            Select(HoseSquad);
            Commands.Ventilate();
            RunUntil(() => Operations.Fan != null, 60);
            Assert.That(Incident.Fire.HasExhaust, Is.True);
            Assert.That(Notices, Does.Contain(IncidentNotice.FanFeedsFire));
        }

        [Test]
        public void SmokeLeavesFaster_WithAnExhaust()
        {
            Assert.That(SmokeWithFan(open: true), Is.LessThan(SmokeWithFan(open: false)));
        }

        [Test]
        public void Report_AppearsAfterExploration_AndAdvisesTheLadder()
        {
            Assert.That(SituationReport.Of(Operations), Is.Null);
            Explore();
            SituationReport report = SituationReport.Of(Operations);
            Assert.That(report.Stance, Is.EqualTo(TacticalStance.Rescue));
            Assert.That(report.Advice, Is.EqualTo(TacticalAdvice.RescueByLadder));
            Incident.Casualty.Hurt(0.7);
            Assert.That(SituationReport.Of(Operations).Advice, Is.EqualTo(TacticalAdvice.RescueInside));
        }

        [Test]
        public void Report_AdvisesRetreat_BeforeTheRoofGivesWay()
        {
            Begin(IncidentCatalog.All.Single(s => s.Id == "incident.house-01"), "road.crossing-nw", "road.crossing-ne");
            Run(10);
            Explore();
            FireCell top = Incident.Fire.CellAt(1, 0);
            Incident.Fire.Ignite(top, 1);
            Incident.Fire.OpenWindows(top);
            SituationReport report = null;
            RunUntil(() => (report = SituationReport.Of(Operations))?.Stance == TacticalStance.Withdraw, 400);
            Assert.That(Incident.IsUnsafe, Is.False, "Die Warnung kommt vor der Einsturzgefahr");
            Assert.That(report.Dangers.Single(ahead => ahead.Danger == Danger.CollapseNear).Seconds, Is.LessThan(25));
        }

        private void StartAttackUntilInside()
        {
            Select(Everyone);
            Commands.StartFireAttack();
            RunUntil(() => Operations.Tasks.Any(task => task.IsInside), 200);
        }

        private void PutOut()
        {
            foreach (FireCell cell in Incident.Fire.Cells.Where(cell => cell.State == FireCellState.Burning))
                Incident.Fire.ApplyWater(cell, 1000);
        }

        private double SecondsToRescue(string[] crew, bool byLadder)
        {
            SetUp();
            Explore();
            double start = Incident.Seconds;
            Select(crew);
            if (byLadder)
                Commands.RescueByLadder();
            else
                Commands.RescueByCushion();
            RunUntil(() => Incident.Casualty.State == CasualtyState.Rescued, 120);
            return Incident.Seconds - start;
        }

        private int BurningAfter(bool shield)
        {
            Begin(IncidentCatalog.All.Single(s => s.Id == "incident.apartments-01"), "road.apartments-01", "road.crossing-ne");
            Run(10);
            Explore();
            if (shield)
            {
                Select(Attack.Concat(WaterSquad).ToArray());
                Commands.Shield();
            }

            Water.ConnectHydrant(Engine, Hydrant("hydrant.02"));
            for (double t = 0; t < 150; t += Step)
                Arrive();
            return Incident.Fire.Cells.Count(cell => cell.State != FireCellState.Intact);
        }

        private static double SmokeWithFan(bool open)
        {
            var fire = new BuildingFire(2, 2, new SeededRandom(1), isEnclosed: true);
            fire.Ignite(fire.CellAt(0, 0), 0.3);
            for (int i = 0; i < 300; i++)
                fire.Tick(0.1);
            fire.ApplyWater(fire.CellAt(0, 0), 1000);
            if (open)
                fire.OpenWindows(fire.CellAt(0, 0));
            fire.IsVentilated = true;
            for (int i = 0; i < 200; i++)
                fire.Tick(0.1);
            return fire.MaxSmoke;
        }
    }
}
