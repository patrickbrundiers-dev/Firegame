using Godot;

namespace FireCommand.Game.Audio;

/// <summary>Lädt die Geräusche und richtet Abspieler ein. Herkunft: Tools/Ton/klang.py.</summary>
public static class Sound
{
    /// <summary>Abstand, in dem ein Geräusch der Spielwelt mit vollem Pegel zu hören ist.</summary>
    private const float FullVolumeDistance = 14;
    private const float MaxDistance = 260;

    /// <summary>Geräusch ohne Ort, läuft auch in der Pause.</summary>
    public static AudioStreamPlayer Create(string name, string channel) => new()
    {
        Name = "Ton_" + name,
        Stream = Load(name, loops: false),
        Bus = channel,
        ProcessMode = Node.ProcessModeEnum.Always
    };

    public static AudioStreamPlayer CreateLoop(string name, string channel) => new()
    {
        Name = "Ton_" + name,
        Stream = Load(name, loops: true),
        Bus = channel
    };

    /// <summary>Geräusch an einem Ort der Spielwelt.</summary>
    public static AudioStreamPlayer3D CreateAt(string name, string channel, bool loops, float volumeDb = 0) => new()
    {
        Name = "Ton_" + name,
        Stream = Load(name, loops),
        Bus = channel,
        VolumeDb = volumeDb,
        UnitSize = FullVolumeDistance,
        MaxDistance = MaxDistance,
        AttenuationFilterCutoffHz = 20500,
        PanningStrength = 0.6f
    };

    /// <summary>Schaltet eine Schleife, ohne sie bei jedem Bild neu zu beginnen.</summary>
    public static void Keep(AudioStreamPlayer3D player, bool on)
    {
        if (on == player.Playing)
            return;
        if (on)
            player.Play((float)GD.RandRange(0, player.Stream.GetLength()));
        else
            player.Stop();
    }

    private static AudioStream Load(string name, bool loops)
    {
        var stream = GD.Load<AudioStreamOggVorbis>($"res://Assets/Ton/{name}.ogg");
        stream.Loop = loops;
        return stream;
    }
}
