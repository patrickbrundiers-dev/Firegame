using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Wasser aus einem Strahlrohr im Gebäude: kurze Sprühstöße in den Rauch oder ein voller Strahl mit Dampf am Ziel.</summary>
public partial class NozzleWater : Node3D
{
    private const float FogRise = 0.75f;

    private readonly CpuParticles3D _jet = ParticleFactory.CreateJet();
    private readonly CpuParticles3D _spray = ParticleFactory.CreateSpray();
    private readonly CpuParticles3D _fog = ParticleFactory.CreateFog();
    private readonly CpuParticles3D _steam = ParticleFactory.CreateSteam();

    public static NozzleWater Create()
    {
        var water = new NozzleWater { Name = "Wasser", TopLevel = true };
        foreach (CpuParticles3D particles in new[] { water._jet, water._spray, water._fog, water._steam })
            water.AddChild(particles);
        return water;
    }

    /// <summary>Sprühkegel schräg nach oben in die Rauchschicht.</summary>
    public void Pulse(Vector3 tip, Vector3 forward, bool isOpen)
    {
        _jet.Emitting = _spray.Emitting = false;
        _fog.GlobalPosition = tip;
        _fog.Direction = (forward + Vector3.Up * FogRise).Normalized();
        _fog.Emitting = isOpen;
        _steam.GlobalPosition = tip + _fog.Direction * 2.4f;
        _steam.Emitting = isOpen;
    }

    /// <summary>Der Strahl wandert über die Brandstelle, damit alles nass wird.</summary>
    public void Extinguish(Vector3 tip, Vector3 target, float time, float seconds)
    {
        Vector3 across = (target - tip).Cross(Vector3.Up).Normalized();
        Vector3 aim = target + across * Mathf.Sin(time * 2.2f) * 0.55f + Vector3.Up * Mathf.Sin(time * 3.7f) * 0.15f;
        _fog.Emitting = false;
        ParticleFactory.Aim(_jet, tip, aim, seconds);
        _spray.GlobalPosition = aim;
        _steam.GlobalPosition = target + Vector3.Up * 0.3f;
        _jet.Emitting = _spray.Emitting = _steam.Emitting = true;
    }

    public void Stop() => _jet.Emitting = _spray.Emitting = _fog.Emitting = _steam.Emitting = false;
}
