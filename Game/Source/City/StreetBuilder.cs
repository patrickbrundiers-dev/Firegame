using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>
/// Baut Straßen, Gehwege, Plätze und Markierungen. Die Flächen liegen wenige Zentimeter übereinander,
/// damit Personen ohne Höhenunterschied darüber laufen.
/// </summary>
public sealed class StreetBuilder
{
    private const float PathTop = 0.012f;
    private const float SidewalkTop = 0.022f;
    private const float CurbTop = 0.034f;
    private const float RoadTop = 0.046f;
    private const float MarkingTop = 0.068f;

    /// <summary>Haltlinien liegen knapp über den übrigen Markierungen.</summary>
    public const float StopLineTop = MarkingTop + 0.004f;

    /// <summary>Kennungen der Einsatzorte, die auf einem Parkplatz oder auf einem Feld liegen.</summary>
    private const string ParkingSite = "location.parking";
    private const string FieldSite = "location.field";

    public const float CurbWidth = 0.22f;
    private const float DashLength = 3f;
    private const float DashSpacing = 8f;

    /// <summary>So weit vor einer Kreuzung ist die Mittellinie durchgezogen.</summary>
    private const float SolidLine = 14;
    private const float ParkingBay = 5.8f;

    private readonly SurfaceBuilder _surfaces = new();
    private readonly CityLayout _layout;
    private readonly GroundPlan _plan;

    private StreetBuilder(CityLayout layout, GroundPlan plan)
    {
        _layout = layout;
        _plan = plan;
    }

    public static Node3D Build(CityLayout layout, GroundPlan plan)
    {
        var builder = new StreetBuilder(layout, plan);
        var streets = new StreetPlan(layout);
        foreach (StreetPlan.Street street in streets.Streets)
            builder.AddStreet(street);
        foreach (StreetPlan.Junction junction in streets.Junctions)
            builder.AddJunction(junction);
        foreach (Vector2 end in streets.DeadEnds)
            builder.AddTurningCircle(end);
        builder.AddPavedAreas();
        MeshInstance3D mesh = builder._surfaces.Build("Strassen");
        mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        return mesh;
    }

    /// <summary>Straßenenden am Kartenrand samt Richtung nach außen.</summary>
    public static IEnumerable<(Vector3 End, Vector3 Outward)> MapExits(CityLayout layout) => new StreetPlan(layout).MapExits
        .Select(exit => (World(exit.End, 0), World(exit.Outward, 0)));

    private static Material RoadMaterial(RoadKind kind) => kind switch
    {
        RoadKind.OldTown => CityMaterials.Setts,
        RoadKind.Pedestrian => CityMaterials.Slabs,
        _ => CityMaterials.Asphalt
    };

    private void AddStreet(StreetPlan.Street street)
    {
        RoadKind kind = street.Kind;
        float begin = street.Begin;
        float end = street.End;
        float road = StreetPlan.SizeOf(kind, StreetPlan.Layer.Road).Half;
        float sidewalk = StreetPlan.SizeOf(kind, StreetPlan.Layer.Sidewalk).Half;
        void Both(Material material, float top, float inner, float outer)
        {
            Band(street, material, top, begin, end, inner, outer);
            Band(street, material, top, begin, end, -outer, -inner);
        }

        Band(street, RoadMaterial(kind), RoadTop, begin, end, -road, road);
        Both(kind == RoadKind.Country ? CityMaterials.Shoulder : CityMaterials.Paving, SidewalkTop, 0, sidewalk);
        switch (kind)
        {
            case RoadKind.Main:
                Both(CityMaterials.Curb, CurbTop, road, road + CurbWidth);
                // Radfahrstreifen am Rand, vor Kreuzungen rot
                Both(CityMaterials.CyclePath, RoadTop + 0.006f, 4.35f, 5.75f);
                Both(CityMaterials.Marking, MarkingTop, 4.15f, 4.31f);
                Dashes(street, 0, begin + SolidLine, end - SolidLine, DashLength, DashSpacing, 0.16f);
                Band(street, CityMaterials.Marking, MarkingTop, begin + 2.5f, Mathf.Min(begin + SolidLine, end), -0.08f, 0.08f);
                Band(street, CityMaterials.Marking, MarkingTop, Mathf.Max(end - SolidLine, begin), end - 2.5f, -0.08f, 0.08f);
                break;
            case RoadKind.Side:
                Both(CityMaterials.Curb, CurbTop + 0.002f, 6, 6 + CurbWidth);
                Both(CityMaterials.Setts, CurbTop, road, 6);
                Both(CityMaterials.Curb, CurbTop + 0.002f, road, road + 0.16f);
                for (float at = begin + 6; at < end - 6; at += ParkingBay)
                {
                    foreach (float side in new[] { -1f, 1f })
                        Strip(street, CityMaterials.Marking, CurbTop + 0.006f, at, 0.12f, side * 4.2f, side * 5.95f);
                }

                foreach ((float at, bool reverse) in new[] { (begin + 9, false), (end - 9, true) })
                {
                    if (end - begin > 40)
                        SpeedLimit(street, at, reverse);
                }

                break;
            case RoadKind.OldTown:
                Both(CityMaterials.Curb, CurbTop, road, road + CurbWidth);
                Both(CityMaterials.Slabs, RoadTop + 0.004f, 4.2f, road);
                Both(CityMaterials.Curb, RoadTop + 0.008f, 4.0f, 4.2f);
                break;
            case RoadKind.Pedestrian:
                foreach (float side in new[] { -3f, 3f })
                    Band(street, CityMaterials.Setts, RoadTop + 0.004f, begin, end, side - 0.3f, side + 0.3f);
                break;
            case RoadKind.Country:
                Both(CityMaterials.Marking, MarkingTop, 4.0f, 4.14f);
                Dashes(street, 0, begin + 4, end - 4, DashLength, DashSpacing, 0.14f);
                break;
        }
    }

    /// <summary>Streifen längs der Straße zwischen zwei Abständen von der Mittellinie.</summary>
    private void Band(StreetPlan.Street street, Material material, float top, float from, float to, float right, float left)
    {
        if (to - from < 0.05f)
            return;
        float[] steps = street.Steps(from, to).ToArray();
        for (int i = 1; i < steps.Length; i++)
        {
            _surfaces.Quad(material, World(street.At(steps[i - 1], right), top), World(street.At(steps[i], right), top),
                World(street.At(steps[i], left), top), World(street.At(steps[i - 1], left), top));
        }
    }

    /// <summary>Streifen quer zur Straße.</summary>
    private void Strip(StreetPlan.Street street, Material material, float top, float at, float width, float from, float to) =>
        Band(street, material, top, at - width / 2, at + width / 2, Mathf.Min(from, to), Mathf.Max(from, to));

    private void Dashes(StreetPlan.Street street, float aside, float from, float to, float length, float spacing, float width)
    {
        int count = Mathf.FloorToInt((to - from + spacing - length) / spacing);
        float start = (from + to - (count - 1) * spacing - length) / 2;
        for (int i = 0; i < count; i++)
            Band(street, CityMaterials.Marking, MarkingTop, start + i * spacing, start + i * spacing + length, aside - width / 2, aside + width / 2);
    }

    /// <summary>Aufgemalte 30 auf der rechten Spur.</summary>
    private void SpeedLimit(StreetPlan.Street street, float at, bool reverse)
    {
        Vector2 ahead = street.DirectionAt(at) * (reverse ? -1 : 1);
        var right = new Vector2(ahead.Y, -ahead.X);
        Vector2 center = street.At(at) + right * 2;
        foreach ((float x, float y, float width, float height) in Thirty)
        {
            Vector2 a = center + right * (x - width / 2) + ahead * (y - height / 2);
            _surfaces.Quad(CityMaterials.Marking, World(a, MarkingTop), World(a + right * width, MarkingTop),
                World(a + right * width + ahead * height, MarkingTop), World(a + ahead * height, MarkingTop));
        }
    }

    /// <summary>Striche der Ziffern 3 und 0: Mitte, Breite, Höhe.</summary>
    private static readonly (float X, float Y, float Width, float Height)[] Thirty =
    {
        (-0.65f, 1.35f, 0.9f, 0.3f), (-0.60f, 0, 0.8f, 0.3f), (-0.65f, -1.35f, 0.9f, 0.3f), (-0.29f, 0, 0.18f, 2.4f),
        (0.65f, 1.35f, 0.9f, 0.3f), (0.65f, -1.35f, 0.9f, 0.3f), (0.29f, 0, 0.18f, 2.4f), (1.01f, 0, 0.18f, 2.4f)
    };

    private void AddJunction(StreetPlan.Junction junction)
    {
        void Fill(Material material, StreetPlan.Layer layer, float top)
        {
            List<Vector2> outline = junction.OutlineOf(layer);
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 a = outline[i];
                Vector2 b = outline[(i + 1) % outline.Count];
                if (a.DistanceSquaredTo(b) > 0.0001f)
                    _surfaces.Quad(material, World(junction.Center, top), World(a, top), World(b, top), World(b, top));
            }
        }

        bool isCountry = junction.Arms.All(arm => arm.Kind == RoadKind.Country);
        RoadKind kind = junction.Arms.Select(arm => arm.Kind).OrderBy(k => k is RoadKind.OldTown or RoadKind.Pedestrian ? 1 : 0).First();
        Fill(RoadMaterial(kind), StreetPlan.Layer.Road, RoadTop);
        Fill(CityMaterials.Curb, StreetPlan.Layer.Curb, CurbTop);
        Fill(isCountry ? CityMaterials.Shoulder : CityMaterials.Paving, StreetPlan.Layer.Sidewalk, SidewalkTop);
        if (junction.Arms.Count < 3)
            return;

        bool hasSignals = HasSignals(junction);
        foreach (StreetPlan.Arm arm in junction.Arms)
        {
            if (hasSignals)
                AddSignalCrossing(junction, arm);
            else if (arm.Kind != RoadKind.Pedestrian && junction.Arms.Any(other => other.Kind == RoadKind.Main) && arm.Kind != RoadKind.Main)
                AddGiveWay(junction, arm);
        }
    }

    /// <summary>Ampeln stehen, wo sich Hauptstraßen treffen.</summary>
    public static bool HasSignals(StreetPlan.Junction junction) => junction.Arms.Count(arm => arm.Kind == RoadKind.Main) >= 3;

    /// <summary>Fußgängerfurt aus zwei unterbrochenen Linien und die Haltlinie davor, wie an deutschen Ampelkreuzungen.</summary>
    private void AddSignalCrossing(StreetPlan.Junction junction, StreetPlan.Arm arm)
    {
        float half = StreetPlan.SizeOf(arm.Kind, StreetPlan.Layer.Road).Half;
        Vector2 At(float along, float left) => junction.Center + arm.Direction * along + arm.Left * left;
        void Patch(float along, float left, float depth, float width) => _surfaces.Quad(CityMaterials.Marking,
            World(At(along - depth / 2, left - width / 2), MarkingTop + 0.004f), World(At(along + depth / 2, left - width / 2), MarkingTop + 0.004f),
            World(At(along + depth / 2, left + width / 2), MarkingTop + 0.004f), World(At(along - depth / 2, left + width / 2), MarkingTop + 0.004f));

        foreach (float line in new[] { arm.Cut - 3.6f, arm.Cut - 0.2f })
        {
            for (float left = -half + 0.5f; left < half; left += 1)
                Patch(line, left, 0.14f, 0.5f);
        }

        // Wer zur Kreuzung fährt, hat die Fahrbahnmitte links von sich.
        Patch(arm.Cut + 1.2f, half / 2, 0.45f, half - 0.3f);
    }

    /// <summary>Wartelinie aus kurzen Balken an Einmündungen in die Hauptstraße.</summary>
    private void AddGiveWay(StreetPlan.Junction junction, StreetPlan.Arm arm)
    {
        for (float left = 0.5f; left < 4; left += 0.9f)
        {
            Vector2 a = junction.Center + arm.Direction * (arm.Cut - 1) + arm.Left * left;
            _surfaces.Quad(CityMaterials.Marking, World(a, MarkingTop), World(a + arm.Direction * 0.4f, MarkingTop),
                World(a + arm.Direction * 0.4f + arm.Left * 0.55f, MarkingTop), World(a + arm.Left * 0.55f, MarkingTop));
        }
    }

    /// <summary>Wendeplatz am Ende einer Sackgasse.</summary>
    private void AddTurningCircle(Vector2 center)
    {
        foreach ((Material material, float top, float radius) in new[]
        {
            (CityMaterials.Asphalt, RoadTop + 0.002f, 9f), (CityMaterials.Curb, CurbTop + 0.002f, 9 + CurbWidth), (CityMaterials.Paving, SidewalkTop + 0.002f, 11f)
        })
        {
            const int parts = 36;
            for (int i = 0; i < parts; i++)
            {
                Vector2 a = center + Vector2.FromAngle(Mathf.Tau * i / parts) * radius;
                Vector2 b = center + Vector2.FromAngle(Mathf.Tau * (i + 1) / parts) * radius;
                _surfaces.Quad(material, World(center, top), World(a, top), World(b, top), World(b, top));
            }
        }
    }

    private static Vector3 World(Vector2 point, float top) => new MapPoint(point.X, point.Y).ToWorld(top);

    private void AddPavedAreas()
    {
        MapLocation[] sites = _layout.IncidentSites.Where(site => site.BuildingId == null && !_plan.IsPaved(site) && !GroundPlan.KeepsGrass(site)).ToArray();
        foreach (MapLocation site in sites)
        {
            MapArea lot = _plan.LotOf(site);
            bool isField = site.Id.StartsWith(FieldSite, StringComparison.Ordinal);
            bool isCountry = _plan.IsAtCountryRoad(site);
            Floor(isCountry ? CityMaterials.Shoulder : CityMaterials.Curb, lot, SidewalkTop + 0.006f, isCountry ? 0.9f : 0.2f);
            Floor(isField ? CityMaterials.Stubble : CityMaterials.Lot, lot, CurbTop + 0.008f, 0);
        }

        foreach (MapArea court in _plan.Forecourts)
            Floor(CityMaterials.Lot, court, CurbTop + 0.008f, 0);
        foreach (MapArea path in _plan.Paths)
            Floor(CityMaterials.Paving, path, PathTop, 0);
        foreach (MapArea yard in _plan.Yards)
        {
            Floor(CityMaterials.Curb, yard, PathTop + 0.004f, 0.2f);
            Floor(CityMaterials.Lot, yard, SidewalkTop + 0.010f, 0);
        }

        foreach (MapArea driveway in _plan.Driveways)
            Floor(CityMaterials.Lot, driveway, SidewalkTop + 0.008f, 0);

        // Parkbuchten und Stellplätze der Feuerwehr
        foreach (MapLocation site in sites.Where(site => site.Id.StartsWith(ParkingSite, StringComparison.Ordinal)))
        {
            for (double x = site.Area.West - 3.5; x <= site.Area.East + 3.6; x += 3.5)
                Mark(new MapPoint(x, site.Area.Center.Z).ToWorld(), 0.12f, 5.2f);
        }

        foreach (StationSite station in _layout.BayGroups)
        {
            // Vor einer Halle führen die Linien vom Tor bis kurz vor den Gehweg.
            Vector3 ahead = Vector3.Forward.Rotated(Vector3.Down, Mathf.DegToRad((float)station.BayHeading));
            bool alongX = Mathf.Abs(ahead.X) > 0.5f;
            Building hall = _layout.Buildings.SingleOrDefault(building => building.Id == station.HallId);
            foreach (string bay in station.Bays)
            {
                Vector3 place = _layout.Roads.PositionOf(bay).ToWorld();
                float start = -5.5f;
                float end = 5.5f;
                if (hall != null)
                {
                    RoadSegment driveway = _layout.Roads.Segments.First(segment => segment.FromId == bay || segment.ToId == bay);
                    start = (hall.Center.ToWorld() - place).Dot(ahead) + (float)(alongX ? hall.Width : hall.Depth) / 2 + 0.3f;
                    end = Mathf.Min(start + 12, (float)(_layout.Roads.LengthOf(driveway) - _layout.RoadWidth / 2) - GroundPlan.SidewalkWidth - 0.3f);
                }

                foreach (float side in new[] { -2.1f, 2.1f })
                    Mark(place + ahead * (start + end) / 2 + ahead.Cross(Vector3.Up) * side, alongX ? end - start : 0.14f, alongX ? 0.14f : end - start);
            }
        }
    }

    private void Mark(Vector3 center, float width, float depth) =>
        _surfaces.Floor(CityMaterials.Marking, center + Vector3.Up * MarkingTop, width, depth);

    private void Floor(Material material, MapArea area, float top, float margin) =>
        _surfaces.Floor(material, area.Center.ToWorld(top), (float)area.Width + margin * 2, (float)area.Depth + margin * 2);
}
