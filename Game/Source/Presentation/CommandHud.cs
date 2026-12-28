using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Units;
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
    private readonly Dictionary<Button, List<string>> _squadButtons = new();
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
        _commands.Center.Notified += ReportNotice;
        _commands.Center.WorkCompleted += ReportWork;
        ProcessMode = ProcessModeEnum.Always;
        if (ConditionTexts.NewsOf(_commands.Center.Conditions.Event) is { } news)
            _messages.Add(news);

        if (!commands.Center.HasCalls)
        {
            Control pause = CreatePauseSign();
            pause.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.Minsize, Margin);
            pause.GrowHorizontal = Control.GrowDirection.Both;
            AddChild(pause);
        }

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
        _commands.Center.Notified -= ReportNotice;
        _commands.Center.WorkCompleted -= ReportWork;
    }

    public override void _Process(double delta)
    {
        _frameRate.Visible = _settings.ShowFrameRate;
        _frameRate.Text = $"{Engine.GetFramesPerSecond():0} Bilder/s";

        foreach (Vehicle vehicle in _vehicles)
        {
            int crew = _commands.Crew.CrewOf(vehicle.Id).Count;
            int status = (int)RadioStatusReport.Of(vehicle.Id, _commands.Traffic, _commands.Center);
            // Unbesetzte Reserve in der Halle braucht keinen Platz in der Liste.
            // Dasselbe gilt für die Freiwillige Feuerwehr, solange niemand sie alarmiert hat.
            _buttons[vehicle.Id].Visible = !_commands.Traffic.IsAtStation(vehicle.Id) || (VolunteerService.Owns(vehicle.Id)
                ? _commands.Center.MissionOf(vehicle.Id) != VehicleMission.None
                : _commands.Center.MembersOf(vehicle.Id).Any());
            ShowEntry(vehicle.Id, $"{vehicle.CallSign} · {vehicle.Type.Name} [{crew}/{vehicle.Type.Seats}]\nStatus {status} – {DescribeVehicle(vehicle.Id)}{DescribeDamage(vehicle.Id)}");
        }

        foreach (Firefighter unit in _units.Where(unit => _buttons.ContainsKey(unit.Id)))
        {
            string vehicleId = _commands.Crew.VehicleOf(unit.Id);
            string state = vehicleId == null
                ? DescribeUnit(unit.Id)
                : $"im {NameOf(vehicleId)}";
            ShowEntry(unit.Id, $"{RankOf(unit)}{unit.Name} – {state}");
            _buttons[unit.Id].Visible = !IsOffDuty(unit.Id);
            _buttons[unit.Id].Disabled = _commands.Center.IsAway(unit.Id);
        }

        foreach ((Button button, List<string> members) in _squadButtons)
        {
            button.Visible = !members.All(IsOffDuty);
            button.Disabled = members.All(Volunteers.IsAway);
        }

        // Mit zwei Wachen kann die Liste höher werden als das Fenster, dann lässt sie sich scrollen.
        float available = GetViewport().GetVisibleRect().Size.Y - _mapPanel.Size.Y - 3 * Margin - PanelPadding;
        _scroll.CustomMinimumSize = new Vector2(PanelWidth, Math.Min(_list.GetCombinedMinimumSize().Y, available));
        ShowNewMessages();
    }

    /// <summary>Übliche Abkürzung vor dem Namen einer Führungskraft.</summary>
    private static string RankOf(Firefighter unit) => unit.Role switch
    {
        CrewRole.GroupLeader => "GF ",
        CrewRole.IncidentCommander => "EL ",
        _ => string.Empty
    };

    private VolunteerTurnout Volunteers => _commands.Center.Volunteers;

    /// <summary>Freiwillige erscheinen erst in der Liste, wenn sie auf dem Weg zum Dienst sind.</summary>
    private bool IsOffDuty(string id) => Volunteers.StateOf(id) is VolunteerState.Home or VolunteerState.Absent
        or VolunteerState.ChangingBack or VolunteerState.WalkingToCar or VolunteerState.DrivingHome;

    private void ShowEntry(string id, string text)
    {
        bool selected = _commands.Selection.Contains(id);
        _buttons[id].Text = text;
        _buttons[id].SetPressedNoSignal(selected);
    }

    /// <summary>Tafel, die nur während der Pause zu sehen ist.</summary>
    public static Control CreatePauseSign()
    {
        PanelContainer sign = UiStyle.CreatePanel();
        sign.Visible = false;
        sign.TreeEntered += () => sign.GetTree().ProcessFrame += Update;
        sign.TreeExiting += () => sign.GetTree().ProcessFrame -= Update;
        void Update() => sign.Visible = sign.GetTree().Paused;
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
        {
            AddEntry(list, vehicle.Id);
            _buttons[vehicle.Id].TooltipText = "An Bord: " + string.Join(", ", VehicleLoad.Of(vehicle.Type).Select(IncidentTexts.NameOf));
        }

        list.AddChild(new HSeparator());

        foreach (Squad squad in squads.Where(squad => _units.Any(unit => unit.SquadId == squad.Id)))
        {
            List<string> members = _units.Where(unit => unit.SquadId == squad.Id).Select(unit => unit.Id).ToList();
            Firefighter first = _units.First(unit => unit.SquadId == squad.Id);
            // Ein Gruppenführer ist allein unterwegs und braucht keinen Knopf für den ganzen Trupp.
            if (first.Role == CrewRole.GroupLeader)
            {
                AddEntry(list, first.Id);
                continue;
            }

            Button squadButton = UiStyle.AddButton(list, squad.Name, () => Select(members));
            squadButton.Name = squad.Id.Replace('.', '_');
            _squadButtons.Add(squadButton, members);
            // Rettungsdienst und Polizei arbeiten selbstständig, ein Knopf je Besatzung genügt.
            if (first.IsFireService || first.IsLeader)
                members.ForEach(id => AddEntry(list, id));
        }

        UiStyle.AddButton(list, "Alle Einsatzkräfte auswählen", () => _commands.Selection.Set(_units.Select(unit => unit.Id).Where(id => !_commands.Center.IsAway(id))));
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

    private void Select(IReadOnlyCollection<string> all)
    {
        List<string> ids = all.Where(id => !_commands.Center.IsAway(id)).ToList();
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
            // Umbrochene Zeilen kennen ihre Höhe erst nach dem Aufbau, die Tafel braucht sie schon jetzt.
            float height = line.GetThemeFont("font").GetMultilineStringSize(text, HorizontalAlignment.Left, MessageWidth, line.GetThemeFontSize("font_size")).Y;
            line.CustomMinimumSize = new Vector2(MessageWidth, height);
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
        if (_vehicles.Find(vehicle => vehicle.Id == id) is { Type.IsFireService: false } partner)
            return $"{partner.Type.Name} {partner.CallSign}";
        return _units.FirstOrDefault(unit => unit.Id == id)?.Name 
            ?? _squads.FirstOrDefault(squad => squad.Id == id)?.Name
            ?? _commands.Traffic.VehicleOf(id).Type.Name + (VolunteerService.Owns(id) ? " Wiesenbrück" : string.Empty);
    }

    private static bool IsUnderLoad(Incident incident) => incident.Scenario.Kind is IncidentKind.PersonUnderLoad or IncidentKind.ScaffoldCollapse;

    private static bool IsPlane(Incident incident) => incident.Scenario.Kind == IncidentKind.PlaneCrash;

    private void ReportNotice(IncidentOperations operations, IncidentNotice notice, string id)
    {
        Incident incident = operations.Incident;
        string text = notice switch
        {
            IncidentNotice.Alarm => _commands.Center.HasCalls ? $"! Notruf aus: {incident.Scenario.Place}" : IncidentTexts.AlarmOf(incident.Scenario),
            IncidentNotice.CallCorrected => IncidentTexts.CorrectionOf(incident),
            IncidentNotice.PersonLocated when incident.HasWitness => $"Zeuge: „Da ist noch jemand drin!“ {IncidentTexts.PlaceOf(incident.Casualty.Cell, incident)}",
            IncidentNotice.PersonLocated => $"Person gefunden: {IncidentTexts.PlaceOf(incident.Casualty.Cell, incident)}",
            IncidentNotice.NobodyInDanger when incident.IsLineLive => "! Erkundung: Die Oberleitung hat noch Strom, erst erden, dann löschen",
            IncidentNotice.NobodyInDanger when incident.OpenWork != null && incident.Scenario.ChanceOfPatientAfterWork > 0 => IncidentTexts.SearchReportOf(incident.Scenario.Kind),
            IncidentNotice.NobodyInDanger when incident.Patients.Count > 0 => "Erkundung: Verletzte, aber niemand ist eingeklemmt",
            IncidentNotice.NobodyInDanger when incident.HasWitness => "Zeuge: „Es sind alle draußen.“ Niemand in Gefahr",
            IncidentNotice.VehicleStabilised when IsUnderLoad(incident) => "Last ist gesichert und unterbaut",
            IncidentNotice.VehicleStabilised when IsPlane(incident) => "Das Flugzeug ist gesichert und unterbaut",
            IncidentNotice.PersonReached when IsPlane(incident) => "Erstzugang geschafft, der Pilot wird betreut",
            IncidentNotice.PersonReached when IsUnderLoad(incident) => "Erstzugang geschafft, die Person wird betreut",
            _ => Describe(notice)
        };
        if (notice != IncidentNotice.Alarm && operations != _commands.Operations)
            text += $", {incident.Scenario.Place}";
        _messages.Add(id == null ? text : $"{text} ({NameOf(id)})");
    }

    private void ReportWork(IncidentOperations operations, WorkKind kind) =>
        _messages.Add(IncidentTexts.ResultOf(kind) + (operations == _commands.Operations ? string.Empty : $", {operations.Incident.Scenario.Place}"));

    /// <summary>So viele Freiwillige sind schon umgezogen und so viele werden erwartet.</summary>
    private string DescribeTurnout(string vehicleId)
    {
        List<string> coming = _commands.Center.MembersOf(vehicleId).Where(id => !IsOffDuty(id)).ToList();
        int ready = coming.Count(id => !_commands.Center.IsAway(id));
        return ready < coming.Count ? $"alarmiert, {ready} von {coming.Count} da" : "rückt aus";
    }

    private string DescribeUnit(string id)
    {
        switch (Volunteers.StateOf(id))
        {
            case VolunteerState.Alerted: return "Melder ausgelöst";
            case VolunteerState.DrivingToStation: return "fährt zum Gerätehaus";
            case VolunteerState.WalkingToStation: return "am Gerätehaus angekommen";
            case VolunteerState.Changing: return "zieht sich um";
        }

        CrewTask task = _commands.Center.Roster.TaskOf(id);
        if (_commands.Center.Roster.IsHurt(id))
            return "verletzt, fällt für diesen Dienst aus";
        if (task == null)
        {
            if (_commands.Center.Roster.IsContaminated(id))
                return $"wird dekontaminiert, noch {Math.Ceiling(_commands.Center.Roster.SecondsToClean(id)):0} s";
            if (_commands.Center.Life is { } life && life.IsInside(id))
                return DescribeInside(life, id);
            Firefighter unit = _units.First(unit => unit.Id == id);
            return _commands.Center.Roster.AttackOf(unit.SquadId) != null
                ? "steht im Löschangriff bereit"
                : Describe(_commands.CrewOrders.LatestOrderOf(id));
        }

        string text = task.Kind switch
        {
            _ when task.IsFetching && task.RescueStage == WindowRescueStage.None => $"holt {IncidentTexts.NameOf(task.Tool.Value)}, {_commands.Traffic.VehicleOf(task.ToolVehicleId).Type.Name}",
            _ when task.IsTrapped => "MAYDAY",
            CrewTaskKind.Explore => "Erkundung",
            CrewTaskKind.ConnectHydrant => "legt Leitung zum Hydranten",
            CrewTaskKind.PlaceDistributor => "setzt den Verteiler",
            CrewTaskKind.LayMainLine => "legt Leitung zum Verteiler",
            CrewTaskKind.LayAttackLines => "legt Schläuche für die Rohre",
            _ when task.IsHeldAtDoor => $"an der Tür, drinnen {task.Cell.Temperature:0} °C",
            CrewTaskKind.OpenGate => "schneidet das Tor auf",
            _ when task.IsWithoutWater => "wartet auf Wasser",
            CrewTaskKind.AttackOutside when task.Phase == CrewTaskPhase.Working && task.Cell?.HasLockedGate == true => "kühlt das Tor",
            CrewTaskKind.AttackOutside when task.HoldsWater => "wartet, eigener Trupp im Raum",
            CrewTaskKind.AttackInside or CrewTaskKind.AttackOutside when task.IsQuick && !task.IsMoppingUp => "Schnellangriff",
            CrewTaskKind.AttackOutside => "Außenangriff",
            CrewTaskKind.AttackInside when task.IsMoppingUp => "löscht Glutnester ab",
            CrewTaskKind.AttackInside => "Innenangriff",
            CrewTaskKind.Shield => "Riegelstellung, kühlt die Nachbarn",
            CrewTaskKind.RescueByLadder => task.RescueStage switch
            {
                WindowRescueStage.None => "bringt die Leiter",
                WindowRescueStage.SettingUp => "richtet die Leiter auf",
                WindowRescueStage.Climbing => "steigt zur Person auf",
                _ => "hilft der Person herunter"
            },
            CrewTaskKind.RescueByCushion => task.RescueStage == WindowRescueStage.None ? "bringt das Sprungpolster" : "Sprungpolster",
            CrewTaskKind.Ventilate => "stellt den Lüfter auf",
            CrewTaskKind.MopUp => "löscht Glutnester ab",
            CrewTaskKind.StandBy => "Sicherheitstrupp",
            CrewTaskKind.HelpSquad => "holt den Trupp in Not heraus",
            CrewTaskKind.Secure => "Brandschutz",
            CrewTaskKind.Work => "Technische Hilfe",
            CrewTaskKind.FreeTrapped when task.Phase == CrewTaskPhase.Working => DescribeRescue(task.Owner),
            CrewTaskKind.FreeTrapped => "bringt das Rettungsgerät",
            CrewTaskKind.Triage => "sichtet die Verletzten",
            CrewTaskKind.Treat => "versorgt Patient",
            CrewTaskKind.LoadPatient => "bringt Patient zum RTW",
            CrewTaskKind.CordonOff => "sperrt ab",
            CrewTaskKind.SetUpCommandPost => "richtet die Führungsstelle ein",
            CrewTaskKind.Lead => "führt",
            _ => "Rettung"
        };
        if (task.IsInside)
            text += $", {BreathingAir.BarOf(_commands.Center.Roster.AirOf(id)):0} bar";
        return task.Phase == CrewTaskPhase.Leaving ? text + ", kommt raus" : text;
    }

    private static string DescribeRescue(IncidentOperations operations) => operations.Incident.TechnicalRescue.Stage switch
    {
        _ when operations.WaitsForFireProtection => "wartet auf den Brandschutz",
        RescueStage.Stabilise => operations.Incident.Scenario.IsCrash ? "sichert das Auto" : "sichert die Last",
        RescueStage.Access => "steigt zur Person",
        _ => "befreit die Person"
    };

    private static string DescribeInside(StationLife life, string id) => life.ActivityOf(id) switch
    {
        StationActivity.RunningToLocker => "läuft zum Spind",
        StationActivity.Dressing => $"zieht sich um, noch {Math.Ceiling(life.SecondsToChange(id)):0} s",
        StationActivity.RunningOut => "umgezogen, rückt aus",
        StationActivity.Undressing => "legt die Einsatzkleidung ab",
        _ => "in der Wache"
    };

    private string DescribeDamage(string id)
    {
        double damage = _commands.Center.Heat.Of(id);
        return damage < 0.03 ? string.Empty : $", Schaden {damage * 100:0} %";
    }

    private string DescribeVehicle(string id) => _commands.Ladders.StateOf(id) switch
    {
        _ when _commands.Center.Heat.IsWrecked(id) => "ausgebrannt",
        _ when _commands.Center.All.Any(operations => operations.RescueLadder == id) => "rettet Person",
        _ when _commands.Center.EmergencyRoom.IsCleaning(id) => $"wird desinfiziert, noch {Math.Ceiling(_commands.Center.EmergencyRoom.SecondsToClean(id)):0} s",
        _ when _commands.Center.EmergencyRoom.IsHandingOver(id) => "Übergabe in der Klinik",
        _ when _commands.Center.EmergencyRoom.IsWaiting(id) => "wartet vor der Notaufnahme",
        _ when _commands.Center.PatientIn(id) != null => "Fahrt in die Klinik",
        _ when _commands.Center.MissionOf(id) == VehicleMission.Turnout => DescribeTurnout(id),
        _ when _commands.Center.MissionOf(id) == VehicleMission.Returning => "kehrt zurück",
        _ when _commands.Center.MissionOf(id) == VehicleMission.Shuttle => DescribeShuttle(id),
        _ when _commands.Operations.Water.Feeds.ContainsKey(id) => "speist das Löschfahrzeug",
        _ when _commands.Center.All.FirstOrDefault(operations => operations.LadderAttackOf(id) != null) is { } site => Describe(site.LadderAttackOf(id), site.Incident),
        LadderState.Raising => "Leiter fährt aus",
        LadderState.Raised => "Leiter in Stellung",
        LadderState.Lowering => "Leiter fährt ein",
        _ => Describe(_commands.VehicleOrders.LatestOrderOf(id))
    };

    private static string Describe(LadderAttack attack, Incident incident) => attack.Stage switch
    {
        LadderAttackStage.GettingReady => "macht sich zum Löschen bereit",
        LadderAttackStage.Moving => "Korb fährt vor das Fenster",
        LadderAttackStage.WaitingForPump => "Korb steht, wartet auf Wasser",
        LadderAttackStage.LayingLine => "verlegt die Leitung in den Korb",
        LadderAttackStage.Rescuing => "rettet Person",
        LadderAttackStage.Spraying when attack.UsesMonitor => $"Wenderohr: {IncidentTexts.PlaceOf(attack.Cell, incident)}",
        LadderAttackStage.Spraying when attack.IsShielding => $"kühlt aus dem Korb: {IncidentTexts.PlaceOf(attack.Cell, incident)}",
        LadderAttackStage.Spraying => $"löscht aus dem Korb: {IncidentTexts.PlaceOf(attack.Cell, incident)}",
        _ => "Rohr im Korb ist zu"
    };

    private string DescribeShuttle(string id) => _commands.Center.ShuttleStepOf(id) switch
    {
        ShuttleStep.GettingReady => "macht sich fertig zum Wasserholen",
        ShuttleStep.ToHydrant => "Pendelverkehr, fährt zum Hydranten",
        ShuttleStep.Filling => $"Pendelverkehr, füllt den Tank ({_commands.Operations.Water.LitersIn(id):0} l)",
        _ => "Pendelverkehr, bringt Wasser"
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
        IncidentNotice.LadderNeedsPump => "! Die Drehleiter braucht Wasser, ein Löschfahrzeug muss näher heran",
        IncidentNotice.LadderLineLaid => "Wasser im Korb der Drehleiter",
        IncidentNotice.SecondSquadEnters => "Starker Brand, ein zweiter Trupp geht mit hinein",
        IncidentNotice.SecondSquadMissing => "! Für einen zweiten Trupp im Haus fehlt ein Sicherheitstrupp, Kräfte nachfordern",
        IncidentNotice.MonitorHeld => "Wasserwerfer ruht, solange ein Trupp im Gebäude ist",
        IncidentNotice.CommandPostReady => "Führungsstelle steht, der Einsatzleiter führt",
        IncidentNotice.NobodyInDanger => "Erkundung: niemand in Gefahr",
        IncidentNotice.SiteSecured => "Brandschutz steht, Kraftstoff gebunden",
        IncidentNotice.GasIgnited => "! Es hat sich entzündet",
        IncidentNotice.FuelIgnited => "! Auslaufender Kraftstoff brennt",
        IncidentNotice.HydrantConnected => "Wasserversorgung vom Hydranten steht",
        IncidentNotice.DistributorPlaced => "Verteiler steht",
        IncidentNotice.MainLineLaid => "Wasser am Verteiler",
        IncidentNotice.AttackLinesLaid => "Leitung für ein Strahlrohr liegt",
        IncidentNotice.TankLow => "! Maschinist: Nur noch ein Viertel im Tank, Hydrant anschließen",
        IncidentNotice.RetreatNoWater => "! Kein Wasser am Rohr, Trupp kommt heraus",
        IncidentNotice.GateOpened => "Tor ist offen, jetzt lässt sich löschen",
        IncidentNotice.GateFlash => "Stichflamme beim Öffnen, das Rohr hält sie zurück",
        IncidentNotice.GateFlashUnprotected => "! Stichflamme beim Öffnen, der Trupp war nicht geschützt",
        IncidentNotice.FirefighterHurt => "! Einsatzkraft verletzt, ein Kollege bringt sie weg. Rettungswagen nötig",
        IncidentNotice.TankEmpty => "! Tank leer, Hydrant anschließen",
        IncidentNotice.RetreatLowAir => "Luft reicht noch für den Rückweg, Trupp kommt heraus",
        IncidentNotice.RetreatHeat => "! Rückzug: zu heiß",
        IncidentNotice.PersonRescued => "Person gerettet",
        IncidentNotice.PersonLost => "✖ Die Person konnte nicht gerettet werden",
        IncidentNotice.FireOut => "Keine Flammen mehr, die Trupps löschen die Glut ab",
        IncidentNotice.FanRunning => "Lüfter läuft, der Rauch zieht ab",
        IncidentNotice.Rekindled => "! Ein Glutnest ist wieder aufgeflammt",
        IncidentNotice.EmbersOut => "Alle Glutnester sind abgelöscht",
        IncidentNotice.CollapseImminent => "! Einsturzgefahr, alle Trupps kommen heraus",
        IncidentNotice.RoofCollapsed => "✖ Das Dach ist eingestürzt",
        IncidentNotice.PatientTreated => "Patient ist versorgt und transportbereit",
        IncidentNotice.DoctorNeeded => "! Ohne Notarzt lässt sich nicht mehr tun",
        IncidentNotice.FireSpread => "! Das Feuer hat auf die Umgebung übergegriffen",
        IncidentNotice.TriageDone => "Alle Verletzten sind gesichtet und eingeteilt",
        IncidentNotice.PatientLoaded => "Patient ist an Bord, Fahrt in die Klinik",
        IncidentNotice.PatientDied => "✖ Der Patient ist verstorben",
        IncidentNotice.OnlookersInWay => "! Schaulustige behindern die Arbeit, eine Streife kann absperren",
        IncidentNotice.SceneCordoned => "Einsatzstelle ist abgesperrt",
        IncidentNotice.AirCheckEarly => "Druckabfrage: ein Drittel der Luft ist verbraucht, noch 200 bar",
        IncidentNotice.AirCheckLate => "! Druckabfrage: nur noch ein Drittel Luft, 100 bar",
        IncidentNotice.Mayday => "! MAYDAY, Trupp kommt nicht mehr aus eigener Kraft heraus",
        IncidentNotice.SafetySquadEnters => "Sicherheitstrupp geht zur Rettung vor",
        IncidentNotice.SquadHelped => "Reserveflasche angeschlossen, Trupp wird herausgebracht",
        IncidentNotice.VehicleStabilised => "Unfallauto ist gesichert und unterbaut",
        IncidentNotice.PersonReached => "Erstzugang geschafft, die Person wird im Auto betreut",
        IncidentNotice.FireProtectionMissing => "! Kraftstoff läuft aus, vor dem Schneiden Brandschutz sicherstellen",
        IncidentNotice.SafetySquadReady => "Sicherheitstrupp steht bereit",
        IncidentNotice.SafetySquadMissing => "! Trupp im Gebäude ohne Sicherheitstrupp",
        IncidentNotice.OutsideWaterHeld => "Wasser halt von außen, eigener Trupp im Raum",
        IncidentNotice.RescueWithoutLine => "! Lebensgefahr: Trupp geht sofort ohne Rohr zur Rettung vor",
        IncidentNotice.Flashover => "! Durchzündung: Ein ganzer Raum steht in Flammen",
        IncidentNotice.SmokeIgnited => "! Rauchgase haben durchgezündet",
        IncidentNotice.RetreatOrdered => "! Rückzug befohlen: Alle Trupps verlassen das Gebäude, gelöscht wird von außen",
        IncidentNotice.EntryAllowed => "Innenangriff ist wieder freigegeben",
        IncidentNotice.ShieldOver => "Riegelstellung beendet, nichts ist mehr bedroht",
        IncidentNotice.PersonTooWeak => "! Die Person ist zu schwach für Leiter und Sprungpolster",
        IncidentNotice.FanFeedsFire => "! Der Lüfter facht das Feuer an, solange dort kein Trupp löscht",
        IncidentNotice.VehicleTooClose => "! Fahrzeug steht zu nah am Feuer und nimmt Schaden",
        IncidentNotice.AlarmLevelRaised => "! Alarmstufe erhöht: dienstfreie Besatzungen und alle Freiwilligen kommen, kleine Notrufe müssen warten",
        IncidentNotice.ClinicFull => "! Notaufnahme belegt, der Rettungswagen muss warten",
        IncidentNotice.AmbulanceCleaning => "Nach der Übergabe wird der Rettungswagen desinfiziert",
        IncidentNotice.AlarmLevelLowered => "Alarmstufe aufgehoben, normaler Dienstplan",
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    };

    public static string Describe(RefusalReason reason) => reason switch
    {
        RefusalReason.OffDuty => "Hat laut Dienstplan gerade keinen Dienst, erst die Alarmstufe erhöhen",
        RefusalReason.Contaminated => "Erst die Dekontamination abwarten, dann aufsitzen",
        RefusalReason.NoCrew => "Keine Besatzung an Bord",
        RefusalReason.NoRoadNearby => "Kein freier Halteplatz in der Nähe",
        RefusalReason.LadderRaised => "Erst die Drehleiter abbauen",
        RefusalReason.VehicleMoving => "Das Fahrzeug fährt noch",
        RefusalReason.VehicleFull => "Alle Plätze sind besetzt",
        RefusalReason.OtherService => "Fährt nur mit Fahrzeugen der eigenen Organisation",
        RefusalReason.VehicleLeft => "Das Fahrzeug ist schon abgefahren",
        RefusalReason.NoLadder => "Dieses Fahrzeug hat keine Drehleiter",
        RefusalReason.NoBuildingInReach => "Kein Gebäude in Reichweite der Leiter",
        RefusalReason.TooFarForQuickAttack => "Kein Löschfahrzeug mit freiem Schnellangriff im Umkreis von 50 Metern, erst näher heranfahren",
        RefusalReason.UnitAboard => "Sitzt im Fahrzeug, erst absitzen",
        RefusalReason.UnitInside => "Ist im Gebäude und kommt jetzt heraus",
        RefusalReason.HosesConnected => "Schläuche liegen noch, erst „Alle abbauen und aufsitzen“",
        RefusalReason.AllOutletsUsed => "Am Verteiler sind alle drei Rohre vergeben",
        RefusalReason.NoIncident => "Hier ist gerade kein Einsatz",
        RefusalReason.AlreadyExplored => "Die Lage ist schon erkundet",
        RefusalReason.NotExplored => "Erst die Lage erkunden",
        RefusalReason.LineLive => "Lebensgefahr: Erst die Oberleitung erden lassen",
        RefusalReason.NobodyInTrouble => "Kein Trupp ist in Not",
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
        RefusalReason.NoEquipmentNearby => "Kein Feuerwehrfahrzeug mit Werkzeug steht in der Nähe",
        RefusalReason.NothingToDo => "Hier ist gerade nichts zu arbeiten",
        RefusalReason.NoRescueToolsNearby => "Weder HLF noch Rüstwagen stehen mit Rettungsgerät in der Nähe",
        RefusalReason.BurningAtPerson => "Erst das Feuer an der Person löschen",
        RefusalReason.NoSmoke => "Hier braucht es keinen Lüfter",
        RefusalReason.StillBurning => "Erst das Feuer löschen",
        RefusalReason.NoEmbers => "Hier glimmt nichts mehr",
        RefusalReason.CollapseDanger => "Einsturzgefahr, niemand darf hinein",
        RefusalReason.LeaderDoesNotWork => "Führungskräfte erkunden und führen, dafür die Trupps auswählen",
        RefusalReason.NoTanker => "Pendelverkehr fährt nur das Tanklöschfahrzeug",
        RefusalReason.NoHydrantFree => "Kein Hydrant ist frei",
        RefusalReason.NoMonitor => "Einen Wasserwerfer hat nur das Tanklöschfahrzeug",
        RefusalReason.TooFarForMonitor => "Der Wasserwerfer reicht 55 Meter weit, erst näher heranfahren",
        RefusalReason.NotLeader => "Führen können nur Gruppenführer und Einsatzleiter",
        RefusalReason.NotFireCrew => "Das ist eine Aufgabe für die Feuerwehr",
        RefusalReason.NotMedicalCrew => "Das kann nur der Rettungsdienst",
        RefusalReason.NotPoliceCrew => "Absperren kann nur die Polizei",
        RefusalReason.AlreadyCordoned => "Die Einsatzstelle ist schon abgesperrt",
        RefusalReason.NoPatient => "Hier ist kein Patient",
        RefusalReason.PatientNotReady => "Der Patient muss erst versorgt werden",
        RefusalReason.NoAmbulanceNearby => "Kein freier Rettungswagen in der Nähe",
        RefusalReason.PatientAboard => "Ein Patient ist an Bord, die Fahrt geht in die Klinik",
        RefusalReason.VehicleBusy => "Das Fahrzeug ist schon im Einsatz",
        RefusalReason.VehicleWrecked => "Das Fahrzeug ist ausgebrannt",
        RefusalReason.RetreatOrdered => "Rückzug ist befohlen, erst den Innenangriff wieder freigeben",
        RefusalReason.NothingToShield => "Hier droht das Feuer nicht überzuspringen",
        RefusalReason.PersonAtGroundFloor => "Im Erdgeschoss braucht es weder Leiter noch Sprungpolster",
        RefusalReason.PersonTooWeak => "Die Person ist zu schwach, ein Trupp muss sie holen",
        RefusalReason.LadderNeedsFour => "Für die Schiebleiter ins 3. OG braucht es vier Kräfte",
        RefusalReason.NoCushionNearby => "Weder HLF noch Drehleiter stehen mit Sprungpolster in der Nähe",
        RefusalReason.PersonOutOfReach => "Die Leiter reicht nicht bis zur Person",
        _ => throw new ArgumentOutOfRangeException(nameof(reason))
    };
}
