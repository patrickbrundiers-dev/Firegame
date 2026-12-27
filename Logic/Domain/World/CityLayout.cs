using System.Collections.Generic;

namespace FireCommand.Domain.World
{
    public enum BuildingKind
    {
        FireStation,
        ApartmentBlock,
        House,
        Commercial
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
    }

    /// <summary>Über eine stabile ID ansprechbarer Ort mit Zufahrt im Straßennetz.</summary>
    public sealed class MapLocation
    {
        public MapLocation(string id, string buildingId, string roadNodeId)
        {
            Id = id;
            BuildingId = buildingId;
            RoadNodeId = roadNodeId;
        }

        public string Id { get; }
        public string BuildingId { get; }
        public string RoadNodeId { get; }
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

    /// <summary>Beschreibung eines Stadtgebiets ohne Darstellung. Kartenmitte ist (0, 0).</summary>
    public sealed class CityLayout
    {
        public CityLayout(
            double width, double depth, double roadWidth, RoadGraph roads,
            IReadOnlyList<Building> buildings, IReadOnlyList<Hydrant> hydrants,
            MapLocation station, IReadOnlyList<MapLocation> incidentSites)
        {
            Width = width;
            Depth = depth;
            RoadWidth = roadWidth;
            Roads = roads;
            Buildings = buildings;
            Hydrants = hydrants;
            Station = station;
            IncidentSites = incidentSites;
        }

        public double Width { get; }
        public double Depth { get; }
        public double RoadWidth { get; }

        /// <summary>Breite schmaler Zufahrten.</summary>
        public double DrivewayWidth => 5;

        public RoadGraph Roads { get; }
        public IReadOnlyList<Building> Buildings { get; }
        public IReadOnlyList<Hydrant> Hydrants { get; }
        public MapLocation Station { get; }
        public IReadOnlyList<MapLocation> IncidentSites { get; }
    }
}
