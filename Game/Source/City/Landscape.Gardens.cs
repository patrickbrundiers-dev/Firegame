using System;
using System.Linq;
using FireCommand.Domain.World;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Gärten, Kleingärten und die Tankstelle.</summary>
public sealed partial class Landscape
{
    private const float HedgeHeight = 1.3f;

    /// <summary>Garten hinter einem Haus. Zum Haus hin bleibt er offen, damit niemand eingesperrt wird.</summary>
    private void AddGarden(MapArea garden, bool houseIsSouth)
    {
        _plan.Reserve(garden);
        double far = houseIsSouth ? garden.North : garden.South;
        double towards = houseIsSouth ? -1 : 1;
        bool isFence = _random.Next(3) == 0;
        AddBoundary(garden.Center.X, far, garden.Width, true, isFence);
        AddBoundary(garden.West, garden.Center.Z + towards * -0.8, garden.Depth - 1.6, false, isFence);

        // Terrasse mit Tisch und Bänken
        double near = houseIsSouth ? garden.South : garden.North;
        double terrace = garden.Center.X - garden.Width / 4 + 0.6;
        Floor(CityMaterials.Paving, terrace - 2.2, terrace + 2.2, Math.Min(near, near - towards * 3.4), Math.Max(near, near - towards * 3.4), GroundTop);
        Box(CityMaterials.Door, terrace, near - towards * 1.9, 0.72f, 1.6, 0.8, 0.06f);
        foreach (double side in new[] { -0.75, 0.75 })
            Box(CityMaterials.Door, terrace, near - towards * 1.9 + side, 0.42f, 1.6, 0.3, 0.06f);

        double x = garden.East - 2.4;
        double z = far + towards * 2.6;
        switch (_random.Next(5))
        {
            case 0:
                AddShed(x, z);
                break;
            case 1:
                AddPool(x - 1, z + towards * 0.8);
                break;
            case 2:
                AddTrampoline(x, z);
                break;
            case 3:
                AddBeds(garden.Center.X, z, Math.Min(garden.Width - 3, 7));
                break;
            default:
                AddShed(x, z);
                AddBeds(garden.West + 3, z, 3.4);
                break;
        }

        if (garden.Depth > 11)
        {
            double tree = garden.West + 2.6;
            double at = garden.Center.Z + towards * -1;
            if (_random.Next(2) == 0)
                AddSwing(tree + 1, at);
        }
    }

    private void AddBoundary(double x, double z, double length, bool alongX, bool isFence)
    {
        double width = alongX ? length : 0.7;
        double depth = alongX ? 0.7 : length;
        if (isFence)
        {
            Box(CityMaterials.Door, x, z, 0.65f, alongX ? length : 0.05, alongX ? 0.05 : length, 0.8f);
            int posts = Math.Max(2, (int)(length / 2.2));
            for (int i = 0; i <= posts; i++)
            {
                double at = (i / (double)posts - 0.5) * length;
                Box(CityMaterials.Door, alongX ? x + at : x, alongX ? z : z + at, 0.6f, 0.1, 0.1, 1.2f);
            }
        }
        else
        {
            Box(CityMaterials.Hedge, x, z, HedgeHeight / 2, width, depth, HedgeHeight);
        }

        _solids.Add(new MapArea(new MapPoint(x, z), alongX ? length : 0.5, alongX ? 0.5 : length));
    }

    private void AddShed(double x, double z)
    {
        Box(CityMaterials.Door, x, z, 1.05f, 2.8, 2.2, 2.1f);
        Box(CityMaterials.Anthracite, x, z, 2.2f, 3.2, 2.6, 0.14f);
        Box(CityMaterials.White, x, z - 1.12, 0.95f, 0.9, 0.05, 1.8f);
        _solids.Add(new MapArea(new MapPoint(x, z), 2.8, 2.2));
    }

    private void AddPool(double x, double z)
    {
        Floor(CityMaterials.Curb, x - 2.7, x + 2.7, z - 1.9, z + 1.9, GroundTop);
        Floor(CityMaterials.PoolWater, x - 2.2, x + 2.2, z - 1.4, z + 1.4, MarkingTop);
        _solids.Add(new MapArea(new MapPoint(x, z), 4.4, 2.8));
    }

    private void AddTrampoline(double x, double z)
    {
        _surfaces.Lathe(CityMaterials.Dark, At(x, z, 0), Vector3.Up, 16, false, new Vector2(1.6f, 0.75f), new Vector2(0.01f, 0.75f));
        _surfaces.Ring(CityMaterials.PoliceBlue, At(x, z, 0.75f), Vector3.Up, 1.7f, 0.12f);
        for (int i = 0; i < 6; i++)
            Box(CityMaterials.Metal, x + Math.Cos(i * Math.Tau / 6) * 1.7, z + Math.Sin(i * Math.Tau / 6) * 1.7, 1.1f, 0.07, 0.07, 2.2f);
        _solids.Add(new MapArea(new MapPoint(x, z), 3.4, 3.4));
    }

    private void AddSwing(double x, double z)
    {
        Box(CityMaterials.Door, x, z, 2.1f, 2.6, 0.1, 0.1f);
        foreach (double side in new[] { -1.3, 1.3 })
            Box(CityMaterials.Door, x + side, z, 1.05f, 0.1, 0.1, 2.1f);
        foreach (double side in new[] { -0.55, -0.15, 0.35, 0.75 })
            Box(CityMaterials.Metal, x + side, z, 1.3f, 0.03, 0.03, 1.6f);
        Box(CityMaterials.Red, x - 0.35, z, 0.5f, 0.5, 0.25, 0.05f);
        Box(CityMaterials.Red, x + 0.55, z, 0.5f, 0.5, 0.25, 0.05f);
    }

    /// <summary>Gemüsebeete in Reihen.</summary>
    private void AddBeds(double x, double z, double width)
    {
        foreach (double row in new[] { -0.8, 0.8 })
        {
            Floor(CityMaterials.Soil, x - width / 2, x + width / 2, z + row - 0.55, z + row + 0.55, GroundTop);
            for (double at = -width / 2 + 0.4; at < width / 2; at += 0.65)
                Box(CityMaterials.Hedge, x + at, z + row, 0.14f, 0.32, 0.4, 0.28f);
        }
    }

    /// <summary>Kleingartenanlage: ein Weg in der Mitte, links und rechts Parzellen mit Laube.</summary>
    private void AddAllotments(MapArea area)
    {
        const double path = 2.4;
        Floor(CityMaterials.Gravel, area.West, area.East, area.Center.Z - path / 2, area.Center.Z + path / 2, GroundTop);
        int plots = (int)(area.Width / 13);
        double width = area.Width / plots;
        double depth = (area.Depth - path) / 2;
        for (int i = 0; i < plots; i++)
        {
            foreach (int side in new[] { -1, 1 })
            {
                double x = area.West + (i + 0.5) * width;
                double z = area.Center.Z + side * (path / 2 + depth / 2);
                AddBoundary(area.West + i * width + 0.4, z, depth - 1, false, false);
                AddBoundary(x, z + side * depth / 2, width, true, false);
                double hut = z + side * depth * 0.2;
                Material wall = (i + side + 3) % 3 == 0 ? CityMaterials.White : (i + side + 3) % 3 == 1 ? CityMaterials.Door : CityMaterials.Awning(1);
                Box(wall, x + 2.4, hut, 1.2f, 4.2, 3.4, 2.4f);
                foreach (float slope in new[] { -1f, 1f })
                {
                    Vector3 up = new Vector3(0, 1, slope * 0.5f).Normalized();
                    _surfaces.Box(CityMaterials.Roof(i + side + 2), At(x + 2.4, hut, 2.85f) + Vector3.Back * slope * 0.95f, Vector3.Right, up.Cross(Vector3.Right).Cross(Vector3.Right) * -1, new Vector3(4.8f, 0.1f, 2.3f));
                }

                Box(CityMaterials.Dark, x + 2.4, hut - side * 1.72, 1.4f, 1.0, 0.05, 0.9f);
                _solids.Add(new MapArea(new MapPoint(x + 2.4, hut), 4.2, 3.4));
                AddBeds(x - 2.6, z - side * depth * 0.12, 4.4);
                if ((i + side) % 3 == 0)
                    AddBeds(x + 2.2, z - side * depth * 0.28, 3.6);
            }
        }

        AddBoundary(area.East, area.Center.Z + path / 2 + depth / 2, depth - 1, false, false);
        AddBoundary(area.East, area.Center.Z - path / 2 - depth / 2, depth - 1, false, false);
    }

    /// <summary>Zapfsäulen unter einem Flachdach, Einfahrt von der Straße im Süden.</summary>
    private void AddFuelStation(MapArea area)
    {
        Floor(CityMaterials.Lot, area.West, area.East, area.South - 4, area.North, GroundTop);
        _plan.Reserve(new MapArea(new MapPoint(area.Center.X, area.Center.Z - 2), area.Width, area.Depth + 4));
        const float height = 5;
        double z = area.Center.Z + 1;
        Box(CityMaterials.White, area.Center.X, z, height, 17, 10, 0.7f);
        Box(CityMaterials.Awning(1), area.Center.X, z, height, 17.1, 10.1, 0.35f);
        foreach (double x in new[] { -4.5, 4.5 })
        {
            Box(CityMaterials.Curb, area.Center.X + x, z, 0.09f, 1.2, 7, 0.18f);
            foreach (double pump in new[] { -2.0, 2 })
            {
                Box(CityMaterials.White, area.Center.X + x, z + pump, 1.0f, 0.6, 0.9, 1.7f);
                Box(CityMaterials.Dark, area.Center.X + x, z + pump, 1.4f, 0.64, 0.6, 0.5f);
            }

            Box(CityMaterials.Metal, area.Center.X + x, z, height / 2, 0.35, 0.35, height);
            _solids.Add(new MapArea(new MapPoint(area.Center.X + x, z), 1.2, 7));
        }

        // Preistafel an der Straße
        double sign = area.West + 1.5;
        Box(CityMaterials.Awning(1), sign, area.South + 0.5, 3, 1.8, 0.35, 6);
        for (int i = 0; i < 3; i++)
            Box(CityMaterials.Dark, sign, area.South + 0.5, 2.2f + i * 1.1f, 1.5, 0.4, 0.8f);
        _solids.Add(new MapArea(new MapPoint(sign, area.South + 0.5), 1.8, 0.4));
    }
}
