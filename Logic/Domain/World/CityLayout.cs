using System;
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
        Police,

        /// <summary>Haus einer geschlossenen Zeile in der Innenstadt.</summary>
        Townhouse,
        TownHall,
        Church,
        School,
        RailwayStation,

        /// <summary>Zuschauertribüne.</summary>
        Stand,

        /// <summary>Anbau des Gerätehauses mit Umkleide und Schulungsraum.</summary>
        VolunteerStation,

        /// <summary>Fachwerkhaus, als Gasthaus oder Laden mit eigener Aufschrift.</summary>
        Farmhouse,
        Barn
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
        public Building(string id, BuildingKind kind, MapPoint center, double width, double depth, double height, string sign = null, bool isTurned = false)
        {
            Id = id;
            Kind = kind;
            Center = center;
            Width = width;
            Depth = depth;
            Height = height;
            Sign = sign;
            IsTurned = isTurned;
        }

        public string Id { get; }
        public BuildingKind Kind { get; }
        public MapPoint Center { get; }
        public double Width { get; }
        public double Depth { get; }
        public double Height { get; }

        /// <summary>Eigene Aufschrift, null für die übliche dieser Gebäudeart.</summary>
        public string Sign { get; }

        /// <summary>Steht das Haus an einer Straße von Süd nach Nord? Eingang und Traufe weisen dann nach Osten oder Westen.</summary>
        public bool IsTurned { get; }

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
            MapArea? forecourt = null, bool hasHall = false, string hallId = null, StationSite reserve = null)
        {
            HallId = hallId ?? (hasHall ? buildingId : null);
            Reserve = reserve;
            Id = id;
            BuildingId = buildingId;
            RoadNodeId = roadNodeId;
            Bays = bays;
            BayHeading = bayHeading;
            CrewStart = crewStart;
            Forecourt = forecourt;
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

        /// <summary>Befestigter Hof. Ohne Angabe reicht er vom Gebäude bis zur Straße.</summary>
        public MapArea? Forecourt { get; }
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
            Grounds = districts.SelectMany(d => d.Grounds).ToList();
            Hydrants = districts.SelectMany(d => d.Hydrants).ToList();
            Stations = districts.SelectMany(d => d.Stations).ToList();
            IncidentSites = districts.SelectMany(d => d.IncidentSites).ToList();

            double west = districts.Min(d => d.Area.West);
            double east = districts.Max(d => d.Area.East);
            double south = districts.Min(d => d.Area.South);
            double north = districts.Max(d => d.Area.North);
            Area = new MapArea(new MapPoint((west + east) / 2, (south + north) / 2), east - west, north - south);
            Barriers = Grounds.SelectMany(BarriersOf).ToList();
        }

        /// <summary>Kleinstes Rechteck um alle Stadtteile.</summary>
        public MapArea Area { get; }

        public double RoadWidth => 12;

        /// <summary>Breite schmaler Zufahrten.</summary>
        public double DrivewayWidth => 5;

        public RoadGraph Roads { get; }
        public IReadOnlyList<Building> Buildings { get; }
        public IReadOnlyList<GroundArea> Grounds { get; }

        /// <summary>Gewässer und Gleise, die weder Personen noch Fahrzeuge betreten. Brücken bleiben frei.</summary>
        public IReadOnlyList<MapArea> Barriers { get; }

        /// <summary>Breite einer Brücke samt Gehwegen.</summary>
        public double BridgeWidth => RoadWidth + 5;

        public IReadOnlyList<Hydrant> Hydrants { get; init; }
        public IReadOnlyList<StationSite> Stations { get; }
        public IReadOnlyList<MapLocation> IncidentSites { get; }

        /// <summary>Straßen von Süd nach Nord, die auf einer Brücke über die Fläche führen, als Lage in Ost-West-Richtung.</summary>
        public IEnumerable<double> BridgesOver(GroundArea ground) => Roads.Segments
            .Select(segment => (From: Roads.PositionOf(segment.FromId), To: Roads.PositionOf(segment.ToId)))
            .Where(ends => Math.Min(ends.From.Z, ends.To.Z) <= ground.Area.South && Math.Max(ends.From.Z, ends.To.Z) >= ground.Area.North
                && ground.Area.West < ends.From.X && ends.From.X < ground.Area.East)
            .Select(ends => ends.From.X).OrderBy(x => x);

        private IEnumerable<MapArea> BarriersOf(GroundArea ground)
        {
            MapArea area = ground.Area;
            if (ground.Kind == GroundKind.Pond)
            {
                // Drei Rechtecke nähern das Oval an.
                yield return new MapArea(area.Center, area.Width * 0.98, area.Depth * 0.4);
                yield return new MapArea(area.Center, area.Width * 0.74, area.Depth * 0.74);
                yield return new MapArea(area.Center, area.Width * 0.4, area.Depth * 0.98);
            }

            if (!ground.CrossesMap)
                yield break;

            double west = area.West;
            foreach (double bridge in BridgesOver(ground).Append(area.East + BridgeWidth / 2))
            {
                double east = bridge - BridgeWidth / 2;
                yield return new MapArea(new MapPoint((west + east) / 2, area.Center.Z), east - west, area.Depth);
                west = bridge + BridgeWidth / 2;
            }
        }

        /// <summary>Alle Stellplatzgruppen: die Wachen und die Plätze ihrer Reserve.</summary>
        public IEnumerable<StationSite> BayGroups => Stations.Concat(Stations.Select(station => station.Reserve).Where(site => site != null));
    }
}
