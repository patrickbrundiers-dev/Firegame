using System.Collections.Generic;
using System.Linq;

namespace FireCommand.Domain.World
{
    public enum BuildingKind
    {
        FireStation,
        ApartmentBlock,
        House,
        Commercial,
        Industrial,
        Clinic,

        /// <summary>Fahrzeughalle neben dem Hauptgebäude einer Wache oder Klinik.</summary>
        VehicleHall,
        Police
    }

    /// <summary>Rechteckige, an den Achsen ausgerichtete Grundfläche. Alle Maße in Metern.</summary>
    public readonly struct MapArea
    {
        public MapArea(MapPoint center, double width, double depth)
        {
            Center = center;
            Width = width;
            Depth = depth;
        }

        public MapPoint Center { get; }
        public double Width { get; }
        public double Depth { get; }
        public double West => Center.X - Width / 2;
        public double East => Center.X + Width / 2;
        public double South => Center.Z - Depth / 2;
        public double North => Center.Z + Depth / 2;
    }

    /// <summary>Rechteckiges, an den Achsen ausgerichtetes Gebäude. Alle Maße in Metern.</summary>
    public sealed class Building
    {
        public Building(string id, BuildingKind kind, MapPoint center, double width, double depth, double height)
        {
            Id = id;
            Kind = kind;
            Center = center;
            Width = width;
            Depth = depth;
            Height = height;
        }

        public string Id { get; }
        public BuildingKind Kind { get; }
        public MapPoint Center { get; }
        public double Width { get; }
        public double Depth { get; }
        public double Height { get; }
        public MapArea Area => new MapArea(Center, Width, Depth);
    }

    /// <summary>
    /// Über eine stabile ID ansprechbarer Einsatzort mit Zufahrt im Straßennetz. Er liegt an einem Gebäude
    /// oder auf einer freien Fläche.
    /// </summary>
    public sealed class MapLocation
    {
        public MapLocation(string id, Building building, string roadNodeId)
        {
            Id = id;
            BuildingId = building.Id;
            Area = building.Area;
            RoadNodeId = roadNodeId;
        }

        public MapLocation(string id, MapArea openArea, string roadNodeId)
        {
            Id = id;
            Area = openArea;
            RoadNodeId = roadNodeId;
        }

        public string Id { get; }

        /// <summary>null auf freier Fläche.</summary>
        public string BuildingId { get; }

        public MapArea Area { get; }
        public string RoadNodeId { get; }
    }

    /// <summary>Lage einer Feuerwache mit Stellplätzen und Aufstellplatz der Mannschaft.</summary>
    public sealed class StationSite
    {
        public StationSite(
            string id, string buildingId, string roadNodeId, IReadOnlyList<string> bays, double bayHeading, MapPoint crewStart,
            bool hasHall = false, string hallId = null, StationSite reserve = null)
        {
            HallId = hallId ?? (hasHall ? buildingId : null);
            Reserve = reserve;
            Id = id;
            BuildingId = buildingId;
            RoadNodeId = roadNodeId;
            Bays = bays;
            BayHeading = bayHeading;
            CrewStart = crewStart;
        }

        /// <summary>Gleiche ID wie in der Verwaltung der Wachen.</summary>
        public string Id { get; }

        public string BuildingId { get; }
        public string RoadNodeId { get; }

        /// <summary>Knoten der Stellplätze im Straßennetz.</summary>
        public IReadOnlyList<string> Bays { get; }

        /// <summary>Richtung der Fahrzeuge auf den Stellplätzen in Grad.</summary>
        public double BayHeading { get; }

        public MapPoint CrewStart { get; }

        /// <summary>Gebäude, in dem die Stellplätze hinter Toren liegen. null bei Stellplätzen im Freien.</summary>
        public string HallId { get; }

        public bool HasHall => HallId != null;

        /// <summary>Stellplätze der Reserve in einer eigenen Halle, null ohne Reserve.</summary>
        public StationSite Reserve { get; }
    }

    public sealed class Hydrant
    {
        public Hydrant(string id, MapPoint position)
        {
            Id = id;
            Position = position;
        }

        public string Id { get; }
        public MapPoint Position { get; }
    }

    /// <summary>Beschreibung der Stadt ohne Darstellung, zusammengesetzt aus einem oder mehreren Stadtteilen.</summary>
    public sealed class CityLayout
    {
        public CityLayout(IReadOnlyList<DistrictModule> districts)
        {
            Roads = new RoadGraph();
            foreach (DistrictModule district in districts)
                district.AddRoads(Roads);
            foreach (RoadLink link in districts.SelectMany(d => d.Links))
            {
                // Ohne den Nachbarstadtteil endet die Straße am Kartenrand.
                if (Roads.Contains(link.FromId) && Roads.Contains(link.ToId))
                    Roads.Connect(link.FromId, link.ToId);
            }

            Buildings = districts.SelectMany(d => d.Buildings).ToList();
            Hydrants = districts.SelectMany(d => d.Hydrants).ToList();
            Stations = districts.SelectMany(d => d.Stations).ToList();
            IncidentSites = districts.SelectMany(d => d.IncidentSites).ToList();

            double west = districts.Min(d => d.Area.West);
            double east = districts.Max(d => d.Area.East);
            double south = districts.Min(d => d.Area.South);
            double north = districts.Max(d => d.Area.North);
            Area = new MapArea(new MapPoint((west + east) / 2, (south + north) / 2), east - west, north - south);
        }

        /// <summary>Kleinstes Rechteck um alle Stadtteile.</summary>
        public MapArea Area { get; }

        public double RoadWidth => 12;

        /// <summary>Breite schmaler Zufahrten.</summary>
        public double DrivewayWidth => 5;

        public RoadGraph Roads { get; }
        public IReadOnlyList<Building> Buildings { get; }
        public IReadOnlyList<Hydrant> Hydrants { get; }
        public IReadOnlyList<StationSite> Stations { get; }
        public IReadOnlyList<MapLocation> IncidentSites { get; }

        /// <summary>Alle Stellplatzgruppen: die Wachen und die Plätze ihrer Reserve.</summary>
        public IEnumerable<StationSite> BayGroups => Stations.Concat(Stations.Select(station => station.Reserve).Where(site => site != null));
    }
}
