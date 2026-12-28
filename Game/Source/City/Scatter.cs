using System.Collections.Generic;
using System.Linq;
using Godot;

namespace FireCommand.Game.City;

/// <summary>
/// Stellt viele gleiche Modelle mit wenigen Zeichenaufrufen auf. Die Karte ist in Felder geteilt,
/// damit Godot weit entfernte Felder auslassen kann.
/// </summary>
public sealed class Scatter
{
    private const float FieldSize = 110;

    private readonly Dictionary<(string Model, int X, int Z), List<Transform3D>> _places = new();
    private readonly Dictionary<string, Mesh[]> _models = new();

    /// <param name="model">Name des Modells, unter dem es <see cref="Register"/> kennt.</param>
    public void Add(string model, Vector3 position, float angle = 0, float scale = 1)
    {
        var key = (model, Mathf.FloorToInt(position.X / FieldSize), Mathf.FloorToInt(position.Z / FieldSize));
        if (!_places.TryGetValue(key, out List<Transform3D> list))
            _places.Add(key, list = new List<Transform3D>());
        list.Add(new Transform3D(new Basis(Vector3.Up, angle).Scaled(Vector3.One * scale), position));
    }

    /// <summary>Übernimmt Netze aus einer Modelldatei. Mehrere Teile bilden gemeinsam ein Modell.</summary>
    public void Register(Node scene, string model, params string[] parts) =>
        _models.Add(model, parts.Select(part => scene.GetNode<MeshInstance3D>(part).Mesh).ToArray());

    public void Register(string model, Mesh mesh) => _models.Add(model, new[] { mesh });

    public Node3D Build(string name)
    {
        var root = new Node3D { Name = name };
        foreach (((string model, int x, int z), List<Transform3D> places) in _places)
        {
            var origin = new Vector3((x + 0.5f) * FieldSize, 0, (z + 0.5f) * FieldSize);
            foreach (Mesh mesh in _models[model])
            {
                var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = places.Count };
                for (int i = 0; i < places.Count; i++)
                    multi.SetInstanceTransform(i, new Transform3D(places[i].Basis, places[i].Origin - origin));
                var instance = new MultiMeshInstance3D { Multimesh = multi, Position = origin };
                if (mesh.SurfaceGetMaterial(0)?.ResourceName == "Laub")
                    instance.MaterialOverride = CityMaterials.Foliage;
                root.AddChild(instance);
            }
        }

        return root;
    }
}
