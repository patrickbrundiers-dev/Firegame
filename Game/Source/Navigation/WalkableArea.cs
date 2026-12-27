using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace FireCommand.Game.Navigation;

/// <summary>
/// Begehbare Fläche für Personen, berechnet aus der Kollisionsgeometrie der Stadt und den stehenden Fahrzeugen.
/// Die Berechnung läuft im Hintergrund. Bis sie fertig ist, gilt die vorherige Fläche.
/// </summary>
public partial class WalkableArea : NavigationRegion3D
{
    private const int FramesUntilMapUpdated = 3;
    private const ulong TimeoutMilliseconds = 20_000;
    private const float ObstacleHeight = 3f;

    private Node3D _source;
    private List<Vector3[]> _obstacles = new();
    private bool _isBaking;
    private bool _isOutdated;

    /// <summary>Berechnet die Fläche neu. <paramref name="source"/> muss bereits im Szenenbaum sein.</summary>
    public void Build(Node3D source)
    {
        _source = source;
        _isOutdated = true;
    }

    /// <summary>Ersetzt die Hindernisse.</summary>
    /// <param name="outlines">Grundflächen als Eckpunkte in Weltkoordinaten.</param>
    public void SetObstacles(IEnumerable<Vector3[]> outlines)
    {
        _obstacles = new List<Vector3[]>(outlines);
        _isOutdated = true;
    }

    /// <summary>Wartet, bis alle Änderungen berechnet und von der Wegsuche übernommen sind.</summary>
    public async Task WaitUntilReady()
    {
        ulong start = Time.GetTicksMsec();
        while (_isBaking || _isOutdated)
        {
            if (Time.GetTicksMsec() - start > TimeoutMilliseconds)
                throw new TimeoutException("Die begehbare Fläche wurde nicht rechtzeitig bereit.");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        for (int i = 0; i < FramesUntilMapUpdated; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    public override void _Process(double delta)
    {
        if (_isOutdated && !_isBaking && _source != null)
            Bake();
    }

    private void Bake()
    {
        _isBaking = true;
        _isOutdated = false;
        var mesh = new NavigationMesh
        {
            GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders,
            CellSize = 0.25f,
            CellHeight = 0.05f,
            AgentRadius = 0.5f,
            AgentHeight = 2f,
            AgentMaxClimb = 0.25f
        };

        var geometry = new NavigationMeshSourceGeometryData3D();
        NavigationServer3D.ParseSourceGeometryData(mesh, geometry, _source);
        foreach (Vector3[] outline in _obstacles)
            geometry.AddProjectedObstruction(outline, 0, ObstacleHeight, false);
        NavigationServer3D.BakeFromSourceGeometryDataAsync(mesh, geometry, Callable.From(() => OnBaked(mesh)));
    }

    private void OnBaked(NavigationMesh mesh)
    {
        if (!IsInstanceValid(this))
            return;

        _isBaking = false;
        NavigationMesh = mesh;
    }
}
