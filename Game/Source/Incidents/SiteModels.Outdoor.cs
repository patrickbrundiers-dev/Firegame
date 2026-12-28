using System;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Modelle für Baustelle, Spielplatz, Wildunfall und Ladesäule.</summary>
public static partial class SiteModels
{
    /// <summary>Höhe der Stange, auf der das Kind im Klettergerüst sitzt.</summary>
    public const float FrameStep = 1.05f;

    private const float TubeRadius = 0.028f;
    private const float PlankWidth = 0.62f;

    private static readonly Material FrameBlue = CityMaterials.Plain("spielgeraet-blau", new Color(0.05f, 0.22f, 0.48f), 0.4f, 0.2f);
    private static readonly Material FrameYellow = CityMaterials.Plain("spielgeraet-gelb", new Color(0.82f, 0.55f, 0.04f), 0.4f, 0.2f);
    private static readonly Material Sand = CityMaterials.Plain("spielsand", new Color(0.66f, 0.55f, 0.38f), 0.95f);
    private static readonly Material GasYellow = CityMaterials.Plain("gasrohr", new Color(0.86f, 0.62f, 0.03f), 0.45f);
    private static readonly Material DeerFur = CityMaterials.Plain("reh", new Color(0.36f, 0.22f, 0.12f), 0.95f);
    private static readonly Material FreshWood = CityMaterials.Plain("bauholz-hell", new Color(0.70f, 0.52f, 0.30f), 0.85f);
    private static readonly Material ChargerGreen = CityMaterials.Plain("ladesaeule-gruen", new Color(0.06f, 0.42f, 0.24f), 0.4f);
    private static readonly Material Track = CityMaterials.Plain("raupenkette", new Color(0.05f, 0.05f, 0.05f), 0.8f, 0.2f);

    /// <summary>Klettergerüst aus Stahlrohr im Sandbett.</summary>
    public static Node3D CreateClimbingFrame()
    {
        const int across = 3;
        const int deep = 2;
        const int high = 2;
        var surfaces = new SurfaceBuilder();
        surfaces.Floor(Sand, Vector3.Up * 0.085f, 5.4f, 4.2f);
        foreach (float z in new[] { -2.15f, 2.15f })
            surfaces.Box(FreshWood, new Vector3(0, 0.12f, z), new Vector3(5.6f, 0.2f, 0.12f));
        foreach (float x in new[] { -2.75f, 2.75f })
            surfaces.Box(FreshWood, new Vector3(x, 0.12f, 0), new Vector3(0.12f, 0.2f, 4.3f));

        Vector3 At(int x, int y, int z) => new((x - across / 2f) * FrameStep, y * FrameStep + 0.08f, (z - deep / 2f) * FrameStep);
        for (int x = 0; x <= across; x++)
        {
            for (int z = 0; z <= deep; z++)
            {
                AddTube(surfaces, FrameBlue, At(x, 0, z), At(x, high, z), 0.035f);
                for (int y = 1; y <= high; y++)
                {
                    if (x < across)
                        AddTube(surfaces, FrameYellow, At(x, y, z), At(x + 1, y, z), TubeRadius);
                    if (z < deep)
                        AddTube(surfaces, FrameYellow, At(x, y, z), At(x, y, z + 1), TubeRadius);
                }
            }
        }

        return surfaces.Build("Klettergeruest");
    }

    /// <summary>Kompaktbagger auf Raupen, der Ausleger zeigt nach +X.</summary>
    public static Node3D CreateExcavator()
    {
        var surfaces = new SurfaceBuilder();
        foreach (float z in new[] { -0.78f, 0.78f })
        {
            surfaces.Box(Track, new Vector3(0, 0.36f, z), new Vector3(1.9f, 0.56f, 0.38f));
            foreach (float x in new[] { -0.95f, 0.95f })
                surfaces.Lathe(Track, new Vector3(x, 0.36f, z - 0.19f), Vector3.Back, 16, false, new Vector2(0.01f, 0), new Vector2(0.28f, 0), new Vector2(0.28f, 0.38f), new Vector2(0.01f, 0.38f));
            for (float x = -0.75f; x <= 0.76f; x += 0.5f)
                surfaces.Lathe(CityMaterials.Metal, new Vector3(x, 0.30f, z + Math.Sign(z) * 0.18f), new Vector3(0, 0, Math.Sign(z)), 12, false, new Vector2(0.15f, 0.02f), new Vector2(0.01f, 0.03f));
        }

        surfaces.Box(CityMaterials.Dark, new Vector3(0, 0.62f, 0), new Vector3(1.1f, 0.24f, 1.3f));
        surfaces.Box(CityMaterials.CraneYellow, new Vector3(-0.35f, 1.05f, 0), new Vector3(1.9f, 0.62f, 1.6f));
        surfaces.Box(CityMaterials.CraneYellow, new Vector3(-0.85f, 1.48f, -0.1f), new Vector3(0.9f, 0.30f, 1.36f));
        // Kabine links, Rahmen dunkel, ringsum Glas
        surfaces.Box(Pane, new Vector3(0.10f, 1.86f, 0.36f), new Vector3(1.12f, 1.02f, 0.80f));
        surfaces.Box(CityMaterials.CraneYellow, new Vector3(0.08f, 2.42f, 0.36f), new Vector3(1.24f, 0.10f, 0.92f));
        foreach (float x in new[] { -0.48f, 0.66f })
        {
            foreach (float z in new[] { -0.05f, 0.77f })
                surfaces.Box(CityMaterials.Dark, new Vector3(x, 1.86f, z), new Vector3(0.07f, 1.06f, 0.07f));
        }

        var hinge = new Vector3(0.62f, 1.25f, -0.32f);
        var knee = new Vector3(2.0f, 2.75f, -0.32f);
        var wrist = new Vector3(3.05f, 1.25f, -0.32f);
        AddBeam(surfaces, CityMaterials.CraneYellow, hinge, knee, 0.24f);
        AddBeam(surfaces, CityMaterials.CraneYellow, knee, wrist, 0.20f);
        AddTube(surfaces, CityMaterials.Metal, hinge + new Vector3(0.1f, -0.25f, 0), hinge.Lerp(knee, 0.62f) + new Vector3(0.12f, -0.12f, 0), 0.05f);
        AddTube(surfaces, CityMaterials.Metal, hinge.Lerp(knee, 0.55f) + Vector3.Up * 0.2f, knee + new Vector3(0.18f, 0.12f, 0), 0.045f);
        // Löffel mit Zähnen
        surfaces.Box(CityMaterials.Dark, wrist + new Vector3(0.10f, -0.32f, 0), new Vector3(0.10f, 0.58f, 0.62f));
        surfaces.Box(CityMaterials.Dark, wrist + new Vector3(-0.16f, -0.58f, 0), new Vector3(0.56f, 0.08f, 0.62f));
        foreach (float z in new[] { -0.30f, 0.30f })
            surfaces.Box(CityMaterials.Dark, wrist + new Vector3(-0.12f, -0.38f, z), new Vector3(0.46f, 0.42f, 0.04f));
        for (int i = 0; i < 4; i++)
            surfaces.Box(CityMaterials.Metal, wrist + new Vector3(-0.50f, -0.58f, -0.24f + i * 0.16f), new Vector3(0.16f, 0.05f, 0.06f));
        return surfaces.Build("Bagger");
    }

    /// <summary>Offener Graben mit Aushub und der gelben Gasleitung.</summary>
    public static Node3D CreateTrench()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Floor(CityMaterials.Dark, new Vector3(0, 0.09f, 0), 2.5f, 1.3f);
        surfaces.Floor(CityMaterials.Soil, new Vector3(0, 0.10f, 0), 2.3f, 1.1f);
        // Der Rand steht etwas höher als der Grund, von oben wirkt die Grube dadurch tief.
        foreach (float z in new[] { -0.72f, 0.72f })
            surfaces.Box(CityMaterials.Soil, new Vector3(0, 0.17f, z), new Vector3(2.8f, 0.20f, 0.24f));
        foreach (float x in new[] { -1.35f, 1.35f })
            surfaces.Box(CityMaterials.Soil, new Vector3(x, 0.17f, 0), new Vector3(0.24f, 0.20f, 1.5f));
        AddTube(surfaces, GasYellow, new Vector3(-1.3f, 0.19f, 0.05f), new Vector3(-0.12f, 0.19f, 0.05f), 0.075f);
        AddTube(surfaces, GasYellow, new Vector3(0.10f, 0.24f, 0.0f), new Vector3(1.3f, 0.19f, 0.05f), 0.075f);
        for (int i = 0; i < 5; i++)
            surfaces.Lathe(CityMaterials.Soil, new Vector3(-1.1f + i * 0.55f, 0.06f, -1.35f - (i % 2) * 0.22f), Vector3.Up, 9, true, new Vector2(0.62f, 0), new Vector2(0.42f, 0.24f), new Vector2(0.18f, 0.42f + i % 3 * 0.08f), new Vector2(0.01f, 0.48f + i % 3 * 0.08f));
        return surfaces.Build("Baugrube");
    }

    /// <summary>Klemmen, mit denen die Feuerwehr das Rohr auf beiden Seiten zudrückt.</summary>
    public static Node3D CreatePipeClamps()
    {
        var surfaces = new SurfaceBuilder();
        foreach (float x in new[] { -0.55f, 0.62f })
        {
            surfaces.Box(CityMaterials.Red, new Vector3(x, 0.32f, 0.05f), new Vector3(0.12f, 0.08f, 0.42f));
            surfaces.Box(CityMaterials.Red, new Vector3(x, 0.14f, 0.05f), new Vector3(0.12f, 0.06f, 0.42f));
            AddTube(surfaces, CityMaterials.Metal, new Vector3(x, 0.34f, 0.05f), new Vector3(x, 0.72f, 0.05f), 0.025f);
            AddTube(surfaces, CityMaterials.Metal, new Vector3(x - 0.16f, 0.72f, 0.05f), new Vector3(x + 0.16f, 0.72f, 0.05f), 0.02f);
        }

        return surfaces.Build("Rohrklemmen");
    }

    /// <summary>Haufen aus Rahmen, Rohren und Bohlen. Ein Feld des Gerüsts hängt noch schief an der Wand.</summary>
    /// <param name="wallAt">Abstand der Wand von der Mitte.</param>
    public static Node3D CreateFallenScaffold(float wallAt)
    {
        var random = new Random(7);
        float Next(double from, double to) => (float)(from + random.NextDouble() * (to - from));
        var surfaces = new SurfaceBuilder();

        // Das stehengebliebene Feld
        const float bay = 2.4f;
        const float level = 2.0f;
        float back = -wallAt + 0.25f;
        for (int side = 0; side < 2; side++)
        {
            float x = 1.7f + side * bay;
            float lean = side == 0 ? -0.35f : -0.05f;
            foreach (float z in new[] { back, back + 0.75f })
                AddTube(surfaces, CityMaterials.Metal, new Vector3(x, 0.05f, z), new Vector3(x + lean, level * 3 + 0.9f, z + 0.06f), TubeRadius);
            for (int y = 1; y <= 3; y++)
                AddTube(surfaces, CityMaterials.Metal, new Vector3(x + lean * y / 3, y * level, back), new Vector3(x + lean * y / 3, y * level, back + 0.8f), TubeRadius);
        }

        for (int y = 1; y <= 3; y++)
        {
            var left = new Vector3(1.7f - 0.35f * y / 3, y * level + 0.04f, back + 0.38f);
            var right = new Vector3(1.7f + bay - 0.05f * y / 3, y * level + 0.04f, back + 0.38f);
            if (y == 3)
                left += new Vector3(0.2f, -1.1f, 0.25f);
            AddBeam(surfaces, FreshWood, left, right, PlankWidth, 0.045f);
            AddTube(surfaces, CityMaterials.Metal, left + new Vector3(0, 1, 0.40f), right + new Vector3(0, 1, 0.40f), TubeRadius);
        }

        AddTube(surfaces, CityMaterials.Metal, new Vector3(1.7f, 0.2f, back + 0.78f), new Vector3(1.7f + bay, level, back + 0.8f), TubeRadius);

        // Was heruntergekommen ist, liegt kreuz und quer.
        for (int i = 0; i < 16; i++)
        {
            Vector3 way = Vector3.Right.Rotated(Vector3.Up, Next(-0.9, 0.9)) + Vector3.Up * Next(-0.16, 0.16);
            var middle = new Vector3(Next(-2.0, 0.9), Next(0.22, 0.95), Next(-1.1, 1.0));
            float half = Next(0.9, 1.5);
            if (i % 3 == 0)
                AddBeam(surfaces, FreshWood, middle - way * half, middle + way * half, PlankWidth * 0.55f, 0.045f);
            else
                AddTube(surfaces, CityMaterials.Metal, middle - way * half, middle + way * half, TubeRadius);
        }

        foreach (float turn in new[] { 0.3f, -0.5f })
        {
            Vector3 along = Vector3.Right.Rotated(Vector3.Up, turn);
            Vector3 up = new Vector3(0, 0.30f, 1).Normalized().Rotated(Vector3.Up, turn);
            var foot = new Vector3(-1.4f + turn, 0.35f, -0.7f);
            foreach (float at in new[] { 0, 1.9f })
                AddTube(surfaces, CityMaterials.Metal, foot + along * at, foot + along * at + up * 1.4f, TubeRadius);
            foreach (float at in new[] { 0.1f, 1.3f })
                AddTube(surfaces, CityMaterials.Metal, foot + up * at, foot + along * 1.9f + up * at, TubeRadius);
        }

        return surfaces.Build("Geruest");
    }

    /// <summary>Totes Reh, liegt auf der Seite.</summary>
    public static Node3D CreateDeer()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Lathe(DeerFur, new Vector3(-0.42f, 0.17f, 0), Vector3.Right, 14, true, new Vector2(0.01f, 0), new Vector2(0.13f, 0.05f), new Vector2(0.18f, 0.25f), new Vector2(0.165f, 0.50f), new Vector2(0.17f, 0.72f), new Vector2(0.10f, 0.88f), new Vector2(0.01f, 0.92f));
        AddTube(surfaces, DeerFur, new Vector3(0.38f, 0.18f, 0.02f), new Vector3(0.68f, 0.13f, -0.16f), 0.07f);
        surfaces.Lathe(DeerFur, new Vector3(0.62f, 0.12f, -0.13f), new Vector3(1, -0.12f, -0.35f).Normalized(), 10, true, new Vector2(0.01f, 0), new Vector2(0.075f, 0.05f), new Vector2(0.06f, 0.16f), new Vector2(0.03f, 0.27f), new Vector2(0.005f, 0.29f));
        surfaces.Box(DeerFur, new Vector3(0.64f, 0.15f, -0.25f), new Vector3(0.05f, 0.03f, 0.13f));
        foreach ((float x, float bend, float lift) in new[] { (-0.32f, -0.12f, 0.10f), (-0.24f, 0.10f, 0.20f), (0.28f, 0.16f, 0.10f), (0.34f, 0.02f, 0.19f) })
        {
            var hip = new Vector3(x, lift, 0.10f);
            Vector3 knee = hip + new Vector3(bend, -0.03f, 0.32f);
            AddTube(surfaces, DeerFur, hip, knee, 0.034f);
            AddTube(surfaces, DeerFur, knee, knee + new Vector3(-bend * 0.7f, -0.02f, 0.30f), 0.020f);
        }

        return surfaces.Build("Reh");
    }

    /// <summary>Schräge Balken stützen die Hauswand ab. Die Wand liegt bei -Z.</summary>
    /// <param name="wallAt">Abstand der Wand von der Mitte.</param>
    public static Node3D CreateWallProps(float wallAt)
    {
        var surfaces = new SurfaceBuilder();
        foreach (float x in new[] { -1.75f, 1.75f })
        {
            surfaces.Box(FreshWood, new Vector3(x, 1.55f, -wallAt + 0.06f), new Vector3(0.28f, 2.9f, 0.06f));
            foreach (float height in new[] { 1.5f, 2.75f })
                AddBeam(surfaces, FreshWood, new Vector3(x, 0.12f, -wallAt + height * 0.72f + 0.35f), new Vector3(x, height, -wallAt + 0.10f), 0.13f);
            surfaces.Box(FreshWood, new Vector3(x, 0.11f, -wallAt + 1.6f), new Vector3(0.30f, 0.07f, 1.7f));
        }

        surfaces.Box(FreshWood, new Vector3(0, 2.75f, -wallAt + 0.12f), new Vector3(3.8f, 0.16f, 0.10f));
        return surfaces.Build("Abstuetzung");
    }

    /// <summary>Abgeplatzter Putz, Ziegelbrocken und Risse, wo das Auto in die Wand gefahren ist.</summary>
    /// <param name="wallAt">Abstand der Wand von der Mitte.</param>
    public static Node3D CreateWallDamage(float wallAt)
    {
        var random = new Random(11);
        float Next(double from, double to) => (float)(from + random.NextDouble() * (to - from));
        var surfaces = new SurfaceBuilder();
        // Ausgebrochene Stelle: vorn fehlt der Putz, dahinter liegt das Mauerwerk frei.
        for (int i = 0; i < 9; i++)
        {
            float angle = i * Mathf.Tau / 9;
            surfaces.Box(CityMaterials.Brick, new Vector3(Mathf.Cos(angle) * Next(0.55, 0.85), 0.80f + Mathf.Sin(angle) * Next(0.35, 0.55), -wallAt + 0.02f), new Vector3(Next(0.5, 0.8), Next(0.35, 0.55), 0.05f));
        }

        surfaces.Box(CityMaterials.Dark, new Vector3(0.05f, 0.72f, -wallAt + 0.03f), new Vector3(1.0f, 0.62f, 0.06f));
        foreach ((float x, float lean) in new[] { (-0.7f, -0.35f), (0.1f, 0.12f), (0.8f, 0.42f) })
        {
            var from = new Vector3(x, 1.15f, -wallAt + 0.035f);
            for (int i = 0; i < 6; i++)
            {
                Vector3 to = from + new Vector3(lean * 0.35f + Next(-0.13, 0.13), Next(0.24, 0.40), 0);
                AddBeam(surfaces, CityMaterials.Dark, from, to, 0.045f - i * 0.005f, 0.02f);
                from = to;
            }
        }

        for (int i = 0; i < 34; i++)
        {
            Vector3 right = Vector3.Right.Rotated(Vector3.Up, Next(0, Mathf.Tau));
            float size = Next(0.07, 0.24);
            surfaces.Box(i % 3 == 0 ? CityMaterials.Curb : CityMaterials.Brick, new Vector3(Next(-1.7, 1.7), 0.09f + size * 0.3f, -wallAt + Next(0.15, 1.1)), right, Vector3.Up.Rotated(right, Next(-0.5, 0.5)),
                new Vector3(size, size * 0.6f, size * 0.7f));
        }

        return surfaces.Build("Wandschaden");
    }

    /// <summary>Angebrochener Ast. Der Nullpunkt liegt an der Bruchstelle, der Ast zeigt nach +X.</summary>
    public static Node3D CreateBranch()
    {
        var root = new Node3D { Name = "Ast" };
        var surfaces = new SurfaceBuilder();
        surfaces.Hose(CityMaterials.Timber, new[] { Vector3.Zero, new Vector3(0.8f, -0.05f, 0.05f), new Vector3(1.7f, 0.08f, 0), new Vector3(2.7f, 0.02f, 0.1f) }, 0.085f, 0.085f);
        AddTube(surfaces, CityMaterials.Timber, new Vector3(1.2f, 0, 0), new Vector3(2.0f, 0.30f, 0.62f), 0.045f);
        AddTube(surfaces, CityMaterials.Timber, new Vector3(1.6f, 0.05f, 0), new Vector3(2.4f, 0.18f, -0.66f), 0.045f);
        // Helles, gesplittertes Holz an der Bruchstelle
        for (int i = 0; i < 5; i++)
            surfaces.Box(FreshWood, new Vector3(-0.05f, 0.07f * Mathf.Cos(i * 1.26f), 0.07f * Mathf.Sin(i * 1.26f)), new Vector3(0.22f + 0.05f * (i % 3), 0.03f, 0.03f));
        root.AddChild(surfaces.Build("Holz"));

        Node plants = GD.Load<PackedScene>("res://Assets/Stadt/pflanzen.glb").Instantiate();
        Mesh leaves = plants.GetNode<MeshInstance3D>("Ahorn_Laub").Mesh;
        plants.Free();
        // Zweige sind verkleinerte Stücke der Baumkrone.
        Vector3 middle = leaves.GetAabb().GetCenter();
        foreach ((Vector3 place, float size) in new[] { (new Vector3(2.0f, 0.1f, 0.3f), 0.30f), (new Vector3(2.7f, 0.1f, -0.2f), 0.26f) })
            root.AddChild(new MeshInstance3D { Mesh = leaves, MaterialOverride = CityMaterials.Foliage, Scale = Vector3.One * size, Position = place - middle * size });
        return root;
    }

    /// <summary>Ladesäule, das Kabel hängt am Halter.</summary>
    public static Node3D CreateCharger()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Box(CityMaterials.Curb, new Vector3(0, 0.12f, 0), new Vector3(0.7f, 0.12f, 0.5f));
        surfaces.Box(CityMaterials.White, new Vector3(0, 0.96f, 0), new Vector3(0.46f, 1.60f, 0.30f));
        surfaces.Box(ChargerGreen, new Vector3(0, 1.69f, 0), new Vector3(0.47f, 0.22f, 0.31f));
        surfaces.Box(CityMaterials.Dark, new Vector3(0, 1.34f, 0.155f), new Vector3(0.28f, 0.20f, 0.02f));
        surfaces.Hose(CityMaterials.Dark, new[] { new Vector3(0.24f, 1.15f, 0.10f), new Vector3(0.36f, 0.6f, 0.16f), new Vector3(0.30f, 0.35f, 0.2f), new Vector3(0.24f, 0.95f, 0.16f) }, 0.02f, 0.02f);
        return surfaces.Build("Ladesaeule");
    }

    /// <summary>Gullyrost, daneben Laub und Schlamm, die ihn verstopft haben.</summary>
    public static Node3D CreateDrain()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Box(CityMaterials.Dark, new Vector3(0, 0.085f, 0), new Vector3(0.52f, 0.02f, 0.52f));
        for (int i = 0; i < 5; i++)
            surfaces.Box(CityMaterials.Metal, new Vector3(-0.2f + i * 0.1f, 0.10f, 0), new Vector3(0.035f, 0.02f, 0.46f));
        return surfaces.Build("Gully");
    }

    private static void AddTube(SurfaceBuilder surfaces, Material material, Vector3 from, Vector3 to, float radius) =>
        surfaces.Lathe(material, from, (to - from).Normalized(), 8, true, new Vector2(0.001f, 0), new Vector2(radius, 0), new Vector2(radius, from.DistanceTo(to)), new Vector2(0.001f, from.DistanceTo(to)));

    /// <summary>Balken oder Bohle zwischen zwei Punkten.</summary>
    /// <param name="height">0 für einen quadratischen Querschnitt.</param>
    private static void AddBeam(SurfaceBuilder surfaces, Material material, Vector3 from, Vector3 to, float width, float height = 0)
    {
        Vector3 along = (to - from).Normalized();
        Vector3 side = along.Cross(Mathf.Abs(along.Y) > 0.95f ? Vector3.Back : Vector3.Up).Normalized();
        surfaces.Box(material, (from + to) / 2, along, side.Cross(along).Normalized(), new Vector3(from.DistanceTo(to), height > 0 ? height : width, width));
    }
}
