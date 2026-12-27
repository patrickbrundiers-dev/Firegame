using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Units;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Anzeige der Einsatzleitung: Trupps, Auftragsstatus, Meldungen und Bedienhinweise.</summary>
public partial class CommandHud : CanvasLayer
{
    private const int MaxMessages = 4;
    private const int PanelWidth = 330;

    private readonly Dictionary<string, Button> _unitButtons = new();
    private readonly Dictionary<OrderStatus, List<string>> _newProblems = new();
    private readonly List<string> _messages = new();

    private IReadOnlyList<Firefighter> _units;
    private UnitSelection _selection;
    private OrderService _orders;
    private Label _header;
    private Label _messageLog;

    public void Initialize(
        IReadOnlyList<Squad> squads, IReadOnlyList<Firefighter> units, UnitSelection selection, OrderService orders)
    {
        _units = units;
        _selection = selection;
        _orders = orders;
        _orders.StatusChanged += CollectProblem;
        ProcessMode = ProcessModeEnum.Always;

        _header = AddLabel(Control.LayoutPreset.TopLeft);
        _messageLog = AddLabel(Control.LayoutPreset.BottomLeft);
        _messageLog.GrowVertical = Control.GrowDirection.Begin;
        AddChild(CreatePanel(squads));
    }

    public override void _ExitTree()
    {
        _orders.StatusChanged -= CollectProblem;
    }

    public override void _Process(double delta)
    {
        string pause = GetTree().Paused ? "PAUSE" : "läuft";
        _header.Text =
            $"FIRE COMMAND – Phase 2 ({pause}, {Engine.GetFramesPerSecond():0} Bilder/s)\n" +
            "Linksklick oder Rahmen: auswählen | Strg: ergänzen | Rechtsklick: gehen\n" +
            "Doppelklick: hinspringen | X: abbrechen | Esc: abwählen | Leertaste: Pause\n" +
            "Mausrad: Zoom | Mittlere Taste: drehen | Rand oder WASD: verschieben";

        foreach (Firefighter unit in _units)
        {
            Button button = _unitButtons[unit.Id];
            button.Text = $"{(_selection.Contains(unit.Id) ? "▶ " : "   ")}{unit.Name} – {Describe(_orders.LatestOrderOf(unit.Id))}";
            button.SetPressedNoSignal(_selection.Contains(unit.Id));
        }

        ShowNewProblems();
    }

    private Control CreatePanel(IReadOnlyList<Squad> squads)
    {
        var panel = new PanelContainer { Name = "Einsatzleitung", CustomMinimumSize = new Vector2(PanelWidth, 0) };
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 16);
        panel.GrowHorizontal = Control.GrowDirection.Begin;

        var list = new VBoxContainer();
        panel.AddChild(list);
        list.AddChild(new Label { Text = "EINSATZLEITUNG", HorizontalAlignment = HorizontalAlignment.Center });

        foreach (Squad squad in squads)
        {
            List<string> members = _units.Where(unit => unit.SquadId == squad.Id).Select(unit => unit.Id).ToList();
            Button squadButton = AddButton(list, squad.Name, () => Select(members));
            squadButton.Name = squad.Id.Replace('.', '_');

            foreach (string unitId in members)
            {
                Button unitButton = AddButton(list, string.Empty, () => Select(new[] { unitId }));
                unitButton.ToggleMode = true;
                unitButton.Alignment = HorizontalAlignment.Left;
                _unitButtons.Add(unitId, unitButton);
            }
        }

        AddButton(list, "Alle auswählen", () => _selection.Set(_units.Select(unit => unit.Id)));
        AddButton(list, "Auftrag abbrechen (X)", () => _orders.Cancel(_selection.UnitIds));
        return panel;
    }

    private void Select(IReadOnlyCollection<string> unitIds)
    {
        if (Input.IsKeyPressed(Key.Ctrl))
            _selection.Add(unitIds);
        else
            _selection.Set(unitIds);
    }

    private static Button AddButton(Container parent, string text, System.Action onPressed)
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

    private void CollectProblem(MoveOrder order)
    {
        if (order.Status != OrderStatus.Blocked && order.Status != OrderStatus.Failed)
            return;

        if (!_newProblems.TryGetValue(order.Status, out List<string> names))
            _newProblems.Add(order.Status, names = new List<string>());
        names.Add(_units.First(unit => unit.Id == order.UnitId).Name);
    }

    private void ShowNewProblems()
    {
        foreach ((OrderStatus status, List<string> names) in _newProblems)
        {
            string who = names.Count == 1 ? names[0] : $"{names.Count} Einsatzkräfte";
            _messages.Add(status == OrderStatus.Blocked
                ? $"! {who}: Weg blockiert, neuer Versuch läuft"
                : $"✖ {who}: Ziel nicht erreichbar, Auftrag beendet");
        }

        _newProblems.Clear();
        if (_messages.Count > MaxMessages)
            _messages.RemoveRange(0, _messages.Count - MaxMessages);
        _messageLog.Text = string.Join('\n', _messages);
    }

    private static string Describe(MoveOrder order) => order?.Status switch
    {
        null => "bereit",
        OrderStatus.Blocked => "blockiert",
        OrderStatus.Completed => "am Ziel",
        OrderStatus.Failed => "Ziel unerreichbar",
        OrderStatus.Cancelled => "abgebrochen",
        _ => "unterwegs"
    };
}
