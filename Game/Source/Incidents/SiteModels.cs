using System.Linq;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Einfache Modelle für Einsatzorte im Freien. Der Nullpunkt liegt am Boden in der Mitte.</summary>
public static partial class SiteModels
{
    public const float BusLength = 11.8f;

    /// <summary>Höhe der Astgabel, auf der das Tier sitzt.</summary>
    public const float BranchHeight = 4.1f;

    private const float BaleRadius = 0.75f;
    private const float BarrelRadius = 0.29f;
    private const float BarrelHeight = 0.88f;

    private static readonly Material Rubber = CityMaterials.Plain("reifen", new Color(0.03f, 0.03f, 0.03f), 0.9f);
    private static readonly Material BinGray = CityMaterials.Plain("tonne-grau", new Color(0.15f, 0.16f, 0.17f), 0.6f);
    private static readonly Material BinBlue = CityMaterials.Plain("tonne-blau", new Color(0.05f, 0.16f, 0.34f), 0.6f);
    private static readonly Material BinYellow = CityMaterials.Plain("tonne-gelb", new Color(0.70f, 0.52f, 0.06f), 0.6f);
    private static readonly Material BusPaint = CityMaterials.Plain("reisebus", new Color(0.62f, 0.66f, 0.68f), 0.3f, 0.2f);
    private static readonly Material BusStripe = CityMaterials.Plain("reisebus-streifen", new Color(0.10f, 0.36f, 0.42f), 0.3f, 0.2f);
    internal static readonly Material Pane = CityMaterials.Plain("busscheibe", new Color(0.03f, 0.045f, 0.05f), 0.1f, 0.3f);
    private static readonly Material BarrelBlue = CityMaterials.Plain("fass", new Color(0.05f, 0.17f, 0.38f), 0.45f, 0.2f);
    private static readonly Material Fur = CityMaterials.Plain("fell", new Color(0.62f, 0.33f, 0.12f), 0.95f);
    private static readonly Material SalvageYellow = CityMaterials.Plain("bergefass", new Color(0.80f, 0.62f, 0.05f), 0.5f);

    /// <summary>Müllgroßbehälter mit 1100 Litern.</summary>
    public static Node3D CreateBin(int variant)
    {
        Material body = (variant % 3) switch { 0 => BinGray, 1 => BinBlue, _ => BinYellow };
        var surfaces = new SurfaceBuilder();
        surfaces.Box(body, new Vector3(0, 0.70f, 0), new Vector3(1.24f, 0.96f, 0.96f));
        surfaces.Box(body, new Vector3(0, 1.16f, 0), new Vector3(1.36f, 0.07f, 1.06f));
        surfaces.Box(CityMaterials.Dark, new Vector3(0, 1.26f, -0.06f), new Vector3(1.30f, 0.14f, 0.86f));
        foreach (float x in new[] { -0.5f, 0.5f })
        {
            surfaces.Box(CityMaterials.Metal, new Vector3(x * 1.3f, 1.02f, 0), new Vector3(0.06f, 0.06f, 0.3f));
            foreach (float z in new[] { -0.36f, 0.36f })
                surfaces.Lathe(Rubber, new Vector3(x - 0.03f, 0.11f, z), Vector3.Right, 12, false, new Vector2(0.01f, 0), new Vector2(0.11f, 0), new Vector2(0.11f, 0.06f), new Vector2(0.01f, 0.06f));
        }

        return surfaces.Build("Muelltonne");
    }

    /// <summary>Seecontainer mit 20 Fuß Länge und Sicken in den Wänden.</summary>
    public static Node3D CreateContainer(int variant)
    {
        var surfaces = new SurfaceBuilder();
        Material steel = CityMaterials.Container(variant);
        surfaces.Box(steel, new Vector3(0, 1.32f, 0), new Vector3(5.94f, 2.38f, 2.34f));
        for (float x = -2.8f; x <= 2.8f; x += 0.35f)
            surfaces.Box(steel, new Vector3(x, 1.32f, 0), new Vector3(0.16f, 2.30f, 2.42f));
        foreach (float x in new[] { -2.97f, 2.97f })
        {
            foreach (float z in new[] { -1.16f, 1.16f })
                surfaces.Box(steel, new Vector3(x, 1.30f, z), new Vector3(0.12f, 2.6f, 0.12f));
        }

        foreach (float y in new[] { 0.08f, 2.54f })
        {
            foreach (float z in new[] { -1.16f, 1.16f })
                surfaces.Box(steel, new Vector3(0, y, z), new Vector3(6.06f, 0.14f, 0.12f));
        }

        foreach (float z in new[] { -0.7f, -0.25f, 0.25f, 0.7f })
            surfaces.Box(CityMaterials.Metal, new Vector3(3.02f, 1.32f, z), new Vector3(0.04f, 2.2f, 0.04f));
        return surfaces.Build("Container");
    }

    /// <summary>Zwei Rundballen auf dem Stoppelfeld.</summary>
    public static Node3D CreateBales(int variant)
    {
        var root = new Node3D { Name = "Ballen" };
        for (int i = 0; i < 2; i++)
        {
            var surfaces = new SurfaceBuilder();
            surfaces.Lathe(CityMaterials.WheatRow, new Vector3(0, BaleRadius, -0.6f), Vector3.Back, 20, false,
                new Vector2(0.01f, 0), new Vector2(BaleRadius - 0.05f, 0), new Vector2(BaleRadius, 0.06f), new Vector2(BaleRadius, 1.14f), new Vector2(BaleRadius - 0.05f, 1.2f), new Vector2(0.01f, 1.2f));
            MeshInstance3D bale = surfaces.Build($"Ballen{i}");
            bale.Position = new Vector3((variant % 2 == 0 ? 0.2f : -0.3f) * i, 0, i * 1.7f - 0.85f);
            bale.Rotation = new Vector3(0, (variant * 2 + i) * 0.3f, 0);
            root.AddChild(bale);
        }

        return root;
    }

    /// <summary>Umgekippte Palette mit Betonplatten, darunter ist die Person eingeklemmt.</summary>
    public static Node3D CreateLoad()
    {
        var surfaces = new SurfaceBuilder();
        for (int i = 0; i < 4; i++)
        {
            var up = new Vector3(0.22f - i * 0.02f, 1, 0).Normalized();
            Vector3 right = new Vector3(up.Y, -up.X, 0).Normalized();
            surfaces.Box(CityMaterials.Curb, new Vector3(0.05f * i, 0.42f + i * 0.17f, 0.08f * (i % 2)), right, up, new Vector3(2.4f, 0.14f, 1.3f));
        }

        surfaces.Box(CityMaterials.Curb, new Vector3(1.5f, 0.08f, 0.9f), new Vector3(2.2f, 0.14f, 1.1f));
        for (int i = 0; i < 5; i++)
            surfaces.Box(CityMaterials.Timbering, new Vector3(-1.45f, 0.35f + i * 0.02f, -0.5f + i * 0.25f), Vector3.Back, Vector3.Right, new Vector3(0.12f, 0.05f, 0.8f));
        foreach (float z in new[] { -0.45f, 0.45f })
            surfaces.Box(CityMaterials.CraneYellow, new Vector3(0, 1.04f, z), new Vector3(2.7f, 0.03f, 0.07f));
        return surfaces.Build("Last");
    }

    /// <summary>Reisebus, Front nach Westen.</summary>
    public static Node3D CreateBus()
    {
        const float half = BusLength / 2;
        const float width = 2.5f;
        var surfaces = new SurfaceBuilder();
        surfaces.Box(BusPaint, new Vector3(0, 1.02f, 0), new Vector3(BusLength, 1.35f, width));
        surfaces.Box(BusStripe, new Vector3(0.2f, 1.22f, 0), new Vector3(BusLength - 0.6f, 0.22f, width + 0.02f));
        surfaces.Box(Pane, new Vector3(0.1f, 2.26f, 0), new Vector3(BusLength - 0.3f, 1.12f, width - 0.06f));
        surfaces.Box(BusPaint, new Vector3(0.1f, 2.96f, 0), new Vector3(BusLength - 0.2f, 0.30f, width));
        surfaces.Box(BusPaint, new Vector3(1.6f, 3.2f, 0), new Vector3(2.6f, 0.2f, 1.7f));
        for (float x = -4.1f; x <= 5.2f; x += 1.55f)
            surfaces.Box(CityMaterials.Dark, new Vector3(x, 2.26f, 0), new Vector3(0.09f, 1.12f, width - 0.02f));
        surfaces.Box(BusPaint, new Vector3(half - 0.12f, 2.2f, 0), new Vector3(0.2f, 1.3f, width - 0.02f));
        surfaces.Box(CityMaterials.Dark, new Vector3(-half, 0.55f, 0), new Vector3(0.12f, 0.30f, width));
        // Die vordere Tür steht offen.
        surfaces.Box(CityMaterials.Dark, new Vector3(-half + 1.15f, 1.55f, width / 2 + 0.01f), new Vector3(0.95f, 2.3f, 0.02f));
        surfaces.Box(Pane, new Vector3(-half + 0.55f, 1.55f, width / 2 + 0.35f), Vector3.Back, Vector3.Up, new Vector3(0.7f, 2.2f, 0.05f));
        foreach (float x in new[] { -half + 2.6f, half - 3.2f, half - 1.9f })
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 hub = new(x, 0.5f, side * (width / 2 - 0.14f));
                surfaces.Lathe(CityMaterials.Dark, hub, new Vector3(0, 0, side), 20, false, new Vector2(0.62f, 0), new Vector2(0.62f, 0.15f), new Vector2(0.01f, 0.15f));
                surfaces.Lathe(Rubber, hub, new Vector3(0, 0, side), 20, false, new Vector2(0.5f, 0), new Vector2(0.5f, 0.19f), new Vector2(0.28f, 0.19f));
                surfaces.Lathe(CityMaterials.Metal, hub, new Vector3(0, 0, side), 14, false, new Vector2(0.28f, 0.17f), new Vector2(0.01f, 0.18f));
            }
        }

        foreach (float z in new[] { -0.9f, 0.9f })
        {
            surfaces.Box(CityMaterials.White, new Vector3(-half - 0.02f, 0.86f, z), new Vector3(0.05f, 0.18f, 0.42f));
            surfaces.Box(CityMaterials.Red, new Vector3(half + 0.01f, 1.1f, z), new Vector3(0.04f, 0.42f, 0.16f));
            // Rückspiegel hängen vor der Frontscheibe.
            surfaces.Box(CityMaterials.Dark, new Vector3(-half - 0.28f, 2.35f, z * 1.35f), new Vector3(0.14f, 0.42f, 0.2f));
        }

        MeshInstance3D bus = surfaces.Build("Reisebus");
        // Die vordere rechte Ecke ist eingedrückt, dahinter sind Seitenscheiben geborsten.
        Material glass = CrashDamage.CreateCrackedGlass(
            new Vector4(-half, 2.2f, 0.35f, 1.9f), new Vector4(-half + 3.6f, 2.3f, width / 2, 1.05f), new Vector4(-half + 6.6f, 2.35f, width / 2, 0.8f));
        Material[] materials = Enumerable.Range(0, bus.Mesh.GetSurfaceCount()).Select(i => bus.Mesh.SurfaceGetMaterial(i)).ToArray();
        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] == Pane)
                materials[i] = glass;
            else if (materials[i] == BusPaint || materials[i] == BusStripe)
                (materials[i] = (Material)materials[i].Duplicate()).NextPass = CrashDamage.Scratches;
        }

        bus.Mesh = CrashDamage.Apply(bus.Mesh, materials,
            new Impact(new Vector3(-half, 1.2f, 0.75f), new Vector3(0.75f, 0, -0.18f), new Vector3(1.9f, 1.9f, 2.1f)),
            // Der Bus ist mit der Seite entlanggeschrammt.
            new Impact(new Vector3(-half + 3.4f, 1.0f, width / 2), new Vector3(0, 0, -0.13f), new Vector3(3.6f, 0.7f, 0.5f)));
        return bus;
    }

    public static Node3D CreateTree()
    {
        var root = new Node3D { Name = "Baum" };
        Node plants = GD.Load<PackedScene>("res://Assets/Stadt/pflanzen.glb").Instantiate();
        foreach (string part in new[] { "Ahorn_Stamm", "Ahorn_Laub" })
        {
            var mesh = new MeshInstance3D { Name = part, Mesh = plants.GetNode<MeshInstance3D>(part).Mesh };
            if (part.EndsWith("Laub", System.StringComparison.Ordinal))
                mesh.MaterialOverride = CityMaterials.Foliage;
            root.AddChild(mesh);
        }

        plants.Free();
        return root;
    }

    /// <summary>Drei stehende Fässer auf einer Palette.</summary>
    public static Node3D CreateBarrels()
    {
        var surfaces = new SurfaceBuilder();
        for (int i = 0; i < 6; i++)
            surfaces.Box(CityMaterials.Timbering, new Vector3(0, 0.13f, -0.5f + i * 0.2f), new Vector3(1.3f, 0.03f, 0.12f));
        foreach (float x in new[] { -0.58f, 0, 0.58f })
            surfaces.Box(CityMaterials.Timbering, new Vector3(x, 0.06f, 0), new Vector3(0.1f, 0.1f, 1.1f));
        foreach ((float x, float z) in new[] { (-0.32f, -0.28f), (0.32f, -0.28f), (-0.32f, 0.32f) })
            AddBarrel(surfaces, BarrelBlue, new Vector3(x, 0.15f, z), Vector3.Up, 1);
        return surfaces.Build("Faesser");
    }

    /// <summary>Umgefallenes, leckes Fass.</summary>
    public static Node3D CreateLeakingBarrel()
    {
        var surfaces = new SurfaceBuilder();
        AddBarrel(surfaces, BarrelBlue, new Vector3(-BarrelHeight / 2, BarrelRadius, 0), Vector3.Right, 1);
        return surfaces.Build("Leckfass");
    }

    /// <summary>Großes gelbes Bergefass, in das das lecke Fass kommt.</summary>
    public static Node3D CreateSalvageDrum()
    {
        var surfaces = new SurfaceBuilder();
        AddBarrel(surfaces, SalvageYellow, Vector3.Zero, Vector3.Up, 1.3f);
        return surfaces.Build("Bergefass");
    }

    /// <summary>Sitzende Katze, blickt nach +Z.</summary>
    public static Node3D CreateCat()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Lathe(Fur, Vector3.Zero, new Vector3(0, 1, 0.12f), 12, true, new Vector2(0.01f, 0), new Vector2(0.10f, 0.03f), new Vector2(0.105f, 0.10f), new Vector2(0.075f, 0.22f), new Vector2(0.045f, 0.28f), new Vector2(0.01f, 0.29f));
        surfaces.Lathe(Fur, new Vector3(0, 0.24f, 0.05f), Vector3.Up, 12, true, new Vector2(0.01f, 0), new Vector2(0.055f, 0.025f), new Vector2(0.062f, 0.06f), new Vector2(0.04f, 0.105f), new Vector2(0.01f, 0.115f));
        foreach (float side in new[] { -1f, 1f })
        {
            surfaces.Lathe(Fur, new Vector3(side * 0.036f, 0.33f, 0.05f), Vector3.Up, 5, false, new Vector2(0.02f, 0), new Vector2(0.002f, 0.055f));
            surfaces.Box(Fur, new Vector3(side * 0.04f, 0.09f, 0.10f), new Vector3(0.035f, 0.18f, 0.035f));
        }

        surfaces.Hose(Fur, new[] { new Vector3(0, 0.03f, -0.09f), new Vector3(0.08f, 0.03f, -0.17f), new Vector3(0.18f, 0.03f, -0.13f), new Vector3(0.22f, 0.04f, -0.03f) }, 0.018f, 0.018f);
        return surfaces.Build("Katze");
    }

    /// <summary>Tauchpumpe mit Ablaufschlauch, der nach vorn wegführt.</summary>
    public static Node3D CreatePump()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Lathe(CityMaterials.Red, Vector3.Zero, Vector3.Up, 16, false, new Vector2(0.01f, 0), new Vector2(0.17f, 0), new Vector2(0.17f, 0.12f), new Vector2(0.13f, 0.14f), new Vector2(0.13f, 0.44f), new Vector2(0.01f, 0.48f));
        surfaces.Ring(CityMaterials.Metal, new Vector3(0, 0.55f, 0), Vector3.Back, 0.08f, 0.012f);
        surfaces.Hose(CityMaterials.HoseFabric(isMain: true),
            new[] { new Vector3(0.12f, 0.22f, 0), new Vector3(0.5f, 0.08f, 0.2f), new Vector3(1.3f, 0.05f, 1.1f), new Vector3(1.7f, 0.05f, 2.6f), new Vector3(2.8f, 0.05f, 4.2f) }, 0.05f, 0.045f);
        return surfaces.Build("Tauchpumpe");
    }

    /// <summary>Losgerissene Blechbahn, hängt an ihrer Oberkante.</summary>
    public static Node3D CreateLooseSheet()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Box(CityMaterials.Zinc, new Vector3(0, -0.75f, 0), new Vector3(1.9f, 1.5f, 0.03f));
        for (float x = -0.8f; x <= 0.8f; x += 0.4f)
            surfaces.Box(CityMaterials.Zinc, new Vector3(x, -0.75f, 0.03f), new Vector3(0.05f, 1.5f, 0.05f));
        return surfaces.Build("Blech");
    }

    /// <summary>Abgesägte Stammstücke am Straßenrand.</summary>
    public static Node3D CreateLogs()
    {
        var surfaces = new SurfaceBuilder();
        foreach ((float x, float y) in new[] { (-0.42f, 0.2f), (0, 0.2f), (0.42f, 0.2f), (-0.2f, 0.54f), (0.22f, 0.54f) })
        {
            var start = new Vector3(x, y, -0.7f);
            surfaces.Lathe(CityMaterials.Timber, start, Vector3.Back, 14, false, new Vector2(0.2f, 0), new Vector2(0.19f, 1.4f));
            surfaces.Lathe(CityMaterials.Wheat, start, Vector3.Back, 14, false, new Vector2(0.2f, 1.4f), new Vector2(0.01f, 1.4f));
            surfaces.Lathe(CityMaterials.Wheat, start, Vector3.Back, 14, false, new Vector2(0.01f, 0), new Vector2(0.2f, 0));
        }

        return surfaces.Build("Stammholz");
    }

    private static void AddBarrel(SurfaceBuilder surfaces, Material material, Vector3 foot, Vector3 axis, float scale)
    {
        float r = BarrelRadius * scale;
        float h = BarrelHeight * scale;
        surfaces.Lathe(material, foot, axis, 20, false, new Vector2(0.01f, 0), new Vector2(r, 0), new Vector2(r, h * 0.32f), new Vector2(r * 1.05f, h * 0.34f), new Vector2(r, h * 0.36f),
            new Vector2(r, h * 0.64f), new Vector2(r * 1.05f, h * 0.66f), new Vector2(r, h * 0.68f), new Vector2(r, h), new Vector2(r * 0.94f, h), new Vector2(r * 0.94f, h * 0.98f), new Vector2(0.01f, h * 0.98f));
    }
}
