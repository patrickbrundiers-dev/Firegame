using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Incidents;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Regen vor der Kamera. Die Tropfen wandern mit ihr, deshalb genügen wenige für die ganze Stadt.</summary>
public partial class RainView : Node3D
{
    private const float SmallestRain = 0.03f;
    private const float FallSpeed = 24;

    private CpuParticles3D _drops;

    public override void _Ready() => AddChild(_drops = ParticleFactory.CreateRain(FallSpeed));

    public void Show(Weather weather, Camera3D camera)
    {
        var rain = (float)weather.Rain;
        _drops.Emitting = rain > SmallestRain;
        Visible = _drops.Emitting;
        if (!Visible)
            return;

        GlobalPosition = camera.GlobalPosition - camera.GlobalBasis.Z * 17;
        Vector3 wind = WindOf(weather);
        _drops.Direction = (Vector3.Down * FallSpeed + wind * 0.5f).Normalized();
        _drops.Color = new Color(1, 1, 1, 0.35f + 0.65f * rain);
    }

    /// <summary>Windgeschwindigkeit in der Spielwelt.</summary>
    public static Vector3 WindOf(Weather weather)
    {
        float towards = Mathf.DegToRad((float)weather.WindTowards);
        return new Vector3(Mathf.Sin(towards), 0, -Mathf.Cos(towards)) * (float)weather.WindSpeed;
    }
}
