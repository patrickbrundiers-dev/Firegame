using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Befestigte Flächen neben den Straßen und die Frage, wo Platz für Bäume und Möbel ist.</summary>
public sealed class GroundPlan
{
    public const float SidewalkWidth = 2.4f;
    private const float WorkingSpace = 17;

    private readonly CityLayout _layout;
    private readonly List<MapArea> _paved = new();

    public GroundPlan(CityLayout layout)
    {
        _layout = layout;
        Lots = layout.IncidentSites.Where(site => site.BuildingId == null && !IsPaved(site)).Select(LotOf).ToList();
        PavedLots = layout.IncidentSites.Where(site => site.BuildingId == null && !IsPaved(site) && !KeepsGrass(site)).Select(LotOf).ToList();
        _paved.AddRange(layout.Grounds.Where(ground => ground.Kind != GroundKind.Park).Select(ground => ground.Area));
        Forecourts = layout.BayGroups.Select(ForecourtOf).ToList();
        _paved.AddRange(Lots);
        _paved.AddRange(Forecourts);
        foreach (Building building in layout.Buildings)
        {
            if (building.Kind is BuildingKind.House or BuildingKind.ApartmentBlock or BuildingKind.Farmhouse)
                Paths.Add(PathOf(building));
            if (building.Kind == BuildingKind.Townhouse)
                Paths.Add(FrontOf(building));
            if (building.Kind == BuildingKind.House)
                Driveways.Add(DrivewayOf(building));
            if (building.Kind is BuildingKind.Commercial or BuildingKind.Industrial or BuildingKind.Barn)
                Yards.AddRange(YardOf(building));
        }

        foreach (GroundArea park in layout.Grounds.Where(ground => ground.Kind == GroundKind.Park))
            Paths.AddRange(PathsThrough(park.Area));
        _paved.AddRange(Paths);
        _paved.AddRange(Driveways);
        _paved.AddRange(Yards);
        foreach (Building building in layout.Buildings.Where(HasGarden))
        {
            if (GardenOf(building) is { } garden)
                Gardens.Add(garden);
        }
    }

    /// <summary>Asphaltierte Plätze an Einsatzorten im Freien, bis zur Straße reichend.</summary>
    public IReadOnlyList<MapArea> Lots { get; }

    /// <summary>Die davon asphaltierten Flächen.</summary>
    public IReadOnlyList<MapArea> PavedLots { get; }

    /// <summary>Plätze, die nur eine Ausweichfläche neben einer Landstraße sind und in einem Bankett statt an einem Bordstein enden.</summary>
    public bool IsAtCountryRoad(MapLocation site) =>
        _layout.Roads.Segments.Any(segment => (segment.FromId == site.RoadNodeId || segment.ToId == site.RoadNodeId) && _layout.Roads.KindOf(segment) == RoadKind.Country);

    public IReadOnlyList<MapArea> Forecourts { get; }
    public List<MapArea> Paths { get; } = new();
    public List<MapArea> Driveways { get; } = new();

    /// <summary>Befestigter Hof um Gewerbebauten samt Zufahrt.</summary>
    public List<MapArea> Yards { get; } = new();


    /// <summary>Gärten hinter Wohnhäusern mit der Seite, an der das Haus liegt.</summary>
    public List<(MapArea Area, bool HouseIsSouth)> Gardens { get; } = new();

    /// <summary>Bäume auf den Inseln zwischen Parkbuchten.</summary>
    public List<MapPoint> IslandTrees { get; } = new();

    /// <summary>Hält einen Platz für ein Bauwerk frei, das nicht als Gebäude zählt.</summary>
    public void Reserve(MapArea area) => _paved.Add(area);

    /// <summary>Kennung der Einsatzorte auf einem Gehweg.</summary>
    private const string SidewalkSite = "location.sidewalk";

    private static readonly string[] GrassSites = { "location.animal", "location.branch", "location.deer", "location.pipe", "location.forest", "location.search",
        "location.plane", "location.shore", "location.quay", "location.tram", "location.train" };

    /// <summary>Liegt der Einsatzort auf einem Gehweg, Platz oder Parkplatz, der ohnehin befestigt ist?</summary>
    public bool IsPaved(MapLocation site) =>
        site.Id.StartsWith(SidewalkSite, StringComparison.Ordinal) || _layout.Grounds.Any(ground => ground.Kind is GroundKind.Plaza or GroundKind.CarPark && Contains(ground.Area, site.Area.Center, -3));

    /// <summary>Im Park, am Feldrand und an der Baugrube bleibt die Wiese, wie sie ist.</summary>
    public static bool KeepsGrass(MapLocation site) => GrassSites.Any(start => site.Id.StartsWith(start, StringComparison.Ordinal));

    /// <summary>Lichter Wald um einen Einsatzort, bis zum Ostrand an der Straße. Dort kommen die Trupps hinein. null, wenn der Wald keinen Einsatzort hat.</summary>
    public MapArea? ClearingIn(MapArea forest)
    {
        const double around = 4;
        MapLocation site = _layout.IncidentSites.FirstOrDefault(site => Contains(forest, site.Area.Center, 0) && site.Area.North < forest.North);
        return site == null ? null : Between(site.Area.West - around, forest.East, Math.Max(forest.South, site.Area.South - WorkingSpace), Math.Min(forest.North, site.Area.North + around));
    }

    /// <summary>Ist der Punkt frei von Straßen, Gebäuden, Wegen und den Arbeitsflächen vor Einsatzorten?</summary>
    public bool IsFree(MapPoint point, float roadDistance, float buildingDistance)
    {
        if (_layout.Hydrants.Any(hydrant => hydrant.Position.DistanceTo(point) < 3.5))
            return false;
        if (_paved.Any(area => Contains(area, point, 1.2)))
            return false;
        if (_layout.Buildings.Any(building => Contains(building.Area, point, buildingDistance)))
            return false;
        if (_layout.IncidentSites.Any(site => Contains(WorkingAreaOf(site), point, 0)))
            return false;
        return _layout.Roads.Segments.All(segment => DistanceTo(_layout, segment, point) >= (segment.IsDriveway ? 5 : roadDistance));
    }

    public static bool Contains(MapArea area, MapPoint point, double margin) =>
        point.X > area.West - margin && point.X < area.East + margin && point.Z > area.South - margin && point.Z < area.North + margin;

    private static MapArea Between(double west, double east, double south, double north) =>
        new(new MapPoint((west + east) / 2, (south + north) / 2), east - west, north - south);

    /// <summary>An Einsatzorten versperrt keine Hecke den Weg um das Haus.</summary>
    private bool HasGarden(Building building) =>
        (building.Kind == BuildingKind.House || FacadePlan.IsTerrace(building)) && !building.IsTurned && _layout.IncidentSites.All(site => site.BuildingId != building.Id);

    /// <summary>Grundstück auf der von der Straße abgewandten Seite, so tief, wie Platz ist. null, wenn er nicht reicht.</summary>
    private (MapArea, bool)? GardenOf(Building house)
    {
        bool isSouth = IsRoadSouthOf(_layout, house);
        double[] sides = FacadePlan.IsTerrace(house) ? new[] { 0.0 } : new[] { 3, 1.5, 0 };
        const double gap = 0.4;
        foreach ((double side, double depth) in sides.SelectMany(side => new[] { 16, 14, 12, 10, 8.5, 7 }.Select(depth => (side, depth))).OrderByDescending(size => size.side * 2 + size.depth))
        {
            MapArea garden = isSouth
                ? Between(house.Area.West - side, house.Area.East + side, house.Area.North + gap, house.Area.North + gap + depth)
                : Between(house.Area.West - side, house.Area.East + side, house.Area.South - gap - depth, house.Area.South - gap);
            bool isFree = garden.South > _layout.Area.South && garden.North < _layout.Area.North
                && _paved.Concat(Gardens.Select(other => other.Area)).Concat(_layout.IncidentSites.Select(WorkingAreaOf))
                    .Concat(_layout.Buildings.Where(other => other != house).Select(other => other.Area))
                    .Concat(_layout.Grounds.Select(ground => ground.Area)).All(area => !Overlaps(garden, area))
                && _layout.Hydrants.All(hydrant => !Contains(garden, hydrant.Position, 2))
                && _layout.Roads.Segments.All(segment => !Overlaps(garden, RoadAreaOf(segment)));
            if (isFree)
                return (garden, isSouth);
        }

        return null;
    }

    private MapArea RoadAreaOf(RoadSegment segment)
    {
        MapPoint a = _layout.Roads.PositionOf(segment.FromId);
        MapPoint b = _layout.Roads.PositionOf(segment.ToId);
        double half = _layout.RoadWidth / 2 + SidewalkWidth;
        return Between(Math.Min(a.X, b.X) - half, Math.Max(a.X, b.X) + half, Math.Min(a.Z, b.Z) - half, Math.Max(a.Z, b.Z) + half);
    }

    private static bool Overlaps(MapArea a, MapArea b) => a.West < b.East - 0.01 && b.West < a.East - 0.01 && a.South < b.North - 0.01 && b.South < a.North - 0.01;

    /// <summary>Südlich des Einsatzorts arbeiten die Trupps, dort soll nichts die Sicht nehmen.</summary>
    private static MapArea WorkingAreaOf(MapLocation site) =>
        Between(site.Area.West - 5, site.Area.East + 5, site.Area.South - WorkingSpace, site.Area.North + 3);

    /// <summary>Fläche vor einem Einsatzort im Freien, bis zur Straße reichend.</summary>
    public MapArea LotOf(MapLocation site)
    {
        double road = _layout.Roads.PositionOf(site.RoadNodeId).Z;
        double margin = _layout.RoadWidth / 2 - 0.5;
        MapArea area = site.Area;
        return road < area.Center.Z
            ? Between(area.West - 7, area.East + 7, road + margin, area.North + 2.5)
            : Between(area.West - 7, area.East + 7, area.South - 2.5, road - margin);
    }

    private MapArea ForecourtOf(StationSite station)
    {
        if (station.Forecourt is { } court)
            return court;

        MapArea area = _layout.Buildings.Single(b => b.Id == (station.HallId ?? station.BuildingId)).Area;
        MapPoint road = _layout.Roads.PositionOf(station.RoadNodeId);
        double edge = _layout.RoadWidth / 2 - 0.5;
        if (Math.Abs(Math.Cos(station.BayHeading * Math.PI / 180)) > 0.5)
        {
            return road.Z > area.Center.Z
                ? Between(area.West, area.East, area.North, road.Z - edge)
                : Between(area.West, area.East, road.Z + edge, area.South);
        }

        return road.X > area.Center.X
            ? Between(area.East, road.X - edge, area.South, area.North)
            : Between(road.X + edge, area.West, area.South, area.North);
    }

    private MapArea PathOf(Building house)
    {
        if (house.IsTurned)
        {
            (double street, bool eastward) = SideRoad(house);
            double z = house.Center.Z;
            return eastward ? Between(house.Area.East, street, z - 0.8, z + 0.8) : Between(street, house.Area.West, z - 0.8, z + 0.8);
        }

        (double road, bool southward) = NearestRoad(house);
        double x = house.Center.X;
        return southward ? Between(x - 0.8, x + 0.8, road, house.Area.South) : Between(x - 0.8, x + 0.8, house.Area.North, road);
    }

    /// <summary>Vor einer Häuserzeile reicht das Pflaster vom Haus bis zur Straße.</summary>
    private MapArea FrontOf(Building house)
    {
        if (house.IsTurned)
        {
            (double street, bool eastward) = SideRoad(house);
            return eastward
                ? Between(house.Area.West - 2, street, house.Area.South, house.Area.North)
                : Between(street, house.Area.East + 2, house.Area.South, house.Area.North);
        }

        (double road, bool southward) = NearestRoad(house);
        return southward ? Between(house.Area.West, house.Area.East, road, house.Area.North + 2) : Between(house.Area.West, house.Area.East, house.Area.South - 2, road);
    }

    /// <summary>Rundweg im Park mit Anschluss an die Straßen im Norden und Osten.</summary>
    private static IEnumerable<MapArea> PathsThrough(MapArea park)
    {
        const double inset = 16;
        const double half = 1.3;
        double west = park.West + inset;
        double east = park.East - inset;
        double south = park.South + inset * 1.5;
        double north = park.North - inset * 1.5;
        yield return Between(west - half, park.East + 6, south - half, south + half);
        yield return Between(west - half, park.East + 6, north - half, north + half);
        yield return Between(west - half, west + half, south + half, north - half);
        yield return Between(east - half, east + half, south + half, north - half);
        yield return Between(east - half, east + half, north + half, park.North + 4);
    }

    private IEnumerable<MapArea> YardOf(Building building)
    {
        const double margin = 4.5;
        MapArea area = building.Area;
        yield return Between(area.West - margin, area.East + margin, area.South - margin, area.North + margin);
        (double road, bool southward) = NearestRoad(building);
        double west = area.West + 2;
        yield return southward ? Between(west, west + 7, road, area.South) : Between(west, west + 7, area.North, road);
    }

    private MapArea DrivewayOf(Building house)
    {
        if (house.IsTurned)
        {
            (double street, bool eastward) = SideRoad(house);
            double south = house.Area.North + 0.8;
            return eastward ? Between(house.Center.X - 3, street, south, south + 3.2) : Between(street, house.Center.X + 3, south, south + 3.2);
        }

        (double road, bool southward) = NearestRoad(house);
        double west = house.Area.East + 0.8;
        return southward ? Between(west, west + 3.2, road, house.Center.Z + 3) : Between(west, west + 3.2, house.Center.Z - 3, road);
    }

    /// <inheritdoc cref="NearestRoadLine"/>
    public double RoadLineOf(Building building) => NearestRoadLine(_layout, building);

    /// <summary>Liegt die nächste Straße vor dem Gebäude südlich, bei einem gedrehten Haus östlich davon?</summary>
    public static bool IsRoadSouthOf(CityLayout layout, Building building) => building.IsTurned
        ? NearestRoadLine(layout, building) > building.Center.X
        : NearestRoadLine(layout, building) < building.Center.Z;

    /// <summary>
    /// Lage der nächsten Straße, an der das Gebäude steht, auf Höhe seiner Mitte: Z einer Straße von West nach Ost, bei gedrehten Häusern X.
    /// </summary>
    private static double NearestRoadLine(CityLayout layout, Building building)
    {
        (double Along, double Across) Turned(MapPoint point) => building.IsTurned ? (point.Z, point.X) : (point.X, point.Z);
        (double along, double across) = Turned(building.Center);
        return layout.Roads.Segments.Where(segment => !segment.IsDriveway)
            .Select(segment => (From: Turned(layout.Roads.PositionOf(segment.FromId)), To: Turned(layout.Roads.PositionOf(segment.ToId))))
            .Where(ends => Math.Abs(ends.From.Across - ends.To.Across) <= Math.Abs(ends.From.Along - ends.To.Along) * 0.8
                && Math.Min(ends.From.Along, ends.To.Along) <= along && Math.Max(ends.From.Along, ends.To.Along) >= along)
            .Select(ends => ends.From.Across + (ends.To.Across - ends.From.Across) * (along - ends.From.Along) / (ends.To.Along - ends.From.Along))
            .MinBy(line => Math.Abs(line - across));
    }

    /// <returns>Rand der nächsten Straße in Ost-West-Richtung und ob sie südlich des Hauses liegt.</returns>
    private (double Edge, bool Southward) NearestRoad(Building house)
    {
        double road = NearestRoadLine(_layout, house);
        bool southward = road < house.Center.Z;
        double edge = _layout.RoadWidth / 2 - 0.5;
        return (southward ? road + edge : road - edge, southward);
    }

    /// <returns>Rand der Straße neben einem gedrehten Haus und ob sie östlich liegt.</returns>
    private (double Edge, bool Eastward) SideRoad(Building house)
    {
        double road = NearestRoadLine(_layout, house);
        bool eastward = road > house.Center.X;
        double edge = _layout.RoadWidth / 2 - 0.5;
        return (eastward ? road - edge : road + edge, eastward);
    }

    /// <summary>Abstand eines Punktes von der Mitte einer Straße.</summary>
    public static double DistanceTo(CityLayout layout, RoadSegment segment, MapPoint point)
    {
        MapPoint a = layout.Roads.PositionOf(segment.FromId);
        MapPoint b = layout.Roads.PositionOf(segment.ToId);
        double dx = b.X - a.X;
        double dz = b.Z - a.Z;
        double share = Math.Clamp(((point.X - a.X) * dx + (point.Z - a.Z) * dz) / (dx * dx + dz * dz), 0, 1);
        return point.DistanceTo(new MapPoint(a.X + dx * share, a.Z + dz * share));
    }
}
