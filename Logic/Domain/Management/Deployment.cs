using System.Collections.Generic;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;

namespace FireCommand.Domain.Management
{
    /// <summary>Kräfte und Fahrzeuge, die zu einem Einsatz ausrücken.</summary>
    public sealed class Deployment
    {
        /// <summary>Ohne eigenen Trupp geht niemand in ein Gebäude, darunter rückt die Wache nicht aus.</summary>
        public const int MinCrew = 2;

        public Deployment(IReadOnlyList<Firefighter> crew, IReadOnlyList<Vehicle> vehicles, ulong seed, IncidentScenario scenario)
        {
            Crew = crew;
            Vehicles = vehicles;
            Seed = seed;
            Scenario = scenario;
        }

        public IReadOnlyList<Firefighter> Crew { get; }
        public IReadOnlyList<Vehicle> Vehicles { get; }

        /// <summary>Startwert für den Verlauf des Einsatzes.</summary>
        public ulong Seed { get; }

        public IncidentScenario Scenario { get; }

        /// <summary>Volle Startbesetzung, unabhängig von einem Spielstand.</summary>
        public static Deployment Starter(IncidentScenario scenario = null) =>
            new Deployment(StarterCrew.Members, new[] { StarterFleet.Engine, StarterFleet.Ladder }, 1, scenario ?? IncidentCatalog.First);
    }
}
