using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.Orders;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Anzeige der Einsatzleitung: Fahrzeuge, Trupps, Auftragsstatus, Meldungen und Bedienhinweise.</summary>
public partial class CommandHud : CanvasLayer
{
    private const int MaxMessages = 5;
    private const int PanelWidth = 360;

    private readonly Dictionary<string, Button> _buttons = new();
    private readonly Dictionary<string, List<string>> _newMessages = new();
    private readonly List<string> _messages = new();

    private IReadOnlyList<Firefighter> _units;
    private List<Vehicle> _vehicles;
    private TacticalCommands _commands;
    private CommandFeedback _feedback;
    private Label _header;
    private Label _messageLog;

    public void Initialize(
        IReadOnlyList<Squad> squads, IReadOnlyList<Firefighter> units, TacticalCommands commands, CommandFeedback feedback)
    {
        _units = units;
        _vehicles = commands.Traffic.Vehicles.ToList();
        _commands = commands;
        _feedback = feedback;
        _commands.CrewOrders.StatusChanged += ReportProblem;
        _commands.VehicleOrders.StatusChanged += ReportProblem;
        _feedback.Refused += ReportRefusal;
        ProcessMode = ProcessModeEnum.Always;

        _header = AddLabel(Control.LayoutPreset.TopLeft);
        _messageLog = AddLabel(Control.LayoutPreset.BottomLeft);
        _messageLog.GrowVertical = Control.GrowDirection.Begin;
        AddChild(CreatePanel(squads));
    }

    public override void _ExitTree()
    {
        _commands.CrewOrders.StatusChanged -= ReportProblem;
        _commands.VehicleOrders.StatusChanged -= ReportProblem;
        _feedback.Refused -= ReportRefusal;
    }

    public override void _Process(double delta)
    {
        string pause = GetTree().Paused ? "PAUSE" : "läuft";
        _header.Text =
            $"FIRE COMMAND – Phase 3 ({pause}, {Engine.GetFramesPerSecond():0} Bilder/s)\n" +
            "Linksklick oder Rahmen: auswählen | Strg: ergänzen | Rechtsklick: gehen, fahren, einsteigen\n" +
            "V: absitzen | L: Drehleiter | X: abbrechen | Esc: abwählen | Leertaste: Pause\n" +
            "Mausrad: Zoom | Mittlere Taste: drehen | Rand oder WASD: verschieben | Doppelklick: hinspringen";

        foreach (Vehicle vehicle in _vehicles)
        {
            int crew = _commands.Crew.CrewOf(vehicle.Id).Count;
            ShowEntry(vehicle.Id, $"{vehicle.Type.Name} [{crew}/{vehicle.Type.Seats}] – {DescribeVehicle(vehicle.Id)}");
        }

        foreach (Firefighter unit in _units)
        {
            string vehicleId = _commands.Crew.VehicleOf(unit.Id);
            string state = vehicleId == null
                ? Describe(_commands.CrewOrders.LatestOrderOf(unit.Id))
                : $"im {NameOf(vehicleId)}";
            ShowEntry(unit.Id, $"{unit.Name} – {state}");
        }

        ShowNewMessages();
    }

    private void ShowEntry(string id, string text)
    {
        bool selected = _commands.Selection.Contains(id);
        _buttons[id].Text = (selected ? "▶ " : "   ") + text;
        _buttons[id].SetPressedNoSignal(selected);
    }

    private Control CreatePanel(IReadOnlyList<Squad> squads)
    {
        var panel = new PanelContainer { Name = "Einsatzleitung", CustomMinimumSize = new Vector2(PanelWidth, 0) };
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 16);
        panel.GrowHorizontal = Control.GrowDirection.Begin;

        var list = new VBoxContainer();
        panel.AddChild(list);
        list.AddChild(new Label { Text = "EINSATZLEITUNG", HorizontalAlignment = HorizontalAlignment.Center });

        foreach (Vehicle vehicle in _vehicles)
            AddEntry(list, vehicle.Id);
        AddButton(list, "Absitzen (V)", _commands.Leave);
        AddButton(list, "Drehleiter auf- oder abbauen (L)", _commands.ToggleLadder);
        list.AddChild(new HSeparator());

        foreach (Squad squad in squads)
        {
            List<string> members = _units.Where(unit => unit.SquadId == squad.Id).Select(unit => unit.Id).ToList();
            Button squadButton = AddButton(list, squad.Name, () => Select(members));
            squadButton.Name = squad.Id.Replace('.', '_');
            members.ForEach(id => AddEntry(list, id));
        }

        AddButton(list, "Alle Einsatzkräfte auswählen", () => _commands.Selection.Set(_units.Select(unit => unit.Id)));
        AddButton(list, "Auftrag abbrechen (X)", _commands.Cancel);
        return panel;
    }

    private void AddEntry(Container list, string id)
    {
        Button button = AddButton(list, string.Empty, () => Select(new[] { id }));
        button.ToggleMode = true;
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

    private static Button AddButton(Container parent, string text, Action onPressed)
    {
        // Ohne Tastaturfokus, sonst würde die Leertaste den zuletzt geklickten Knopf auslösen.
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += onPressed;
        parent.AddChild(button);
        return button;
    }

    private Label AddLabel(Control.LayoutPreset corner)
    {
        var label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", 18);
        label.AddThemeConstantOverride("outline_size", 6);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        AddChild(label);
        label.SetAnchorsAndOffsetsPreset(corner, Control.LayoutPresetMode.Minsize, 16);
        return label;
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
        _messageLog.Text = string.Join('\n', _messages);
    }

    private string NameOf(string id)
    {
        return _units.FirstOrDefault(unit => unit.Id == id)?.Name ?? _commands.Traffic.VehicleOf(id).Type.Name;
    }

    private string DescribeVehicle(string id) => _commands.Ladders.StateOf(id) switch
    {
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
        _ => throw new ArgumentOutOfRangeException(nameof(reason))
    };
}
