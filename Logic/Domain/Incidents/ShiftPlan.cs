using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Core;

namespace FireCommand.Domain.Incidents
{
    /// <summary>Einsatz, der zu einem festen Zeitpunkt des Dienstes beginnt.</summary>
    public sealed class PlannedCall
    {
        public PlannedCall(double startsAt, IncidentScenario scenario, bool viaControlCenter = true)
        {
            StartsAt = startsAt;
            Scenario = scenario;
            ViaControlCenter = viaControlCenter;
        }

        /// <summary>Sekunden nach Dienstbeginn.</summary>
        public double StartsAt { get; }

        public IncidentScenario Scenario { get; }

        /// <summary>Der Notruf muss angenommen werden. Sonst wird direkt alarmiert, etwa in Tests.</summary>
        public bool ViaControlCenter { get; }
    }

    /// <summary>Stellt die Notrufe eines Dienstes zusammen: Brände und Unfälle mit Abstand, dazwischen Notfälle für den Rettungsdienst.</summary>
    public static class ShiftPlan
    {
        private const double FirstCall = 8;
        private const double SecondsBetweenFires = 420;
        private const double SecondsBetweenFiresWithTwoStations = 170;
        private const double SecondsToFirstMedical = 75;
        private const double MaxDelay = 40;

        /// <param name="shifts">Bisher geleistete Dienste.</param>
        public static IReadOnlyList<PlannedCall> Create(int shifts, int stationCount, string lastScenarioId, ulong seed)
        {
            var random = new SeededRandom(seed);
            int fires = Math.Min(shifts < 2 ? 1 : 2, IncidentCatalog.All.Count) + (stationCount > 1 ? 1 : 0);
            int emergencies = shifts < 1 ? 1 : shifts < 4 ? 2 : 3;
            double gap = stationCount > 1 ? SecondsBetweenFiresWithTwoStations : SecondsBetweenFires;

            var calls = new List<PlannedCall>();
            string last = lastScenarioId;
            var used = new HashSet<string>();
            for (int i = 0; i < fires; i++)
            {
                IncidentScenario scenario;
                do
                    scenario = IncidentCatalog.Next(last, random.NextUInt64());
                while (!used.Add(scenario.Id));
                last = scenario.Id;
                calls.Add(new PlannedCall(FirstCall + i * gap + (i == 0 ? 0 : random.NextDouble() * MaxDelay), scenario));
            }

            List<IncidentScenario> medical = IncidentCatalog.Medical.ToList();
            for (int i = 0; i < emergencies; i++)
            {
                IncidentScenario scenario = medical[random.NextInt(0, medical.Count)];
                medical.Remove(scenario);
                calls.Add(new PlannedCall(SecondsToFirstMedical + i * (gap / 2) + random.NextDouble() * MaxDelay, scenario));
            }

            return calls.OrderBy(call => call.StartsAt).ToList();
        }

        /// <summary>Ein einzelner Einsatz, bei dem der Spieler ohne Leitstelle ausrückt.</summary>
        public static IReadOnlyList<PlannedCall> Single(IncidentScenario scenario) =>
            new[] { new PlannedCall(Incident.DefaultSecondsBeforeAlarm, scenario, viaControlCenter: false) };
    }
}
