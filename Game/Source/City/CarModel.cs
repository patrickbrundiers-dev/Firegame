using Godot;

namespace FireCommand.Game.City;

/// <summary>Sichtbares Auto ohne Vorbild eines echten Herstellers. Front zeigt nach -Z.</summary>
public partial class CarModel : MeshInstance3D
{
    public const float Length = 4.4f;
    public const float Width = 1.8f;
    public const float Height = 1.45f;

    /// <param name="paint">Lackmaterial, das der Aufrufer später noch verändern kann.</param>
    public static CarModel Create(Material paint, bool estate)
    {
        Node scene = GD.Load<PackedScene>("res://Assets/Stadt/autos.glb").Instantiate();
        var car = new CarModel { Name = "Auto", Mesh = scene.GetNode<MeshInstance3D>(estate ? "Kombi" : "Limousine").Mesh };
        scene.Free();
        for (int i = 0; i < car.Mesh.GetSurfaceCount(); i++)
        {
            if (car.Mesh.SurfaceGetMaterial(i).ResourceName == "Lack")
                car.SetSurfaceOverrideMaterial(i, paint);
        }

        return car;
    }

    public static StandardMaterial3D Paint(Color color) => new()
    {
        AlbedoColor = color, Roughness = 0.28f, Metallic = 0.25f, ClearcoatEnabled = true, Clearcoat = 0.6f, ClearcoatRoughness = 0.1f
    };
}
