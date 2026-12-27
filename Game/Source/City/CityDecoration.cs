using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Verteilt Bäume, Büsche und Straßenmöbel. Gleicher Startwert ergibt immer dieselbe Stadt.</summary>
public sealed class CityDecoration
{
    private const int Seed = 112;
    private const float TreeSpacing = 15;
    private const float LampSpacing = 34;
    private const float ForestDepth = 190;
    private static readonly string[] Trees = { "Linde", "Ahorn", "Birke" };

    private readonly Random _random = new(Seed);
    private readonly Scatter _scatter = new();
    private readonly List<MapPoint> _trees = new();
    private readonly CityLayout _layout;
    private readonly GroundPlan _plan;

    private CityDecoration(CityLayout layout, GroundPlan plan)
    {
        _layout = layout;
        _plan = plan;
        var plants = GD.Load<PackedScene>("res://Assets/Stadt/pflanzen.glb").Instantiate();
        foreach (string tree in Trees)
            _scatter.Register(plants, tree, tree + "_Stamm", tree + "_Laub");
        _scatter.Register(plants, "Busch", "Busch_Laub");
        plants.Free();
        var furniture = GD.Load<PackedScene>("res://Assets/Stadt/moebel.glb").Instantiate();
        foreach (string name in new[] { "Laterne", "Hydrant", "Bank", "Muell", "Schild" })
            _scatter.Register(furniture, name, name);
        furniture.Free();
    }

    public static Node3D Build(CityLayout layout, GroundPlan plan)
    {
        var decoration = new CityDecoration(layout, plan);
        foreach (Hydrant hydrant in layout.Hydrants)
            decoration._scatter.Add("Hydrant", hydrant.Position.ToWorld(), decoration.AnyAngle());
        decoration.LineRoads();
        decoration.PlantGardens();
        decoration.PlantBuildings();
        decoration.PlantSurroundings();
        foreach (MapArea lot in plan.Lots)
            decoration._scatter.Add("Schild", new MapPoint(lot.West - 0.6, lot.Center.Z).ToWorld(), 0);
        return decoration._scatter.Build("Ausstattung");
    }

    private void LineRoads()
    {
        float half = (float)_layout.RoadWidth / 2;
        foreach (RoadSegment segment in _layout.Roads.Segments.Where(segment => !segment.IsDriveway))
        {
            Vector3 from = _layout.Roads.PositionOf(segment.FromId).ToWorld();
            Vector3 to = _layout.Roads.PositionOf(segment.ToId).ToWorld();
            Vector3 along = (to - from).Normalized();
            Vector3 across = along.Cross(Vector3.Up);
            float length = from.DistanceTo(to);
            foreach (float side in new[] { -1f, 1f })
            {
                for (float at = 14; at < length - 12; at += TreeSpacing)
                {
                    Vector3 place = from + along * at + across * side * (half + GroundPlan.SidewalkWidth + 1.1f);
                    if (_plan.IsFree(place.ToMap(), half + 3, 4))
                        PlantTree(place, "Linde", 0.72f, 0.88f);
                }
            }

            int lamp = 0;
            for (float at = 12; at < length - 9; at += LampSpacing)
            {
                float side = lamp++ % 2 == 0 ? 1 : -1;
                Vector3 place = from + along * at + across * side * (half + 0.55f);
                if (_plan.IsFree(place.ToMap(), half + 0.3f, 1))
                    _scatter.Add("Laterne", place, Mathf.Atan2(across.X * side, across.Z * side));
            }
        }
    }

    private void PlantGardens()
    {
        for (int i = 0; i < 900; i++)
        {
            var point = new MapPoint(
                Mathf.Lerp(_layout.Area.West, _layout.Area.East, _random.NextDouble()),
                Mathf.Lerp(_layout.Area.South, _layout.Area.North, _random.NextDouble()));
            if (_trees.Any(tree => tree.DistanceTo(point) < 8.5) || !_plan.IsFree(point, 12, 5))
                continue;

            if (_random.NextDouble() < 0.62)
                PlantTree(point.ToWorld(), Trees[_random.Next(Trees.Length)], 0.75f, 1.1f);
            else
                PlantBushes(point.ToWorld());
        }
    }

    private void PlantBuildings()
    {
        foreach (Building building in _layout.Buildings.Where(b => b.Kind is BuildingKind.House or BuildingKind.ApartmentBlock))
        {
            // Beete an den Giebeln, dort laufen keine Trupps entlang.
            foreach (double side in new[] { building.Area.West - 0.9, building.Area.East + 0.9 })
            {
                for (double z = building.Area.South + 1.2; z < building.Area.North - 0.8; z += 1.5)
                {
                    var point = new MapPoint(side, z);
                    if (_plan.Driveways.All(driveway => !GroundPlan.Contains(driveway, point, 0.8)))
                        _scatter.Add("Busch", point.ToWorld(), AnyAngle(), Range(0.55f, 0.85f));
                }
            }
        }

        foreach (Building shop in _layout.Buildings.Where(b => b.Kind == BuildingKind.Commercial))
        {
            foreach (double x in new[] { shop.Area.West + 3, shop.Area.East - 3 })
            {
                _scatter.Add("Bank", new MapPoint(x, shop.Area.South - 1.2).ToWorld(), 0);
                _scatter.Add("Muell", new MapPoint(x + 1.4, shop.Area.South - 1.0).ToWorld(), 0);
            }
        }
    }

    private void PlantSurroundings()
    {
        List<(Vector3 End, Vector3 Outward)> exits = StreetBuilder.MapExits(_layout).ToList();
        MapArea area = _layout.Area;
        for (int i = 0; i < 1500; i++)
        {
            var point = new MapPoint(
                area.West - ForestDepth + _random.NextDouble() * (area.Width + ForestDepth * 2),
                area.South - ForestDepth + _random.NextDouble() * (area.Depth + ForestDepth * 2));
            if (GroundPlan.Contains(area, point, 6))
                continue;

            Vector3 place = point.ToWorld();
            if (exits.Any(exit => (place - exit.End).Cross(exit.Outward).Length() < 14 && (place - exit.End).Dot(exit.Outward) > -2))
                continue;

            _scatter.Add(Trees[_random.Next(Trees.Length)], place, AnyAngle(), Range(0.95f, 1.4f));
        }
    }

    private void PlantTree(Vector3 place, string kind, float smallest, float largest)
    {
        _trees.Add(place.ToMap());
        _scatter.Add(kind, place, AnyAngle(), Range(smallest, largest));
    }

    private void PlantBushes(Vector3 place)
    {
        for (int i = 0; i < 3; i++)
            _scatter.Add("Busch", place + new Vector3(Range(-1.2f, 1.2f), 0, Range(-1.2f, 1.2f)), AnyAngle(), Range(0.7f, 1.2f));
    }

    private float AnyAngle() => Range(0, Mathf.Tau);

    private float Range(float from, float to) => Mathf.Lerp(from, to, _random.NextSingle());
}
