using System;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.World;
using Godot;

namespace FireCommand.Game;

/// <summary>
/// Nimmt Spielbilder für Berichte auf und beendet das Spiel. Aufruf mit "-- --screenshot=Pfad.png".
/// </summary>
public partial class ScreenshotTour : Node
{
    private const string Argument = "--screenshot=";

    private const int MaxWaitSeconds = 150;

    private readonly MainScene _main;
    private readonly string _path;
    private DistrictScene _district;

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
        while (department.Budget < StationCatalog.East.Price + 4 * FireDepartment.HiringCost)
            department.CompleteIncident(new IncidentReport(true, 0.08, 1, 340, 1200), Deployment.Starter());
        department.OpenStation(StationCatalog.East);
        for (int i = 0; i < 3; i++)
            department.Hire(department.Applicants[0]);
        department.Assign(department.Members[2], "squad.east-attack");
        department.Assign(department.Members[3], "squad.east-attack");
        department.Assign(department.Members[6], "squad.water");
        department.Assign(department.Members[7], "squad.water");
        while (department.Members.Any(member => member.IsExhausted))
            department.EndDay();
        _main.Station.ShowNews(new[] { "Feuerwache Ost ist eröffnet, teile ihr jetzt Kräfte zu" });
        await Save("wache");

        _main.Station.Visible = false;
        Deployment ready = department.CreateDeployment();
        await ShowAccident(ready);
        await ShowWarehouse(ready);
        GetTree().Quit();
    }

    private async Task ShowAccident(Deployment ready)
    {
        await Load(ready, "incident.accident-01");
        TacticalCommands commands = _district.Commands;
        await DriveEveryoneToIncident();
        commands.Selection.Set(CrewOf(ready, "squad.attack"));
        commands.Explore();
        commands.Selection.Set(CrewOf(ready, "squad.east-attack"));
        commands.Secure();
        await PlayUntil(() => commands.Operations.Incident.IsExplored && !commands.Operations.Incident.HasFuelLeak);
        commands.Selection.Set(CrewOf(ready, "squad.attack"));
        commands.FreeTrapped();
        await PlayUntil(() => commands.Operations.Tasks.Any(task => task.Phase == CrewTaskPhase.Working));
        LookAtIncident(zoom: 11);
        await Play(3);
        await Save("unfall");
    }

    private async Task ShowWarehouse(Deployment ready)
    {
        await Load(ready, "incident.industrial-01");
        TacticalCommands commands = _district.Commands;
        await DriveEveryoneToIncident();
        commands.Selection.Set(CrewOf(ready, "squad.attack").Concat(CrewOf(ready, "squad.east-attack")));
        commands.AttackOutside();
        await PlayUntil(() => commands.Operations.Tasks.Count(task => task.IsSpraying) == 2);
        LookAtIncident(zoom: 4);
        await Play(4);
        await Save("lagerhalle");

        _district.StrategyCamera.LookAt(new MapPoint(330, -25));
        _district.StrategyCamera.Zoom(-20);
        await Save("oststadt");
    }

    private async Task Load(Deployment ready, string scenarioId)
    {
        _district?.QueueFree();
        _district = GD.Load<PackedScene>("res://Scenes/DistrictTest.tscn").Instantiate<DistrictScene>();
        IncidentScenario scenario = IncidentCatalog.All.Single(s => s.Id == scenarioId);
        _district.Deployment = new Deployment(ready.Crew, ready.Vehicles, ready.Seed, scenario);
        AddChild(_district);
        await _district.Walkable.WaitUntilReady();
    }

    private async Task DriveEveryoneToIncident()
    {
        TacticalCommands commands = _district.Commands;
        await PlayUntil(() => commands.Operations.Incident.Phase == IncidentPhase.Active);
        foreach (StationProfile station in StationCatalog.All)
        {
            commands.Selection.Set(_district.Deployment.Crew
                .Where(unit => StationCatalog.OfSquad(unit.SquadId) == station).Select(unit => unit.Id));
            commands.Board(station.Vehicles[0].Id);
        }

        await PlayUntil(() => _district.Units.Values.All(unit => !unit.Visible));
        string[] engines = StationCatalog.All.Select(station => station.Vehicles[0].Id).ToArray();
        commands.Selection.Set(engines);
        commands.Move(_district.Layout.Roads.PositionOf(commands.Operations.Incident.Site.RoadNodeId));
        await Play(1);
        await PlayUntil(() => engines.All(id => !commands.Traffic.IsMoving(id)));
        commands.Leave();
        await Play(1);
        await _district.Walkable.WaitUntilReady();
    }

    private void LookAtIncident(double zoom)
    {
        _district.StrategyCamera.LookAt(_district.Commands.Operations.Incident.Entrance);
        _district.StrategyCamera.Zoom(-50);
        _district.StrategyCamera.Zoom(zoom);
    }

    private static string[] CrewOf(Deployment deployment, string squadId) =>
        deployment.Crew.Where(unit => unit.SquadId == squadId).Select(unit => unit.Id).ToArray();

    private async Task PlayUntil(Func<bool> condition)
    {
        for (int i = 0; i < MaxWaitSeconds && !condition(); i++)
            await Play(1);
        if (!condition())
            GD.PushError("Die Aufnahme hat den gewünschten Moment nicht erreicht.");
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
