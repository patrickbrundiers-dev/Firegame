using System.Collections.Generic;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;

namespace FireCommand.Domain.Management
{
    /// <summary>Kräfte und Fahrzeuge, die zu einem Einsatz ausrücken.</summary>
    public sealed class Deployment
    {
        /// <summary>Ohne eigenen Trupp geht niemand in ein Gebäude, darunter rückt die Wache nicht aus.</summary>
        public const int MinCrew = 2;

        public Deployment(IReadOnlyList<Firefighter> crew, IReadOnlyList<Vehicle> vehicles, ulong seed)
        {
            Crew = crew;
            Vehicles = vehicles;
            Seed = seed;
        }

        public IReadOnlyList<Firefighter> Crew { get; }
        public IReadOnlyList<Vehicle> Vehicles { get; }

        /// <summary>Startwert für den Verlauf des Einsatzes.</summary>
        public ulong Seed { get; }

        /// <summary>Volle Startbesetzung, unabhängig von einem Spielstand.</summary>
        public static Deployment Starter() =>
            new Deployment(StarterCrew.Members, new[] { StarterFleet.Engine, StarterFleet.Ladder }, 1);
    }
}
