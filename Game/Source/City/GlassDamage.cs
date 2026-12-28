using System;
using System.Collections.Generic;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Scheiben eines Fahrzeugs in der Hitze: Erst springen sie, dann fallen sie heraus und geben den verkohlten Innenraum frei.</summary>
public sealed class GlassDamage
{
    private const float HeatToCrack = 0.3f;
    private const float HeatToBurst = 0.65f;

    private readonly List<(MeshInstance3D Mesh, int Surface)> _panes = new();
    private int _stage;

    public GlassDamage(Node3D model)
    {
        if (model is MeshInstance3D self)
            Collect(self);
        foreach (Node node in model.FindChildren("*", nameof(MeshInstance3D), true, false))
            Collect((MeshInstance3D)node);
    }

    /// <param name="heat">0 unbeschädigt, 1 ausgebrannt.</param>
    public void Show(float heat)
    {
        int stage = heat >= HeatToBurst ? 2 : heat >= HeatToCrack ? 1 : 0;
        if (stage <= _stage)
            return;

        _stage = stage;
        foreach ((MeshInstance3D mesh, int surface) in _panes)
        {
            Aabb size = mesh.Mesh.GetAabb();
            Vector3 middle = size.GetCenter();
            float height = size.Position.Y + size.Size.Y * 0.75f;
            mesh.SetSurfaceOverrideMaterial(surface, stage == 2
                ? CityMaterials.Char
                : CrashDamage.CreateCrackedGlass(
                    new Vector4(size.Position.X, height, middle.Z - size.Size.Z * 0.2f, 1.5f), new Vector4(size.End.X, height, middle.Z - size.Size.Z * 0.2f, 1.5f),
                    new Vector4(middle.X, height, size.Position.Z + size.Size.Z * 0.25f, 1.6f)));
        }
    }

    private void Collect(MeshInstance3D mesh)
    {
        for (int i = 0; mesh.Mesh != null && i < mesh.Mesh.GetSurfaceCount(); i++)
        {
            string name = mesh.Mesh.SurfaceGetMaterial(i)?.ResourceName ?? "";
            if (name.StartsWith("Glas", StringComparison.Ordinal) || name == "Scheibe")
                _panes.Add((mesh, i));
        }
    }
}
