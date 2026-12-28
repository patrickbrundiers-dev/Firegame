using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Navigation;

/// <summary>
/// Begehbare Fläche für Personen, berechnet aus der Kollisionsgeometrie der Stadt und den stehenden Fahrzeugen.
/// Die Stadt ist in Kacheln geteilt, damit ein parkendes Fahrzeug nur seine Umgebung neu berechnen lässt.
/// Die Berechnung läuft im Hintergrund. Bis sie fertig ist, gilt die vorherige Fläche.
/// </summary>
public partial class WalkableArea : Node3D
{
    private const double TileSize = 60;
    private const int FramesUntilMapUpdated = 3;
    private const ulong TimeoutMilliseconds = 20_000;

    // Die Voreinstellung bricht nach 4096 Flächen ab. Das reicht nicht bis ans andere Ende der Stadt.
    private const int MaxSearchedPolygons = 100_000;

    private readonly List<WalkableTile> _tiles = new();

    public override void _Ready() => ConnectInBackground(true);

    /// <summary>
    /// Verknüpft geänderte Kacheln nebenbei, damit kein Bild darauf wartet. Ohne Bildschirm läuft die Spielzeit schneller als
    /// die Uhr und das Ergebnis käme in Tests zu spät, dort wird deshalb immer gewartet.
    /// </summary>
    private void ConnectInBackground(bool on) =>
        NavigationServer3D.MapSetUseAsyncIterations(GetWorld3D().NavigationMap, on && DisplayServer.GetName() != "headless");

    /// <returns>Weg über die begehbare Fläche. Ist das Ziel unerreichbar, endet er am nächstgelegenen Punkt.</returns>
    public static Vector3[] PathBetween(Rid map, Vector3 from, Vector3 to)
    {
        using var query = new NavigationPathQueryParameters3D
        {
            Map = map,
            StartPosition = from,
            TargetPosition = to,
            PathSearchMaxPolygons = MaxSearchedPolygons
        };
        using var result = new NavigationPathQueryResult3D();
        NavigationServer3D.QueryPath(query, result);
        return result.Path;
    }

    /// <returns>Nächster begehbarer Platz am Boden oder null, wenn im Umkreis nur Dächer sind.</returns>
    public static Vector3? GroundNear(Rid map, Vector3 place)
    {
        const float farthest = 5;
        const float highest = 0.6f;
        const int directions = 12;
        for (float distance = 0.5f; distance <= farthest; distance += 0.5f)
        {
            for (int i = 0; i < directions; i++)
            {
                Vector3 sample = place + Vector3.Right.Rotated(Vector3.Up, i * Mathf.Tau / directions) * distance;
                Vector3 closest = NavigationServer3D.MapGetClosestPoint(map, sample);
                if (closest.Y - place.Y < highest)
                    return closest;
            }
        }

        return null;
    }

    /// <summary>Berechnet die Fläche neu. <paramref name="source"/> muss bereits im Szenenbaum sein.</summary>
    public void Build(Node3D source, MapArea area)
    {
        var geometry = new NavigationMeshSourceGeometryData3D();
        NavigationServer3D.ParseSourceGeometryData(WalkableTile.CreateMesh(), geometry, source);
        if (_tiles.Count == 0)
            CreateTiles(area);
        _tiles.ForEach(tile => tile.SetCity(geometry));
    }

    /// <summary>Ersetzt die Hindernisse.</summary>
    /// <param name="outlines">Grundflächen als Eckpunkte in Weltkoordinaten.</param>
    public void SetObstacles(IEnumerable<Vector3[]> outlines)
    {
        List<Vector3[]> all = outlines.ToList();
        _tiles.ForEach(tile => tile.SetObstacles(all));
    }

    /// <summary>Wartet, bis alle Änderungen berechnet und von der Wegsuche übernommen sind.</summary>
    public async Task WaitUntilReady()
    {
        ulong start = Time.GetTicksMsec();
        while (_tiles.Any(tile => !tile.IsReady))
        {
            if (Time.GetTicksMsec() - start > TimeoutMilliseconds)
                throw new TimeoutException("Die begehbare Fläche wurde nicht rechtzeitig bereit.");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // Wer darauf wartet, braucht das Ergebnis sofort und nicht erst nach der Berechnung im Hintergrund.
        ConnectInBackground(false);
        for (int i = 0; i < FramesUntilMapUpdated; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        ConnectInBackground(true);
    }

    private void CreateTiles(MapArea area)
    {
        for (double west = area.West; west < area.East; west += TileSize)
        {
            for (double south = area.South; south < area.North; south += TileSize)
            {
                double width = Math.Min(TileSize, area.East - west);
                double depth = Math.Min(TileSize, area.North - south);
                var tile = new WalkableTile(new MapArea(new MapPoint(west + width / 2, south + depth / 2), width, depth));
                _tiles.Add(tile);
                AddChild(tile);
            }
        }
    }
}

/// <summary>
/// Rechteckiger Ausschnitt der begehbaren Fläche. Nachbarkacheln verbindet die Wegsuche an den Kanten. Dafür vergleicht
/// Godot jede offene Kante der Karte mit jeder anderen. Nur die Flächen am Kachelrand nehmen deshalb daran teil,
/// sonst stünde das Spiel bei jedem anhaltenden Fahrzeug für Sekunden still.
/// </summary>
public partial class WalkableTile : NavigationRegion3D
{
    private const float ObstacleHeight = 3f;
    private const float Cell = 0.25f;

    /// <summary>Überlappung beim Berechnen, damit die Kachelgrenze selbst nicht als Hindernis gilt.</summary>
    private const float Border = 1.5f;

    /// <summary>Flächen im Inneren der Kachel. Sie hängen über gemeinsame Eckpunkte an denen am Rand.</summary>
    private readonly NavigationRegion3D _inside = new() { Name = "Innen", UseEdgeConnections = false };

    private NavigationMeshSourceGeometryData3D _city;
    private readonly Aabb _bounds;
    private List<Vector3[]> _obstacles = new();
    private bool _isBaking;
    private bool _isOutdated;

    // Godot verlangt einen Konstruktor ohne Parameter.
    public WalkableTile()
    {
    }

    public WalkableTile(MapArea area)
    {
        Vector3 corner = new MapPoint(area.West, area.North).ToWorld(-1);
        _bounds = new Aabb(corner, new Vector3((float)area.Width, 30, (float)area.Depth)).Grow(Border);
    }

    public override void _Ready() => AddChild(_inside);

    public bool IsReady => !_isBaking && !_isOutdated;

    public static NavigationMesh CreateMesh() => new()
    {
        GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders,
        CellSize = Cell,
        CellHeight = 0.05f,
        AgentRadius = 0.5f,
        AgentHeight = 2f,
        AgentMaxClimb = 0.25f
    };

    public void SetCity(NavigationMeshSourceGeometryData3D city)
    {
        _city = city;
        _isOutdated = true;
    }

    public void SetObstacles(IReadOnlyList<Vector3[]> all)
    {
        List<Vector3[]> inside = all.Where(outline => outline.Aggregate(new Aabb(outline[0], Vector3.Zero), (box, corner) => box.Expand(corner))
            .Grow(Border).Intersects(_bounds)).ToList();
        bool unchanged = inside.Count == _obstacles.Count && inside.Zip(_obstacles).All(pair => pair.First.SequenceEqual(pair.Second));
        if (unchanged)
            return;

        _obstacles = inside;
        _isOutdated = true;
    }

    public override void _Process(double delta)
    {
        if (_isOutdated && !_isBaking)
            Bake();
    }

    private void Bake()
    {
        _isBaking = true;
        _isOutdated = false;
        NavigationMesh mesh = CreateMesh();
        mesh.FilterBakingAabb = _bounds;
        mesh.BorderSize = Border;

        var geometry = new NavigationMeshSourceGeometryData3D();
        geometry.Merge(_city);
        foreach (Vector3[] outline in _obstacles)
            geometry.AddProjectedObstruction(outline, 0, ObstacleHeight, false);
        NavigationServer3D.BakeFromSourceGeometryDataAsync(mesh, geometry, Callable.From(() => OnBaked(mesh)));
    }

    private void OnBaked(NavigationMesh mesh)
    {
        if (!IsInstanceValid(this))
            return;

        _isBaking = false;
        Vector3[] points = mesh.GetVertices();
        NavigationMesh atEdge = CreateMesh();
        NavigationMesh inside = CreateMesh();
        atEdge.Vertices = points;
        inside.Vertices = points;
        for (int i = 0; i < mesh.GetPolygonCount(); i++)
        {
            int[] polygon = mesh.GetPolygon(i);
            (TouchesEdge(polygon, points) ? atEdge : inside).AddPolygon(polygon);
        }

        NavigationMesh = atEdge;
        _inside.NavigationMesh = inside;
    }

    /// <summary>Liegt eine Seite der Fläche auf der Grenze der Kachel?</summary>
    private bool TouchesEdge(int[] polygon, Vector3[] points)
    {
        Aabb tile = _bounds.Grow(-Border);
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector3 from = points[polygon[i]];
            Vector3 to = points[polygon[(i + 1) % polygon.Length]];
            if (AreNear(from.X, to.X, tile.Position.X) || AreNear(from.X, to.X, tile.End.X)
                || AreNear(from.Z, to.Z, tile.Position.Z) || AreNear(from.Z, to.Z, tile.End.Z))
                return true;
        }

        return false;
    }

    private static bool AreNear(float first, float second, float edge) => Mathf.Abs(first - edge) < Cell && Mathf.Abs(second - edge) < Cell;
}
