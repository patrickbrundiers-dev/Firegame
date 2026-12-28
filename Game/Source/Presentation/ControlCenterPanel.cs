using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.CameraControl;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Game.Audio;
using FireCommand.Game.Incidents;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Leitstelle am oberen Bildrand: laufende Einsätze, klingelnde Notrufe und Alarmierung der Fahrzeuge.</summary>
public partial class ControlCenterPanel : CanvasLayer
{
    private const int DistanceToEdge = 16;
    private const int DialogWidth = 540;
    private const double SecondsBetweenRings = 3;

    private readonly Dictionary<string, Button> _vehicleButtons = new();
    private readonly Dictionary<IncidentOperations, Button> _incidentButtons = new();
    private TacticalCommands _commands;
    private StrategyCamera _camera;
    private Func<string, string> _nameOf;
    private InterfaceSound _sound;
    private VBoxContainer _column;
    private HFlowContainer _strip;
    private PanelContainer _stripPanel;
    private PanelContainer _call;
    private PanelContainer _dispatch;
    private Label _dispatchTitle;
    private Label _dispatchText;
    private Button _alarm;
    private Button _more;
    private Button _raise;
    private Label _conditions;
    private IncidentOperations _dispatchFor;
    private double _sinceRing;

    private ControlCenter Center => _commands.Center;

    /// <summary>Ältester Notruf, den noch niemand angenommen hat.</summary>
    private IncidentOperations Ringing => Center.Reported.FirstOrDefault(
        operations => operations.Incident.Phase == IncidentPhase.Active && !Center.IsAnswered(operations));

    public void Initialize(TacticalCommands commands, StrategyCamera camera, Func<string, string> nameOf, InterfaceSound sound)
    {
        _commands = commands;
        _camera = camera;
        _nameOf = nameOf;
        _sound = sound;
        ProcessMode = ProcessModeEnum.Always;

        _column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_column);
        _stripPanel = UiStyle.CreatePanel();
        _column.AddChild(_stripPanel);
        var strip = new VBoxContainer();
        _stripPanel.AddChild(strip);
        UiStyle.AddLabel(strip, "LEITSTELLE", 13, UiStyle.Warning).HorizontalAlignment = HorizontalAlignment.Center;
        _conditions = UiStyle.AddLabel(strip, string.Empty, 15);
        _conditions.HorizontalAlignment = HorizontalAlignment.Center;
        _strip = new HFlowContainer { CustomMinimumSize = new Vector2(DialogWidth, 0), Alignment = FlowContainer.AlignmentMode.Center };
        strip.AddChild(_strip);
        _more = UiStyle.AddButton(_strip, "Kräfte nachalarmieren", () => OpenDispatch(_commands.Operations));
        _raise = UiStyle.AddButton(_strip, "Alarmstufe erhöhen", Center.RaiseAlarmLevel);
        UiStyle.Highlight(_raise);

        CreateCall();
        CreateDispatch();
        _column.AddChild(CommandHud.CreatePauseSign());
    }

    public override void _Process(double delta)
    {
        IncidentOperations ringing = Ringing;
        _call.Visible = ringing != null;
        _sinceRing += delta;
        if (ringing != null && _sinceRing >= SecondsBetweenRings && !GetTree().Paused)
        {
            _sinceRing = 0;
            _sound.Play("notruf");
        }

        ShowStrip();
        ShowDispatch();
        // Breite und Mitte ergeben sich aus dem Inhalt.
        _column.ResetSize();
        _column.Position = new Vector2((GetViewport().GetVisibleRect().Size.X - _column.Size.X) / 2, DistanceToEdge);
    }

    private void CreateCall()
    {
        _call = UiStyle.CreatePanel(accented: true);
        _column.AddChild(_call);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 20);
        _call.AddChild(row);
        var text = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddChild(text);
        UiStyle.AddLabel(text, "NOTRUF 112", 24, UiStyle.Bad);
        UiStyle.AddLabel(text, "Ein Anrufer wartet auf die Leitstelle.");
        Button answer = UiStyle.AddButton(row, "Annehmen", Answer);
        answer.CustomMinimumSize = new Vector2(150, 48);
        answer.AddThemeFontSizeOverride("font_size", 20);
        UiStyle.Highlight(answer);
    }

    private void CreateDispatch()
    {
        _dispatch = UiStyle.CreatePanel(accented: true);
        _dispatch.Visible = false;
        _column.AddChild(_dispatch);
        var list = new VBoxContainer();
        _dispatch.AddChild(list);
        _dispatchTitle = UiStyle.AddLabel(list, string.Empty, 22);
        _dispatchText = UiStyle.AddLabel(list, string.Empty);
        _dispatchText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _dispatchText.CustomMinimumSize = new Vector2(DialogWidth, 0);
        var vehicles = new GridContainer { Columns = 2 };
        list.AddChild(vehicles);
        foreach (Vehicle vehicle in _commands.Traffic.Vehicles)
        {
            Button button = UiStyle.AddButton(vehicles, string.Empty, () => { });
            button.ToggleMode = true;
            UiStyle.Style(button);
            button.Alignment = HorizontalAlignment.Left;
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _vehicleButtons.Add(vehicle.Id, button);
        }

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        list.AddChild(row);
        _alarm = UiStyle.AddButton(row, "Alarmieren", Dispatch);
        _alarm.CustomMinimumSize = new Vector2(200, 42);
        _alarm.AddThemeFontSizeOverride("font_size", 20);
        UiStyle.Highlight(_alarm);
        UiStyle.AddButton(row, "Ort zeigen", () => _camera.LookAt(_dispatchFor.Incident.Entrance)).CustomMinimumSize = new Vector2(120, 42);
        UiStyle.AddButton(row, "Schließen", () => _dispatchFor = null).CustomMinimumSize = new Vector2(120, 42);
    }

    private void Answer()
    {
        IncidentOperations operations = Ringing;
        if (operations == null)
            return;

        Center.Answer(operations);
        _sound.Play("funk");
        OpenDispatch(operations);
    }

    private void OpenDispatch(IncidentOperations operations)
    {
        _dispatchFor = operations;
        IReadOnlyList<string> advice = Center.VehiclesAt(operations).Any()
            ? Array.Empty<string>()
            : DispatchAdvice.For(operations.Incident, Center);
        foreach ((string id, Button button) in _vehicleButtons)
            button.SetPressedNoSignal(advice.Contains(id));
    }

    private void Dispatch()
    {
        Center.Dispatch(Chosen.ToList(), _dispatchFor);
        _sound.Play("alarm");
        _dispatchFor = null;
    }

    private IEnumerable<string> Chosen => _vehicleButtons.Where(entry => entry.Value.ButtonPressed && !entry.Value.Disabled).Select(entry => entry.Key);

    private void ShowDispatch()
    {
        if (_dispatchFor?.Incident.Phase != IncidentPhase.Active)
            _dispatchFor = null;
        _dispatch.Visible = _dispatchFor != null;
        if (_dispatchFor == null)
            return;

        IncidentScenario scenario = _dispatchFor.Incident.Scenario;
        _dispatchTitle.Text = $"{IncidentTexts.NameOf(_dispatchFor.Incident)}, {scenario.Place}";
        _dispatchText.Text = IncidentTexts.CallOf(_dispatchFor.Incident);
        foreach ((string id, Button button) in _vehicleButtons)
        {
            button.Disabled = !Center.IsFree(id);
            string donor = Center.DonorOf(id);
            button.Text = $"{_nameOf(id)}\n" + (!Center.IsOnDuty(id) ? ConditionTexts.DutyOf(id)
                : Center.EmergencyRoom.IsCleaning(id) ? "wird desinfiziert"
                : button.Disabled ? "nicht verfügbar"
                : donor != null ? $"Besatzung von {_nameOf(donor)}"
                : $"{Center.DistanceTo(id, scenario):0} m entfernt{(VolunteerService.Owns(id) ? ", Freiwillige" : string.Empty)}");
        }

        _alarm.Disabled = !Chosen.Any();
    }

    private void ShowStrip()
    {
        foreach (IncidentOperations operations in Center.Reported)
        {
            if (!_incidentButtons.TryGetValue(operations, out Button button))
            {
                button = UiStyle.AddButton(_strip, string.Empty, () => Show(operations));
                button.ToggleMode = true;
                UiStyle.Style(button);
                _incidentButtons.Add(operations, button);
                _strip.MoveChild(_more, -1);
                _strip.MoveChild(_raise, -1);
            }

            Incident incident = operations.Incident;
            button.Visible = incident.Phase == IncidentPhase.Active && Center.IsAnswered(operations);
            button.SetPressedNoSignal(operations == _commands.Operations);
            int sent = Center.VehiclesAt(operations).Count();
            string state = sent == 0 ? "keine Kräfte" : sent == 1 ? "1 Fahrzeug" : $"{sent} Fahrzeuge";
            button.Text = $"{IncidentTexts.NameOf(incident)} {(int)incident.Seconds / 60:00}:{(int)incident.Seconds % 60:00}\n{incident.Scenario.Place} · {state}";
        }

        _conditions.Text = $"{ConditionTexts.ClockOf(Center.Hour)} · {ConditionTexts.WeatherOf(Center.Weather)}"
            + $" · Klinik {Center.EmergencyRoom.FreePlaces} von {EmergencyRoom.Places} Plätzen frei"
            + (Center.IsAlarmLevelRaised ? " · ALARMSTUFE ERHÖHT" : string.Empty);
        _raise.Visible = Center.CanRaiseAlarmLevel;
        _strip.Visible = _strip.GetChildren().OfType<Control>().Any(child => child.Visible);
        _more.Visible = _dispatchFor == null && Center.IsAnswered(_commands.Operations) && _commands.Operations.Incident.Phase == IncidentPhase.Active;
    }

    private void Show(IncidentOperations operations)
    {
        Center.Focus(operations);
        _camera.LookAt(operations.Incident.Entrance);
    }
}
