using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Game.Management;
using FireCommand.Infrastructure;
using Godot;

namespace FireCommand.Game;

/// <summary>Wechselt zwischen der Wache und den Einsätzen.</summary>
public partial class MainScene : Node
{
    /// <summary>Springt nach dem Start direkt in einen Einsatz, für die automatische Startprüfung.</summary>
    private const string StartIncidentArgument = "--start-incident";

    private Deployment _deployment;

    /// <summary>Ordner der Spielstände. Vor dem Einhängen in den Szenenbaum änderbar.</summary>
    public string SaveDirectory { get; set; } = "user://spielstaende";

    public StationScreen Station { get; private set; }

    /// <summary>null, solange der Spieler auf der Wache ist.</summary>
    public DistrictScene District { get; private set; }

    public override void _Ready()
    {
        Station = new StationScreen { Name = "Wache" };
        AddChild(Station);
        Station.Initialize(
            FireDepartment.CreateNew(GD.Randi()), new SaveGameStore(ProjectSettings.GlobalizePath(SaveDirectory)));
        Station.IncidentRequested += StartIncident;
        GD.Print("Wache bereit");

        if (OS.GetCmdlineUserArgs().Contains(StartIncidentArgument))
            StartIncident();
        if (ScreenshotTour.RequestedPath() is { } path)
            AddChild(new ScreenshotTour(this, path));
    }

    private void StartIncident()
    {
        _deployment = Station.Department.CreateDeployment();
        Station.Visible = false;
        District = GD.Load<PackedScene>("res://Scenes/DistrictTest.tscn").Instantiate<DistrictScene>();
        District.Deployment = _deployment;
        District.Left += ReturnToStation;
        AddChild(District);
    }

    private void ReturnToStation(IncidentReport report)
    {
        GetTree().Paused = false;
        District.QueueFree();
        District = null;
        IReadOnlyList<string> news = Station.Department.CompleteIncident(report, _deployment);
        Station.Visible = true;
        Station.ShowNews(news.Prepend($"Einsatz mit {report.Points} von 100 Punkten beendet"));
    }
}
