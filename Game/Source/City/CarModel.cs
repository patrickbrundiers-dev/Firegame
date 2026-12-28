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

    /// <summary>Unfallauto: Die Front ist eingedrückt und das Blech gestaucht.</summary>
    public static CarModel CreateWreck(Material paint, int variant)
    {
        const float crush = 0.62f;
        const float crumpleZone = 1.35f;
        CarModel car = Create(paint, variant);
        var wreck = new ArrayMesh();
        for (int i = 0; i < car.Mesh.GetSurfaceCount(); i++)
        {
            Godot.Collections.Array arrays = car.Mesh.SurfaceGetArrays(i);
            Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            for (int v = 0; v < vertices.Length; v++)
            {
                Vector3 at = vertices[v];
                float depth = Mathf.Clamp((-at.Z - (Length / 2 - crumpleZone)) / crumpleZone, 0, 1);
                float dent = depth * depth * crush * (0.75f + 0.25f * Mathf.Sin(at.X * 3.1f + 0.6f));
                float buckle = depth * (Mathf.Sin(at.Z * 17 + at.X * 5) * 0.030f + Mathf.Sin(at.X * 13) * 0.022f);
                vertices[v] = at + new Vector3(Mathf.Sin(at.Y * 9) * 0.03f * depth, at.Y > 0.5f ? buckle + 0.10f * depth : 0, dent);
            }

            arrays[(int)Mesh.ArrayType.Vertex] = vertices;
            wreck.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            wreck.SurfaceSetMaterial(i, car.GetSurfaceOverrideMaterial(i) ?? car.Mesh.SurfaceGetMaterial(i));
        }

        for (int i = 0; i < wreck.GetSurfaceCount(); i++)
            car.SetSurfaceOverrideMaterial(i, null);
        car.Mesh = wreck;
        ShadowCaster.Restore(car);
        return car;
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
