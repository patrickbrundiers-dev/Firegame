using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Domain.Incidents;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Leiste am unteren Bildrand mit den Befehlen für die aktuelle Auswahl. Sie zeigt nur Icons, die Namen stehen im Hinweis unter der Maus.</summary>
public partial class ActionBar : CanvasLayer
{
    private const int DistanceToEdge = 16;
    private const int Gap = 3;
    private const int MaxPerRow = 12;
    private const int MaxNames = 12;
    private const string CancelText = "Abbrechen (X)";
    private const double SecondsBetweenChecks = 0.2;

    private static readonly ShaderMaterial Grey = new() { Shader = GD.Load<Shader>("res://Assets/Shader/grau.gdshader") };

    private TacticalCommands _commands;
    private Func<string, string> _nameOf;
    private PanelContainer _panel;
    private HBoxContainer _selection;
    private HFlowContainer _buttons;
    private readonly List<(CommandEntry Entry, Button Button)> _shown = new();
    private double _untilCheck;

    public void Initialize(TacticalCommands commands, Func<string, string> nameOf)
    {
        _commands = commands;
        _nameOf = nameOf;
        ProcessMode = ProcessModeEnum.Always;
        _panel = UiStyle.CreatePanel();
        AddChild(_panel);
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize, DistanceToEdge);
        _panel.GrowHorizontal = Control.GrowDirection.Both;
        _panel.GrowVertical = Control.GrowDirection.Begin;
        _panel.Theme = UiStyle.CreateTooltipTheme();
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        _panel.AddChild(row);
        _selection = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Stop, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        row.AddChild(_selection);
        _buttons = new HFlowContainer();
        _buttons.AddThemeConstantOverride("h_separation", Gap);
        _buttons.AddThemeConstantOverride("v_separation", Gap);
        row.AddChild(_buttons);
        _commands.Selection.Changed += Rebuild;
        _commands.Center.FocusChanged += Rebuild;
        Rebuild();
    }

    public override void _ExitTree()
    {
        _commands.Selection.Changed -= Rebuild;
        _commands.Center.FocusChanged -= Rebuild;
    }

    /// <summary>Welche Befehle es gibt und welche davon gehen, ändert sich auch ohne neue Auswahl mit der Lage.</summary>
    public override void _Process(double delta)
    {
        _untilCheck -= delta;
        if (_untilCheck > 0 || _commands.Selection.UnitIds.Count == 0)
            return;

        _untilCheck = SecondsBetweenChecks;
        List<CommandEntry> entries = CollectEntries();
        if (!entries.Select(entry => entry.Text).SequenceEqual(_shown.Select(shown => shown.Entry.Text)))
        {
            Show(entries);
            return;
        }

        // Die Knöpfe bleiben stehen, damit Klicks und der Hinweis unter der Maus nicht verloren gehen.
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Obstacle != _shown[i].Entry.Obstacle)
                ShowState(entries[i], _shown[i].Button);
            _shown[i] = (entries[i], _shown[i].Button);
        }
    }

    private List<CommandEntry> CollectEntries()
    {
        var entries = new List<CommandEntry>();
        bool isActive = _commands.Operations.Incident.Phase == IncidentPhase.Active;
        if (isActive)
            entries.AddRange(IncidentActions.For(_commands));
        if (!IncidentActions.HasCrew(_commands))
        {
            if (_commands.Center.HasCalls)
                entries.Add(new CommandEntry("Zur Wache fahren", _commands.ReturnToStation));
            entries.Add(new CommandEntry("Absitzen (V)", _commands.Leave, _commands.ObstacleToLeave()));
            if (IncidentActions.HasLadder(_commands) && !isActive)
                entries.Add(new CommandEntry("Drehleiter auf- oder abbauen", _commands.ToggleLadder, _commands.ObstacleToLadder()));
        }

        if (_commands.CanCancel)
            entries.Add(new CommandEntry(CancelText, _commands.Cancel));
        return entries;
    }

    private void Rebuild()
    {
        IReadOnlyList<string> selected = _commands.Selection.UnitIds;
        _panel.Visible = selected.Count > 0;
        if (selected.Count == 0)
        {
            Show(new List<CommandEntry>());
            return;
        }

        ShowSelection(selected);
        Show(CollectEntries());
    }

    private void Show(List<CommandEntry> entries)
    {
        UiStyle.Clear(_buttons);
        _shown.Clear();
        foreach (CommandEntry entry in entries)
            _shown.Add((entry, AddCommand(entry)));

        // Der Platz für „Abbrechen“ bleibt frei, sonst rücken alle Icons unter der Maus weg, sobald ein Auftrag beginnt.
        int places = entries.Count + (entries.Any(entry => entry.Text == CancelText) ? 0 : 1);
        int perRow = Mathf.Min(places, MaxPerRow);
        _buttons.CustomMinimumSize = new Vector2(Mathf.Max(0, perRow * (UiStyle.IconButtonSize + Gap) - Gap), 0);
        // Eine einmal breite Leiste soll bei weniger Knöpfen wieder schrumpfen.
        _panel.ResetSize();
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize, DistanceToEdge);
    }

    /// <summary>Zahl der ausgewählten Kräfte und Fahrzeuge. Wer das ist, steht im Hinweis.</summary>
    private void ShowSelection(IReadOnlyList<string> selected)
    {
        UiStyle.Clear(_selection);
        string more = selected.Count > MaxNames ? $"\nund {selected.Count - MaxNames} weitere" : string.Empty;
        _selection.TooltipText = "Ausgewählt:\n" + string.Join('\n', selected.Take(MaxNames).Select(_nameOf)) + more;
        int vehicles = selected.Count(id => _commands.Traffic.Vehicles.Any(vehicle => vehicle.Id == id));
        AddCount(CommandIcons.People, selected.Count - vehicles);
        AddCount(CommandIcons.Vehicles, vehicles);
    }

    private void AddCount(string icon, int count)
    {
        if (count == 0)
            return;

        _selection.AddChild(new TextureRect
        {
            Texture = CommandIcons.Load(icon),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
            CustomMinimumSize = new Vector2(24, 24),
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
        UiStyle.AddLabel(_selection, count.ToString(), 18).MouseFilter = Control.MouseFilterEnum.Ignore;
    }

    /// <summary>Ein Befehl ohne Icon bleibt als Textknopf bedienbar.</summary>
    private Button AddCommand(CommandEntry entry)
    {
        Button button = CommandIcons.Of(entry.Text) is { } icon
            ? UiStyle.AddIconButton(_buttons, icon, entry.Text, CommandIcons.ColorOf(entry.Text), entry.Run)
            : UiStyle.AddButton(_buttons, entry.Text, entry.Run);
        ShowState(entry, button);
        return button;
    }

    /// <summary>Was gerade nicht geht, ist grau und nennt im Hinweis unter dem Namen den Grund.</summary>
    private static void ShowState(CommandEntry entry, Button button)
    {
        button.Disabled = !entry.IsPossible;
        button.Material = entry.IsPossible ? null : Grey;
        button.TooltipText = entry.Obstacle is { } reason ? $"{entry.Text}\n{CommandHud.Describe(reason)}" : entry.Text;
    }
}
