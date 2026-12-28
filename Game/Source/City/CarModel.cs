using System.Linq;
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

        ShadowCaster.Simplify(car);
        return car;
    }

    /// <summary>Unfallauto mit eingedrücktem Blech, gesplitterten Scheiben und zerkratztem Lack.</summary>
    /// <param name="side">Getroffene Seite.</param>
    public static CarModel CreateWreck(StandardMaterial3D paint, int variant, CrashSide side)
    {
        CarModel car = Create(paint, variant);
        paint.NextPass = CrashDamage.Scratches;
        Aabb size = car.Mesh.GetAabb();
        (Impact impact, Vector3 crack) = side switch
        {
            CrashSide.Front => (new Impact(new Vector3(-0.15f, 0.55f, size.Position.Z), new Vector3(0.05f, -0.03f, 0.80f), new Vector3(2.3f, 1.4f, 1.6f)), new Vector3(-0.25f, 1.16f, -0.55f)),
            CrashSide.Left => (new Impact(new Vector3(-0.95f, 0.55f, 0.05f), new Vector3(0.42f, 0.02f, 0.05f), new Vector3(1.05f, 1.15f, 1.65f)), new Vector3(-0.72f, 1.12f, 0.1f)),
            _ => (new Impact(new Vector3(0.1f, 0.6f, size.End.Z), new Vector3(0.03f, 0, -0.65f), new Vector3(2.3f, 1.4f, 1.5f)), new Vector3(0.1f, 1.2f, size.End.Z - 0.5f))
        };
        Material glass = CrashDamage.CreateCrackedGlass(new Vector4(crack.X, crack.Y, crack.Z, 1.25f));
        Material[] materials = Enumerable.Range(0, car.Mesh.GetSurfaceCount()).Select(i =>
            car.Mesh.SurfaceGetMaterial(i).ResourceName == "Glas" ? glass : car.GetSurfaceOverrideMaterial(i) ?? car.Mesh.SurfaceGetMaterial(i)).ToArray();
        for (int i = 0; i < materials.Length; i++)
            car.SetSurfaceOverrideMaterial(i, null);
        car.Mesh = CrashDamage.Apply(car.Mesh, materials, impact);
        ShadowCaster.Restore(car);
        return car;
    }

    /// <summary>Entfernt ein Rad. Vom Rad bleibt nichts übrig, das Radhaus ist leer.</summary>
    /// <param name="hub">Mitte des Rads.</param>
    public void DropWheel(Vector3 hub)
    {
        ShadowCaster.Restore(this);
        Material[] materials = Enumerable.Range(0, Mesh.GetSurfaceCount()).Select(i => GetSurfaceOverrideMaterial(i) ?? Mesh.SurfaceGetMaterial(i)).ToArray();
        for (int i = 0; i < materials.Length; i++)
            SetSurfaceOverrideMaterial(i, null);
        Mesh = CrashDamage.WithoutWheel(Mesh, materials, hub);
    }

    /// <summary>Schneidet das Dach mitsamt Säulen und Scheiben ab. Zurück bleibt der offene Wagen, geliefert wird das Dach als eigenes Teil.</summary>
    public MeshInstance3D CutRoof(float height)
    {
        ShadowCaster.Restore(this);
        Mesh whole = Mesh;
        Material[] materials = Enumerable.Range(0, whole.GetSurfaceCount()).Select(i => GetSurfaceOverrideMaterial(i) ?? whole.SurfaceGetMaterial(i)).ToArray();
        ArrayMesh roof = ShellCut.Part(whole, materials, height, above: true);
        for (int i = 0; i < materials.Length; i++)
            SetSurfaceOverrideMaterial(i, null);
        Mesh = ShellCut.Part(whole, materials, height, above: false);
        return new MeshInstance3D { Name = "Dach", Mesh = roof };
    }

    public static StandardMaterial3D Paint(Color color) => new()
    {
        AlbedoColor = color, AlbedoTexture = GD.Load<Texture2D>(Path + "_schatten.png"),
        Roughness = 0.28f, Metallic = 0.25f, ClearcoatEnabled = true, Clearcoat = 0.7f, ClearcoatRoughness = 0.08f
    };
}
