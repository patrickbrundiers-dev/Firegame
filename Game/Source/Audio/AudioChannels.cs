using FireCommand.Game.Settings;
using Godot;

namespace FireCommand.Game.Audio;

/// <summary>Tonkanäle des Spiels, jeder mit eigenem Lautstärkeregler.</summary>
public static class AudioChannels
{
    public const string Effects = "Effekte";
    public const string Siren = "Martinhorn";
    public const string Ambience = "Umgebung";
    public const string Interface = "Meldungen";

    private const string Master = "Master";

    public static void Apply(GameSettings settings)
    {
        SetVolume(Master, settings.MasterVolume);
        SetVolume(Effects, settings.EffectsVolume);
        SetVolume(Siren, settings.SirenVolume);
        SetVolume(Ambience, settings.AmbienceVolume);
        SetVolume(Interface, settings.InterfaceVolume);
    }

    private static void SetVolume(string channel, float volume)
    {
        int index = AudioServer.GetBusIndex(channel);
        if (index < 0)
        {
            index = AudioServer.BusCount;
            AudioServer.AddBus(index);
            AudioServer.SetBusName(index, channel);
            AudioServer.SetBusSend(index, Master);
        }

        AudioServer.SetBusMute(index, volume <= 0);
        AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(Mathf.Max(volume, 0.0001f)));
    }
}
