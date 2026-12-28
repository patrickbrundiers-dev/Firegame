using System.Collections.Generic;
using System.Linq;
using FireCommand.Game.Presentation;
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
    private readonly Dictionary<string, (Mesh Mesh, bool IsFoliage)[]> _models = new();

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
        _models.Add(model, parts.Select(part => Inspect(scene.GetNode<MeshInstance3D>(part).Mesh)).ToArray());

    public void Register(string model, Mesh mesh) => _models.Add(model, new[] { Inspect(mesh) });

    /// <summary>
    /// Fragt den Werkstoff je Modell nur einmal ab. Bei vielen Abfragen hintereinander ist Godot schon einmal
    /// abgestürzt („Handle is not initialized“), vermutlich weil die Speicherbereinigung dazwischenkam.
    /// </summary>
    private static (Mesh Mesh, bool IsFoliage) Inspect(Mesh mesh)
    {
        Material material = mesh.SurfaceGetMaterial(0);
        return (mesh, material?.ResourceName == "Laub");
    }

    public ScatterField Build(string name)
    {
        var root = new ScatterField { Name = name };
        foreach (((string model, int x, int z), List<Transform3D> places) in _places)
        {
            var origin = new Vector3((x + 0.5f) * FieldSize, 0, (z + 0.5f) * FieldSize);
            List<ScatteredThing> things = places.Select(place => new ScatteredThing(model, place)).ToList();
            root.Things.AddRange(things);
            foreach ((Mesh mesh, bool isFoliage) in _models[model])
            {
                MultiMesh multi = Place(mesh, isFoliage, isShadow: false);
                var instance = new MultiMeshInstance3D { Multimesh = multi, Position = origin };
                if (ShadowCaster.Of(mesh) is { } shadow)
                {
                    instance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                    root.AddChild(new MultiMeshInstance3D
                    {
                        Multimesh = Place(shadow, isFoliage, isShadow: true), Position = origin, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly
                    });
                }

                if (isFoliage)
                    instance.MaterialOverride = CityMaterials.Foliage;
                root.AddChild(instance);
            }

            MultiMesh Place(Mesh mesh, bool isFoliage, bool isShadow)
            {
                var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = places.Count };
                for (int i = 0; i < places.Count; i++)
                {
                    multi.SetInstanceTransform(i, new Transform3D(places[i].Basis, places[i].Origin - origin));
                    things[i].Add(multi, i, isFoliage, isShadow);
                }

                return multi;
            }
        }

        return root;
    }
}

/// <summary>Wurzel der verteilten Modelle. Kennt jedes einzelne, damit es sich später verändern lässt.</summary>
public partial class ScatterField : Node3D
{
    public List<ScatteredThing> Things { get; } = new();
}

/// <summary>Ein einzelnes verteiltes Modell, etwa ein Baum oder ein geparktes Auto.</summary>
public sealed class ScatteredThing
{
    private readonly List<(MultiMesh Mesh, int Index, bool IsFoliage, bool IsShadow)> _parts = new();

    public ScatteredThing(string model, Transform3D place)
    {
        Model = model;
        Place = place;
    }

    public string Model { get; }
    public Transform3D Place { get; }

    internal void Add(MultiMesh mesh, int index, bool isFoliage, bool isShadow) => _parts.Add((mesh, index, isFoliage, isShadow));

    /// <summary>Ersetzt das Modell durch ein eigenständiges, das für sich verrußen und brennen kann.</summary>
    public Node3D TakeOut()
    {
        var single = new Node3D { Name = Model, Transform = Place };
        foreach ((MultiMesh mesh, int index, bool isFoliage, bool isShadow) in _parts)
        {
            mesh.SetInstanceTransform(index, new Transform3D(Basis.FromScale(Vector3.One * 0.0001f), Vector3.Down * 50));
            if (isShadow)
                continue;

            single.AddChild(new MeshInstance3D { Name = isFoliage ? Foliage : "Teil", Mesh = mesh.Mesh, MaterialOverride = isFoliage ? CityMaterials.Foliage : null });
        }

        return single;
    }

    /// <summary>Name des Teils mit den Blättern.</summary>
    public const string Foliage = "Laub";
}
