using FireCommand.Domain.Vehicles;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Vehicles;

/// <summary>
/// Lichtmast auf dem Dach eines Löschfahrzeugs. Zuerst läuft der Stromerzeuger an, dann fährt der Mast aus, zuletzt
/// gehen die Scheinwerfer an. Fährt das Fahrzeug los, ist der Mast schnell wieder unten.
/// </summary>
public partial class LightMast : Node3D
{
    private const int Stages = 4;
    private const float StageLength = 1.05f;
    private const float FirstRadius = 0.07f;
    private const float SecondsToStart = 3;
    private const float SecondsToExtend = 6;
    private const float SecondsToRetract = 2.5f;
    private const float SecondsToWarmUp = 1.5f;
    private const float Glare = 7;

    private readonly Node3D[] _stages = new Node3D[Stages];
    private readonly StandardMaterial3D _lamps = new()
    {
        AlbedoColor = new Color(0.95f, 0.97f, 1f), Roughness = 0.2f, EmissionEnabled = true, Emission = new Color(0.92f, 0.96f, 1f), EmissionEnergyMultiplier = 0
    };

    private float _generator;
    private float _extension;
    private float _light;

    /// <summary>Helligkeit der Scheinwerfer, 0 bis 1.</summary>
    public float Light => _light;

    /// <summary>0 eingefahren, 1 ganz oben.</summary>
    public float Extension => _extension;

    /// <summary>Scheinwerferkopf in der Welt.</summary>
    public Vector3 Head => _stages[^1].GlobalPosition + Vector3.Up * StageLength;

    /// <summary>Löschfahrzeuge und Rüstwagen haben einen Mast, auf der Drehleiter ist dafür kein Platz.</summary>
    public static bool Fits(VehicleType type) => type.IsFireService && !type.HasLadder && !type.IsCommand && (type.TankLiters > 0 || type.HasHeavyRescueTools);

    /// <param name="place">Fuß des Mastes auf dem Dach, bezogen auf das Fahrzeug.</param>
    public static LightMast Create(Vector3 place)
    {
        var mast = new LightMast { Name = "Lichtmast", Position = place, Visible = false };
        Node3D parent = mast;
        for (int i = 0; i < Stages; i++)
        {
            var stage = new Node3D();
            parent.AddChild(stage);
            var surfaces = new SurfaceBuilder();
            float radius = FirstRadius - i * 0.013f;
            surfaces.Lathe(CityMaterials.White, Vector3.Zero, Vector3.Up, 8, true, new Vector2(radius, 0), new Vector2(radius, StageLength));
            surfaces.Lathe(CityMaterials.Anthracite, Vector3.Up * (StageLength - 0.07f), Vector3.Up, 8, true,
                new Vector2(radius + 0.018f, 0), new Vector2(radius + 0.018f, 0.07f), new Vector2(0, 0.07f));
            if (i == 0)
                surfaces.Box(CityMaterials.Anthracite, Vector3.Up * 0.05f, new Vector3(0.34f, 0.10f, 0.34f));
            if (i == Stages - 1)
                mast.AddLamps(surfaces);
            MeshInstance3D tube = surfaces.Build("Rohr");
            tube.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            stage.AddChild(tube);
            mast._stages[i] = parent = stage;
        }

        return mast;
    }

    /// <param name="isWanted">Es ist dunkel und das Fahrzeug steht am Einsatzort.</param>
    /// <param name="isDriving">Das Fahrzeug fährt, der Mast muss sofort herunter.</param>
    public void Show(bool isWanted, bool isDriving, float delta)
    {
        bool isUp = isWanted && !isDriving;
        _generator = isUp ? Mathf.Min(1, _generator + delta / SecondsToStart) : 0;
        _extension = _generator >= 1
            ? Mathf.Min(1, _extension + delta / SecondsToExtend)
            : Mathf.Max(0, _extension - delta / SecondsToRetract);
        _light = Mathf.MoveToward(_light, isUp && _extension >= 1 ? 1 : 0, delta / SecondsToWarmUp);
        Visible = isUp || _extension > 0;
        _lamps.EmissionEnergyMultiplier = _light * Glare;
        for (int i = 1; i < Stages; i++)
            _stages[i].Position = Vector3.Up * Mathf.Lerp(0.05f, StageLength - 0.05f, Mathf.SmoothStep(0, 1, _extension));
    }

    /// <summary>Querträger mit zwei Scheinwerfern nach jeder Seite.</summary>
    private void AddLamps(SurfaceBuilder surfaces)
    {
        Vector3 top = Vector3.Up * StageLength;
        surfaces.Box(CityMaterials.Anthracite, top, new Vector3(1.0f, 0.06f, 0.06f));
        foreach (float side in new[] { -0.36f, 0.36f })
        {
            surfaces.Box(CityMaterials.Anthracite, top + new Vector3(side, 0.12f, 0), new Vector3(0.40f, 0.24f, 0.16f));
            foreach (float face in new[] { -0.085f, 0.085f })
                surfaces.Box(_lamps, top + new Vector3(side, 0.12f, face), new Vector3(0.34f, 0.18f, 0.012f));
        }
    }
}
