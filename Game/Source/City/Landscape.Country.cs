using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Felder, Wald, Bauernhöfe und der Alarmparkplatz im Umland.</summary>
public sealed partial class Landscape
{
    private const float BaleRadius = 0.75f;
    private int _fieldCount;

    /// <summary>Benachbarte Äcker wechseln zwischen Getreide, Stoppeln mit Strohballen, Rüben und frisch gepflügter Erde.</summary>
    private void AddField(MapArea area)
    {
        int crop = _fieldCount++ % 4;
        (Material ground, Material row, double spacing, double width, float height) = crop switch
        {
            0 => (CityMaterials.Wheat, CityMaterials.WheatRow, 2.6, 2.2, 0.55f),
            1 => (CityMaterials.Stubble, CityMaterials.Wheat, 3.2, 0.5, 0.06f),
            2 => (CityMaterials.Soil, CityMaterials.Pitch, 1.6, 0.8, 0.28f),
            _ => (CityMaterials.Soil, CityMaterials.Furrow, 1.3, 0.6, 0.14f)
        };
        Floor(ground, area, GroundTop);
        bool alongX = area.Width > area.Depth;
        double across = alongX ? area.Depth : area.Width;
        int rows = (int)((across - 1) / spacing);
        for (int i = 0; i < rows; i++)
        {
            double at = (i - (rows - 1) / 2.0) * spacing;
            // Alle paar Bahnen bleibt eine Fahrgasse für den Traktor frei.
            if (crop is 0 or 2 && i % 8 == 4)
                continue;
            double line = (alongX ? area.Center.Z : area.Center.X) + at;
            foreach ((double from, double to) in FreePartsOf(area, alongX, line, width / 2))
            {
                if (alongX)
                    Box(row, (from + to) / 2, line, height / 2, to - from, width, height);
                else
                    Box(row, line, (from + to) / 2, height / 2, width, to - from, height);
            }
        }

        if (crop != 1)
            return;

        for (double x = area.West + 9; x < area.East - 6; x += 17)
        {
            for (double z = area.South + 8; z < area.North - 6; z += 15)
            {
                var place = new MapPoint(x + _random.NextDouble() * 5, z + _random.NextDouble() * 5);
                if (!_plan.Lots.Any(lot => GroundPlan.Contains(lot, place, 2)))
                    AddBale(place.X, place.Z, BaleRadius);
            }
        }
    }

    /// <summary>Teile einer Bahn, die nicht unter dem Platz eines Einsatzorts liegen.</summary>
    private List<(double From, double To)> FreePartsOf(MapArea field, bool alongX, double line, double halfWidth)
    {
        const double headland = 1.2;
        const double shortest = 1.5;
        double start = (alongX ? field.West : field.South) + 1;
        double end = (alongX ? field.East : field.North) - 1;
        var parts = new List<(double, double)>();
        IEnumerable<(double From, double To)> gaps = _plan.Lots
            .Where(lot => alongX
                ? line + halfWidth > lot.South - headland && line - halfWidth < lot.North + headland
                : line + halfWidth > lot.West - headland && line - halfWidth < lot.East + headland)
            .Select(lot => alongX ? (lot.West - headland, lot.East + headland) : (lot.South - headland, lot.North + headland))
            .OrderBy(gap => gap.Item1);
        foreach ((double from, double to) in gaps)
        {
            if (Math.Min(from, end) - start > shortest)
                parts.Add((start, Math.Min(from, end)));
            start = Math.Max(start, to);
        }

        if (end - start > shortest)
            parts.Add((start, end));
        return parts;
    }

    /// <summary>Liegender Rundballen.</summary>
    private void AddBale(double x, double z, float y)
    {
        const float length = 1.3f;
        var axis = Vector3.Right.Rotated(Vector3.Up, (float)_random.NextDouble() * 0.6f);
        _surfaces.Lathe(CityMaterials.Wheat, At(x, z, y) - axis * length / 2, axis, 14, false,
            new Vector2(0.001f, 0), new Vector2(BaleRadius, 0), new Vector2(BaleRadius, length), new Vector2(0.001f, length));
        _solids.Add(new MapArea(new MapPoint(x, z), 1.5, 1.5));
    }

    /// <summary>Gepflasterter Hof mit Hochsilo, Ballenstapel und Anhänger.</summary>
    private void AddFarmyard(MapArea area)
    {
        Floor(CityMaterials.Cobbles, area, GroundTop);
        double x = area.West + 3;
        double z = area.North - 3.2;
        const float height = 11;
        _surfaces.Lathe(CityMaterials.Metal, At(x, z, 0), Vector3.Up, 20, false,
            new Vector2(2, 0), new Vector2(2, height), new Vector2(1.2f, height + 0.9f), new Vector2(0.01f, height + 1.2f));
        for (float y = 1.5f; y < height; y += 1.5f)
            _surfaces.Lathe(CityMaterials.Curb, At(x, z, y), Vector3.Up, 20, false, new Vector2(2.04f, 0), new Vector2(2.04f, 0.12f));
        Box(CityMaterials.Anthracite, x + 2.1, z, height / 2, 0.12, 0.5, height);
        _solids.Add(new MapArea(new MapPoint(x, z), 4, 4));

        double stack = area.West + 2.2;
        for (int i = 0; i < 3; i++)
        {
            for (int level = 0; level < 3 - i; level++)
                AddBale(stack, area.South + 2 + (i + level * 0.5) * 1.55, BaleRadius + level * 1.3f);
        }

        // Anhänger mit Bordwänden
        double trailer = area.East - 3.4;
        double at = area.South + 3;
        Box(CityMaterials.ShutterGreen, trailer, at, 1.0f, 4.6, 2.2, 0.15f);
        foreach (double side in new[] { -1.1, 1.1 })
            Box(CityMaterials.ShutterGreen, trailer, at + side, 1.4f, 4.6, 0.08, 0.7f);
        foreach (double end in new[] { -2.3, 2.3 })
            Box(CityMaterials.ShutterGreen, trailer + end, at, 1.4f, 0.08, 2.2, 0.7f);
        Box(CityMaterials.WheatRow, trailer, at, 1.45f, 4.4, 2, 0.75f);
        foreach (double wheel in new[] { -1.4, 1.4 })
            Box(CityMaterials.Dark, trailer + wheel, at, 0.45f, 0.9, 2.3, 0.9f);
        _solids.Add(new MapArea(new MapPoint(trailer, at), 4.8, 2.4));
    }

    /// <summary>Maibaum mit zwei Kränzen und Bänken ringsum.</summary>
    private void AddMaypole(double x, double z)
    {
        const float height = 13;
        for (int i = 0; i < 13; i++)
            _surfaces.Lathe(i % 2 == 0 ? CityMaterials.White : CityMaterials.ShutterGreen, At(x, z, i * height / 13), Vector3.Up, 10, false,
                new Vector2(0.14f, 0), new Vector2(0.14f, height / 13));
        _surfaces.Ring(CityMaterials.Hedge, At(x, z, height - 1.6f), Vector3.Up, 0.9f, 0.16f);
        _surfaces.Ring(CityMaterials.Hedge, At(x, z, height - 3.4f), Vector3.Up, 1.4f, 0.18f);
        _surfaces.Lathe(CityMaterials.Hedge, At(x, z, height), Vector3.Up, 8, false, new Vector2(0.7f, 0), new Vector2(0.01f, 1.8f));
        Box(CityMaterials.Sandstone, x, z, 0.25f, 1.6, 1.6, 0.5f);
        _solids.Add(new MapArea(new MapPoint(x, z), 1.6, 1.6));
        foreach (double side in new[] { -3.2, 3.2 })
        {
            Box(CityMaterials.Door, x + side, z, 0.45f, 0.45, 2, 0.08f);
            foreach (double foot in new[] { -0.7, 0.7 })
                Box(CityMaterials.Anthracite, x + side, z + foot, 0.2f, 0.4, 0.08, 0.4f);
            _solids.Add(new MapArea(new MapPoint(x + side, z), 0.5, 2));
        }
    }

    /// <summary>Leere Stellplätze mit Zufahrt. Die Autos kommen erst bei Alarm, siehe <see cref="AlarmParkingPlan"/>.</summary>
    private void AddAlarmParking(MapArea area)
    {
        double road = _layout.Roads.Segments.Where(segment => !segment.IsDriveway)
            .Select(segment => (From: _layout.Roads.PositionOf(segment.FromId), To: _layout.Roads.PositionOf(segment.ToId)))
            .Where(ends => Math.Abs(ends.From.Z - ends.To.Z) < 0.1 && Math.Min(ends.From.X, ends.To.X) <= area.Center.X && Math.Max(ends.From.X, ends.To.X) >= area.Center.X)
            .Select(ends => ends.From.Z).MinBy(z => Math.Abs(z - area.Center.Z));
        Floor(CityMaterials.Curb, area.West - 0.2, area.East + 0.2, area.South - 0.2, area.North + 0.2, GroundTop - 0.004f);
        Floor(CityMaterials.Lot, area, GroundTop + 0.006f);
        Floor(CityMaterials.Lot, area.Center.X - 4, area.Center.X + 4, area.North, road - _layout.RoadWidth / 2 + 0.5, GroundTop + 0.03f);
        foreach (MapPoint place in AlarmParkingPlan.Places(area))
        {
            foreach (double side in new[] { -AlarmParkingPlan.Spacing / 2, AlarmParkingPlan.Spacing / 2 })
                Line(place.X, place.Z + side, AlarmParkingPlan.BayDepth, 0.12);
        }

        // Schild an der Einfahrt
        double sign = area.Center.X + 5.6;
        Box(CityMaterials.Metal, sign, area.North - 0.6, 1.3f, 0.1, 0.1, 2.6f);
        Box(CityMaterials.Red, sign, area.North - 0.6, 2.4f, 1.5, 0.08, 0.7f);
        Box(CityMaterials.White, sign, area.North - 0.55, 2.4f, 1.2, 0.08, 0.14f);
        _solids.Add(new MapArea(new MapPoint(sign, area.North - 0.6), 0.2, 0.2));
    }
}
