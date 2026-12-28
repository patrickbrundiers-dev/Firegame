using System.Collections.Generic;
using FireCommand.Domain.Vehicles;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Units;

/// <summary>Was ein Trupp beim Aufbau des Löschangriffs vom Fahrzeug zum Ziel trägt.</summary>
public enum SetupGear
{
    Distributor,
    Standpipe,
    HoseBasket
}

/// <summary>
/// Gerät in der Hand einer Einsatzkraft. Der Griff liegt im Ursprung, +Z zeigt nach vorn. Im Trupp trägt jeder etwas
/// anderes: einer den Spreizer, der zweite das Schneidgerät.
/// </summary>
public sealed class HandTool
{
    private static readonly Dictionary<(Tool, bool), HandTool> Cache = new();
    private static readonly Dictionary<SetupGear, HandTool> Gear = new();

    private static readonly Material Orange = CityMaterials.Plain("warnorange", new Color(0.80f, 0.20f, 0.02f), 0.6f);
    private static readonly Material Yellow = CityMaterials.Plain("werkzeuggelb", new Color(0.82f, 0.60f, 0.03f), 0.5f);
    private static readonly Material BagRed = CityMaterials.Plain("notfallrucksack", new Color(0.52f, 0.035f, 0.03f), 0.75f);
    private static readonly Material Reflex = CityMaterials.Plain("reflexstreifen", new Color(0.80f, 0.82f, 0.80f), 0.35f, 0.2f);
    private static readonly Material Handle = CityMaterials.Plain("werkzeugstiel", new Color(0.62f, 0.43f, 0.20f), 0.7f);
    private static readonly Material Steel = CityMaterials.Plain("werkzeugstahl", new Color(0.30f, 0.31f, 0.33f), 0.35f, 0.8f);
    private static readonly Material Screen = CityMaterials.Plain("bildschirm", new Color(0.05f, 0.24f, 0.18f), 0.2f);

    private readonly Mesh _mesh;

    private HandTool(Mesh mesh, float drop, bool isLong)
    {
        _mesh = mesh;
        Drop = drop;
        IsLong = isLong;
    }

    /// <summary>Wie weit es unter die Hand reicht. So hoch liegt der Griff, wenn es am Boden steht.</summary>
    public float Drop { get; }

    /// <summary>Axt und Brechstange hängen am Gürtel, wenn die Hände gebraucht werden.</summary>
    public bool IsLong { get; }

    /// <returns>null, wenn dieser Trupp dafür keine zweite Hand braucht.</returns>
    public static HandTool Of(Tool tool, bool isSecond)
    {
        if (Cache.TryGetValue((tool, isSecond), out HandTool known))
            return known;

        HandTool created = tool switch
        {
            Tool.EntryTools => isSecond ? new HandTool(ThermalCamera(), 0.2f, false) : new HandTool(Axe(), 0.1f, true),
            Tool.RescueTools => isSecond ? new HandTool(Cutter(), 0.2f, false) : new HandTool(Spreader(), 0.2f, false),
            Tool.CutOffSaw => isSecond ? null : new HandTool(CutOffSaw(), 0.2f, false),
            Tool.SafetyBag => isSecond ? null : new HandTool(SafetyBag(), 0.40f, false),
            Tool.EmergencyBag => isSecond ? new HandTool(Monitor(), 0.32f, false) : new HandTool(Backpack(), 0.56f, false),
            Tool.DoctorCase => isSecond ? new HandTool(Monitor(), 0.32f, false) : new HandTool(DoctorCase(), 0.40f, false),
            Tool.Cones => new HandTool(Cones(), 0.56f, false),
            Tool.Extinguisher => isSecond ? null : new HandTool(Extinguisher(), 0.52f, false),
            _ => null
        };
        Cache.Add((tool, isSecond), created);
        return created;
    }

    /// <summary>Material für den Aufbau, das am Ziel verbaut wird.</summary>
    public static HandTool Of(SetupGear gear)
    {
        if (!Gear.TryGetValue(gear, out HandTool created))
        {
            created = gear switch
            {
                SetupGear.Distributor => new HandTool(Distributor(), 0.42f, false),
                SetupGear.Standpipe => new HandTool(Standpipe(), 0.55f, false),
                _ => new HandTool(HoseBasket(), 0.42f, false)
            };
            Gear.Add(gear, created);
        }

        return created;
    }

    public MeshInstance3D CreateNode() => new() { Name = "Geraet", Mesh = _mesh };

    /// <summary>Verteiler am Tragegriff: ein B-Eingang, drei Abgänge mit Handrädern.</summary>
    private static ArrayMesh Distributor()
    {
        var body = new SurfaceBuilder();
        Vector3 middle = new(0, -0.24f, 0);
        body.Lathe(CityMaterials.Red, middle + Vector3.Forward * 0.18f, Vector3.Back, 14, true, new(0.05f, 0), new(0.055f, 0.12f), new(0.09f, 0.2f), new(0.05f, 0.3f));
        foreach (float side in new[] { -1f, 0f, 1f })
        {
            Vector3 way = new Vector3(side * 0.7f, 0, 1).Normalized();
            body.Lathe(CityMaterials.Red, middle + way * 0.05f, way, 12, true, new(0.035f, 0), new(0.035f, 0.17f));
            body.Lathe(Steel, middle + way * 0.21f, way, 12, true, new(0.045f, 0), new(0.045f, 0.05f), new(0.001f, 0.05f));
            body.Lathe(CityMaterials.Dark, middle + way * 0.13f + Vector3.Up * 0.03f, Vector3.Up, 10, true, new(0.012f, 0), new(0.012f, 0.05f), new(0.035f, 0.05f), new(0.035f, 0.065f), new(0.001f, 0.065f));
        }

        body.Lathe(Steel, middle + Vector3.Forward * 0.23f, Vector3.Back, 12, true, new(0.001f, 0), new(0.058f, 0), new(0.058f, 0.06f));
        Strap(body, 0.12f, -0.2f);
        return body.BuildMesh();
    }

    /// <summary>Standrohr mit zwei Abgängen, dazu der Hydrantenschlüssel.</summary>
    private static ArrayMesh Standpipe()
    {
        var body = new SurfaceBuilder();
        body.Lathe(Steel, new Vector3(0, -0.55f, 0.05f), Vector3.Up, 14, true, new(0.001f, 0), new(0.06f, 0), new(0.06f, 0.08f), new(0.032f, 0.10f), new(0.032f, 0.75f), new(0.05f, 0.80f), new(0.001f, 0.84f));
        foreach (float side in new[] { -1f, 1f })
            body.Lathe(CityMaterials.Red, new Vector3(0, 0.18f, 0.05f), Vector3.Right * side, 12, true, new(0.03f, 0), new(0.03f, 0.13f), new(0.045f, 0.13f), new(0.045f, 0.19f), new(0.001f, 0.19f));
        body.Lathe(Handle, new Vector3(0.05f, -0.5f, -0.06f), Vector3.Up, 8, false, new(0.014f, 0), new(0.014f, 0.85f));
        body.Box(Steel, new Vector3(0.05f, 0.35f, -0.06f), new Vector3(0.03f, 0.03f, 0.4f));
        return body.BuildMesh();
    }

    /// <summary>Tragekorb mit C-Schläuchen in Buchten.</summary>
    private static ArrayMesh HoseBasket()
    {
        var body = new SurfaceBuilder();
        for (int i = 0; i < 5; i++)
            body.Box(CityMaterials.HoseFabric(false), new Vector3((i - 2) * 0.034f, -0.25f, 0), new Vector3(0.026f, 0.24f, 0.62f));
        foreach (float z in new[] { -0.2f, 0.2f })
        {
            body.Box(Steel, new Vector3(0, -0.385f, z), new Vector3(0.20f, 0.02f, 0.03f));
            foreach (float side in new[] { -1f, 1f })
                body.Box(Steel, new Vector3(side * 0.095f, -0.26f, z), new Vector3(0.012f, 0.26f, 0.03f));
        }

        Strap(body, 0.2f, -0.12f);
        return body.BuildMesh();
    }

    private static ArrayMesh Axe()
    {
        var body = new SurfaceBuilder();
        // Feuerwehraxt und Brechstange zusammen, wie sie der Angriffstrupp trägt
        body.Lathe(Handle, new Vector3(0, 0, -0.42f), Vector3.Back, 8, true, new(0.016f, 0), new(0.018f, 0.4f), new(0.016f, 0.82f));
        body.Box(CityMaterials.Red, new Vector3(0, -0.02f, 0.38f), new Vector3(0.035f, 0.17f, 0.10f));
        body.Box(Steel, new Vector3(0, -0.13f, 0.38f), new Vector3(0.014f, 0.08f, 0.16f));
        body.Box(Steel, new Vector3(0, 0.10f, 0.38f), new Vector3(0.022f, 0.09f, 0.022f));
        Vector3 bar = new(-0.05f, 0, 0);
        body.Lathe(Steel, bar + new Vector3(0, 0, -0.40f), Vector3.Back, 6, false, new(0.014f, 0), new(0.014f, 0.76f));
        body.Box(Steel, bar + new Vector3(0, -0.04f, 0.38f), new Vector3(0.05f, 0.10f, 0.03f));
        body.Box(Steel, bar + new Vector3(0, 0.02f, -0.44f), new Vector3(0.045f, 0.02f, 0.10f));
        return body.BuildMesh();
    }

    private static ArrayMesh ThermalCamera()
    {
        var body = new SurfaceBuilder();
        body.Box(CityMaterials.Dark, new Vector3(0, -0.02f, 0), new Vector3(0.045f, 0.14f, 0.05f));
        body.Box(Yellow, new Vector3(0, 0.09f, 0.04f), new Vector3(0.12f, 0.11f, 0.18f));
        body.Box(Screen, new Vector3(0, 0.09f, -0.055f), new Vector3(0.09f, 0.075f, 0.012f));
        body.Lathe(CityMaterials.Dark, new Vector3(0, 0.09f, 0.13f), Vector3.Back, 12, true, new(0.032f, 0), new(0.036f, 0.04f), new(0.001f, 0.035f));
        return body.BuildMesh();
    }

    private static ArrayMesh Spreader()
    {
        SurfaceBuilder body = HydraulicTool();
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 root = new(side * 0.05f, -0.07f, 0.27f);
            Vector3 elbow = new(side * 0.12f, -0.07f, 0.42f);
            Vector3 tip = new(side * 0.025f, -0.07f, 0.66f);
            Arm(body, root, elbow, 0.075f);
            Arm(body, elbow, tip, 0.055f);
        }

        return body.BuildMesh();
    }

    private static ArrayMesh Cutter()
    {
        SurfaceBuilder body = HydraulicTool();
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 elbow = new(side * 0.13f, -0.07f, 0.38f);
            Arm(body, new Vector3(side * 0.04f, -0.07f, 0.26f), elbow, 0.08f);
            Arm(body, elbow, new Vector3(side * 0.07f, -0.07f, 0.52f), 0.045f);
        }

        return body.BuildMesh();
    }

    /// <summary>Trennschleifer mit Verbrennungsmotor: Motorblock, Bügelgriff, vorn die Scheibe unter ihrer Schutzhaube.</summary>
    private static ArrayMesh CutOffSaw()
    {
        var body = new SurfaceBuilder();
        body.Box(Orange, new Vector3(0, -0.10f, -0.05f), new Vector3(0.20f, 0.20f, 0.30f));
        body.Box(CityMaterials.Dark, new Vector3(0, -0.06f, -0.27f), new Vector3(0.05f, 0.13f, 0.16f));
        body.Box(CityMaterials.Dark, new Vector3(0, 0.02f, 0.03f), new Vector3(0.24f, 0.03f, 0.03f));
        body.Box(Steel, new Vector3(0.09f, -0.10f, 0.25f), new Vector3(0.03f, 0.07f, 0.34f));
        Vector3 hub = new(0.05f, -0.10f, 0.42f);
        body.Lathe(Steel, hub, Vector3.Right, 24, true, new(0.001f, 0), new(0.17f, 0), new(0.17f, 0.008f), new(0.001f, 0.008f));
        body.Box(CityMaterials.Dark, hub + new Vector3(0, 0.13f, -0.06f), new Vector3(0.05f, 0.10f, 0.26f));
        return body.BuildMesh();
    }

    /// <summary>Zylinder mit Tragebügel und Schlauchanschluss, vorn sitzen Spreiz- oder Schneidarme.</summary>
    private static SurfaceBuilder HydraulicTool()
    {
        var body = new SurfaceBuilder();
        Vector3 axis = new(0, -0.07f, -0.24f);
        body.Lathe(Yellow, axis, Vector3.Back, 16, true, new(0.001f, 0), new(0.055f, 0), new(0.07f, 0.03f), new(0.07f, 0.34f), new(0.05f, 0.38f));
        body.Lathe(CityMaterials.Dark, axis, Vector3.Back, 16, true, new(0.074f, 0.12f), new(0.074f, 0.16f));
        body.Box(Steel, new Vector3(0, -0.07f, 0.19f), new Vector3(0.17f, 0.11f, 0.12f));
        body.Box(CityMaterials.Dark, Vector3.Zero, new Vector3(0.032f, 0.032f, 0.22f));
        body.Box(CityMaterials.Dark, new Vector3(0, -0.02f, 0.11f), new Vector3(0.03f, 0.07f, 0.03f));
        body.Box(CityMaterials.Dark, new Vector3(0, -0.02f, -0.11f), new Vector3(0.03f, 0.07f, 0.03f));
        body.Box(CityMaterials.Dark, new Vector3(0, -0.07f, -0.32f), new Vector3(0.05f, 0.05f, 0.16f));
        return body;
    }

    private static void Arm(SurfaceBuilder body, Vector3 from, Vector3 to, float width)
    {
        Vector3 along = to - from;
        body.Box(Steel, (from + to) / 2, along.Normalized(), Vector3.Up, new Vector3(along.Length() + 0.03f, 0.045f, width));
    }

    private static ArrayMesh Backpack()
    {
        var body = new SurfaceBuilder();
        body.Box(BagRed, new Vector3(0, -0.32f, 0), new Vector3(0.24f, 0.48f, 0.36f));
        body.Box(BagRed, new Vector3(-0.15f, -0.38f, 0), new Vector3(0.08f, 0.30f, 0.28f));
        body.Box(Reflex, new Vector3(0, -0.22f, 0), new Vector3(0.246f, 0.035f, 0.366f));
        body.Box(Reflex, new Vector3(-0.15f, -0.42f, 0), new Vector3(0.086f, 0.03f, 0.286f));
        Cross(body, new Vector3(-0.194f, -0.32f, 0));
        Strap(body, 0.10f, -0.08f);
        return body.BuildMesh();
    }

    private static ArrayMesh DoctorCase()
    {
        var body = new SurfaceBuilder();
        body.Box(Orange, new Vector3(0, -0.22f, 0), new Vector3(0.18f, 0.32f, 0.48f));
        foreach (float z in new[] { -0.14f, 0.14f })
            body.Box(Steel, new Vector3(0, -0.075f, z), new Vector3(0.19f, 0.05f, 0.04f));
        body.Box(CityMaterials.Dark, new Vector3(0, -0.22f, 0), new Vector3(0.186f, 0.012f, 0.486f));
        Cross(body, new Vector3(-0.092f, -0.29f, 0));
        Strap(body, 0.08f, -0.06f);
        return body.BuildMesh();
    }

    private static ArrayMesh SafetyBag()
    {
        var body = new SurfaceBuilder();
        body.Box(CityMaterials.Red, new Vector3(0, -0.23f, 0), new Vector3(0.24f, 0.28f, 0.60f));
        body.Box(Reflex, new Vector3(0, -0.23f, 0), new Vector3(0.246f, 0.04f, 0.606f));
        body.Lathe(Yellow, new Vector3(0, -0.12f, -0.36f), Vector3.Back, 14, true, new(0.001f, 0), new(0.07f, 0.04f), new(0.07f, 0.62f), new(0.025f, 0.68f), new(0.025f, 0.72f));
        Strap(body, 0.14f, -0.06f);
        return body.BuildMesh();
    }

    /// <summary>EKG mit Defibrillator.</summary>
    private static ArrayMesh Monitor()
    {
        var body = new SurfaceBuilder();
        body.Box(CityMaterials.Anthracite, new Vector3(0, -0.20f, 0), new Vector3(0.20f, 0.24f, 0.30f));
        body.Box(Screen, new Vector3(-0.102f, -0.16f, 0.04f), new Vector3(0.008f, 0.12f, 0.17f));
        body.Box(Yellow, new Vector3(-0.102f, -0.27f, 0), new Vector3(0.008f, 0.05f, 0.26f));
        Strap(body, 0.10f, -0.08f);
        return body.BuildMesh();
    }

    private static ArrayMesh Cones()
    {
        var body = new SurfaceBuilder();
        for (int i = 0; i < 3; i++)
        {
            Vector3 foot = new(0, -0.56f + i * 0.045f, 0);
            body.Box(Orange, foot + Vector3.Up * 0.012f, new Vector3(0.30f, 0.024f, 0.30f));
            body.Lathe(Orange, foot, Vector3.Up, 16, true, new(0.11f, 0.02f), new(0.022f, 0.47f), new(0.001f, 0.47f));
        }

        Vector3 top = new(0, -0.47f, 0);
        body.Lathe(Reflex, top, Vector3.Up, 16, true, new(0.082f, 0.16f), new(0.064f, 0.25f));
        body.Lathe(Reflex, top, Vector3.Up, 16, true, new(0.050f, 0.32f), new(0.038f, 0.38f));
        return body.BuildMesh();
    }

    private static ArrayMesh Extinguisher()
    {
        var body = new SurfaceBuilder();
        body.Lathe(CityMaterials.Red, new Vector3(0, -0.52f, 0), Vector3.Up, 16, true, new(0.001f, 0), new(0.075f, 0.01f), new(0.075f, 0.40f), new(0.03f, 0.46f), new(0.02f, 0.48f));
        body.Box(CityMaterials.Dark, new Vector3(0, -0.01f, 0.03f), new Vector3(0.025f, 0.03f, 0.14f));
        body.Box(CityMaterials.Dark, new Vector3(0.09f, -0.24f, 0), new Vector3(0.024f, 0.36f, 0.024f));
        body.Box(CityMaterials.White, new Vector3(-0.073f, -0.30f, 0), new Vector3(0.012f, 0.14f, 0.08f));
        return body.BuildMesh();
    }

    private static void Strap(SurfaceBuilder body, float half, float drop)
    {
        body.Box(CityMaterials.Dark, Vector3.Zero, new Vector3(0.03f, 0.025f, half * 2));
        foreach (float side in new[] { -1f, 1f })
            body.Box(CityMaterials.Dark, new Vector3(0, drop / 2, side * half), new Vector3(0.02f, -drop + 0.02f, 0.02f));
    }

    private static void Cross(SurfaceBuilder body, Vector3 center)
    {
        body.Box(CityMaterials.White, center, new Vector3(0.012f, 0.11f, 0.035f));
        body.Box(CityMaterials.White, center, new Vector3(0.012f, 0.035f, 0.11f));
    }
}
