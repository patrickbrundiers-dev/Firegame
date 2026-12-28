using System.Collections.Generic;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Waldstück, Rettungsboot, Bootssteg, Greifzug und Erdungsstangen.</summary>
public static partial class SiteModels
{
    public const float BoatLength = 4.6f;

    /// <summary>Höhe der Oberleitung über dem Gleis.</summary>
    public const float LineHeight = 6.1f;

    private static readonly Material Tube = CityMaterials.Plain("bootsschlauch", new Color(0.72f, 0.16f, 0.04f), 0.55f);
    private static readonly Material Deck = CityMaterials.Plain("bootsboden", new Color(0.33f, 0.35f, 0.37f), 0.7f);
    private static readonly Material Rope = CityMaterials.Plain("stahlseil", new Color(0.35f, 0.36f, 0.37f), 0.4f, 0.5f);
    private static readonly Material Tank = CityMaterials.Plain("tauchflasche", new Color(0.80f, 0.66f, 0.06f), 0.4f);
    private static readonly Material Litter = CityMaterials.Plain("nadelstreu", new Color(0.17f, 0.12f, 0.06f), 0.95f);

    /// <summary>Drei Bäume mit Unterholz. Laub und Büsche stehen unter dem Knoten „Laub“, damit das Feuer sie verzehren kann.</summary>
    public static Node3D CreateWood(int variant, float width, float depth)
    {
        var root = new Node3D { Name = "Waldstueck" };
        var leaves = new Node3D { Name = "Laub" };
        root.AddChild(leaves);
        Node plants = GD.Load<PackedScene>("res://Assets/Stadt/pflanzen.glb").Instantiate();
        Mesh MeshOf(string part) => plants.GetNode<MeshInstance3D>(part).Mesh;
        string[] kinds = { "Ahorn", "Birke", "Linde" };
        for (int i = 0; i < 3; i++)
        {
            string kind = kinds[(variant + i) % kinds.Length];
            var place = new Transform3D(
                new Basis(Vector3.Up, variant * 1.7f + i * 2.1f).Scaled(Vector3.One * (0.72f + 0.09f * ((variant + i) % 3))),
                new Vector3((i - 1) * width * 0.34f, 0, (i % 2 == 0 ? -0.22f : 0.12f) * depth));
            root.AddChild(new MeshInstance3D { Mesh = MeshOf(kind + "_Stamm"), Transform = place });
            leaves.AddChild(new MeshInstance3D { Mesh = MeshOf(kind + "_Laub"), Transform = place, MaterialOverride = CityMaterials.Foliage });
        }

        for (int i = 0; i < 4; i++)
        {
            var place = new Transform3D(
                new Basis(Vector3.Up, i * 1.9f + variant).Scaled(Vector3.One * (0.75f + 0.12f * (i % 3))),
                new Vector3((i - 1.5f) * width * 0.27f, 0, (0.38f - 0.14f * (i % 2)) * depth));
            leaves.AddChild(new MeshInstance3D { Mesh = MeshOf("Busch_Laub"), Transform = place, MaterialOverride = CityMaterials.Foliage });
        }

        plants.Free();
        var ground = new SurfaceBuilder();
        SiteProps.AddBlot(ground, Litter, new Vector3(0, 0.03f + variant * 0.002f, 0), width * 0.62f, depth * 0.55f, variant);
        // Reisig und ein liegender Stamm
        for (int i = 0; i < 7; i++)
        {
            Vector3 along = Vector3.Right.Rotated(Vector3.Up, i * 1.4f + variant);
            ground.Box(CityMaterials.Timber, new Vector3(Mathf.Sin(i * 2.2f) * width * 0.4f, 0.09f, Mathf.Cos(i * 1.7f) * depth * 0.4f), along, Vector3.Up, new Vector3(1.0f + 0.2f * (i % 3), 0.06f, 0.06f));
        }

        root.AddChild(ground.Build("Waldboden"));
        return root;
    }

    /// <summary>Schlauchboot mit festem Boden und Außenborder, Bug nach -Z. Der Nullpunkt liegt in der Wasserlinie.</summary>
    public static Node3D CreateBoat()
    {
        const float half = BoatLength / 2;
        const float beam = 0.82f;
        var surfaces = new SurfaceBuilder();
        surfaces.Box(Deck, new Vector3(0, 0.02f, 0.1f), new Vector3(1.4f, 0.12f, BoatLength - 0.9f));
        var tube = new List<Vector3>();
        for (int i = 0; i <= 4; i++)
            tube.Add(new Vector3(-beam, 0.24f, half - i * 0.65f));
        for (int i = 0; i <= 8; i++)
        {
            float angle = Mathf.Pi * i / 8;
            tube.Add(new Vector3(-Mathf.Cos(angle) * beam, 0.26f + 0.16f * Mathf.Sin(angle), -0.55f - Mathf.Sin(angle) * (half - 0.55f)));
        }

        for (int i = 4; i >= 0; i--)
            tube.Add(new Vector3(beam, 0.24f, half - i * 0.65f));
        surfaces.Hose(Tube, tube, 0.24f, 0.24f);
        foreach (float side in new[] { -beam, beam })
            surfaces.Lathe(Tube, new Vector3(side, 0.24f, half - 0.02f), Vector3.Back, 12, true, new Vector2(0.24f, 0), new Vector2(0.14f, 0.2f), new Vector2(0.01f, 0.28f));
        surfaces.Box(Deck, new Vector3(0, 0.30f, half - 0.12f), new Vector3(1.4f, 0.55f, 0.07f));
        surfaces.Box(CityMaterials.Dark, new Vector3(0, 0.72f, half + 0.12f), new Vector3(0.36f, 0.42f, 0.5f));
        surfaces.Box(CityMaterials.Dark, new Vector3(0, 0.1f, half + 0.16f), new Vector3(0.12f, 0.9f, 0.2f));
        surfaces.Box(CityMaterials.White, new Vector3(0, 0.78f, half + 0.12f), new Vector3(0.38f, 0.08f, 0.52f));
        foreach (float z in new[] { -0.6f, 0.7f })
            surfaces.Box(CityMaterials.Timbering, new Vector3(0, 0.36f, z), new Vector3(1.35f, 0.06f, 0.32f));
        surfaces.Ring(CityMaterials.White, new Vector3(0.36f, 0.42f, -1.3f), Vector3.Up, 0.26f, 0.06f);
        return surfaces.Build("Rettungsboot");
    }

    /// <summary>Schwimmsteg an der Kaimauer. Der Nullpunkt liegt oben auf der Mauer, der Steg nach -Z davor und reicht nach Osten.</summary>
    /// <param name="water">Höhe des Wasserspiegels unter der Mauer, negativ.</param>
    public static Node3D CreateLanding(float water)
    {
        float top = water + 0.42f;
        var surfaces = new SurfaceBuilder();
        // Podest über der Mauer, von dem die Rampe hinunterführt
        surfaces.Box(CityMaterials.Timbering, new Vector3(0, 0.12f, -0.35f), new Vector3(2.2f, 0.1f, 2.0f));
        const float rampStart = 1.1f;
        const float rampEnd = 6.6f;
        float drop = top - 0.12f;
        Vector3 along = new Vector3(rampEnd - rampStart, drop, 0).Normalized();
        float length = new Vector2(rampEnd - rampStart, drop).Length();
        var middle = new Vector3((rampStart + rampEnd) / 2, (0.12f + top) / 2 + 0.04f, -0.75f);
        surfaces.Box(CityMaterials.Metal, middle, along, new Vector3(-along.Y, along.X, 0), new Vector3(length, 0.08f, 1.2f));
        for (int i = 0; i < 12; i++)
        {
            Vector3 at = middle + along * (i - 5.5f) * length / 12;
            surfaces.Box(CityMaterials.Anthracite, at + Vector3.Up * 0.05f, along, new Vector3(-along.Y, along.X, 0), new Vector3(0.06f, 0.03f, 1.15f));
        }

        foreach (float side in new[] { -0.2f, -1.32f })
        {
            surfaces.Box(CityMaterials.Anthracite, middle + new Vector3(0, 0.98f, side + 0.75f), along, new Vector3(-along.Y, along.X, 0), new Vector3(length, 0.06f, 0.06f));
            for (int i = 0; i <= 4; i++)
                surfaces.Box(CityMaterials.Anthracite, middle + along * (i - 2) * length / 4.2f + new Vector3(0, 0.5f, side + 0.75f), new Vector3(0.06f, 1.0f, 0.06f));
        }

        // Schwimmkörper mit Bohlen
        surfaces.Box(CityMaterials.Anthracite, new Vector3(8.2f, top - 0.26f, -2.0f), new Vector3(9.4f, 0.4f, 2.9f));
        for (int i = 0; i < 31; i++)
            surfaces.Box(CityMaterials.Timbering, new Vector3(3.65f + i * 0.303f, top - 0.03f, -2.0f), new Vector3(0.27f, 0.06f, 3.0f));
        foreach (float x in new[] { 3.4f, 13.0f })
        {
            surfaces.Lathe(CityMaterials.Timber, new Vector3(x, water - 0.6f, -3.3f), Vector3.Up, 12, false, new Vector2(0.16f, 0), new Vector2(0.16f, 2.7f), new Vector2(0.01f, 2.75f));
            surfaces.Lathe(CityMaterials.White, new Vector3(x, water + 1.85f, -3.3f), Vector3.Up, 12, false, new Vector2(0.165f, 0), new Vector2(0.165f, 0.18f));
        }

        // Poller und Rettungsring
        foreach (float x in new[] { 8.0f, 11.6f })
            surfaces.Lathe(CityMaterials.Metal, new Vector3(x, top, -3.2f), Vector3.Up, 10, false, new Vector2(0.09f, 0), new Vector2(0.09f, 0.22f), new Vector2(0.15f, 0.24f), new Vector2(0.15f, 0.29f), new Vector2(0.01f, 0.3f));
        surfaces.Box(CityMaterials.Metal, new Vector3(12.4f, top + 0.6f, -0.8f), new Vector3(0.08f, 1.2f, 0.08f));
        surfaces.Ring(CityMaterials.Red, new Vector3(12.4f, top + 1.15f, -0.88f), Vector3.Forward, 0.28f, 0.06f);
        return surfaces.Build("Bootssteg");
    }

    /// <summary>Pressluftflasche für den Rücken des Tauchers.</summary>
    public static Node3D CreateDivingGear()
    {
        var surfaces = new SurfaceBuilder();
        foreach (float side in new[] { -0.09f, 0.09f })
            surfaces.Lathe(Tank, new Vector3(side, 1.02f, -0.2f), Vector3.Up, 12, true, new Vector2(0.01f, 0), new Vector2(0.08f, 0.02f), new Vector2(0.08f, 0.44f), new Vector2(0.03f, 0.50f), new Vector2(0.01f, 0.54f));
        surfaces.Box(CityMaterials.Dark, new Vector3(0, 1.64f, 0.12f), new Vector3(0.2f, 0.12f, 0.06f));
        return surfaces.Build("Tauchgeraet");
    }

    /// <summary>Greifzug mit Erdankern. Das Seil läuft nach -Z zum Wasser.</summary>
    public static Node3D CreateWinch()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Box(CityMaterials.Red, new Vector3(0, 0.26f, 0), new Vector3(0.2f, 0.26f, 0.7f));
        surfaces.Box(CityMaterials.Metal, new Vector3(0.12f, 0.62f, 0.1f), Vector3.Right, new Vector3(0, 1, 0.5f).Normalized(), new Vector3(0.05f, 0.8f, 0.05f));
        surfaces.Box(CityMaterials.Metal, new Vector3(0, 0.12f, 0.75f), new Vector3(1.0f, 0.06f, 0.35f));
        foreach (float x in new[] { -0.4f, 0, 0.4f })
            surfaces.Lathe(CityMaterials.Metal, new Vector3(x, 0, 0.75f), new Vector3(0, 1, 0.35f), 8, false, new Vector2(0.025f, 0), new Vector2(0.025f, 0.5f), new Vector2(0.05f, 0.51f), new Vector2(0.01f, 0.53f));
        return surfaces.Build("Greifzug");
    }

    /// <summary>Gespanntes Seil von einem Meter Länge in Richtung -Z.</summary>
    public static MeshInstance3D CreateRope()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Lathe(Rope, Vector3.Zero, Vector3.Forward, 6, false, new Vector2(0.022f, 0), new Vector2(0.022f, 1));
        return surfaces.Build("Seil");
    }

    /// <summary>Erdungsstange von der Schiene zum Fahrdraht, samt grüngelbem Kabel.</summary>
    public static Node3D CreateEarthingRod()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Lathe(CityMaterials.CraneYellow, Vector3.Zero, Vector3.Up, 8, false, new Vector2(0.04f, 0), new Vector2(0.035f, LineHeight - 0.25f));
        surfaces.Ring(CityMaterials.Metal, new Vector3(0, LineHeight - 0.1f, 0), Vector3.Right, 0.13f, 0.025f);
        surfaces.Hose(CityMaterials.ShutterGreen, new[]
        {
            new Vector3(0, LineHeight - 0.3f, 0.05f), new Vector3(0.12f, 4, 0.12f), new Vector3(0.18f, 2, 0.2f), new Vector3(0.3f, 0.5f, 0.35f), new Vector3(0.2f, 0.2f, 0.72f)
        }, 0.022f, 0.022f);
        surfaces.Box(CityMaterials.Metal, new Vector3(0.2f, 0.2f, 0.72f), new Vector3(0.12f, 0.14f, 0.2f));
        return surfaces.Build("Erdung");
    }

    /// <summary>Rotweißer Stab, mit dem die Suchkette ihr Gebiet absteckt.</summary>
    public static Node3D CreateSearchPole()
    {
        var surfaces = new SurfaceBuilder();
        for (int i = 0; i < 6; i++)
            surfaces.Lathe(i % 2 == 0 ? CityMaterials.Red : CityMaterials.White, new Vector3(0, i * 0.25f, 0), Vector3.Up, 8, false, new Vector2(0.03f, 0), new Vector2(0.03f, 0.25f));
        surfaces.Quad(CityMaterials.CraneYellow, new Vector3(0, 1.2f, 0), new Vector3(0.42f, 1.22f, 0.05f), new Vector3(0.42f, 1.46f, 0.05f), new Vector3(0, 1.5f, 0));
        surfaces.Quad(CityMaterials.CraneYellow, new Vector3(0.42f, 1.22f, 0.045f), new Vector3(0, 1.2f, -0.005f), new Vector3(0, 1.5f, -0.005f), new Vector3(0.42f, 1.46f, 0.045f));
        return surfaces.Build("Suchstab");
    }
}
