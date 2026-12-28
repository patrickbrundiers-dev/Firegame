using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Ablauf der Brandbekämpfung nach den Dienstvorschriften 3 und 7, Abweichungen und Nachlöscharbeiten.</summary>
    public sealed class FireProcedureTests : IncidentTestBase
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
        public void WaterSquad_BecomesSafetySquad_AndStaysOutside()
        {
            StartWith(Everyone);
            RunUntil(() => Operations.HasSafetySquad, 300);
            Assert.That(Operations.Tasks.Single(task => task.Kind == CrewTaskKind.StandBy).SquadId, Is.EqualTo("squad.water"));
            Assert.That(Notices, Does.Contain(IncidentNotice.SafetySquadReady));
            Assert.That(Notices, Does.Not.Contain(IncidentNotice.SafetySquadMissing));
        }

        [Test]
        public void OutsideWater_NeverHitsARoomWithAnOwnSquad()
        {
            StartWith(Everyone);
            RunUntil(() =>
            {
                CrewTask outside = Operations.Tasks.FirstOrDefault(task => task.Kind == CrewTaskKind.AttackOutside && task.IsSpraying);
                if (outside != null)
                    Assert.That(Operations.Tasks.Any(task => task.IsInside && task.Phase == CrewTaskPhase.Working && task.Cell == outside.Cell), Is.False);
                return Incident.Phase == IncidentPhase.Closed;
            }, 700);
        }

        [Test]
        public void RescueWaitsForWater_UnlessLifeIsInDanger()
        {
            StartWith(Everyone);
            RunUntil(() => Operations.Tasks.Any(task => task.Kind == CrewTaskKind.RescueInside), 200);
            CrewTask rescue = Operations.Tasks.First(task => task.Kind == CrewTaskKind.RescueInside);
            Assert.That(rescue.UsesNozzle, Is.Not.EqualTo(Notices.Contains(IncidentNotice.RescueWithoutLine)));
            if (rescue.UsesNozzle)
                Assert.That(Operations.Distributor.IsConnected, Is.True);
        }

        [Test]
        public void SquadAtTheFire_HangsASmokeCurtain()
        {
            StartWith(new[] { Attack[0], Attack[1] });
            RunUntil(() => Operations.Tasks.Any(task => task.IsInside && task.IsSpraying), 300);
            Assert.That(Operations.Tasks.First(task => task.IsInside && task.IsSpraying).Cell.HasSmokeCurtain, Is.True);
        }

        [Test]
        public void QuickAttack_NeedsNoDistributor_ButTheEngineNearby()
        {
            Begin(IncidentCatalog.First, "road.crossing-se", "road.apartments-01");
            Run(10);
            Select(Attack);
            Commands.QuickAttack();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.TooFarForQuickAttack));

            Begin(IncidentCatalog.First, "road.apartments-01", "road.crossing-ne");
            Run(10);
            Select(Attack);
            Commands.QuickAttack();
            RunUntil(() => Operations.Tasks.Any(task => task.IsQuick && task.IsSpraying), 120);
            Assert.That(Operations.Distributor, Is.Null);
            Assert.That(Operations.PumpForQuickAttack, Is.Null, "Die eine Leitung ist vergeben");
            Assert.That(Notices, Does.Contain(IncidentNotice.SafetySquadMissing));

            StartWith(WaterSquad.Concat(HoseSquad).ToArray());
            RunUntil(() => Operations.Distributor?.IsConnected == true, 200);
        }

        [Test]
        public void Curtain_KeepsSmokeInTheRoom()
        {
            double Neighbour(bool curtain)
            {
                var fire = new BuildingFire(3, 4, new Core.SeededRandom(1));
                fire.Ignite(fire.CellAt(1, 1), 0.8);
                if (curtain)
                    fire.HangSmokeCurtain(fire.CellAt(1, 1));
                for (int i = 0; i < 60; i++)
                    fire.Tick(1);
                return fire.CellAt(1, 2).Smoke;
            }

            Assert.That(Neighbour(true), Is.LessThan(Neighbour(false) * 0.6));
        }

        [Test]
        public void Embers_FlareUpAgain_UnlessCooled()
        {
            BuildingFire Extinguished()
            {
                var fire = new BuildingFire(1, 2, new Core.SeededRandom(1), isEnclosed: true);
                fire.Ignite(fire.CellAt(0, 0), 0.5);
                fire.ApplyWater(fire.CellAt(0, 0), 1000);
                Assert.That(fire.HasEmbers && !fire.IsBurning, Is.True);
                return fire;
            }

            BuildingFire left = Extinguished();
            BuildingFire cooled = Extinguished();
            cooled.Cool(cooled.CellAt(0, 0), 1);
            for (int i = 0; i < 300; i++)
            {
                left.Tick(1);
                cooled.Tick(1);
            }

            Assert.That(left.Rekindled, Is.EqualTo(1));
            Assert.That(cooled.Rekindled, Is.Zero);
        }

        [Test]
        public void Fan_ClearsSmoke_ButFeedsAnOpenFire()
        {
            (double Smoke, double Intensity) After(bool fan, bool burning)
            {
                var fire = new BuildingFire(2, 2, new Core.SeededRandom(1), isEnclosed: true);
                fire.Ignite(fire.CellAt(0, 0), 0.05);
                for (int i = 0; i < 40; i++)
                    fire.Tick(1);
                if (!burning)
                    fire.ApplyWater(fire.CellAt(0, 0), 1000);
                fire.OpenWindows(fire.CellAt(0, 0));
                fire.IsVentilated = fan;
                for (int i = 0; i < 40; i++)
                    fire.Tick(1);
                return (fire.MaxSmoke, fire.CellAt(0, 0).Intensity);
            }

            Assert.That(After(true, false).Smoke, Is.LessThan(After(false, false).Smoke * 0.6));
            Assert.That(After(true, true).Intensity, Is.GreaterThan(After(false, true).Intensity));
        }

        [Test]
        public void MopUp_IsRefusedWhileBurning()
        {
            Select(Attack);
            Commands.MopUp();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.StillBurning));
        }

        private void StartWith(params string[] ids)
        {
            Select(ids);
            Commands.StartFireAttack();
        }
    }
}
