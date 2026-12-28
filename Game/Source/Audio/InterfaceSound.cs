using System.Collections.Generic;
using Godot;

namespace FireCommand.Game.Audio;

/// <summary>Kurze Töne für Bedienung und Meldungen.</summary>
public partial class InterfaceSound : Node
{
    /// <summary>Gleiche Töne einer Gruppe klingen nur einmal.</summary>
    private const ulong MinMillisecondsBetween = 120;

    private readonly Dictionary<string, (AudioStreamPlayer Player, ulong LastPlayed)> _players = new();

    /// <summary>Zuletzt gespielter Ton, für Tests.</summary>
    public string LastPlayed { get; private set; }

    public void Play(string name)
    {
        ulong now = Time.GetTicksMsec();
        if (!_players.TryGetValue(name, out (AudioStreamPlayer Player, ulong LastPlayed) entry))
        {
            entry.Player = Sound.Create(name, AudioChannels.Interface);
            AddChild(entry.Player);
        }
        else if (now - entry.LastPlayed < MinMillisecondsBetween)
        {
            return;
        }

        entry.Player.Play();
        _players[name] = (entry.Player, now);
        LastPlayed = name;
    }

    public override void _ExitTree()
    {
        foreach ((AudioStreamPlayer player, _) in _players.Values)
            player.Stop();
    }
}
