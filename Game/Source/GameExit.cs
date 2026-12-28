using System;
using System.Threading.Tasks;
using Godot;

namespace FireCommand.Game;

/// <summary>Beendet das Spiel geordnet, damit Tonausgabe und Grafik ihre Daten vorher freigeben.</summary>
public static class GameExit
{
    /// <summary>Die Tonausgabe läuft in einem eigenen Ablauf und gibt gestoppte Geräusche erst kurz danach frei.</summary>
    private const double SecondsToRelease = 0.25;

    /// <param name="scene">Teil des Spiels, der vorher entfernt wird.</param>
    public static async Task Quit(SceneTree tree, Node scene, int code = 0)
    {
        scene?.QueueFree();
        ulong end = Time.GetTicksMsec() + (ulong)(SecondsToRelease * 1000);
        while (Time.GetTicksMsec() < end)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        tree.Quit(code);
    }
}
