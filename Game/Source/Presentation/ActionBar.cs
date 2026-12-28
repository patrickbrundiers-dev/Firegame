using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Domain.Incidents;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Leiste am unteren Bildrand mit den Befehlen für die aktuelle Auswahl.</summary>
public partial class ActionBar : CanvasLayer
{
    private const int DistanceToEdge = 16;

    private TacticalCommands _commands;
    private Func<string, string> _nameOf;
    private PanelContainer _panel;
    private Label _title;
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
        var list = new VBoxContainer();
        _panel.AddChild(list);
        _title = UiStyle.AddLabel(list, string.Empty);
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        _buttons = new HFlowContainer { CustomMinimumSize = new Vector2(560, 0), Alignment = FlowContainer.AlignmentMode.Center };
        list.AddChild(_buttons);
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

        _title.Text = selected.Count <= 3 ? string.Join(", ", selected.Select(_nameOf)) : $"{selected.Count} Einheiten ausgewählt";
        bool crew = IncidentActions.HasCrew(_commands);
        if (_shownPhase == IncidentPhase.Active)
        {
            foreach ((string text, Action run) in IncidentActions.For(_commands))
                UiStyle.AddButton(_buttons, text, run);
        }

        if (!crew)
        {
            if (_commands.Center.HasCalls)
                UiStyle.AddButton(_buttons, "Zur Wache fahren", _commands.ReturnToStation);
            UiStyle.AddButton(_buttons, "Absitzen (V)", _commands.Leave);
            if (IncidentActions.HasLadder(_commands) && _shownPhase != IncidentPhase.Active)
                UiStyle.AddButton(_buttons, "Drehleiter auf- oder abbauen", _commands.ToggleLadder);
        }

        UiStyle.AddButton(_buttons, "Abbrechen (X)", _commands.Cancel);
        // Eine einmal breite Leiste soll bei weniger Knöpfen wieder schrumpfen.
        _panel.ResetSize();
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize, DistanceToEdge);
    }
}
