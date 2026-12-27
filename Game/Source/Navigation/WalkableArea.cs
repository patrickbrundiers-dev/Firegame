using System;
using System.Threading.Tasks;
using Godot;

namespace FireCommand.Game.Navigation;

/// <summary>Berechnet die begehbare Fläche für Personen aus der Kollisionsgeometrie eines Objekts.</summary>
public static class WalkableArea
{
    private const int MaxFramesUntilReady = 120;

    /// <summary>Fügt die Fläche zu <paramref name="source"/> hinzu, das bereits im Szenenbaum sein muss.</summary>
    public static NavigationRegion3D Bake(Node3D source)
    {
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
        NavigationServer3D.ParseSourceGeometryData(mesh, geometry, source);
        NavigationServer3D.BakeFromSourceGeometryData(mesh, geometry);

        var region = new NavigationRegion3D { Name = "BegehbareFlaeche", NavigationMesh = mesh };
        source.AddChild(region);
        return region;
    }

    /// <summary>
    /// Godot übernimmt eine neue Fläche erst einige Physikschritte später. Vorher gilt jedes Ziel als unerreichbar.
    /// </summary>
    public static async Task WaitUntilReady(Node3D node)
    {
        Rid map = node.GetWorld3D().NavigationMap;
        for (int i = 0; i < MaxFramesUntilReady; i++)
        {
            if (NavigationServer3D.MapGetIterationId(map) > 0
                && NavigationServer3D.MapGetClosestPointOwner(map, Vector3.Zero).IsValid)
                return;
            await node.ToSignal(node.GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        throw new TimeoutException("Die begehbare Fläche wurde nicht rechtzeitig bereit.");
    }
}
