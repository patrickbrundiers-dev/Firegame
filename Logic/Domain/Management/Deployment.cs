using System.Collections.Generic;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;

namespace FireCommand.Domain.Management
{
    /// <summary>Kräfte und Fahrzeuge eines Dienstes und die Einsätze, die auf sie warten.</summary>
    public sealed class Deployment
    {
        /// <summary>Ohne eigenen Trupp geht niemand in ein Gebäude, darunter rückt die Wache nicht aus.</summary>
        public const int MinCrew = 2;

        public Deployment(IReadOnlyList<Firefighter> crew, IReadOnlyList<Vehicle> vehicles, ulong seed, IncidentScenario scenario)
            : this(crew, vehicles, seed, ShiftPlan.Single(scenario))
        {
        }

        public Deployment(IReadOnlyList<Firefighter> crew, IReadOnlyList<Vehicle> vehicles, ulong seed, IReadOnlyList<PlannedCall> calls,
            ShiftConditions conditions = null)
        {
            Conditions = conditions ?? ShiftConditions.Default;
            Crew = crew;
            Vehicles = vehicles;
            Seed = seed;
            Calls = calls;
        }

        public IReadOnlyList<Firefighter> Crew { get; }
        public IReadOnlyList<Vehicle> Vehicles { get; }

        /// <summary>Uhrzeit, Wetter und Besonderheiten des Dienstes.</summary>
        public ShiftConditions Conditions { get; }

        /// <summary>Startwert für den Verlauf des Einsatzes.</summary>
        public ulong Seed { get; }

        /// <summary>Einsätze des Dienstes in der Reihenfolge ihrer Meldung.</summary>
        public IReadOnlyList<PlannedCall> Calls { get; }

        /// <summary>Volle Startbesetzung, unabhängig von einem Spielstand.</summary>
        public static Deployment Starter(IncidentScenario scenario = null) =>
            new Deployment(StarterCrew.Members, new[] { StarterFleet.Engine, StarterFleet.Ladder }, 1, scenario ?? IncidentCatalog.First);
    }
}
