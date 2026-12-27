using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Sichtbares Auto ohne Vorbild eines echten Herstellers. Front zeigt nach -Z.</summary>
public partial class CarModel : MeshInstance3D
{
    public const float Length = 4.4f;
    public const float Width = 1.8f;
    public const float Height = 1.45f;

    private const string Path = "res://Assets/Stadt/autos";
    private static readonly string[] Kinds = { "Limousine", "Kombi", "Kleinwagen" };

    /// <param name="paint">Lackmaterial, das der Aufrufer später noch verändern kann.</param>
    /// <param name="variant">Wählt eine der vorhandenen Bauformen.</param>
    public static CarModel Create(Material paint, int variant)
    {
        var car = new CarModel { Name = "Auto", Mesh = ShadedModel.Load(Path).MeshOf(Kinds[variant % Kinds.Length]) };
        for (int i = 0; i < car.Mesh.GetSurfaceCount(); i++)
        {
            if (car.Mesh.SurfaceGetMaterial(i).ResourceName == "Lack")
                car.SetSurfaceOverrideMaterial(i, paint);
        }

        return car;
    }

    public static StandardMaterial3D Paint(Color color) => new()
    {
        AlbedoColor = color, AlbedoTexture = GD.Load<Texture2D>(Path + "_schatten.png"),
        Roughness = 0.28f, Metallic = 0.25f, ClearcoatEnabled = true, Clearcoat = 0.7f, ClearcoatRoughness = 0.08f
    };
}
