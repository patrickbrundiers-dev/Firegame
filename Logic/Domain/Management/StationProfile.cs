using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Domain.Management
{
    /// <summary>Was eine Wache mitbringt. Beträge sind Spielwerte in Euro.</summary>
    public sealed class StationProfile
    {
        /// <summary>Gleiche ID wie der Standort in der Stadt.</summary>
        public string Id { get; init; }

        public string Name { get; init; }
        public IReadOnlyList<Squad> Squads { get; init; }
        public IReadOnlyList<Vehicle> Vehicles { get; init; }

        /// <summary>Plätze für Einsatzkräfte.</summary>
        public int Capacity { get; init; }

        public int Price { get; init; }

        /// <summary>Täglicher Zuschuss der Stadt für diese Wache.</summary>
        public int DailyGrant { get; init; }
    }

    /// <summary>Alle Wachen des Spiels. Die erste gehört von Anfang an dazu.</summary>
    public static class StationCatalog
    {
        public static readonly StationProfile Main = new StationProfile
        {
            Id = StarterDistrict.StationId,
            Name = "Feuerwache 1",
            Squads = StarterCrew.Squads,
            Vehicles = new[] { StarterFleet.Engine, StarterFleet.Ladder },
            Capacity = 9,
            DailyGrant = 1000
        };

        public static readonly StationProfile East = new StationProfile
        {
            Id = EastDistrict.StationId,
            Name = "Feuerwache Ost",
            Squads = new[] { new Squad("squad.east-attack", "Angriffstrupp Ost"), new Squad("squad.east-water", "Wassertrupp Ost") },
            Vehicles = new[] { StarterFleet.EastEngine },
            Capacity = 6,
            Price = 25000,
            DailyGrant = 500
        };

        public static readonly IReadOnlyList<StationProfile> All = new[] { Main, East };

        /// <summary>Alle Standorte in der Stadt, auch die Rettungswache des Landkreises.</summary>
        public static IEnumerable<StationProfile> WithRescueService => All.Append(RescueService.Station);

        public static StationProfile OfSquad(string squadId) =>
            WithRescueService.Single(station => station.Squads.Any(squad => squad.Id == squadId));

        public static StationProfile OfVehicle(string vehicleId) =>
            WithRescueService.Single(station => station.Vehicles.Any(vehicle => vehicle.Id == vehicleId));
    }
}
