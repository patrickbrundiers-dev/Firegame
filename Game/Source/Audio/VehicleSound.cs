using FireCommand.Game.Vehicles;
using Godot;

namespace FireCommand.Game.Audio;

/// <summary>Motor, Martinhorn und Türen eines Fahrzeugs.</summary>
public sealed class VehicleSound
{
    private const float PitchChangePerSecond = 0.9f;

    private readonly AudioStreamPlayer3D _engine = Sound.CreateAt("motor", AudioChannels.Effects, loops: true, volumeDb: -5);
    private readonly AudioStreamPlayer3D _siren = Sound.CreateAt("martinhorn", AudioChannels.Siren, loops: true);
    private readonly AudioStreamPlayer3D _door = Sound.CreateAt("tuer", AudioChannels.Effects, loops: false);

    public VehicleSound(VehicleNode node)
    {
        node.AddChild(_engine);
        node.AddChild(_siren);
        node.AddChild(_door);
    }

    public void Update(bool running, float pitch, bool siren, float delta)
    {
        Sound.Keep(_engine, running);
        _engine.PitchScale = Mathf.MoveToward(_engine.PitchScale, pitch, PitchChangePerSecond * delta);
        if (siren != _siren.Playing)
        {
            if (siren)
                _siren.Play();
            else
                _siren.Stop();
        }
    }

    public void SlamDoor()
    {
        if (!_door.Playing)
            _door.Play();
    }

    public void Stop()
    {
        _engine.Stop();
        _siren.Stop();
        _door.Stop();
    }
}
