using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>
    /// Spielt Einsätze von der Wache bis zur Bewertung nur nach den Hinweisen für neue Spieler.
    /// Die Bedenkzeit vor jedem Befehl zeigt zugleich, wie streng ein Einsatz abgestimmt ist.
    /// </summary>
    public sealed class IncidentGuideTests : IncidentTestBase
    {
        private const double SecondsPerWalk = 8;
        private const double MaxSeconds = 1500;

        private static IEnumerable<string> ScenarioIds => IncidentCatalog.All.Select(scenario => scenario.Id);

        private static IEnumerable<string> TechnicalIds => IncidentCatalog.Technical.Select(scenario => scenario.Id);

        [TestCaseSource(nameof(ScenarioIds))]
        [TestCaseSource(nameof(TechnicalIds))]
        public void FollowingTheHints_WinsEveryIncident(string scenarioId)
        {
            IncidentReport report = Play(scenarioId, secondsToThink: 10);
            Assert.That(report.PersonRescued, Is.EqualTo(report.HadCasualty));
            Assert.That(report.Points, Is.GreaterThanOrEqualTo(65));
        }

        [TestCaseSource(nameof(ScenarioIds))]
        [TestCaseSource(nameof(TechnicalIds))]
        public void SlowPlayers_AreStillRewarded(string scenarioId)
        {
            Assert.That(Play(scenarioId, secondsToThink: 25).Points, Is.GreaterThanOrEqualTo(50));
        }

        [TestCaseSource(nameof(ScenarioIds))]
        public void QuickPlayers_ScoreBetterThanSlowOnes(string scenarioId)
        {
            Assert.That(Play(scenarioId, secondsToThink: 4).Points, Is.GreaterThan(Play(scenarioId, secondsToThink: 40).Points));
        }

        private IncidentReport Play(string scenarioId, double secondsToThink)
        {
            StationSite station = City.Create().Stations[0];
            Begin(IncidentCatalog.All.Concat(IncidentCatalog.Technical).Single(s => s.Id == scenarioId), station.Bays[0], station.Bays[1]);
            var steps = new List<GuideStep>();
            double wait = secondsToThink;
            for (double t = 0; t < MaxSeconds && Incident.Phase != IncidentPhase.Closed; t += Step)
            {
                if (t % SecondsPerWalk < Step)
                    World.ArriveAll();
                Commands.Tick(Step);
                GuideStep step = IncidentGuide.NextStep(Commands);
                if (step is GuideStep.WaitForAlarm or GuideStep.WaitForArrival or GuideStep.WaitForCrews or GuideStep.None)
                {
                    wait = secondsToThink;
                    continue;
                }

                wait -= Step;
                if (wait > 0)
                    continue;

                Follow(step);
                steps.Add(step);
                wait = secondsToThink;
            }

            Assert.That(Incident.Phase, Is.EqualTo(IncidentPhase.Closed), string.Join(", ", steps));
            IncidentReport report = Incident.Report;
            TestContext.Out.WriteLine($"BALANCE {scenarioId,-24} Bedenkzeit {secondsToThink,3} s: {report.Points,3} Punkte, "
                + $"{report.Seconds:0} s, Schaden {report.Damage:P0}, {report.Liters:0} l, {report.EmergencyRetreats} Rückzüge, Person {report.PersonRescued}");
            return report;
        }

        private void Follow(GuideStep step)
        {
            switch (step)
            {
                case GuideStep.BoardCrew:
                    Select(Attack.Concat(WaterSquad).Concat(HoseSquad).ToArray());
                    Commands.Board(Engine);
                    break;
                case GuideStep.DriveToIncident:
                    Select(Engine);
                    Commands.DriveToIncident();
                    break;
                case GuideStep.LeaveVehicle:
                    Select(Engine);
                    Commands.Leave();
                    break;
                case GuideStep.Explore:
                    Select(Attack);
                    Commands.Explore();
                    break;
                case GuideStep.SecureFuel:
                    Select(WaterSquad);
                    Commands.Secure();
                    break;
                case GuideStep.Work:
                    SelectFreeSquad();
                    Commands.Work();
                    break;
                case GuideStep.FreeTrapped:
                    Select(Attack);
                    Commands.FreeTrapped();
                    break;
                case GuideStep.RescuePerson:
                    Select(Attack);
                    Commands.RescueInside();
                    break;
                case GuideStep.RescueByWindow:
                    SelectFreeSquad();
                    Commands.RescueByLadder();
                    break;
                case GuideStep.ConnectHydrant:
                    Select(HoseSquad);
                    Commands.ToggleHydrant(NearestHydrant());
                    break;
                case GuideStep.StartFireAttack:
                    Select(Engine);
                    Commands.StartFireAttack();
                    break;
                case GuideStep.ExtinguishFire:
                    Select(WaterSquad);
                    if (Incident.Scenario.HasInterior)
                        Commands.AttackInside();
                    else
                        Commands.AttackOutside();
                    break;
                case GuideStep.Ventilate:
                    SelectFreeSquad();
                    Commands.Ventilate();
                    break;
                case GuideStep.MopUp:
                    SelectFreeSquad();
                    Commands.MopUp();
                    break;
                case GuideStep.ReinforceAttack:
                    SelectFreeSquad();
                    Commands.AttackOutside();
                    break;
            }
        }

        private void SelectFreeSquad()
        {
            string squad = IncidentGuide.FreeSquads(Commands).First();
            Select(StarterCrew.Members.Where(unit => unit.SquadId == squad).Select(unit => unit.Id).ToArray());
        }

        private Hydrant NearestHydrant() =>
            City.Create().Hydrants.OrderBy(hydrant => hydrant.Position.DistanceTo(Incident.Entrance)).First();
    }
}
