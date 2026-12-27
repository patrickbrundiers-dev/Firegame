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
        Lots = layout.IncidentSites.Where(site => site.BuildingId == null).Select(LotOf).ToList();
        Forecourts = layout.BayGroups.Select(ForecourtOf).ToList();
        _paved.AddRange(Lots);
        _paved.AddRange(Forecourts);
        foreach (Building building in layout.Buildings)
        {
            if (building.Kind is BuildingKind.House or BuildingKind.ApartmentBlock)
                Paths.Add(PathOf(building));
            if (building.Kind == BuildingKind.House)
                Driveways.Add(DrivewayOf(building));
            if (building.Kind is BuildingKind.Commercial or BuildingKind.Industrial)
                Yards.AddRange(YardOf(building));
        }

        _paved.AddRange(Paths);
        _paved.AddRange(Driveways);
        _paved.AddRange(Yards);
    }

    /// <summary>Asphaltierte Plätze an Einsatzorten im Freien, bis zur Straße reichend.</summary>
    public IReadOnlyList<MapArea> Lots { get; }

    public IReadOnlyList<MapArea> Forecourts { get; }
    public List<MapArea> Paths { get; } = new();
    public List<MapArea> Driveways { get; } = new();

    /// <summary>Befestigter Hof um Gewerbebauten samt Zufahrt.</summary>
    public List<MapArea> Yards { get; } = new();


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

    /// <summary>Kann hier jemand stehen, ohne auf der Fahrbahn oder in einem Gebäude zu sein?</summary>
    public static bool IsBesideRoad(CityLayout layout, MapPoint point) =>
        layout.Buildings.All(building => !Contains(building.Area, point, 1))
        && layout.Roads.Segments.All(segment => DistanceTo(layout, segment, point) > (segment.IsDriveway ? 2.5 : layout.RoadWidth / 2 + 0.5));

    public static bool Contains(MapArea area, MapPoint point, double margin) =>
        point.X > area.West - margin && point.X < area.East + margin && point.Z > area.South - margin && point.Z < area.North + margin;

    private static MapArea Between(double west, double east, double south, double north) =>
        new(new MapPoint((west + east) / 2, (south + north) / 2), east - west, north - south);

    /// <summary>Südlich des Einsatzorts arbeiten die Trupps, dort soll nichts die Sicht nehmen.</summary>
    private static MapArea WorkingAreaOf(MapLocation site) =>
        Between(site.Area.West - 5, site.Area.East + 5, site.Area.South - WorkingSpace, site.Area.North + 3);

    private MapArea LotOf(MapLocation site)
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
        (double road, bool southward) = NearestRoad(house);
        double x = house.Center.X;
        return southward ? Between(x - 0.8, x + 0.8, road, house.Area.South) : Between(x - 0.8, x + 0.8, house.Area.North, road);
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
        (double road, bool southward) = NearestRoad(house);
        double west = house.Area.East + 0.8;
        return southward ? Between(west, west + 3.2, road, house.Center.Z + 3) : Between(west, west + 3.2, house.Center.Z - 3, road);
    }

    /// <returns>Rand der nächsten Straße in Ost-West-Richtung und ob sie südlich des Hauses liegt.</returns>
    private (double Edge, bool Southward) NearestRoad(Building house)
    {
        double road = _layout.Roads.Segments
            .Where(segment => !segment.IsDriveway)
            .Select(segment => (From: _layout.Roads.PositionOf(segment.FromId), To: _layout.Roads.PositionOf(segment.ToId)))
            .Where(ends => Math.Abs(ends.From.Z - ends.To.Z) < 0.1)
            .Select(ends => ends.From.Z)
            .MinBy(z => Math.Abs(z - house.Center.Z));
        bool southward = road < house.Center.Z;
        double edge = _layout.RoadWidth / 2 - 0.5;
        return (southward ? road + edge : road - edge, southward);
    }

    private static double DistanceTo(CityLayout layout, RoadSegment segment, MapPoint point)
    {
        MapPoint a = layout.Roads.PositionOf(segment.FromId);
        MapPoint b = layout.Roads.PositionOf(segment.ToId);
        double dx = b.X - a.X;
        double dz = b.Z - a.Z;
        double share = Math.Clamp(((point.X - a.X) * dx + (point.Z - a.Z) * dz) / (dx * dx + dz * dz), 0, 1);
        return point.DistanceTo(new MapPoint(a.X + dx * share, a.Z + dz * share));
    }
}
