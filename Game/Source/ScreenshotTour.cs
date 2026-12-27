using System;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Domain.Incidents;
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
        Incident incident = _scene.Commands.Operations.Incident;
        MapPoint road = _scene.Layout.Roads.PositionOf(_scene.Layout.IncidentSites[0].RoadNodeId);
        Board(engine, "unit.01", "unit.02", "unit.03", "unit.04");
        Board(ladder, "unit.05", "unit.06");
        await Play(9);
        _scene.Commands.Selection.Set(new[] { engine, ladder });
        _scene.Commands.Move(road);
        await Play(38);
        _scene.Commands.Leave();
        Select("unit.01", "unit.02");
        _scene.Commands.Explore();
        await Play(26);
        _scene.StrategyCamera.LookAt(new MapPoint(80, 58));
        _scene.StrategyCamera.Zoom(-2);
        await Save("lage");

        _scene.Commands.RescueInside();
        Select("unit.05", "unit.06");
        _scene.Commands.ToggleHydrant(_scene.Layout.Hydrants.Single(h => h.Id == "hydrant.02"));
        Select("unit.03", "unit.04");
        _scene.Commands.AttackOutside();
        await Play(21);
        await Save("angriff");

        _scene.Commands.AttackInside();
        await PlayUntil(() => incident.Phase == IncidentPhase.Closed);
        await Play(1);
        await Save("abschluss");
        GetTree().Quit();
    }

    private void Board(string vehicleId, params string[] units)
    {
        _scene.Commands.Selection.Set(units);
        _scene.Commands.Board(vehicleId);
    }

    private void Select(params string[] ids) => _scene.Commands.Selection.Set(ids);

    private async Task PlayUntil(Func<bool> condition)
    {
        for (int i = 0; i < 400 && !condition(); i++)
            await Play(1);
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
