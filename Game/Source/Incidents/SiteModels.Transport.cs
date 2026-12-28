using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Lastzug, Rangierlok, Güterwagen und Sportflugzeug.</summary>
public static partial class SiteModels
{
    /// <summary>Länge einer Zughälfte, also von halber Lok oder einem kurzen Güterwagen.</summary>
    public const float RailPart = 6.5f;

    private const float FloorOfTrailer = 1.25f;

    private static readonly Material TruckPaint = CityMaterials.Plain("zugmaschine", new Color(0.10f, 0.24f, 0.42f), 0.3f, 0.2f);
    private static readonly Material Tarpaulin = CityMaterials.Plain("lkw-plane", new Color(0.70f, 0.69f, 0.64f), 0.75f);
    private static readonly Material TarpaulinFold = CityMaterials.Plain("lkw-plane-falte", new Color(0.58f, 0.57f, 0.53f), 0.8f);
    private static readonly Material LocoPaint = CityMaterials.Plain("rangierlok", new Color(0.62f, 0.27f, 0.05f), 0.4f, 0.1f);
    private static readonly Material WagonPaint = CityMaterials.Plain("gueterwagen", new Color(0.30f, 0.15f, 0.10f), 0.7f);
    private static readonly Material PlanePaint = CityMaterials.Plain("sportflugzeug", new Color(0.86f, 0.87f, 0.86f), 0.25f, 0.1f);
    private static readonly Material PlaneStripe = CityMaterials.Plain("sportflugzeug-streifen", new Color(0.08f, 0.22f, 0.45f), 0.3f, 0.1f);

    /// <summary>Zugmaschine, blickt nach Westen (-X).</summary>
    public static Node3D CreateTractor()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Box(CityMaterials.Dark, new Vector3(0, 0.78f, 0), new Vector3(5.9f, 0.32f, 0.95f));
        // Fahrerhaus mit schräger Frontscheibe
        surfaces.Box(TruckPaint, new Vector3(-1.95f, 1.45f, 0), new Vector3(2.0f, 1.3f, 2.46f));
        surfaces.Box(TruckPaint, new Vector3(-1.75f, 2.55f, 0), new Vector3(1.6f, 0.95f, 2.40f));
        surfaces.Box(TruckPaint, new Vector3(-1.62f, 3.18f, 0), new Vector3(1.86f, 0.34f, 2.42f));
        surfaces.Box(TruckPaint, new Vector3(-1.35f, 3.48f, 0), new Vector3(1.2f, 0.3f, 2.1f));
        const float half = 1.17f;
        var low = -2.97f;
        var high = -2.52f;
        surfaces.Quad(Pane, new Vector3(low, 2.08f, -half), new Vector3(low, 2.08f, half), new Vector3(high, 3.05f, half), new Vector3(high, 3.05f, -half));
        foreach (float side in new[] { -1f, 1f })
        {
            surfaces.Box(Pane, new Vector3(-2.0f, 2.5f, side * 1.215f), new Vector3(0.86f, 0.72f, 0.03f));
            surfaces.Box(CityMaterials.Dark, new Vector3(-1.92f, 1.55f, side * 1.235f), new Vector3(1.0f, 0.03f, 0.02f));
            surfaces.Box(CityMaterials.Dark, new Vector3(-2.75f, 2.45f, side * 1.45f), new Vector3(0.12f, 0.75f, 0.24f));
            surfaces.Box(CityMaterials.White, new Vector3(-2.96f, 1.02f, side * 0.92f), new Vector3(0.06f, 0.24f, 0.42f));
            // Tank und Trittstufen
            surfaces.Lathe(CityMaterials.Metal, new Vector3(-0.35f, 0.75f, side * 0.95f), Vector3.Right, 16, false, new Vector2(0.01f, 0), new Vector2(0.32f, 0), new Vector2(0.32f, 1.2f), new Vector2(0.01f, 1.2f));
            surfaces.Box(CityMaterials.Dark, new Vector3(-1.5f, 0.55f, side * 1.12f), new Vector3(0.5f, 0.12f, 0.24f));
        }

        surfaces.Box(CityMaterials.Dark, new Vector3(-2.97f, 1.45f, 0), new Vector3(0.05f, 0.62f, 1.7f));
        for (int i = 0; i < 4; i++)
            surfaces.Box(CityMaterials.Metal, new Vector3(-3.0f, 1.25f + i * 0.14f, 0), new Vector3(0.03f, 0.03f, 1.6f));
        surfaces.Box(CityMaterials.Dark, new Vector3(-2.95f, 0.62f, 0), new Vector3(0.16f, 0.34f, 2.44f));
        // Sattelplatte
        surfaces.Lathe(CityMaterials.Metal, new Vector3(1.6f, 0.96f, 0), Vector3.Up, 18, false, new Vector2(0.5f, 0), new Vector2(0.5f, 0.1f), new Vector2(0.01f, 0.12f));
        AddTruckAxle(surfaces, -1.75f, 1.04f, false);
        AddTruckAxle(surfaces, 1.65f, 0.98f, true);
        return surfaces.Build("Zugmaschine");
    }

    /// <summary>Auflieger mit Plane, 13,6 Meter lang. Die Achsen sitzen hinten (+X).</summary>
    public static Node3D CreateTrailer()
    {
        const float half = 6.8f;
        var root = new Node3D { Name = "Auflieger" };
        var surfaces = new SurfaceBuilder();
        surfaces.Box(CityMaterials.Dark, new Vector3(0, FloorOfTrailer - 0.12f, 0), new Vector3(2 * half, 0.24f, 2.4f));
        surfaces.Box(CityMaterials.Metal, new Vector3(0, FloorOfTrailer + 0.05f, 0), new Vector3(2 * half, 0.12f, 2.52f));
        foreach (float side in new[] { -1f, 1f })
        {
            surfaces.Box(CityMaterials.Dark, new Vector3(-2.6f, 0.45f, side * 0.8f), new Vector3(0.12f, 0.9f, 0.12f));
            surfaces.Box(CityMaterials.Metal, new Vector3(0.6f, 0.68f, side * 1.18f), new Vector3(4.6f, 0.5f, 0.05f));
            surfaces.Box(CityMaterials.Red, new Vector3(half + 0.02f, 0.95f, side * 0.95f), new Vector3(0.05f, 0.16f, 0.42f));
        }

        foreach (float axle in new[] { 3.0f, 4.3f, 5.6f })
            AddTruckAxle(surfaces, axle, 1.04f, true);
        surfaces.Box(CityMaterials.Dark, new Vector3(half - 0.2f, 0.62f, 0), new Vector3(0.1f, 0.16f, 2.3f));
        // Gerippe, das nach dem Brand der Plane stehen bleibt
        for (int i = 0; i <= 5; i++)
        {
            float x = -half + 0.06f + i * (2 * half - 0.12f) / 5;
            foreach (float side in new[] { -1f, 1f })
                surfaces.Box(CityMaterials.Metal, new Vector3(x, FloorOfTrailer + 1.4f, side * 1.2f), new Vector3(0.08f, 2.7f, 0.08f));
            surfaces.Box(CityMaterials.Metal, new Vector3(x, FloorOfTrailer + 2.72f, 0), new Vector3(0.08f, 0.08f, 2.4f));
        }

        // Paletten, die unter der Plane zum Vorschein kommen
        for (int i = 0; i < 8; i++)
        {
            foreach (float side in new[] { -0.6f, 0.6f })
                surfaces.Box(CityMaterials.Timbering, new Vector3(-half + 1 + i * 1.65f, FloorOfTrailer + 0.68f, side), new Vector3(1.2f, 1.1f, 1.05f));
        }

        root.AddChild(surfaces.Build("Fahrgestell"));
        var cover = new SurfaceBuilder();
        cover.Box(Tarpaulin, new Vector3(0, FloorOfTrailer + 1.46f, 0), new Vector3(2 * half, 2.7f, 2.5f));
        for (int i = 0; i < 17; i++)
        {
            foreach (float side in new[] { -1f, 1f })
                cover.Box(TarpaulinFold, new Vector3(-half + 0.4f + i * 0.8f, FloorOfTrailer + 1.46f, side * 1.255f), new Vector3(0.05f, 2.62f, 0.02f));
        }

        root.AddChild(cover.Build("Plane"));
        return root;
    }

    private static void AddTruckAxle(SurfaceBuilder surfaces, float x, float outside, bool isDouble)
    {
        const float radius = 0.5f;
        foreach (float side in new[] { -1f, 1f })
        {
            float width = isDouble ? 0.52f : 0.30f;
            var hub = new Vector3(x, radius, side * (outside - width + 0.17f));
            var axis = new Vector3(0, 0, side);
            surfaces.Lathe(Rubber, hub, axis, 20, false, new Vector2(0.01f, 0), new Vector2(radius, 0), new Vector2(radius, width), new Vector2(0.29f, width));
            surfaces.Lathe(CityMaterials.Metal, hub, axis, 14, false, new Vector2(0.29f, width - 0.03f), new Vector2(0.12f, isDouble ? width - 0.14f : width), new Vector2(0.01f, isDouble ? width - 0.14f : width));
        }
    }

    /// <summary>Teil 0 bis 3 des Rangierzugs von West nach Ost: Motorvorbau und Führerhaus der Lok, danach zwei Güterwagen.</summary>
    public static Node3D CreateTrainPart(int part)
    {
        var surfaces = new SurfaceBuilder();
        if (part < 2)
        {
            surfaces.Box(CityMaterials.Anthracite, new Vector3(0, 1.02f, 0), new Vector3(RailPart, 0.42f, 2.9f));
            if (part == 0)
                AddEngineHood(surfaces);
            else
                AddCab(surfaces);
        }
        else
        {
            AddWagon(surfaces, part);
        }

        foreach (float axle in part < 2 ? new[] { -1.5f, 1.5f } : new[] { -1.9f, 1.9f })
        {
            foreach (float side in new[] { -1f, 1f })
                surfaces.Lathe(CityMaterials.Rail, new Vector3(axle, 0.68f, side * 0.68f), new Vector3(0, 0, side), 20, false, new Vector2(0.01f, 0), new Vector2(0.5f, 0), new Vector2(0.48f, 0.12f), new Vector2(0.2f, 0.10f), new Vector2(0.01f, 0.16f));
            surfaces.Box(CityMaterials.Dark, new Vector3(axle, 0.68f, 0), new Vector3(0.14f, 0.14f, 2.1f));
        }

        // Puffer an den Enden des Fahrzeugs
        foreach (int end in part switch { 0 => new[] { -1 }, 1 => new[] { 1 }, _ => new[] { -1, 1 } })
        {
            foreach (float side in new[] { -0.88f, 0.88f })
                surfaces.Lathe(CityMaterials.Dark, new Vector3(end * (RailPart / 2 - 0.35f), 1.05f, side), new Vector3(end, 0, 0), 14, false, new Vector2(0.09f, 0), new Vector2(0.09f, 0.28f), new Vector2(0.23f, 0.29f), new Vector2(0.23f, 0.34f), new Vector2(0.01f, 0.35f));
        }

        return surfaces.Build("Zugteil" + part);
    }

    private static void AddEngineHood(SurfaceBuilder surfaces)
    {
        const float left = -RailPart / 2 + 0.7f;
        const float length = RailPart - 0.7f;
        surfaces.Box(LocoPaint, new Vector3(left + length / 2, 2.05f, 0), new Vector3(length, 1.65f, 1.9f));
        surfaces.Box(LocoPaint, new Vector3(left + length / 2, 2.95f, 0), new Vector3(length, 0.18f, 1.6f));
        surfaces.Box(CityMaterials.White, new Vector3(left + length / 2, 1.38f, 0), new Vector3(length + 0.02f, 0.14f, 1.94f));
        // Wartungsklappen, Kühlergitter und Auspuff
        for (int i = 0; i < 5; i++)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                surfaces.Box(CityMaterials.Dark, new Vector3(left + 0.6f + i * 1.12f, 2.05f, side * 0.955f), new Vector3(0.03f, 1.3f, 0.02f));
                if (i % 2 == 0)
                    surfaces.Box(CityMaterials.Dark, new Vector3(left + 1.15f + i * 1.12f, 2.25f, side * 0.96f), new Vector3(0.8f, 0.6f, 0.03f));
            }
        }

        surfaces.Box(CityMaterials.Dark, new Vector3(left - 0.01f, 2.1f, 0), new Vector3(0.05f, 1.1f, 1.3f));
        surfaces.Lathe(CityMaterials.Dark, new Vector3(1.2f, 3.0f, 0.3f), Vector3.Up, 12, false, new Vector2(0.14f, 0), new Vector2(0.14f, 0.45f), new Vector2(0.01f, 0.45f));
        AddLocoFront(surfaces, -1);
    }

    private static void AddCab(SurfaceBuilder surfaces)
    {
        const float cab = -1.75f;
        surfaces.Box(LocoPaint, new Vector3(cab, 1.85f, 0), new Vector3(2.6f, 1.25f, 2.86f));
        surfaces.Box(Pane, new Vector3(cab, 2.88f, 0), new Vector3(2.5f, 0.86f, 2.78f));
        foreach (float x in new[] { -1.22f, 0, 1.22f })
        {
            foreach (float side in new[] { -1.38f, 1.38f })
                surfaces.Box(LocoPaint, new Vector3(cab + x, 2.88f, side), new Vector3(0.14f, 0.88f, 0.08f));
        }

        surfaces.Box(CityMaterials.White, new Vector3(cab, 3.45f, 0), new Vector3(2.9f, 0.26f, 3.0f));
        surfaces.Box(LocoPaint, new Vector3(1.05f, 1.95f, 0), new Vector3(3.0f, 1.45f, 1.9f));
        surfaces.Box(CityMaterials.White, new Vector3(1.05f, 1.38f, 0), new Vector3(3.02f, 0.14f, 1.94f));
        surfaces.Box(CityMaterials.Dark, new Vector3(1.1f, 2.05f, 0.96f), new Vector3(1.6f, 0.7f, 0.02f));
        AddLocoFront(surfaces, 1);
    }

    /// <summary>Rangierertritt mit Geländer, Lampen und gestreifter Pufferbohle.</summary>
    private static void AddLocoFront(SurfaceBuilder surfaces, int end)
    {
        float x = end * (RailPart / 2 - 0.36f);
        for (int i = -4; i <= 4; i++)
            surfaces.Box(i % 2 == 0 ? CityMaterials.CraneYellow : CityMaterials.Dark, new Vector3(x + end * 0.02f, 1.02f, i * 0.32f), new Vector3(0.06f, 0.44f, 0.32f));
        foreach (float side in new[] { -1.35f, 1.35f })
        {
            surfaces.Box(CityMaterials.CraneYellow, new Vector3(x - end * 0.1f, 1.75f, side), new Vector3(0.05f, 1.1f, 0.05f));
            surfaces.Box(CityMaterials.CraneYellow, new Vector3(x - end * 1.4f, 2.28f, side), new Vector3(2.7f, 0.05f, 0.05f));
            surfaces.Box(CityMaterials.White, new Vector3(x - end * 0.36f, 2.55f, side * 0.45f), new Vector3(0.08f, 0.2f, 0.2f));
        }
    }

    /// <summary>Kurzer offener Güterwagen, der eine mit Holz, der andere mit Schrott beladen.</summary>
    private static void AddWagon(SurfaceBuilder surfaces, int part)
    {
        const float length = RailPart - 0.8f;
        surfaces.Box(CityMaterials.Anthracite, new Vector3(0, 1.08f, 0), new Vector3(length, 0.3f, 2.7f));
        foreach (float side in new[] { -1.38f, 1.38f })
        {
            surfaces.Box(WagonPaint, new Vector3(0, 1.95f, side), new Vector3(length, 1.45f, 0.08f));
            for (int i = 0; i <= 5; i++)
                surfaces.Box(WagonPaint, new Vector3(-length / 2 + 0.06f + i * (length - 0.12f) / 5, 1.95f, side * 1.03f), new Vector3(0.12f, 1.5f, 0.1f));
        }

        foreach (float end in new[] { -1f, 1f })
            surfaces.Box(WagonPaint, new Vector3(end * (length / 2 - 0.04f), 1.95f, 0), new Vector3(0.08f, 1.45f, 2.7f));
        for (int i = 0; i < 14; i++)
        {
            float x = Mathf.Sin(i * 4.1f) * length * 0.38f;
            float z = Mathf.Sin(i * 2.7f) * 1.0f;
            Vector3 right = Vector3.Right.Rotated(Vector3.Up, i * 1.3f);
            if (part == 2)
                surfaces.Box(CityMaterials.Timbering, new Vector3(0, 1.6f + i / 5 * 0.4f, -1.05f + i % 5 * 0.52f), new Vector3(length - 0.4f, 0.36f, 0.46f));
            else
                surfaces.Box(i % 3 == 0 ? CityMaterials.Metal : CityMaterials.Rail, new Vector3(x, 2.2f + 0.05f * (i % 4), z), right, Vector3.Up.Rotated(right, 0.4f * Mathf.Sin(i)), new Vector3(1.5f, 0.5f, 0.9f));
        }
    }

    /// <summary>
    /// Abgestürztes Sportflugzeug mit vier Sitzen, Tiefdecker. Es liegt mit der Nase im Acker, blickt nach Westen (-X), der linke Flügel ist abgerissen.
    /// </summary>
    public static Node3D CreatePlane()
    {
        var root = new Node3D { Name = "Flugzeug" };
        var body = new SurfaceBuilder();
        Vector3 back = Vector3.Right;
        // Rumpf, nach hinten schlank
        body.Lathe(PlanePaint, new Vector3(-2.2f, 0, 0), back, 18, true,
            new Vector2(0.20f, 0), new Vector2(0.42f, 0.12f), new Vector2(0.52f, 0.5f), new Vector2(0.60f, 1.4f), new Vector2(0.60f, 2.6f), new Vector2(0.46f, 3.6f), new Vector2(0.26f, 5.2f), new Vector2(0.10f, 6.1f), new Vector2(0.01f, 6.2f));
        foreach (float side in new[] { -1f, 1f })
            body.Box(PlaneStripe, new Vector3(0.6f, 0.08f, side * 0.585f), new Vector3(3.0f, 0.12f, 0.05f));
        // Kabine
        body.Box(PlanePaint, new Vector3(0.25f, 0.92f, 0), new Vector3(1.5f, 0.08f, 0.92f));
        foreach (float x in new[] { -0.5f, 0.25f, 1.0f })
        {
            foreach (float side in new[] { -0.45f, 0.45f })
                body.Box(PlanePaint, new Vector3(x, 0.68f, side), new Vector3(0.07f, 0.5f, 0.06f));
        }

        body.Quad(Pane, new Vector3(-1.1f, 0.48f, -0.42f), new Vector3(-1.1f, 0.48f, 0.42f), new Vector3(-0.5f, 0.92f, 0.42f), new Vector3(-0.5f, 0.92f, -0.42f));
        body.Box(Pane, new Vector3(0.25f, 0.68f, 0), new Vector3(1.45f, 0.44f, 0.86f));
        body.Quad(Pane, new Vector3(1.8f, 0.5f, 0.38f), new Vector3(1.8f, 0.5f, -0.38f), new Vector3(1.0f, 0.92f, -0.42f), new Vector3(1.0f, 0.92f, 0.42f));
        // Rechter Flügel hält noch, vom linken steht nur der Stumpf.
        body.Box(PlanePaint, new Vector3(0.15f, -0.28f, -2.7f), Vector3.Right, new Vector3(0, 1, -0.08f).Normalized(), new Vector3(1.45f, 0.17f, 4.6f));
        body.Box(PlaneStripe, new Vector3(0.15f, -0.44f, -4.75f), Vector3.Right, new Vector3(0, 1, -0.08f).Normalized(), new Vector3(1.47f, 0.18f, 0.55f));
        body.Box(PlanePaint, new Vector3(0.15f, -0.30f, 0.95f), new Vector3(1.45f, 0.17f, 0.9f));
        body.Box(CityMaterials.Metal, new Vector3(0.05f, -0.30f, 1.5f), new Vector3(0.7f, 0.08f, 0.35f));
        // Leitwerk
        body.Box(PlanePaint, new Vector3(3.55f, 0.12f, 0), new Vector3(0.8f, 0.08f, 3.1f));
        body.Box(PlaneStripe, new Vector3(3.62f, 0.75f, 0), new Vector3(0.75f, 1.25f, 0.08f));
        // Fahrwerk, vorn weggeknickt
        body.Box(CityMaterials.Metal, new Vector3(0.6f, -0.62f, -1.3f), new Vector3(0.07f, 0.55f, 0.07f));
        body.Lathe(Rubber, new Vector3(0.6f, -0.9f, -1.36f), Vector3.Back, 14, false, new Vector2(0.01f, 0), new Vector2(0.19f, 0), new Vector2(0.19f, 0.13f), new Vector2(0.01f, 0.13f));
        // Verbogene Luftschraube
        body.Lathe(CityMaterials.Dark, new Vector3(-2.2f, 0, 0), Vector3.Left, 12, true, new Vector2(0.18f, 0), new Vector2(0.10f, 0.2f), new Vector2(0.01f, 0.3f));
        foreach (float blade in new[] { 0.5f, 0.5f + Mathf.Pi })
        {
            Vector3 way = new Vector3(0.35f, Mathf.Sin(blade), Mathf.Cos(blade)).Normalized();
            body.Box(CityMaterials.Dark, new Vector3(-2.3f, 0, 0) + way * 0.45f, way, way.Cross(Vector3.Right).Normalized(), new Vector3(0.85f, 0.03f, 0.13f));
        }

        MeshInstance3D hull = body.Build("Rumpf");
        hull.Position = new Vector3(0, 0.72f, 0);
        hull.Rotation = new Vector3(0.10f, 0, 0.16f);
        root.AddChild(hull);

        var wing = new SurfaceBuilder();
        wing.Box(PlanePaint, Vector3.Zero, new Vector3(1.45f, 0.17f, 3.7f));
        wing.Box(PlaneStripe, new Vector3(0, 0, 1.6f), new Vector3(1.47f, 0.18f, 0.55f));
        wing.Box(CityMaterials.Metal, new Vector3(-0.1f, 0, -1.95f), new Vector3(0.6f, 0.07f, 0.3f));
        MeshInstance3D torn = wing.Build("Fluegel");
        torn.Position = new Vector3(2.4f, 0.24f, 3.0f);
        torn.Rotation = new Vector3(0.07f, 0.9f, -0.1f);
        root.AddChild(torn);
        return root;
    }

    /// <summary>Aufgerissene Erde hinter dem Flugzeug und verstreute Trümmer. Es kam von Osten.</summary>
    public static Node3D CreateFurrow()
    {
        var surfaces = new SurfaceBuilder();
        for (int i = 0; i < 9; i++)
            SiteProps.AddBlot(surfaces, CityMaterials.Furrow, new Vector3(-2.2f + i * 1.9f, 0.05f + i * 0.0015f, 0.25f * Mathf.Sin(i * 1.3f)), 1.5f, 0.75f - i * 0.05f, i);
        for (int i = 0; i < 22; i++)
        {
            Vector3 right = Vector3.Right.Rotated(Vector3.Up, i * 1.9f);
            var place = new Vector3(-2.5f + i * 0.65f, 0.12f, Mathf.Sin(i * 2.6f) * (1.4f + i * 0.09f));
            Material material = (i % 4) switch { 0 => CityMaterials.Dark, 1 => PlaneStripe, _ => PlanePaint };
            surfaces.Box(material, place, right, Vector3.Up.Rotated(right, 0.5f * Mathf.Sin(i)), new Vector3(0.18f + 0.09f * (i % 4), 0.03f, 0.16f + 0.05f * (i % 3)));
        }

        for (int i = 0; i < 10; i++)
        {
            Vector3 right = Vector3.Right.Rotated(Vector3.Up, i * 2.2f);
            surfaces.Box(CityMaterials.Furrow, new Vector3(-3.0f + 0.35f * Mathf.Cos(i), 0.12f, -0.9f + i * 0.2f), right, Vector3.Up.Rotated(right, 0.5f), new Vector3(0.45f, 0.28f, 0.35f));
        }

        return surfaces.Build("Schneise");
    }
}
