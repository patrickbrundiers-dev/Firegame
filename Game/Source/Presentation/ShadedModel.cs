using System.Collections.Generic;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Lädt die Teile eines Fahrzeug- oder Automodells und verbindet sie mit der gemeinsamen Verschattungskarte.</summary>
public sealed class ShadedModel
{
    private static readonly Dictionary<string, ShadedModel> Cache = new();

    private readonly Dictionary<string, (Mesh Mesh, Vector3 Position)> _parts = new();

    private ShadedModel(string path)
    {
        var shading = GD.Load<Texture2D>($"{path}_schatten.png");
        var materials = new Dictionary<string, Material>();
        var scene = GD.Load<PackedScene>($"{path}.glb").Instantiate<Node3D>();
        foreach (Node child in scene.GetChildren())
        {
            if (child is not MeshInstance3D part)
                continue;

            var mesh = (Mesh)part.Mesh.Duplicate();
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            {
                var source = (StandardMaterial3D)mesh.SurfaceGetMaterial(i);
                if (!materials.TryGetValue(source.ResourceName, out Material material))
                    materials.Add(source.ResourceName, material = Finish(source, shading));
                mesh.SurfaceSetMaterial(i, material);
            }

            _parts.Add(part.Name, (mesh, part.Position));
        }

        scene.Free();
    }

    /// <param name="path">Modelldatei ohne Endung. Daneben liegt die Karte mit dem Zusatz "_schatten.png".</param>
    public static ShadedModel Load(string path)
    {
        if (!Cache.TryGetValue(path, out ShadedModel model))
            Cache.Add(path, model = new ShadedModel(path));
        return model;
    }

    public Mesh MeshOf(string part) => _parts[part].Mesh;

    public bool Has(string part) => _parts.ContainsKey(part);

    /// <summary>Hängt ein Teil an <paramref name="parent"/>, von sich aus an der Stelle, die das Modell vorgibt.</summary>
    public MeshInstance3D Attach(Node3D parent, string part, Vector3? position = null)
    {
        (Mesh mesh, Vector3 place) = _parts[part];
        var instance = new MeshInstance3D { Name = part, Mesh = mesh, Position = position ?? place };
        parent.AddChild(instance);
        ShadowCaster.Simplify(instance);
        return instance;
    }

    private static Material Finish(StandardMaterial3D source, Texture2D shading)
    {
        var material = (StandardMaterial3D)source.Duplicate();
        material.AlbedoTexture = shading;
        switch (source.ResourceName)
        {
            case "Lack":
                material.ClearcoatEnabled = true;
                material.Clearcoat = 0.7f;
                material.ClearcoatRoughness = 0.08f;
                break;
            case "Scheibe":
                material.AlbedoTexture = null;
                material.AlbedoColor = new Color(0.03f, 0.045f, 0.05f, 0.62f);
                material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                material.MetallicSpecular = 0.8f;
                break;
            case "Scheinwerfer":
                material.EmissionEnergyMultiplier = 0.35f;
                break;
        }

        return material;
    }
}
