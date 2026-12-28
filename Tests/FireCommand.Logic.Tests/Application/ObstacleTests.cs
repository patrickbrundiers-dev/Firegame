using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Die Vorschau der Befehlsleiste muss zu dem passen, was die Befehle wirklich tun.</summary>
    public sealed class ObstacleTests : IncidentTestBase
    {
        private static readonly SiteCommand[] ForFireCrews =
        {
            SiteCommand.StartFireAttack, SiteCommand.QuickAttack, SiteCommand.AttackInside, SiteCommand.AttackOutside, SiteCommand.Shield,
            SiteCommand.StandBy, SiteCommand.HelpSquad, SiteCommand.Ventilate, SiteCommand.MopUp, SiteCommand.RescueInside,
            SiteCommand.RescueByLadder, SiteCommand.RescueByCushion, SiteCommand.Secure, SiteCommand.FreeTrapped, SiteCommand.OpenGate, SiteCommand.Work, SiteCommand.CordonOff
        };

        public enum Situation { Arrived, Explored, SingleMember, PumpFarAway, Extinguished, Defensive }

        [Test]
        public void Preview_MatchesTheCommand([ValueSource(nameof(ForFireCrews))] SiteCommand command, [Values] Situation situation)
        {
            Begin(IncidentCatalog.First, situation == Situation.PumpFarAway ? "road.station-01" : "road.crossing-ne", "road.apartments-01");
            Run(10);
            if (situation != Situation.Arrived)
                Explore();
            if (situation == Situation.Extinguished)
            {
                foreach (FireCell cell in Incident.Fire.Cells)
                    Incident.Fire.ApplyWater(cell, 1000);
                Run(1);
            }

            if (situation == Situation.Defensive)
                Commands.OrderRetreat();
            Select(situation == Situation.SingleMember ? new[] { Attack[0] } : Attack);

            RefusalReason? expected = Commands.ObstacleTo(command);
            Assert.That(Commands.ObstacleTo(command), Is.EqualTo(expected), "Die Vorschau ändert nichts");
            Refusals.Clear();
            Run(command);

            Assert.That(Refusals.Cast<RefusalReason?>().FirstOrDefault(), Is.EqualTo(expected));
            bool started = Attack.Any(id => Commands.Operations.TaskOf(id) != null || Commands.Center.Roster.AttackOf("squad.attack") != null);
            Assert.That(started, Is.EqualTo(expected == null));
        }

        [Test]
        public void Cancel_IsOfferedOnlyWhileSomethingIsRunning()
        {
            Begin(IncidentCatalog.First, "road.crossing-ne", "road.apartments-01");
            Run(10);
            Select(Attack);
            Assert.That(Commands.CanCancel, Is.False);
            Commands.Explore();
            Assert.That(Commands.CanCancel, Is.True);
            Commands.Cancel();
            Assert.That(Commands.CanCancel, Is.False);
        }

        [Test]
        public void ExploringTwice_IsPointless()
        {
            Begin(IncidentCatalog.First, "road.crossing-ne", "road.apartments-01");
            Run(10);
            Select(Attack);
            Assert.That(Commands.ObstacleTo(SiteCommand.Explore), Is.Null);
            Explore();
            Assert.That(Commands.ObstacleTo(SiteCommand.Explore), Is.EqualTo(RefusalReason.AlreadyExplored));
        }

        [Test]
        public void VehiclesWithoutCrew_CanNeitherDriveNorRaiseTheLadder()
        {
            Begin(IncidentCatalog.First, "road.crossing-ne", "road.apartments-01");
            Run(10);
            Select(Ladder);
            Assert.That(Commands.ObstacleToDrive(), Is.EqualTo(RefusalReason.NoCrew));
            Assert.That(Commands.ObstacleToLeave(), Is.EqualTo(RefusalReason.NoCrew));
            Assert.That(Commands.ObstacleToLadder(), Is.EqualTo(RefusalReason.NoCrew));
            Commands.ToggleLadder();
            Assert.That(Refusals.Last(), Is.EqualTo(RefusalReason.NoCrew));
        }

        private void Run(SiteCommand command)
        {
            var actions = new Dictionary<SiteCommand, Action>
            {
                [SiteCommand.StartFireAttack] = Commands.StartFireAttack, [SiteCommand.QuickAttack] = Commands.QuickAttack,
                [SiteCommand.AttackInside] = Commands.AttackInside, [SiteCommand.AttackOutside] = Commands.AttackOutside,
                [SiteCommand.Shield] = Commands.Shield, [SiteCommand.StandBy] = Commands.StandBy, [SiteCommand.HelpSquad] = Commands.HelpSquad,
                [SiteCommand.Ventilate] = Commands.Ventilate, [SiteCommand.MopUp] = Commands.MopUp, [SiteCommand.RescueInside] = Commands.RescueInside,
                [SiteCommand.RescueByLadder] = Commands.RescueByLadder, [SiteCommand.RescueByCushion] = Commands.RescueByCushion,
                [SiteCommand.Secure] = Commands.Secure, [SiteCommand.FreeTrapped] = Commands.FreeTrapped, [SiteCommand.OpenGate] = Commands.OpenGate, [SiteCommand.Work] = Commands.Work,
                [SiteCommand.CordonOff] = Commands.CordonOff
            };
            actions[command]();
        }
    }
}
