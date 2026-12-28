using System.Linq;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Vehicles;

/// <summary>Gelbes Lauflicht am Heck. Es warnt den Verkehr, solange ein Fahrzeug an der Einsatzstelle auf der Straße steht.</summary>
public partial class RearWarning : Node3D
{
    private const int Lamps = 6;
    private const float Spacing = 0.27f;
    private const double SecondsPerStep = 0.16;

    /// <summary>Am Ende jedes Durchlaufs bleiben alle Lampen kurz dunkel.</summary>
    private const int PauseSteps = 3;
    private const float Glare = 6;

    private readonly StandardMaterial3D[] _lamps = Enumerable.Range(0, Lamps).Select(_ => new StandardMaterial3D
    {
        AlbedoColor = new Color(0.75f, 0.42f, 0.03f), Roughness = 0.25f, EmissionEnabled = true, Emission = new Color(1f, 0.58f, 0.04f), EmissionEnergyMultiplier = 0
    }).ToArray();

    /// <param name="place">Mitte des Balkens am Heck, bezogen auf das Fahrzeug. Fahrzeuge blicken nach -Z.</param>
    public static RearWarning Create(Vector3 place)
    {
        var warning = new RearWarning { Name = "Heckwarnlicht", Position = place };
        var surfaces = new SurfaceBuilder();
        surfaces.Box(CityMaterials.Anthracite, Vector3.Zero, new Vector3(Lamps * Spacing + 0.06f, 0.16f, 0.06f));
        for (int i = 0; i < Lamps; i++)
            surfaces.Box(warning._lamps[i], new Vector3((i - (Lamps - 1) / 2f) * Spacing, 0, 0.035f), new Vector3(Spacing * 0.78f, 0.11f, 0.02f));
        MeshInstance3D bar = surfaces.Build("Balken");
        bar.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        warning.AddChild(bar);
        return warning;
    }

    /// <param name="seconds">Spielzeit, damit das Licht in der Pause steht.</param>
    public void Show(bool isOn, double seconds)
    {
        int step = (int)(seconds / SecondsPerStep) % (Lamps + PauseSteps);
        for (int i = 0; i < Lamps; i++)
            _lamps[i].EmissionEnergyMultiplier = isOn && step < Lamps && i <= step ? Glare : 0;
    }
}
