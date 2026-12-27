using System;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Domain.World;
using FireCommand.Game.Navigation;
using Godot;

namespace FireCommand.Game;

/// <summary>
/// Nimmt Spielbilder für Berichte auf und beendet das Spiel. Aufruf mit "-- --screenshot=Pfad.png".
/// </summary>
public partial class ScreenshotTour : Node
{
    private const string Argument = "--screenshot=";

    private readonly DistrictScene _scene;
    private readonly string _path;

    // Godot verlangt einen Konstruktor ohne Parameter.
    public ScreenshotTour()
    {
    }

    public ScreenshotTour(DistrictScene scene, string path)
    {
        _scene = scene;
        _path = path;
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <returns>Pfad aus der Kommandozeile oder null, wenn keine Bilder gewünscht sind.</returns>
    public static string RequestedPath()
    {
        string argument = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(Argument, StringComparison.Ordinal));
        return argument?[Argument.Length..];
    }

    public override async void _Ready()
    {
        await WalkableArea.WaitUntilReady(_scene);

        _scene.Selection.Set(new[] { "unit.01", "unit.02" });
        await Save("auswahl");

        _scene.Selection.Set(_scene.Units.Keys);
        _scene.Orders.Move(_scene.Selection.UnitIds, new MapPoint(-35, 12));
        _scene.StrategyCamera.LookAt(new MapPoint(-50, -4));
        await Play(2.5);
        await Save("unterwegs");

        Building station = _scene.Layout.Buildings.Single(b => b.Id == _scene.Layout.Station.BuildingId);
        _scene.Selection.Set(new[] { "unit.03", "unit.04" });
        _scene.Orders.Move(_scene.Selection.UnitIds, station.Center);
        await Play(1);
        await Save("blockiert");
        GetTree().Quit();
    }

    /// <summary>Lässt das Spiel ohne Zeichnen weiterlaufen, das spart ohne Grafikkarte viel Zeit.</summary>
    private async Task Play(double seconds)
    {
        RenderingServer.RenderLoopEnabled = false;
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        RenderingServer.RenderLoopEnabled = true;
    }

    private async Task Save(string name)
    {
        for (int i = 0; i < 3; i++)
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        string path = $"{_path.TrimSuffix(".png")}-{name}.png";
        Error error = GetViewport().GetTexture().GetImage().SavePng(path);
        if (error != Error.Ok)
            GD.PushError($"Bild nicht gespeichert: {path} ({error})");
    }
}
