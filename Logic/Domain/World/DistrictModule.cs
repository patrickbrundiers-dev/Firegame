using System;
using System.Collections.Generic;

namespace FireCommand.Domain.World
{
    /// <summary>
    /// Eigenständiger Stadtteil in den gemeinsamen Koordinaten der Stadt. Ein neuer Stadtteil braucht nur
    /// eine weitere Beschreibung dieser Art und einen Eintrag in <see cref="City"/>.
    /// </summary>
    public sealed class DistrictModule
    {
        public string Id { get; init; }
        public MapArea Area { get; init; }
        public IReadOnlyList<Building> Buildings { get; init; } = Array.Empty<Building>();
        public IReadOnlyList<GroundArea> Grounds { get; init; } = Array.Empty<GroundArea>();
        public IReadOnlyList<Hydrant> Hydrants { get; init; } = Array.Empty<Hydrant>();
        public IReadOnlyList<StationSite> Stations { get; init; } = Array.Empty<StationSite>();
        public IReadOnlyList<MapLocation> IncidentSites { get; init; } = Array.Empty<MapLocation>();

        /// <summary>Fügt die eigenen Knoten und Straßen hinzu.</summary>
        public Action<RoadGraph> AddRoads { get; init; }

        /// <summary>Straßen zu Nachbarstadtteilen.</summary>
        public IReadOnlyList<RoadLink> Links { get; init; } = Array.Empty<RoadLink>();
    }

    /// <summary>Verbindung zwischen den Straßennetzen zweier Stadtteile.</summary>
    public readonly struct RoadLink
    {
        public RoadLink(string fromId, string toId)
        {
            FromId = fromId;
            ToId = toId;
        }

        public string FromId { get; }
        public string ToId { get; }
    }

    /// <summary>Alle Stadtteile des Spiels.</summary>
    public static class City
    {
        public static CityLayout Create() => new CityLayout(new[]
        {
            StarterDistrict.CreateModule(), EastDistrict.CreateModule(), NorthDistrict.CreateModule(), ParkDistrict.CreateModule(), VillageDistrict.CreateModule()
        });
    }
}
