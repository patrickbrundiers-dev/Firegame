using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Game.Incidents;
using FireCommand.Game.Settings;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Anzeige der Einsatzleitung: Fahrzeuge, Trupps, Auftragsstatus, Meldungen und Übersichtskarte.</summary>
public partial class CommandHud : CanvasLayer
{
    private const int MaxMessages = 5;
    private const int PanelWidth = 340;

    /// <summary>Breite der Übersichtskarte, passend zur Liste darüber.</summary>
    public const int MapWidth = PanelWidth;

    private const int MessageWidth = 440;
    private const int Margin = 16;
    private const int PanelPadding = 24;

    private readonly Dictionary<string, Button> _buttons = new();
    private readonly Dictionary<string, List<string>> _newMessages = new();
    private readonly List<string> _messages = new();
    private List<string> _shownMessages = new();

    private IReadOnlyList<Firefighter> _units;
    private IReadOnlyList<Squad> _squads;
    private List<Vehicle> _vehicles;
    private TacticalCommands _commands;
    private ScrollContainer _scroll;
    private Control _list;
    private CommandFeedback _feedback;
    private Label _frameRate;
    private Control _pause;
    private VBoxContainer _messageLog;
    private PanelContainer _messagePanel;
    private Control _panel;
    private Control _mapPanel;
    private GameSettings _settings;

    /// <param name="onMenu">Öffnet das Pausemenü.</param>
    public void Initialize(
        IReadOnlyList<Squad> squads, IReadOnlyList<Firefighter> units, TacticalCommands commands, CommandFeedback feedback,
        GameSettings settings, MiniMap map, Action onMenu)
    {
        _settings = settings;
        _units = units;
        _squads = squads;
        _vehicles = commands.Traffic.Vehicles.ToList();
        _commands = commands;
        _feedback = feedback;
        _commands.CrewOrders.StatusChanged += ReportProblem;
        _commands.VehicleOrders.StatusChanged += ReportProblem;
        _feedback.Refused += ReportRefusal;
        _commands.Operations.Notified += ReportNotice;
        ProcessMode = ProcessModeEnum.Always;

        _pause = CreatePauseSign();
        AddChild(_pause);
        _messagePanel = UiStyle.CreatePanel();
        AddChild(_messagePanel);
        _messagePanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, Margin);
        _messagePanel.GrowVertical = Control.GrowDirection.Begin;
        _messagePanel.MouseFilter = Control.MouseFilterEnum.Ignore;
        _messagePanel.Visible = false;
        _messageLog = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _messagePanel.AddChild(_messageLog);
        _panel = CreatePanel(squads, onMenu);
        AddChild(_panel);
        _mapPanel = CreateMapPanel(map);
        AddChild(_mapPanel);
    }

    public override void _ExitTree()
    {
        _commands.CrewOrders.StatusChanged -= ReportProblem;
        _commands.VehicleOrders.StatusChanged -= ReportProblem;
        _feedback.Refused -= ReportRefusal;
        _commands.Operations.Notified -= ReportNotice;
    }

    public override void _Process(double delta)
    {
        _pause.Visible = GetTree().Paused;
        _frameRate.Visible = _settings.ShowFrameRate;
        _frameRate.Text = $"{Engine.GetFramesPerSecond():0} Bilder/s";

        foreach (Vehicle vehicle in _vehicles)
        {
            int crew = _commands.Crew.CrewOf(vehicle.Id).Count;
            int status = (int)RadioStatusReport.Of(vehicle.Id, _commands.Traffic, Incident);
            ShowEntry(vehicle.Id, $"{vehicle.CallSign} · {vehicle.Type.Name} [{crew}/{vehicle.Type.Seats}]\nStatus {status} – {DescribeVehicle(vehicle.Id)}");
        }

        foreach (Firefighter unit in _units)
        {
            string vehicleId = _commands.Crew.VehicleOf(unit.Id);
            string state = vehicleId == null
                ? DescribeUnit(unit.Id)
                : $"im {NameOf(vehicleId)}";
            ShowEntry(unit.Id, $"{unit.Name} – {state}");
        }

        // Mit zwei Wachen kann die Liste höher werden als das Fenster, dann lässt sie sich scrollen.
        float available = GetViewport().GetVisibleRect().Size.Y - _mapPanel.Size.Y - 3 * Margin - PanelPadding;
        _scroll.CustomMinimumSize = new Vector2(PanelWidth, Math.Min(_list.GetCombinedMinimumSize().Y, available));
        ShowNewMessages();
    }

    private Incident Incident => _commands.Operations.Incident;

    private void ShowEntry(string id, string text)
    {
        bool selected = _commands.Selection.Contains(id);
        _buttons[id].Text = text;
        _buttons[id].SetPressedNoSignal(selected);
    }

    private static Control CreatePauseSign()
    {
        PanelContainer sign = UiStyle.CreatePanel();
        sign.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.Minsize, Margin);
        sign.GrowHorizontal = Control.GrowDirection.Both;
        sign.MouseFilter = Control.MouseFilterEnum.Ignore;
        var list = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        sign.AddChild(list);
        UiStyle.AddLabel(list, "PAUSE", 26, UiStyle.Warning).HorizontalAlignment = HorizontalAlignment.Center;
        UiStyle.AddLabel(list, "Befehle bleiben möglich, weiter mit der Leertaste", 14, UiStyle.Muted);
        return sign;
    }

    private static Control CreateMapPanel(MiniMap map)
    {
        PanelContainer panel = UiStyle.CreatePanel();
        panel.AddChild(map);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, Margin);
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        panel.GrowVertical = Control.GrowDirection.Begin;
        return panel;
    }

    private Control CreatePanel(IReadOnlyList<Squad> squads, Action onMenu)
    {
        PanelContainer panel = UiStyle.CreatePanel();
        panel.Name = "Einsatzleitung";
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, Margin);
        panel.GrowHorizontal = Control.GrowDirection.Begin;

        var list = new VBoxContainer();
        _list = list;
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        panel.AddChild(_scroll);
        _scroll.AddChild(list);
        list.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var head = new HBoxContainer();
        list.AddChild(head);
        UiStyle.AddLabel(head, "Einsatzleitung", 20).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _frameRate = UiStyle.AddLabel(head, string.Empty, 14, UiStyle.Muted);
        UiStyle.AddButton(head, "Menü", onMenu);

        foreach (Vehicle vehicle in _vehicles)
            AddEntry(list, vehicle.Id);
        list.AddChild(new HSeparator());

        foreach (Squad squad in squads.Where(squad => _units.Any(unit => unit.SquadId == squad.Id)))
        {
            List<string> members = _units.Where(unit => unit.SquadId == squad.Id).Select(unit => unit.Id).ToList();
            Button squadButton = UiStyle.AddButton(list, squad.Name, () => Select(members));
            squadButton.Name = squad.Id.Replace('.', '_');
            members.ForEach(id => AddEntry(list, id));
        }

        UiStyle.AddButton(list, "Alle Einsatzkräfte auswählen", () => _commands.Selection.Set(_units.Select(unit => unit.Id)));
        UiStyle.AddButton(list, "Alle abbauen und aufsitzen", _commands.RecallAll);
        return panel;
    }

    private void AddEntry(Container list, string id)
    {
        Button button = UiStyle.AddButton(list, string.Empty, () => Select(new[] { id }));
        button.ToggleMode = true;
        UiStyle.Style(button);
        button.Alignment = HorizontalAlignment.Left;
        _buttons.Add(id, button);
    }

    private void Select(IReadOnlyCollection<string> ids)
    {
        if (Input.IsKeyPressed(Key.Ctrl))
            _commands.Selection.Add(ids);
        else
            _commands.Selection.Set(ids);
    }

    private void ReportProblem(MoveOrder order)
    {
        if (order.Status == OrderStatus.Blocked)
            Report(order.UnitId, "! Weg blockiert, neuer Versuch läuft");
        else if (order.Status == OrderStatus.Failed)
            Report(order.UnitId, "✖ Ziel nicht erreichbar, Auftrag beendet");
    }

    private void ReportRefusal(string id, RefusalReason reason) => Report(id, "✖ " + Describe(reason));

    /// <summary>Sammelt gleiche Meldungen eines Bildes, damit eine Gruppe nur eine Zeile braucht.</summary>
    private void Report(string id, string text)
    {
        if (!_newMessages.TryGetValue(text, out List<string> names))
            _newMessages.Add(text, names = new List<string>());
        names.Add(NameOf(id));
    }

    private void ShowNewMessages()
    {
        foreach ((string text, List<string> names) in _newMessages)
            _messages.Add($"{text} ({(names.Count <= 2 ? string.Join(", ", names) : $"{names.Count} Einheiten")})");

        _newMessages.Clear();
        if (_messages.Count > MaxMessages)
            _messages.RemoveRange(0, _messages.Count - MaxMessages);
        if (_messages.SequenceEqual(_shownMessages))
            return;

        _shownMessages = _messages.ToList();
        _messagePanel.Visible = true;
        UiStyle.Clear(_messageLog);
        foreach (string text in _messages)
        {
            Label line = UiStyle.AddLabel(_messageLog, text, 16, ColorOf(text));
            line.MouseFilter = Control.MouseFilterEnum.Ignore;
            line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            line.CustomMinimumSize = new Vector2(MessageWidth, 0);
        }

        // Nach langen Meldungen soll die Tafel wieder kleiner werden.
        _messagePanel.ResetSize();
        _messagePanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, Margin);
    }

    private static Color? ColorOf(string message) => message[0] switch
    {
        '!' => UiStyle.Warning,
        '✖' => UiStyle.Bad,
        _ => null
    };

    /// <summary>Anzeigename einer Einsatzkraft, eines Trupps oder eines Fahrzeugs.</summary>
    public string NameOf(string id)
    {
        return _units.FirstOrDefault(unit => unit.Id == id)?.Name 
            ?? _squads.FirstOrDefault(squad => squad.Id == id)?.Name
            ?? _commands.Traffic.VehicleOf(id).Type.Name;
    }

    private void ReportNotice(IncidentNotice notice, string id)
    {
        string text = notice switch
        {
            IncidentNotice.Alarm => IncidentTexts.AlarmOf(Incident.Scenario),
            IncidentNotice.PersonLocated => $"Person gefunden: {IncidentTexts.PlaceOf(Incident.Casualty.Cell, Incident)}",
            _ => Describe(notice)
        };
        _messages.Add(id == null ? text : $"{text} ({NameOf(id)})");
    }

    private string DescribeUnit(string id)
    {
        CrewTask task = _commands.Operations.TaskOf(id);
        if (task == null)
            return Describe(_commands.CrewOrders.LatestOrderOf(id));

        string text = task.Kind switch
        {
            CrewTaskKind.Explore => "Erkundung",
            CrewTaskKind.ConnectHydrant => "Hydrant",
            CrewTaskKind.AttackOutside => "Außenangriff",
            CrewTaskKind.AttackInside => "Innenangriff",
            CrewTaskKind.Secure => "Brandschutz",
            CrewTaskKind.FreeTrapped => "befreit Person",
            _ => "Rettung"
        };
        if (task.IsInside)
            text += $", Luft {_commands.Operations.AirOf(id) * 100:0} %";
        return task.Phase == CrewTaskPhase.Leaving ? text + ", kommt raus" : text;
    }

    private string DescribeVehicle(string id) => _commands.Ladders.StateOf(id) switch
    {
        _ when _commands.Operations.RescueLadder == id => "rettet Person",
        LadderState.Raising => "Leiter fährt aus",
        LadderState.Raised => "Leiter in Stellung",
        LadderState.Lowering => "Leiter fährt ein",
        _ => Describe(_commands.VehicleOrders.LatestOrderOf(id))
    };

    private static string Describe(MoveOrder order) => order?.Status switch
    {
        null => "bereit",
        OrderStatus.Blocked => "blockiert",
        OrderStatus.Completed => "am Ziel",
        OrderStatus.Failed => "Ziel unerreichbar",
        OrderStatus.Cancelled => "abgebrochen",
        _ => "unterwegs"
    };

    private static string Describe(IncidentNotice notice) => notice switch
    {
        IncidentNotice.NobodyInDanger => "Erkundung: niemand in Gefahr",
        IncidentNotice.SiteSecured => "Brandschutz steht, Kraftstoff gebunden",
        IncidentNotice.FuelIgnited => "! Auslaufender Kraftstoff brennt",
        IncidentNotice.HydrantConnected => "Wasserversorgung vom Hydranten steht",
        IncidentNotice.TankEmpty => "! Tank leer, Hydrant anschließen",
        IncidentNotice.RetreatLowAir => "! Rückzug: Atemluft knapp",
        IncidentNotice.RetreatHeat => "! Rückzug: zu heiß",
        IncidentNotice.PersonRescued => "Person gerettet",
        IncidentNotice.PersonLost => "✖ Die Person konnte nicht gerettet werden",
        IncidentNotice.FireOut => "Feuer aus",
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    };

    private static string Describe(RefusalReason reason) => reason switch
    {
        RefusalReason.NoCrew => "Keine Besatzung an Bord",
        RefusalReason.NoRoadNearby => "Kein freier Halteplatz in der Nähe",
        RefusalReason.LadderRaised => "Erst die Drehleiter abbauen",
        RefusalReason.VehicleMoving => "Das Fahrzeug fährt noch",
        RefusalReason.VehicleFull => "Alle Plätze sind besetzt",
        RefusalReason.VehicleLeft => "Das Fahrzeug ist schon abgefahren",
        RefusalReason.NoLadder => "Dieses Fahrzeug hat keine Drehleiter",
        RefusalReason.NoBuildingInReach => "Kein Gebäude in Reichweite der Leiter",
        RefusalReason.UnitAboard => "Sitzt im Fahrzeug, erst absitzen",
        RefusalReason.UnitInside => "Ist im Gebäude und kommt jetzt heraus",
        RefusalReason.HosesConnected => "Schläuche angeschlossen, erst abbauen",
        RefusalReason.NoIncident => "Hier ist gerade kein Einsatz",
        RefusalReason.NotExplored => "Erst die Lage erkunden",
        RefusalReason.NobodyMissing => "Es wird niemand mehr vermisst",
        RefusalReason.NothingBurning => "Hier brennt nichts",
        RefusalReason.NoBreathingApparatus => "Trupp ohne Atemschutz darf nicht hinein",
        RefusalReason.SquadIncomplete => "Dafür braucht es mindestens zwei Kräfte eines Trupps",
        RefusalReason.AirLow => "Zu wenig Atemluft, Flaschenwechsel läuft",
        RefusalReason.NoPumpNearby => "Kein stehendes Löschfahrzeug in Schlauchreichweite",
        RefusalReason.LadderNotReady => "Erst die Drehleiter aufbauen",
        RefusalReason.LadderBusy => "Auf der Leiter läuft gerade die Rettung",
        RefusalReason.NothingLeaking => "Der Brandschutz ist nicht mehr nötig",
        RefusalReason.NobodyTrapped => "Es ist niemand mehr eingeklemmt",
        RefusalReason.NoRescueToolsNearby => "Das HLF mit dem Rettungsgerät steht nicht in der Nähe",
        RefusalReason.BurningAtPerson => "Erst das Feuer an der Person löschen",
        RefusalReason.PersonOutOfReach => "Die Leiter reicht nicht bis zur Person",
        _ => throw new ArgumentOutOfRangeException(nameof(reason))
    };
}
