using System.Collections.Generic;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Gemeinsame Materialien der Stadt. Jedes wird nur einmal angelegt.</summary>
public static class CityMaterials
{
    private enum Pattern
    {
        Plaster,
        RoofTiles,
        Asphalt,
        Paving,
        Grass,
        Sheet,
        Gravel,
        Brick,
        Setts,
        Slabs
    }

    private static readonly Color[] HouseColors =
    {
        new(0.73f, 0.70f, 0.63f), new(0.76f, 0.75f, 0.72f), new(0.66f, 0.60f, 0.51f), new(0.64f, 0.65f, 0.62f), new(0.72f, 0.66f, 0.54f)
    };

    private static readonly Color[] TownColors =
    {
        // Gedeckte Töne wie an Altbauten aus Sandstein und Kalkputz
        new(0.72f, 0.67f, 0.56f), new(0.60f, 0.61f, 0.55f), new(0.66f, 0.54f, 0.44f), new(0.76f, 0.74f, 0.69f), new(0.58f, 0.55f, 0.50f),
        new(0.68f, 0.59f, 0.44f), new(0.64f, 0.53f, 0.47f), new(0.70f, 0.69f, 0.66f)
    };

    private static readonly Color[] ContainerColors =
    {
        new(0.45f, 0.12f, 0.08f), new(0.08f, 0.20f, 0.38f), new(0.10f, 0.32f, 0.20f), new(0.62f, 0.60f, 0.56f), new(0.70f, 0.38f, 0.08f)
    };

    private static readonly Color[] RoofColors = { new(0.36f, 0.20f, 0.155f), new(0.235f, 0.23f, 0.235f), new(0.33f, 0.215f, 0.17f) };

    private static readonly Dictionary<string, Material> Cache = new();

    public static Material Grass => Surface("gras", Pattern.Grass, new Color(0.235f, 0.315f, 0.145f));
    public static Material Asphalt => Surface("asphalt", Pattern.Asphalt, new Color(0.265f, 0.285f, 0.30f));
    public static Material CyclePath => Surface("radweg", Pattern.Asphalt, new Color(0.40f, 0.17f, 0.13f));
    public static Material Setts => Surface("kopfstein", Pattern.Setts, new Color(0.36f, 0.35f, 0.345f));
    public static Material Slabs => Surface("gehwegplatten", Pattern.Slabs, new Color(0.56f, 0.52f, 0.46f));
    public static Material Shoulder => Surface("bankett", Pattern.Gravel, new Color(0.34f, 0.32f, 0.24f));
    public static Material Lot => Surface("hof", Pattern.Asphalt, new Color(0.345f, 0.36f, 0.365f));
    public static Material Paving => Surface("platten", Pattern.Paving, new Color(0.50f, 0.49f, 0.47f));
    public static Material Curb => Surface("bordstein", Pattern.Plaster, new Color(0.72f, 0.71f, 0.68f));
    public static Material Gravel => Surface("kies", Pattern.Gravel, new Color(0.52f, 0.51f, 0.49f));
    public static Material Plinth => Surface("sockel", Pattern.Plaster, new Color(0.40f, 0.39f, 0.38f));
    public static Material Brick => Surface("klinker", Pattern.Brick, new Color(0.43f, 0.235f, 0.175f));
    public static Material StationWall => Surface("wache", Pattern.Plaster, new Color(0.70f, 0.69f, 0.67f));
    public static Material BlockWall => Surface("wohnblock", Pattern.Plaster, new Color(0.68f, 0.62f, 0.51f));
    public static Material BlockAccent => Surface("wohnblock-akzent", Pattern.Plaster, new Color(0.50f, 0.35f, 0.26f));
    public static Material GarageWall => Surface("garage", Pattern.Plaster, new Color(0.63f, 0.60f, 0.53f));
    public static Material GarageInside => Surface("garage-innen", Pattern.Plaster, new Color(0.45f, 0.45f, 0.44f));
    public static Material ClinicWall => Surface("klinik", Pattern.Plaster, new Color(0.80f, 0.80f, 0.77f));
    public static Material ClinicAccent => Plain("klinik-akzent", new Color(0.05f, 0.33f, 0.36f), 0.5f);
    public static Material Char => Plain("kohle", new Color(0.022f, 0.020f, 0.019f), 0.95f);
    public static Material Ash => Surface("asche", Pattern.Gravel, new Color(0.085f, 0.08f, 0.078f));
    public static Material OfficeWall => Surface("buero", Pattern.Plaster, new Color(0.66f, 0.68f, 0.69f));
    public static Material HallSheet => Surface("halle", Pattern.Sheet, new Color(0.60f, 0.65f, 0.69f));
    public static Material MarketSheet => Surface("markt", Pattern.Sheet, new Color(0.68f, 0.67f, 0.65f));
    public static Material Gate => Surface("tor", Pattern.Sheet, new Color(0.30f, 0.36f, 0.42f));

    public static Material Slate => Surface("schiefer", Pattern.RoofTiles, new Color(0.20f, 0.205f, 0.22f));
    public static Material RoofFelt => Surface("dachbahn", Pattern.Gravel, new Color(0.27f, 0.27f, 0.275f));
    public static Material Zinc => Plain("zink", new Color(0.40f, 0.42f, 0.44f), 0.45f, 0.35f);
    public static Material Terracotta => Surface("terrakotta", Pattern.Plaster, new Color(0.55f, 0.30f, 0.20f));
    public static Material Timbering => Surface("holzlatten", Pattern.Sheet, new Color(0.42f, 0.27f, 0.16f));
    public static Material Cobbles => Surface("pflaster", Pattern.Setts, new Color(0.50f, 0.45f, 0.40f));
    public static Material Sandstone => Surface("sandstein", Pattern.Plaster, new Color(0.62f, 0.49f, 0.36f));
    public static Material Trim => Surface("gesims", Pattern.Plaster, new Color(0.80f, 0.77f, 0.70f));
    public static Material Solar => Plain("solar", new Color(0.025f, 0.04f, 0.09f), 0.15f, 0.3f);
    public static Material Soil => Surface("beet", Pattern.Gravel, new Color(0.20f, 0.14f, 0.09f));
    public static Material Hedge => Surface("hecke", Pattern.Grass, new Color(0.13f, 0.22f, 0.08f));
    public static Material Pitch => Surface("rasen", Pattern.Grass, new Color(0.19f, 0.32f, 0.12f));
    public static Material PitchLight => Surface("rasen-hell", Pattern.Grass, new Color(0.22f, 0.36f, 0.14f));
    public static Material Ballast => Surface("schotter", Pattern.Gravel, new Color(0.36f, 0.33f, 0.30f));
    public static Material Shore => Surface("ufer", Pattern.Gravel, new Color(0.46f, 0.41f, 0.31f));
    public static Material Copper => Plain("kupferdach", new Color(0.27f, 0.47f, 0.40f), 0.6f);
    public static Material Sleeper => Plain("schwelle", new Color(0.30f, 0.28f, 0.26f), 0.9f);
    public static Material Rail => Plain("schiene", new Color(0.42f, 0.36f, 0.32f), 0.35f, 0.7f);
    public static Material CraneYellow => Plain("krangelb", new Color(0.78f, 0.52f, 0.05f), 0.5f);
    public static Material TrainRed => Plain("zugrot", new Color(0.55f, 0.06f, 0.05f), 0.3f, 0.1f);

    public static Material Timber => Surface("balken", Pattern.Plaster, new Color(0.17f, 0.11f, 0.07f));
    public static Material TimberInfill => Surface("gefach", Pattern.Plaster, new Color(0.80f, 0.77f, 0.69f));
    public static Material BarnWood => Surface("scheune", Pattern.Sheet, new Color(0.34f, 0.20f, 0.12f));
    public static Material ShutterGreen => Plain("gruen", new Color(0.09f, 0.22f, 0.13f), 0.6f);
    public static Material StationRed => Surface("geraetehaus", Pattern.Plaster, new Color(0.50f, 0.085f, 0.065f));
    public static Material LightBrick => Surface("klinker-hell", Pattern.Brick, new Color(0.66f, 0.60f, 0.50f));
    public static Material DarkSheet => Surface("halle-dunkel", Pattern.Sheet, new Color(0.17f, 0.185f, 0.20f));
    public static Material Wheat => Surface("weizen", Pattern.Grass, new Color(0.58f, 0.45f, 0.20f));
    public static Material WheatRow => Surface("aehren", Pattern.Grass, new Color(0.66f, 0.52f, 0.24f));
    public static Material Stubble => Surface("stoppeln", Pattern.Grass, new Color(0.47f, 0.40f, 0.23f));
    public static Material Furrow => Surface("furche", Pattern.Gravel, new Color(0.26f, 0.185f, 0.12f));

    public static Material Water => Cached("wasser", () =>
    {
        var material = new ShaderMaterial { Shader = ShaderOf("wasser") };
        material.SetShaderParameter("rauschen", GD.Load<Texture2D>("res://Assets/Stadt/rauschen.png"));
        return material;
    });

    public static Material PoolWater => Plain("becken", new Color(0.10f, 0.42f, 0.50f), 0.08f);

    public static Material Awning(int variant) => Plain($"markise{variant % 3}", new[]
    {
        new Color(0.62f, 0.12f, 0.09f), new Color(0.10f, 0.33f, 0.22f), new Color(0.72f, 0.55f, 0.14f)
    }[variant % 3], 0.8f);

    public static Material TownWall(int variant) =>
        Surface($"altbau{variant % TownColors.Length}", Pattern.Plaster, TownColors[variant % TownColors.Length]);

    public static Material Container(int variant) =>
        Surface($"container{variant % ContainerColors.Length}", Pattern.Sheet, ContainerColors[variant % ContainerColors.Length]);

    public static Material Marking => Plain("markierung", new Color(0.86f, 0.86f, 0.83f), 0.8f);
    public static Material White => Plain("weiss", new Color(0.88f, 0.88f, 0.86f), 0.5f);
    public static Material Anthracite => Plain("anthrazit", new Color(0.20f, 0.21f, 0.23f), 0.5f);
    public static Material Red => Plain("rot", new Color(0.58f, 0.07f, 0.055f), 0.45f);
    public static Material PoliceBlue => Plain("polizeiblau", new Color(0.04f, 0.13f, 0.34f), 0.45f);
    public static Material Metal => Plain("metall", new Color(0.66f, 0.68f, 0.70f), 0.4f, 0.6f);
    public static Material Door => Plain("tuer", new Color(0.36f, 0.20f, 0.12f), 0.55f);
    public static Material Dark => Plain("dunkel", new Color(0.09f, 0.09f, 0.10f), 0.8f);

    public static Material ShelterGlass => Cached("wartehaus", () => new StandardMaterial3D
    {
        AlbedoColor = new Color(0.62f, 0.74f, 0.76f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f
    });

    public static Material Lamp => Cached("lampe", () => new StandardMaterial3D
    {
        AlbedoColor = Colors.White, EmissionEnabled = true, Emission = new Color(1f, 0.95f, 0.85f), EmissionEnergyMultiplier = 1.5f
    });

    /// <summary>Licht hinter den Fenstern und in den Lampen. Ohne Aufruf sieht die Stadt aus wie am frühen Abend.</summary>
    /// <param name="night">0 heller Tag, 1 Nacht.</param>
    /// <param name="occupied">Anteil der Fenster, hinter denen Licht brennt.</param>
    public static void ShowLights(float night, float occupied)
    {
        var glass = (ShaderMaterial)Glass;
        glass.SetShaderParameter("licht", Mathf.Lerp(1, 2.4f, night));
        glass.SetShaderParameter("bewohnt", occupied);
        ((StandardMaterial3D)Lamp).EmissionEnergyMultiplier = Mathf.Lerp(1.5f, 3.5f, night);
    }

    /// <summary>Durchsichtige Scheibe für Innenräume.</summary>
    public static Material ClearGlass => Cached("klarglas", () => new StandardMaterial3D
    {
        AlbedoColor = new Color(0.72f, 0.84f, 0.88f, 0.28f), Roughness = 0.08f, Transparency = BaseMaterial3D.TransparencyEnum.Alpha
    });

    public static Material Glass => Cached("glas", () => new ShaderMaterial { Shader = ShaderOf("fenster") });

    /// <summary>Fenster ohne Licht dahinter, wenn im Haus der Strom weg ist.</summary>
    public static Material DarkGlass => Cached("glas-dunkel", () =>
    {
        var material = new ShaderMaterial { Shader = ShaderOf("fenster") };
        material.SetShaderParameter("licht", 0f);
        return material;
    });

    public static Material Foliage => Cached("laub", () =>
    {
        var material = new ShaderMaterial { Shader = ShaderOf("laub") };
        material.SetShaderParameter("laub", GD.Load<Texture2D>("res://Assets/Stadt/laub.png"));
        return material;
    });

    /// <summary>Gewebe der Schläuche: naturweiß für die dicken Leitungen, gelb für die zu den Strahlrohren.</summary>
    public static Material HoseFabric(bool isMain) => Cached(isMain ? "schlauch-b" : "schlauch-c", () =>
    {
        var material = new ShaderMaterial { Shader = ShaderOf("schlauch") };
        material.SetShaderParameter("rauschen", GD.Load<Texture2D>("res://Assets/Stadt/rauschen.png"));
        material.SetShaderParameter("farbe", isMain ? new Color(0.80f, 0.77f, 0.69f) : new Color(0.79f, 0.66f, 0.22f));
        material.SetShaderParameter("streifen", isMain ? new Color(0.62f, 0.12f, 0.10f) : new Color(0.16f, 0.15f, 0.14f));
        return material;
    });

    public static Material HouseWall(int variant) =>
        Surface($"haus{variant % HouseColors.Length}", Pattern.Plaster, HouseColors[variant % HouseColors.Length]);

    public static Material Roof(int variant) =>
        Surface($"dach{variant % RoofColors.Length}", Pattern.RoofTiles, RoofColors[variant % RoofColors.Length]);

    private static Shader ShaderOf(string name) => GD.Load<Shader>($"res://Assets/Shader/{name}.gdshader");

    private static Material Surface(string name, Pattern pattern, Color color) => Cached(name, () =>
    {
        var material = new ShaderMaterial { Shader = ShaderOf("flaeche") };
        material.SetShaderParameter("rauschen", GD.Load<Texture2D>("res://Assets/Stadt/rauschen.png"));
        material.SetShaderParameter("farbe", color);
        material.SetShaderParameter("muster", (int)pattern);
        material.SetShaderParameter("rauheit", pattern == Pattern.Sheet ? 0.55f : 0.92f);
        return material;
    });

    public static Material Plain(string name, Color color, float roughness, float metallic = 0) =>
        Cached(name, () => new StandardMaterial3D { AlbedoColor = color, Roughness = roughness, Metallic = metallic });

    private static Material Cached(string name, System.Func<Material> create)
    {
        if (!Cache.TryGetValue(name, out Material material))
            Cache.Add(name, material = create());
        return material;
    }
}
