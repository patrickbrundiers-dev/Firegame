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
    /// <summary>Eigene Kollisionsebene: Stämme und Pfosten versperren Personen den Weg, fangen aber keine Mausklicks ab.</summary>
    public const uint ObstacleLayer = 4;

    private const int Seed = 112;
    private const float TreeSpacing = 15;
    private const float LampSpacing = 34;
    private const float ForestDepth = 190;
    private const float ShareInClearing = 0.3f;
    private static readonly (float Side, float Shift)[] LampPlaces = { (1, 0), (1, 5), (1, -5), (-1, 0), (-1, 5), (-1, -5), (1, 10), (-1, 10) };
    private static readonly string[] Trees = { "Linde", "Ahorn", "Birke" };

    private readonly Random _random = new(Seed);
    private readonly Scatter _scatter = new();
    private readonly List<MapPoint> _trees = new();
    private readonly List<Transform3D> _lamps = new();
    private readonly StaticBody3D _obstacles = new() { Name = "Hindernisse", CollisionLayer = ObstacleLayer, CollisionMask = 0 };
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

    /// <param name="solids">Bauwerke und Gewässer, um die Personen und Fahrzeuge herum müssen.</param>
    public static Node3D Build(CityLayout layout, GroundPlan plan, IEnumerable<MapArea> solids)
    {
        var decoration = new CityDecoration(layout, plan);
        foreach (MapArea solid in solids)
            decoration.Block(solid.Center.ToWorld(), (float)solid.Width, (float)solid.Depth);
        foreach (Hydrant hydrant in layout.Hydrants)
            decoration._scatter.Add("Hydrant", hydrant.Position.ToWorld(), decoration.AnyAngle());
        decoration.LineRoads();
        decoration.PlantGardens();
        decoration.PlantBuildings();
        decoration.PlantSurroundings();
        decoration.PlantForests();
        decoration.FurnishParks();
        foreach (MapArea lot in plan.PavedLots)
        {
            Vector3 place = new MapPoint(lot.West - 0.6, lot.Center.Z).ToWorld();
            decoration._scatter.Add("Schild", place, 0);
            decoration.Block(place, 0.15f, 0.15f);
        }

        Node3D root = decoration._scatter.Build("Ausstattung");
        root.AddChild(decoration._obstacles);
        root.AddChild(StreetLamps.Create(decoration._lamps));
        return root;
    }

    public static bool IsTree(string model) => Trees.Contains(model);

    /// <summary>Stämme, Pfosten und Bänke, denen auch Fahrzeuge ausweichen.</summary>
    public static IEnumerable<MapArea> ObstaclesIn(Node3D city) =>
        city.FindChild("Hindernisse", true, false).GetChildren().OfType<CollisionShape3D>()
            .Select(shape => (shape.Position, ((BoxShape3D)shape.Shape).Size))
            .Select(box => new MapArea(box.Position.ToMap(), box.Size.X, box.Size.Z));

    private void LineRoads()
    {
        foreach (MapPoint tree in _plan.IslandTrees)
            PlantTree(tree.ToWorld(), "Linde", 0.55f, 0.68f);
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
                float first = lamp++ % 2 == 0 ? 1 : -1;
                // Vor Einfahrten und Parkbuchten rückt die Laterne ein Stück weiter, notfalls auf die andere Seite.
                foreach ((float side, float shift) in LampPlaces)
                {
                    Vector3 place = from + along * Mathf.Min(at + shift, length - 9) + across * first * side * (half + 0.55f);
                    if (!_plan.IsFree(place.ToMap(), half + 0.3f, 1))
                        continue;

                    AddLamp(place, Mathf.Atan2(across.X * first * side, across.Z * first * side));
                    Block(place, 0.2f, 0.2f);
                    break;
                }
            }
        }
    }

    private void AddLamp(Vector3 place, float angle)
    {
        _scatter.Add("Laterne", place, angle);
        _lamps.Add(new Transform3D(new Basis(Vector3.Up, angle), place));
    }

    private void PlantGardens()
    {
        // Gleiche Dichte, egal wie groß die Stadt ist
        Plant(_layout.Area, (int)(_layout.Area.Width * _layout.Area.Depth / 170));
        foreach (GroundArea park in _layout.Grounds.Where(ground => ground.Kind == GroundKind.Park))
            Plant(park.Area, 260);
    }

    private void Plant(MapArea area, int attempts)
    {
        for (int i = 0; i < attempts; i++)
        {
            var point = new MapPoint(Mathf.Lerp(area.West, area.East, _random.NextDouble()), Mathf.Lerp(area.South, area.North, _random.NextDouble()));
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
                Vector3 bench = new MapPoint(x, shop.Area.South - 1.2).ToWorld();
                Vector3 bin = new MapPoint(x + 1.4, shop.Area.South - 1.0).ToWorld();
                _scatter.Add("Bank", bench, 0);
                _scatter.Add("Muell", bin, 0);
                Block(bench, 1.7f, 0.5f);
                Block(bin, 0.5f, 0.5f);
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
            if (GroundPlan.Contains(area, point, 6)
                || _layout.Grounds.Any(ground => ground.CrossesMap && point.Z > ground.Area.South - 5 && point.Z < ground.Area.North + 5))
                continue;

            Vector3 place = point.ToWorld();
            if (exits.Any(exit => (place - exit.End).Cross(exit.Outward).Length() < 14 && (place - exit.End).Dot(exit.Outward) > -2))
                continue;

            _scatter.Add(Trees[_random.Next(Trees.Length)], place, AnyAngle(), Range(0.95f, 1.4f));
        }
    }

    private void PlantForests()
    {
        const double spacing = 6.5;
        foreach (MapArea forest in _layout.Grounds.Where(ground => ground.Kind == GroundKind.Forest).Select(ground => ground.Area))
        {
            MapArea? clearing = _plan.ClearingIn(forest);
            for (double x = forest.West + 2; x < forest.East - 1; x += spacing)
            {
                for (double z = forest.South + 2; z < forest.North - 1; z += spacing)
                {
                    var place = new MapPoint(x + Range(0, 3.6f), z + Range(0, 3.6f));
                    if (clearing is { } open && GroundPlan.Contains(open, place, 1.5))
                    {
                        // Hier stehen nur einzelne Bäume, damit die Trupps durchkommen und zu sehen sind.
                        if (_random.NextSingle() > ShareInClearing)
                            continue;
                        Block(place.ToWorld(), 0.5f, 0.5f);
                    }

                    _scatter.Add(Trees[_random.Next(Trees.Length)], place.ToWorld(), AnyAngle(), Range(0.95f, 1.45f));
                }
            }
        }
    }

    private void FurnishParks()
    {
        foreach (GroundArea park in _layout.Grounds.Where(ground => ground.Kind == GroundKind.Park))
        {
            foreach (MapArea path in _plan.Paths.Where(path => GroundPlan.Contains(park.Area, path.Center, 0)))
            {
                bool alongX = path.Width > path.Depth;
                double length = Math.Max(path.Width, path.Depth);
                for (double at = 9 - length / 2; at < length / 2 - 6; at += 19)
                {
                    MapPoint bench = alongX ? new MapPoint(path.Center.X + at, path.North + 0.7) : new MapPoint(path.East + 0.7, path.Center.Z + at);
                    MapPoint lamp = alongX ? new MapPoint(bench.X + 5, path.South - 0.5) : new MapPoint(path.West - 0.5, bench.Z + 5);
                    float angle = alongX ? 0 : Mathf.Pi / 2;
                    _scatter.Add("Bank", bench.ToWorld(), angle);
                    AddLamp(lamp.ToWorld(), alongX ? Mathf.Pi : -Mathf.Pi / 2);
                    Block(bench.ToWorld(), alongX ? 1.7f : 0.5f, alongX ? 0.5f : 1.7f);
                    Block(lamp.ToWorld(), 0.2f, 0.2f);
                }
            }
        }
    }

    private void PlantTree(Vector3 place, string kind, float smallest, float largest)
    {
        _trees.Add(place.ToMap());
        Block(place, 0.4f, 0.4f);
        _scatter.Add(kind, place, AnyAngle(), Range(smallest, largest));
    }

    private void PlantBushes(Vector3 place)
    {
        for (int i = 0; i < 3; i++)
            _scatter.Add("Busch", place + new Vector3(Range(-1.2f, 1.2f), 0, Range(-1.2f, 1.2f)), AnyAngle(), Range(0.7f, 1.2f));
    }

    private void Block(Vector3 place, float width, float depth)
    {
        const float height = 2;
        _obstacles.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(width, height, depth) }, Position = place + Vector3.Up * height / 2 });
    }

    private float AnyAngle() => Range(0, Mathf.Tau);

    private float Range(float from, float to) => Mathf.Lerp(from, to, _random.NextSingle());
}
