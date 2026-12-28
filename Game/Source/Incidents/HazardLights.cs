using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Warnblinker eines Unfallwagens. Vorn sind die Leuchten zerbrochen, es blinken Heck und Spiegel.</summary>
public partial class HazardLights : Node3D
{
    private const double Period = 0.8;

    private static readonly Material Amber = CreateAmber();

    private double _time;
    private bool _isOff;
    private Node3D _lamps;

    public static HazardLights CreateFor(CarModel car)
    {
        float rear = car.Mesh.GetAabb().End.Z;
        var surfaces = new SurfaceBuilder();
        foreach (float side in new[] { -1f, 1f })
        {
            surfaces.Box(Amber, new Vector3(side * 0.66f, 0.74f, rear - 0.03f), new Vector3(0.20f, 0.10f, 0.10f));
            surfaces.Box(Amber, new Vector3(side * 0.98f, 0.98f, -0.55f), new Vector3(0.10f, 0.05f, 0.05f));
        }

        var lights = new HazardLights { Name = "Warnblinker", Transform = car.Transform };
        MeshInstance3D lamps = surfaces.Build("Blinker");
        lamps.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        lights.AddChild(lights._lamps = lamps);
        return lights;
    }

    public override void _Process(double delta)
    {
        _time += delta;
        _lamps.Visible = !_isOff && _time % Period < Period / 2;
    }

    public void TurnOff() => _isOff = true;

    private static StandardMaterial3D CreateAmber() => new()
    {
        AlbedoColor = new Color(1, 0.5f, 0.05f), EmissionEnabled = true, Emission = new Color(1, 0.42f, 0.03f), EmissionEnergyMultiplier = 5
    };
}
