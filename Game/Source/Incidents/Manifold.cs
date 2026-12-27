using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Verteiler: ein Eingang bei -Z, drei Abgänge mit Handrädern bei +Z. Zur Lesbarkeit etwas größer als in echt.</summary>
public static class Manifold
{
    private const float AxisHeight = 0.24f;

    public static Node3D Create()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Box(CityMaterials.Red, new Vector3(0, AxisHeight, 0), new Vector3(0.62f, 0.22f, 0.26f));
        surfaces.Box(CityMaterials.Red, new Vector3(0, AxisHeight, -0.26f), new Vector3(0.20f, 0.20f, 0.30f));
        surfaces.Box(CityMaterials.Metal, new Vector3(0, AxisHeight, -0.44f), new Vector3(0.27f, 0.27f, 0.10f));
        foreach (float outlet in new[] { -1f, 0f, 1f })
        {
            Vector3 direction = new Vector3(outlet * 0.45f, 0, 1).Normalized();
            Vector3 right = Vector3.Up.Cross(direction);
            Vector3 start = new Vector3(outlet * 0.23f, AxisHeight, 0.12f);
            surfaces.Box(CityMaterials.Red, start + direction * 0.12f, right, Vector3.Up, new Vector3(0.15f, 0.15f, 0.26f));
            surfaces.Box(CityMaterials.Metal, start + direction * 0.28f, right, Vector3.Up, new Vector3(0.20f, 0.20f, 0.08f));
            surfaces.Box(CityMaterials.Metal, new Vector3(outlet * 0.23f, AxisHeight + 0.20f, 0.04f), new Vector3(0.04f, 0.18f, 0.04f));
            surfaces.Box(CityMaterials.Dark, new Vector3(outlet * 0.23f, AxisHeight + 0.30f, 0.04f), new Vector3(0.20f, 0.04f, 0.20f));
        }

        foreach (float side in new[] { -1f, 1f })
            surfaces.Box(CityMaterials.Dark, new Vector3(side * 0.22f, 0.07f, 0), new Vector3(0.06f, 0.14f, 0.36f));
        Node3D manifold = surfaces.Build("Verteiler");
        manifold.Visible = false;
        return manifold;
    }
}
