using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Core;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Weitere Einsatzarten neben dem Wohnungsbrand.</summary>
    public sealed class IncidentKindTests : IncidentTestBase
    {
        [Test]
        public void EveryScenario_EndsWithoutHelp()
        {
            foreach (IncidentScenario scenario in IncidentCatalog.All)
            {
                BeginAt(scenario.Id);
                RunUntil(() => Incident.Phase == IncidentPhase.Closed, 6000);
                Assert.That(Incident.Report.PersonRescued, Is.False, scenario.Id);
                Assert.That(Incident.Report.Points, Is.LessThan(50), scenario.Id);
            }
        }

        [TestCase("incident.house-01", "hydrant.01")]
        [TestCase("incident.house-02", "hydrant.11")]
        [TestCase("incident.commercial-01", "hydrant.04")]
        [TestCase("incident.apartments-02", "hydrant.05")]
        [TestCase("incident.industrial-01", "hydrant.09")]
        public void BuildingFire_CanBeWon(string scenarioId, string hydrantId)
        {
            BeginAt(scenarioId);
            Run(8 + 90);
            Explore();
            bool hasCasualty = Incident.Casualty != null;
            Assert.That(Notices, Does.Contain(hasCasualty ? IncidentNotice.PersonLocated : IncidentNotice.NobodyInDanger));

            Select(Attack);
            if (hasCasualty)
                Commands.RescueInside();
            else
                Commands.AttackInside();
            Select(WaterSquad);
            Commands.AttackInside();
            Select(HoseSquad);
            Commands.ToggleHydrant(Hydrant(hydrantId));
            RunUntil(() => !Incident.Fire.IsBurning && !Commands.Operations.Tasks.Any(task => task.IsInside), 600);
            if (Incident.Phase != IncidentPhase.Closed)
            {
                // War die Luft für die Glut zu knapp, geht ein Trupp mit frischen Flaschen hinein.
                Run(40);
                Select(Attack);
                Commands.MopUp();
                RunUntil(() => Incident.Phase == IncidentPhase.Closed, 200);
            }

            Report();
            Assert.That(Incident.Report.PersonRescued, Is.EqualTo(hasCasualty));
            Assert.That(Incident.Report.Points, Is.GreaterThan(65));
        }

        [TestCase("incident.parking-01")]
        [TestCase("incident.parking-02")]
        public void VehicleFire_IsExtinguishedFromOutside(string scenarioId)
        {
            BeginAt(scenarioId);
            Run(8 + 60);
            Select(Attack);
            Commands.AttackOutside();
            RunUntil(() => Incident.Phase == IncidentPhase.Closed, 400);
            Report();
            Assert.That(Incident.Report.HadCasualty, Is.False);
            Assert.That(Incident.Report.Points, Is.GreaterThan(65));
            Assert.That(Incident.Fire.Cells.Any(c => c.State == FireCellState.Intact), Is.True, "Mindestens ein Auto bleibt verschont");
        }

        [Test]
        public void Accident_IsSecured_AndPersonFreed()
        {
            BeginAt("incident.accident-01");
            Run(8 + 60);
            Select(Attack);
            Commands.FreeTrapped();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.NotExplored));

            Explore();
            Select("unit.01");
            Commands.FreeTrapped();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.SquadIncomplete));

            Select(Attack);
            Commands.FreeTrapped();
            Select(WaterSquad);
            Commands.Secure();
            RunUntil(() => Incident.Phase == IncidentPhase.Closed, 200);
            Report();
            Assert.That(Notices, Does.Contain(IncidentNotice.SiteSecured).And.Contain(IncidentNotice.PersonRescued));
            Assert.That(Notices, Does.Not.Contain(IncidentNotice.FuelIgnited));
            Assert.That(Incident.Report.Points, Is.GreaterThan(90));

            Select(WaterSquad);
            Commands.Secure();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.NoIncident));
        }

        [Test]
        public void Freeing_FollowsFixedOrder_AndWaitsForFireProtection()
        {
            BeginAt("incident.accident-01");
            Run(10);
            Explore();
            Assert.That(Incident.TechnicalRescue.Stage, Is.EqualTo(RescueStage.Stabilise));
            Select(Attack);
            Commands.FreeTrapped();
            RunUntil(() => Notices.Contains(IncidentNotice.FireProtectionMissing), 90);
            Assert.That(Notices, Does.Contain(IncidentNotice.VehicleStabilised).And.Contain(IncidentNotice.PersonReached));
            Assert.That(Incident.Casualty.IsCaredFor, Is.True);
            Run(5);
            Assert.That(Incident.TechnicalRescue.Share, Is.Zero, "Kein Schnitt bei auslaufendem Kraftstoff");

            Incident.Secure();
            RunUntil(() => Incident.Casualty.State == CasualtyState.Rescued, 60);
        }

        [Test]
        public void ImmediateRescue_IsFaster_ButHurts()
        {
            (double Seconds, double Health) Free(System.Action order)
            {
                BeginAt("incident.accident-01");
                Run(10);
                Explore();
                Incident.Secure();
                double start = Incident.Seconds;
                Select(Attack);
                order();
                RunUntil(() => Incident.Casualty.State == CasualtyState.Rescued, 120);
                return (Incident.Seconds - start, Incident.Casualty.Health);
            }

            (double seconds, double health) = Free(() => Commands.FreeTrapped());
            (double quickSeconds, double quickHealth) = Free(() => Commands.FreeAtOnce());
            Assert.That(quickSeconds, Is.LessThan(seconds - 20));
            Assert.That(quickHealth, Is.LessThan(health - 0.15));
        }

        [Test]
        public void UnsecuredFuel_Ignites_AndEndangersPerson()
        {
            BeginAt("incident.accident-01");
            Run(10);
            Explore();
            RunUntil(() => Notices.Contains(IncidentNotice.FuelIgnited), 250);
            Assert.That(Incident.Seconds, Is.GreaterThan(140));
            Assert.That(Incident.Fire.IsBurning, Is.True);

            Assert.That(Incident.Casualty.Cell.State, Is.EqualTo(FireCellState.Burning));
            Select(Attack);
            Commands.FreeTrapped();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.BurningAtPerson));
            Commands.AttackOutside();
            RunUntil(() => !Incident.Fire.IsBurning, 60);

            Commands.FreeTrapped();
            RunUntil(() => Incident.Phase == IncidentPhase.Closed, 100);
            Assert.That(Incident.Report.PersonRescued, Is.True, "Schnelles Löschen rettet die Person noch");
        }

        [Test]
        public void Freeing_NeedsVehicleWithRescueTools()
        {
            BeginAt("incident.accident-01");
            Run(10);
            Explore();
            Select(HoseSquad);
            Commands.Board(Engine);
            Arrive();
            Select(Engine);
            Commands.Move(new Domain.World.MapPoint(-60, 80));
            RunUntil(() => !Commands.Traffic.IsMoving(Engine), 200);

            Select(Attack);
            Commands.FreeTrapped();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.NoRescueToolsNearby));
        }

        [Test]
        public void ElectricCar_BurnsAgain_UntilTheBatteryIsCooled()
        {
            BeginAt("incident.electric-01");
            Run(8 + 60);
            Explore();
            Select(Attack);
            Commands.AttackOutside();
            RunUntil(() => Incident.IsBatteryHot, 400);
            Assert.That(Incident.Phase, Is.EqualTo(IncidentPhase.Active), "Mit heißem Akku ist der Einsatz nicht zu Ende");
            RunUntil(() => Notices.Contains(IncidentNotice.Rekindled), 90);

            Select(Attack);
            Commands.AttackOutside();
            RunUntil(() => Incident.IsBatteryHot, 200);
            Commands.Work();
            RunUntil(() => Incident.Phase == IncidentPhase.Closed, 200);
            Assert.That(Notices.Count(notice => notice == IncidentNotice.Rekindled), Is.EqualTo(1), "Beim Kühlen flammt nichts mehr auf");
        }

        [Test]
        public void TrainFire_IsOnlyFought_OnceTheLineIsEarthed()
        {
            BeginAt("incident.train-01");
            Run(8 + 60);
            Assert.That(Incident.IsLineLive, Is.True);
            Select(Attack);
            Commands.AttackOutside();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.LineLive));

            Select(Engine);
            Commands.StartFireAttack();
            Select(Attack.Concat(WaterSquad).Concat(HoseSquad).ToArray());
            Commands.StartFireAttack();
            while (Incident.IsLineLive && Incident.Seconds < 400)
            {
                Assert.That(Commands.Operations.Tasks.Any(task => task.IsSpraying), Is.False, "Kein Wasser unter Spannung");
                Arrive();
            }

            Assert.That(Incident.IsLineLive, Is.False, "Ein Trupp erdet die Leitung von selbst");
            RunUntil(() => Incident.Phase == IncidentPhase.Closed, 500);
            Report();
            Assert.That(Incident.Report.Points, Is.GreaterThan(50));
        }

        [TestCase("incident.search-01")]
        [TestCase("incident.search-02")]
        public void MissingPerson_IsFoundAfterTheSearch(string scenarioId)
        {
            BeginAt(scenarioId);
            Run(8 + 20);
            Explore();
            Assert.That(Incident.Patients, Is.Empty);
            Select(Attack);
            Commands.Work();
            Select(WaterSquad);
            Commands.Work();
            RunUntil(() => Incident.OpenWork == null, 200);
            Domain.World.MapPoint found = Incident.PatientPlace;
            Assert.That(found.X, Is.InRange(Incident.Area.West, Incident.Area.East));
        }

        [Test]
        public void Diver_BringsTheDriver_BeforeTheCarIsPulledOut()
        {
            IncidentScenario scenario = IncidentCatalog.Technical.Single(s => s.Id == "incident.submerged-01");
            var incident = new Incident(scenario, Domain.World.City.Create().IncidentSites.Single(s => s.Id == scenario.SiteId), new SeededRandom(1), 0, withRescueService: true);
            incident.Tick(1);
            incident.Explore();
            Assert.That(incident.Patients, Is.Empty);
            incident.OpenWork.Advance(1000);
            incident.Tick(1);
            Assert.That(incident.Patients, Has.Count.EqualTo(1));
            Assert.That(incident.OpenWork.Kind, Is.EqualTo(WorkKind.PullOutCar));
        }

        private void BeginAt(string scenarioId)
        {
            IncidentScenario scenario = IncidentCatalog.All.Concat(IncidentCatalog.Technical).Single(s => s.Id == scenarioId);
            string node = Domain.World.City.Create().IncidentSites.Single(s => s.Id == scenario.SiteId).RoadNodeId;
            Begin(scenario, node, "road.crossing-sw");
        }

        private void Report()
        {
            IncidentReport report = Incident.Report;
            TestContext.WriteLine($"{Incident.Scenario.Id}: {report.Points} Punkte, {report.Seconds:0} s, Schaden {report.Damage:P0}, "
                + $"{report.Liters:0} l, {report.EmergencyRetreats} Rückzüge, Person {Incident.Casualty?.Health:P0}");
        }
    }
}
