using System.Linq;
using FireCommand.Core;

namespace FireCommand.Domain.Incidents
{
    /// <summary>
    /// Was der Anrufer meldet. Es kann von der wirklichen Lage abweichen, solange niemand von der Feuerwehr oder
    /// dem Rettungsdienst vor Ort war.
    /// </summary>
    public sealed class EmergencyCall
    {
        private const double ShareWithClearKeyword = 0.75;
        private const double ShareRightAboutPeople = 0.8;
        private const double ShareRightAboutSeverity = 0.75;

        private EmergencyCall(bool isKeywordClear, bool reportsPerson, bool reportsSevere)
        {
            IsKeywordClear = isKeywordClear;
            ReportsPerson = reportsPerson;
            ReportsSevere = reportsSevere;
        }

        /// <summary>Der Anrufer weiß, was passiert ist. Sonst sieht er nur Rauch oder hört einen Knall.</summary>
        public bool IsKeywordClear { get; }

        /// <summary>Laut Anrufer ist noch jemand in Gefahr.</summary>
        public bool ReportsPerson { get; }

        /// <summary>Laut Anrufer schwebt jemand in Lebensgefahr.</summary>
        public bool ReportsSevere { get; }

        /// <summary>Alles stimmt.</summary>
        public static EmergencyCall Accurate(IncidentScenario scenario) =>
            new EmergencyCall(true, scenario.CasualtyAt != null, scenario.IsSevere || scenario.IsCasualtyTrapped || scenario.Injured.Any(injury => injury.IsSevere));

        /// <summary>Aufgeregter Anrufer, der sich in Teilen irren kann.</summary>
        public static EmergencyCall Of(IncidentScenario scenario, SeededRandom random)
        {
            EmergencyCall truth = Accurate(scenario);
            bool isKeywordClear = random.NextDouble() < ShareWithClearKeyword;
            bool isRightAboutPeople = random.NextDouble() < ShareRightAboutPeople;
            bool isRightAboutSeverity = random.NextDouble() < ShareRightAboutSeverity;
            // Bei Bränden im Freien gibt es niemanden, der noch drinnen sein könnte.
            bool canErrAboutPeople = scenario.HasInterior || scenario.IsCasualtyTrapped;
            return new EmergencyCall(
                isKeywordClear || scenario.IsMedical,
                isRightAboutPeople || !canErrAboutPeople ? truth.ReportsPerson : !truth.ReportsPerson,
                isRightAboutSeverity || !scenario.IsMedical ? truth.ReportsSevere : !truth.ReportsSevere);
        }
    }
}
