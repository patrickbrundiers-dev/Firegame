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
    private const int Gap = 4;
    private const int MaxPerRow = 12;
    private const int MaxNames = 12;

    private TacticalCommands _commands;
    private Func<string, string> _nameOf;
    private PanelContainer _panel;
    private HBoxContainer _selection;
    private HFlowContainer _buttons;
    private IncidentPhase _shownPhase;
    private bool _shownPatient;
    private string _shownActions = string.Empty;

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
        row.AddThemeConstantOverride("separation", 12);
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

    public override void _Process(double delta)
    {
        if (_shownPhase != _commands.Operations.Incident.Phase || _shownPatient != _commands.Operations.IsPatientHere
            || _shownActions != NamesOfActions())
            Rebuild();
    }

    /// <summary>Welche Aufträge gerade möglich sind, ändert sich auch ohne neue Auswahl mit der Lage.</summary>
    private string NamesOfActions() => _commands.Selection.UnitIds.Count == 0 || _commands.Operations.Incident.Phase != IncidentPhase.Active
        ? string.Empty
        : string.Join('|', IncidentActions.For(_commands).Select(action => action.Text));

    private void Rebuild()
    {
        _shownActions = NamesOfActions();
        _shownPhase = _commands.Operations.Incident.Phase;
        _shownPatient = _commands.Operations.IsPatientHere;
        IReadOnlyList<string> selected = _commands.Selection.UnitIds;
        _panel.Visible = selected.Count > 0;
        UiStyle.Clear(_buttons);
        if (selected.Count == 0)
            return;

        ShowSelection(selected);
        bool crew = IncidentActions.HasCrew(_commands);
        if (_shownPhase == IncidentPhase.Active)
        {
            foreach ((string text, Action run) in IncidentActions.For(_commands))
                AddCommand(text, run);
        }

        if (!crew)
        {
            if (_commands.Center.HasCalls)
                AddCommand("Zur Wache fahren", _commands.ReturnToStation);
            AddCommand("Absitzen (V)", _commands.Leave);
            if (IncidentActions.HasLadder(_commands) && _shownPhase != IncidentPhase.Active)
                AddCommand("Drehleiter auf- oder abbauen", _commands.ToggleLadder);
        }

        AddCommand("Abbrechen (X)", _commands.Cancel);
        int perRow = Mathf.Min(_buttons.GetChildCount(), MaxPerRow);
        _buttons.CustomMinimumSize = new Vector2(perRow * (UiStyle.IconButtonSize + Gap) - Gap, 0);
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
    private void AddCommand(string text, Action run)
    {
        if (CommandIcons.Of(text) is { } icon)
            UiStyle.AddIconButton(_buttons, icon, text, run);
        else
            UiStyle.AddButton(_buttons, text, run);
    }
}
