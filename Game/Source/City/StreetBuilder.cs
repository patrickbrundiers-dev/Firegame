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
    /// <summary>Straßen am Kartenrand laufen sichtbar so weit weiter.</summary>
    private const float Extension = 260;

    private const float PathTop = 0.012f;
    private const float SidewalkTop = 0.022f;
    private const float CurbTop = 0.034f;
    private const float RoadTop = 0.046f;
    private const float CrossRoadTop = 0.056f;
    private const float MarkingTop = 0.068f;
    private const float CurbWidth = 0.22f;
    private const float DashLength = 3f;
    private const float DashSpacing = 8f;
    private const float StripeWidth = 0.5f;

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
        foreach (RoadSegment segment in layout.Roads.Segments.Where(segment => !segment.IsDriveway))
            builder.AddRoad(segment);
        builder.AddPavedAreas();
        builder.AddCrossings();
        MeshInstance3D mesh = builder._surfaces.Build("Strassen");
        mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        return mesh;
    }

    /// <summary>Straßenenden am Kartenrand samt Richtung nach außen.</summary>
    public static IEnumerable<(Vector3 End, Vector3 Outward)> MapExits(CityLayout layout)
    {
        IEnumerable<string> ends = layout.Roads.Segments.Where(segment => !segment.IsDriveway)
            .SelectMany(segment => new[] { segment.FromId, segment.ToId });
        foreach (string id in ends.GroupBy(id => id).Where(group => group.Count() == 1).Select(group => group.Key))
        {
            MapPoint point = layout.Roads.PositionOf(id);
            if (GroundPlan.Contains(layout.Area, point, -12))
                continue;

            RoadSegment segment = layout.Roads.Segments.First(s => s.FromId == id || s.ToId == id);
            MapPoint inner = layout.Roads.PositionOf(segment.FromId == id ? segment.ToId : segment.FromId);
            yield return (point.ToWorld(), (point.ToWorld() - inner.ToWorld()).Normalized());
        }
    }

    private void AddRoad(RoadSegment segment)
    {
        Vector3 from = _layout.Roads.PositionOf(segment.FromId).ToWorld();
        Vector3 to = _layout.Roads.PositionOf(segment.ToId).ToWorld();
        foreach ((Vector3 end, Vector3 outward) in MapExits(_layout))
        {
            if (end.IsEqualApprox(from)) from += outward * Extension;
            if (end.IsEqualApprox(to)) to += outward * Extension;
        }

        var width = (float)_layout.RoadWidth;
        Vector3 center = (from + to) / 2;
        float length = from.DistanceTo(to);
        bool alongX = Math.Abs(to.X - from.X) > Math.Abs(to.Z - from.Z);
        void Layer(Material material, float top, float extra)
        {
            float across = width + extra;
            _surfaces.Floor(material, center + Vector3.Up * top, alongX ? length + across : across, alongX ? across : length + across);
        }

        Layer(CityMaterials.Paving, SidewalkTop + (alongX ? 0.003f : 0), GroundPlan.SidewalkWidth * 2);
        Layer(CityMaterials.Curb, CurbTop + (alongX ? 0.003f : 0), CurbWidth * 2);
        Layer(CityMaterials.Asphalt, alongX ? CrossRoadTop : RoadTop, 0);

        Vector3 direction = (to - from).Normalized();
        for (float at = width * 1.2f; at <= length - width * 1.2f; at += DashSpacing)
            Mark(from + direction * at, alongX ? DashLength : 0.16f, alongX ? 0.16f : DashLength);
    }

    private void AddPavedAreas()
    {
        foreach (MapArea lot in _plan.Lots)
        {
            Floor(CityMaterials.Curb, lot, SidewalkTop + 0.006f, 0.2f);
            Floor(CityMaterials.Lot, lot, CurbTop + 0.008f, 0);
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
        foreach (MapLocation site in _layout.IncidentSites.Where(site => site.BuildingId == null && !_plan.IsPaved(site)))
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

    private void AddCrossings()
    {
        foreach (string id in _layout.Roads.Segments.Where(segment => !segment.IsDriveway)
            .SelectMany(segment => new[] { segment.FromId, segment.ToId }).Distinct())
        {
            Vector3 node = _layout.Roads.PositionOf(id).ToWorld();
            List<Vector3> arms = _layout.Roads.Segments
                .Where(segment => !segment.IsDriveway && (segment.FromId == id || segment.ToId == id))
                .Select(segment => (_layout.Roads.PositionOf(segment.FromId == id ? segment.ToId : segment.FromId).ToWorld() - node).Normalized())
                .ToList();
            if (arms.Count < 3)
                continue;

            foreach (Vector3 arm in arms)
                AddZebra(node, arm);
        }
    }

    private void AddZebra(Vector3 node, Vector3 arm)
    {
        var width = (float)_layout.RoadWidth;
        Vector3 across = arm.Cross(Vector3.Up);
        bool alongX = Math.Abs(arm.X) > 0.5f;
        Vector3 center = node + arm * (width / 2 + 3.2f);
        for (float at = -width / 2 + 0.75f; at < width / 2; at += StripeWidth * 2)
            Mark(center + across * at, alongX ? 3 : StripeWidth, alongX ? StripeWidth : 3);
        // Haltlinie auf der Spur, die zur Kreuzung führt (Rechtsverkehr)
        Vector3 stop = node + arm * (width / 2 + 5.8f) - across * (width / 4);
        Mark(stop, alongX ? 0.4f : width / 2 - 0.4f, alongX ? width / 2 - 0.4f : 0.4f);
    }

    private void Mark(Vector3 center, float width, float depth) =>
        _surfaces.Floor(CityMaterials.Marking, center + Vector3.Up * MarkingTop, width, depth);

    private void Floor(Material material, MapArea area, float top, float margin) =>
        _surfaces.Floor(material, area.Center.ToWorld(top), (float)area.Width + margin * 2, (float)area.Depth + margin * 2);
}
