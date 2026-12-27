using System;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Domain.Vehicles;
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
        await _scene.Walkable.WaitUntilReady();

        string engine = StarterFleet.Engine.Id;
        string ladder = StarterFleet.Ladder.Id;
        MapPoint incident = _scene.Layout.Roads.PositionOf(_scene.Layout.IncidentSites[0].RoadNodeId);
        _scene.StrategyCamera.Zoom(3);
        Board(engine, "unit.01", "unit.02", "unit.03", "unit.04");
        Board(ladder, "unit.05", "unit.06");
        _scene.Commands.Selection.Set(_scene.Units.Keys);
        await Play(0.8);
        await Save("aufsitzen");

        await Play(6);
        _scene.Commands.Selection.Set(new[] { engine, ladder });
        _scene.Commands.Move(incident);
        await Play(6);
        _scene.StrategyCamera.LookAt(_scene.Commands.Traffic.PoseOf(engine).Position);
        await Save("anfahrt");

        await Play(25);
        _scene.Commands.Selection.Set(new[] { ladder });
        _scene.Commands.ToggleLadder();
        _scene.Commands.Selection.Set(new[] { engine });
        _scene.Commands.Leave();
        _scene.Commands.Move(new MapPoint(66, 62));
        await Play(9);
        _scene.StrategyCamera.Rotate(25);
        _scene.StrategyCamera.Zoom(-2);
        _scene.StrategyCamera.LookAt(new MapPoint(62, incident.Z));
        await Save("einsatzort");
        GetTree().Quit();
    }

    private void Board(string vehicleId, params string[] units)
    {
        _scene.Commands.Selection.Set(units);
        _scene.Commands.Board(vehicleId);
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
