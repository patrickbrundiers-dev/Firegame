using System;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using Godot;

namespace FireCommand.Game;

/// <summary>
/// Nimmt Spielbilder für Berichte auf und beendet das Spiel. Aufruf mit "-- --screenshot=Pfad.png".
/// </summary>
public partial class ScreenshotTour : Node
{
    private const string Argument = "--screenshot=";

    private readonly MainScene _main;
    private readonly string _path;

    // Godot verlangt einen Konstruktor ohne Parameter.
    public ScreenshotTour()
    {
    }

    public ScreenshotTour(MainScene main, string path)
    {
        _main = main;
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
        FireDepartment department = _main.Station.Department;
        await Save("wache");

        department.StartCourse(department.Members[4]);
        department.Assign(department.Members[5], null);
        department.Hire(department.Applicants[0]);
        department.Hire(department.Applicants[0]);
        var report = new IncidentReport(true, 0.08, 1, 340, 1200);
        department.CompleteIncident(report, department.CreateDeployment());
        department.Repair(department.Vehicles[1]);
        department.Assign(department.Members[6], "squad.hose");
        department.StartCourse(department.Members[7]);
        _main.Station.ShowNews(new[] { $"Einsatz mit {report.Points} von 100 Punkten beendet", "DLK 23/12 ist in der Werkstatt" });
        await Save("betrieb");

        // Ausgerückt wird nur mit dem, was gerade bereit ist: hier ohne Drehleiter und ohne Lehrgangsteilnehmer.
        _main.FindChildren("*", nameof(Button), true, false).Cast<Button>()
            .Single(button => button.Text == "Zum nächsten Einsatz").EmitSignal(BaseButton.SignalName.Pressed);
        await _main.District.Walkable.WaitUntilReady();
        _main.District.StrategyCamera.Zoom(4);
        await Play(9);
        await Save("ausruecken");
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
