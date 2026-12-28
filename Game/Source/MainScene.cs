using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Game.Audio;
using FireCommand.Game.Management;
using FireCommand.Game.Menu;
using FireCommand.Game.Settings;
using FireCommand.Infrastructure;
using Godot;

namespace FireCommand.Game;

/// <summary>Wechselt zwischen Startmenü, Wache und Einsätzen.</summary>
public partial class MainScene : Node
{
    /// <summary>Springt nach dem Start direkt in einen Einsatz, für die automatische Startprüfung.</summary>
    private const string StartIncidentArgument = "--start-incident";

    /// <summary>Beendet das Spiel nach dieser Zeit wie über das Menü, ebenfalls für die Startprüfung.</summary>
    private const string QuitAfterArgument = "--quit-after-seconds=";

    private Deployment _deployment;
    private bool _isQuitting;
    private SaveGameStore _store;
    private bool _wasPaused;

    /// <summary>Ordner der Spielstände. Vor dem Einhängen in den Szenenbaum änderbar.</summary>
    public string SaveDirectory { get; set; } = "user://spielstaende";

    /// <summary>Datei der Einstellungen. Vor dem Einhängen in den Szenenbaum änderbar.</summary>
    public string SettingsPath { get; set; } = "user://einstellungen.cfg";

    public GameSettings Settings { get; private set; }

    public MenuScreen Menu { get; private set; }

    /// <summary>null, solange noch kein Spiel begonnen hat.</summary>
    public StationScreen Station { get; private set; }

    /// <summary>null, solange der Spieler nicht im Einsatz ist.</summary>
    public DistrictScene District { get; private set; }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Settings = GameSettings.Load(SettingsPath);
        Settings.Changed += ApplySettings;
        ApplySettings();
        _store = new SaveGameStore(ProjectSettings.GlobalizePath(SaveDirectory));
        Menu = new MenuScreen { Name = "Menue" };
        AddChild(Menu);
        Menu.Initialize(Settings, _store);
        Menu.NewGameRequested += () => OpenStation(FireDepartment.CreateNew(GD.Randi()));
        Menu.LoadRequested += LoadGame;
        Menu.TitleRequested += ShowTitle;
        Menu.QuitRequested += Quit;
        GetTree().AutoAcceptQuit = false;
        Menu.Closed += () => GetTree().Paused = _wasPaused;

        if (ScreenshotTour.RequestedPath() is { } path)
        {
            Settings.Quality = GraphicsQuality.High;
            Settings.Apply();
            OpenStation(FireDepartment.CreateNew(GD.Randi()), keepAutomaticSave: true);
            AddChild(new ScreenshotTour(this, path));
        }
        else if (OS.GetCmdlineUserArgs().Contains(StartIncidentArgument))
        {
            OpenStation(FireDepartment.CreateNew(GD.Randi()), keepAutomaticSave: true);
            StartIncident();
        }
        else
        {
            Menu.ShowTitle();
            GD.Print("Startmenü bereit");
        }

        string quitAfter = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(QuitAfterArgument, StringComparison.Ordinal));
        if (quitAfter != null)
            GetTree().CreateTimer(quitAfter[QuitAfterArgument.Length..].ToFloat()).Timeout += Quit;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
            Quit();
    }

    private async void Quit()
    {
        if (_isQuitting)
            return;

        _isQuitting = true;
        SceneTree tree = GetTree();
        tree.Paused = false;
        await GameExit.Quit(tree, this);
    }

    public override void _ExitTree() => Settings.Changed -= ApplySettings;

    public override void _UnhandledInput(InputEvent input)
    {
        if (Station?.Visible != true || input is not InputEventKey { Pressed: true, Echo: false } key)
            return;
        if (key.Keycode == Key.Escape)
            OpenMenu();
        else if (key.Keycode == Key.F1)
            OpenHelp();
    }

    private void ApplySettings()
    {
        AudioChannels.Apply(Settings);
        DisplaySettings.ApplyWindow(Settings);
        if (!Settings.Save(SettingsPath))
            GD.PushWarning("Die Einstellungen lassen sich nicht speichern.");
    }

    private void OpenMenu()
    {
        Pause();
        Menu.ShowPause(duringIncident: District != null);
    }

    private void OpenHelp()
    {
        Pause();
        Menu.ShowHelp();
    }

    /// <summary>Hält das Spiel an. Eine Pause des Spielers bleibt nach dem Menü bestehen.</summary>
    private void Pause()
    {
        _wasPaused = GetTree().Paused;
        GetTree().Paused = true;
    }

    private void ShowTitle()
    {
        CloseGame();
        Menu.ShowTitle();
    }

    private void CloseGame()
    {
        GetTree().Paused = false;
        District?.QueueFree();
        District = null;
        Station?.QueueFree();
        Station = null;
    }

    private void LoadGame(int slot)
    {
        try
        {
            LoadedGame game = _store.Load(slot);
            OpenStation(game.Department, keepAutomaticSave: true);
            if (game.FromBackup)
                Station.ShowNews(new[] { "! Der Spielstand war beschädigt, die vorherige Sicherung ist geladen" });
        }
        catch (InvalidSaveGameException exception)
        {
            ShowTitle();
            Menu.ShowTitle(exception.Message);
        }
    }

    /// <param name="keepAutomaticSave">Schreibt erst nach dem nächsten Tag automatisch.</param>
    private void OpenStation(FireDepartment department, bool keepAutomaticSave = false)
    {
        CloseGame();
        Menu.Visible = false;
        Station = new StationScreen { Name = "Wache" };
        AddChild(Station);
        Station.Initialize(department, _store);
        Station.IncidentRequested += StartIncident;
        Station.DayEnded += SaveAutomatically;
        Station.MenuRequested += OpenMenu;
        if (!keepAutomaticSave)
            SaveAutomatically();
        GD.Print("Wache bereit");
    }

    private void SaveAutomatically()
    {
        try
        {
            _store.Save(SaveGameStore.AutomaticSlot, Station.Department);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning(exception.Message);
            Station.ShowNews(new[] { "✖ Automatisches Speichern fehlgeschlagen. Ist der Datenträger voll oder schreibgeschützt?" });
        }
    }

    private void StartIncident()
    {
        // Was der Spieler auf der Wache entschieden hat, soll einen abgebrochenen Einsatz überstehen.
        if (!OS.GetCmdlineUserArgs().Contains(StartIncidentArgument))
            SaveAutomatically();
        _deployment = Station.Department.CreateDeployment();
        Station.Visible = false;
        District = GD.Load<PackedScene>("res://Scenes/DistrictTest.tscn").Instantiate<DistrictScene>();
        District.Deployment = _deployment;
        District.Settings = Settings;
        District.Left += ReturnToStation;
        District.MenuRequested += OpenMenu;
        District.HelpRequested += OpenHelp;
        AddChild(District);
    }

    private void ReturnToStation()
    {
        GetTree().Paused = false;
        ControlCenter center = District.Commands.Center;
        List<IncidentReport> reports = center.All.Select(operations => operations.Incident.Report).ToList();
        District.QueueFree();
        District = null;
        IReadOnlyList<string> news = Station.Department.CompleteShift(reports, _deployment, center.Heat.Of, center.UsedVehicles);
        Station.Visible = true;
        double points = reports.Average(report => report.Points);
        Station.ShowNews(news.Prepend(reports.Count == 1
            ? $"Einsatz mit {points:0} von 100 Punkten beendet"
            : $"Dienst mit {reports.Count} Einsätzen beendet, im Schnitt {points:0} von 100 Punkten"));
        SaveAutomatically();
    }
}
