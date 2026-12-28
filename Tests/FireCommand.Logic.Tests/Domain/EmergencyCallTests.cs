using System.Collections.Generic;
using System.Linq;
using FireCommand.Core;
using FireCommand.Domain.Incidents;
using NUnit.Framework;

namespace FireCommand.Domain.Tests
{
    public sealed class EmergencyCallTests
    {
        [Test]
        public void Callers_AreMostlyRight_ButNotAlways()
        {
            var random = new SeededRandom(5);
            foreach (IncidentScenario scenario in IncidentCatalog.All.Concat(IncidentCatalog.Medical))
            {
                EmergencyCall truth = EmergencyCall.Accurate(scenario);
                List<EmergencyCall> calls = Enumerable.Range(0, 400).Select(_ => EmergencyCall.Of(scenario, random)).ToList();
                double right = calls.Count(call => call.IsKeywordClear && call.ReportsPerson == truth.ReportsPerson && call.ReportsSevere == truth.ReportsSevere) / 400.0;
                Assert.That(right, Is.InRange(0.5, 0.95), scenario.Id);
            }
        }

        [Test]
        public void Knowledge_GrowsFromTheCall_ToTheSceneItself()
        {
            IncidentScenario scenario = IncidentCatalog.All.First(s => s.HasInterior && s.CasualtyAt == null);
            var random = new SeededRandom(1);
            EmergencyCall wrong;
            do
                wrong = EmergencyCall.Of(scenario, random);
            while (wrong.IsKeywordClear || !wrong.ReportsPerson);

            var incident = new Incident(scenario, new World.MapLocation(scenario.SiteId, new World.MapArea(new World.MapPoint(0, 0), 10, 10), "road"), random, call: wrong);
            Assert.That(incident.IsKindKnown, Is.False);
            Assert.That(incident.Known.ReportsPerson, Is.True);
            incident.Reach();
            Assert.That(incident.IsKindKnown, Is.True, "Rauch und Flammen sieht schon das erste Fahrzeug");
            Assert.That(incident.Known.ReportsPerson, Is.True, "Ob jemand drin ist, zeigt erst die Erkundung");
            incident.Explore();
            Assert.That(incident.Known.ReportsPerson, Is.False);
        }

        [Test]
        public void MinorCase_TurnsSevere_WithoutHelp()
        {
            var patient = new Patient(isSevere: false);
            patient.Tick(300);
            Assert.That(patient.IsSevere, Is.False);
            patient.Tick(400);
            Assert.That(patient.IsSevere, Is.True);
            Assert.That(patient.NeedsDoctor, Is.True);
        }
    }
}
