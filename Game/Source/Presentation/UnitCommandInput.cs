using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.CameraControl;
using FireCommand.Application.Incidents;
using FireCommand.Application.Selection;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Units;
using FireCommand.Game.Vehicles;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>
/// Übersetzt Mausklicks und Tasten in Auswahl und Befehle und zeichnet den Auswahlrahmen.
/// Funktioniert auch während der Pause.
/// </summary>
public partial class UnitCommandInput : Control
{
    private const float DragThreshold = 6;
    private const float MinPickRadius = 18;
    private const ulong MillisecondsForJump = 400;
    private const float UnitCenterHeight = 0.9f;
    private const double PatientRadius = 3;
    private const double GatePickRadius = 4;

    private const double SecondsBetweenHints = 0.1;
    private static readonly Vector2 HintOffset = new(18, 16);
    private static readonly Vector2 HintSize = new(32, 32);
    private static readonly StyleBox HintBox = UiStyle.CreateHintBox();

    private static readonly Color FrameColor = new(0.15f, 1f, 0.25f);

    private IReadOnlyCollection<FirefighterNode> _units;
    private IReadOnlyCollection<VehicleNode> _vehicles;
    private TacticalCommands _commands;
    private StrategyCamera _strategyCamera;
    private CityLayout _layout;
    private ContextMenu _menu;
    private SelectionGroups _groups;
    private int _lastGroup;
    private ulong _lastGroupAt;
    private Vector2? _dragStart;
    private Vector2 _dragEnd;
    private bool _dragging;
    private Vector2 _mouse;
    private double _untilHint;
    // Bleibt hier gehalten, sonst gibt Godot das Bild frei, während es noch gezeichnet wird.
    private Texture2D _hintIcon;

    /// <summary>Icon am Mauszeiger für das, was der Rechtsklick hier auslöst, null ohne Auswahl oder über einer Tafel.</summary>
    public string Hint { get; private set; }

    public void Initialize(
        IReadOnlyCollection<FirefighterNode> units, IReadOnlyCollection<VehicleNode> vehicles,
        TacticalCommands commands, StrategyCamera strategyCamera, CityLayout layout, ContextMenu menu)
    {
        _units = units;
        _vehicles = vehicles;
        _commands = commands;
        _groups = new SelectionGroups(commands.Selection);
        _strategyCamera = strategyCamera;
        _layout = layout;
        _menu = menu;
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    private UnitSelection Selection => _commands.Selection;

    /// <summary>Strg und Ziffer merkt sich die Auswahl, die Ziffer allein holt sie zurück, zweimal kurz nacheinander springt die Kamera hin.</summary>
    private void UseGroup(int number, bool store)
    {
        if (store)
        {
            _groups.Store(number);
            return;
        }

        if (!_groups.Recall(number))
            return;
        ulong now = Time.GetTicksMsec();
        if (_lastGroup == number && now - _lastGroupAt < MillisecondsForJump)
            LookAt(Selection.UnitIds[0]);
        _lastGroup = number;
        _lastGroupAt = now;
    }

    private void LookAt(string id)
    {
        Node3D node = (Node3D)_units.FirstOrDefault(unit => unit.Unit.Id == id && unit.Visible)
            ?? _vehicles.FirstOrDefault(vehicle => vehicle.Vehicle.Id == (_commands.Crew.VehicleOf(id) ?? id));
        if (node != null)
            _strategyCamera.LookAt(node.GlobalPosition.ToMap());
    }

    public override void _Input(InputEvent input)
    {
        if (input is not InputEventMouseMotion motion)
            return;

        _mouse = motion.Position;
        if (Hint != null)
            QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _untilHint -= delta;
        if (_untilHint > 0)
            return;

        _untilHint = SecondsBetweenHints;
        bool isBusy = Selection.UnitIds.Count == 0 || _menu.Visible || _dragStart != null || GetViewport().GuiGetHoveredControl() != null;
        string hint = isBusy ? null : HintAt(_mouse);
        if (hint == Hint)
            return;

        Hint = hint;
        _hintIcon = hint == null ? null : CommandIcons.Load(hint);
        QueueRedraw();
    }

    /// <summary>Folgt denselben Regeln wie <see cref="CommandAt"/>.</summary>
    private string HintAt(Vector2 screenPosition)
    {
        if (HitAt(screenPosition) is not { } hit)
            return null;

        bool hasUnits = SelectedUnits.Any();
        if (hit.Vehicle != null)
            return !hasUnits ? null : IconFor(CommandIcons.Board, _commands.ObstacleToBoard(hit.Vehicle.Vehicle.Id));
        if (hasUnits && HydrantAt(screenPosition) != null)
            return CommandIcons.Hydrant;

        MapPoint place = hit.Position.ToMap();
        if (OperationsAt(place, hit.PlaceId) is { } operations)
        {
            // Welche Befehle an einem anderen Einsatzort gelten, steht erst nach dem Klick fest.
            if (operations != _commands.Operations)
                return CommandIcons.Menu;
            IReadOnlyList<CommandEntry> actions = IncidentActions.For(_commands);
            if (actions.Count == 0)
                return CommandIcons.Impossible;
            CommandEntry first = actions.FirstOrDefault(action => action.IsPossible);
            return first.Text == null ? CommandIcons.Impossible : CommandIcons.FileOf(first.Text) ?? CommandIcons.Menu;
        }

        return hasUnits ? CommandIcons.Walk : IconFor(CommandIcons.Drive, _commands.ObstacleToDrive(place));
    }

    private static string IconFor(string icon, RefusalReason? obstacle) => obstacle == null ? icon : CommandIcons.Impossible;

    public override void _UnhandledInput(InputEvent input)
    {
        if (_menu.Visible && input is InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            _menu.Close();
            GetViewport().SetInputAsHandled();
            return;
        }

        switch (input)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } left:
                HandleLeftButton(left);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } right:
                CommandAt(right.Position);
                break;
            case InputEventMouseMotion motion when _dragStart is { } start:
                _dragEnd = motion.Position;
                _dragging |= start.DistanceTo(_dragEnd) > DragThreshold;
                QueueRedraw();
                break;
            // Ohne Auswahl bleibt Esc für das Pausemenü übrig.
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } when Selection.UnitIds.Count > 0:
                Selection.Set(Array.Empty<string>());
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.X }:
                _commands.Cancel();
                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.V }:
                _commands.Leave();
                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.L }:
                _commands.ToggleLadder();
                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Tab }:
                if (_commands.Center.FocusNext() is { } next)
                    _strategyCamera.LookAt(next.Incident.Entrance);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: >= Key.Key1 and <= Key.Key9 } digit:
                UseGroup((int)(digit.Keycode - Key.Key0), digit.CtrlPressed);
                break;
        }
    }

    public override void _Draw()
    {
        if (_hintIcon != null)
        {
            var place = new Rect2(_mouse + HintOffset, HintSize);
            DrawStyleBox(HintBox, place);
            DrawTextureRect(_hintIcon, place.Grow(-3), false);
        }

        if (!_dragging || _dragStart is not { } start)
            return;

        Rect2 frame = FrameBetween(start, _dragEnd);
        DrawRect(frame, new Color(FrameColor, 0.15f));
        DrawRect(frame, FrameColor, false, 2);
    }

    private void HandleLeftButton(InputEventMouseButton button)
    {
        if (button.Pressed)
        {
            _dragStart = button.Position;
            _dragEnd = button.Position;
            _dragging = false;
            if (button.DoubleClick && NodeAt(button.Position) is { } focused)
                _strategyCamera.LookAt(focused.GlobalPosition.ToMap());
            return;
        }

        if (_dragStart is not { } start)
            return;

        if (_dragging || start.DistanceTo(button.Position) > DragThreshold)
            SelectInside(FrameBetween(start, button.Position), button.CtrlPressed);
        else
            SelectAt(button.Position, button.CtrlPressed);

        _dragStart = null;
        _dragging = false;
        QueueRedraw();
    }

    private void SelectAt(Vector2 position, bool extend)
    {
        string id = NodeAt(position) switch
        {
            FirefighterNode unit => unit.Unit.Id,
            VehicleNode vehicle => vehicle.Vehicle.Id,
            _ => null
        };
        if (extend)
        {
            if (id != null)
                Selection.Toggle(id);
            return;
        }

        Selection.Set(id == null ? Array.Empty<string>() : new[] { id });
    }

    private void SelectInside(Rect2 frame, bool extend)
    {
        // Fahrzeuge nur, wenn keine Einsatzkräfte im Rahmen sind. Sonst führe das Fahrzeug beim nächsten Klick mit.
        List<string> inside = _units
            .Where(unit => unit.Visible && ScreenPosition(unit) is { } position && frame.HasPoint(position))
            .Select(unit => unit.Unit.Id)
            .ToList();
        if (inside.Count == 0)
        {
            inside = _vehicles
                .Where(vehicle => ScreenPosition(vehicle) is { } position && frame.HasPoint(position))
                .Select(vehicle => vehicle.Vehicle.Id)
                .ToList();
        }

        if (extend)
            Selection.Add(inside);
        else
            Selection.Set(inside);
    }

    private void CommandAt(Vector2 screenPosition)
    {
        if (Selection.UnitIds.Count == 0 || HitAt(screenPosition) is not { } hit)
            return;

        if (hit.Vehicle != null)
            _commands.Board(hit.Vehicle.Vehicle.Id);
        else if (HydrantAt(screenPosition) is { } hydrant && SelectedUnits.Any())
            _commands.ToggleHydrant(hydrant);
        else if (OperationsAt(hit.Position.ToMap(), hit.PlaceId) is { } operations)
            OpenMenu(screenPosition, operations);
        else
            _commands.Move(hit.Position.ToMap());
    }

    /// <summary>Befehle gelten ab jetzt für den angeklickten Einsatzort.</summary>
    private void OpenMenu(Vector2 screenPosition, IncidentOperations operations)
    {
        _commands.Center.Focus(operations);
        IReadOnlyList<CommandEntry> actions = IncidentActions.For(_commands);
        if (actions.Count > 0)
            _menu.Open(screenPosition, actions);
    }

    private IncidentOperations OperationsAt(MapPoint point, string placeId) => _commands.Center.Reported
        .Where(operations => operations.Incident.Phase == IncidentPhase.Active)
        .FirstOrDefault(operations => (placeId != null && placeId == (operations.Incident.Site.BuildingId ?? operations.Incident.Site.Id))
            || (operations.IsPatientHere && operations.Incident.PatientPlace.DistanceTo(point) < PatientRadius));

    private IEnumerable<string> SelectedUnits => _units.Select(unit => unit.Unit.Id).Where(Selection.Contains);

    private Hydrant HydrantAt(Vector2 position)
    {
        Camera3D camera = GetViewport().GetCamera3D();
        return _layout.Hydrants
            .Where(hydrant => !camera.IsPositionBehind(hydrant.Position.ToWorld()))
            .FirstOrDefault(hydrant => camera.UnprojectPosition(hydrant.Position.ToWorld(0.5f)).DistanceTo(position) <= MinPickRadius);
    }

    private Node3D NodeAt(Vector2 position) => (Node3D)UnitAt(position) ?? HitAt(position)?.Vehicle;

    private FirefighterNode UnitAt(Vector2 position)
    {
        FirefighterNode nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (FirefighterNode unit in _units)
        {
            if (!unit.Visible || ScreenPosition(unit) is not { } center)
                continue;

            float distance = center.DistanceTo(position);
            Vector2 feet = GetViewport().GetCamera3D().UnprojectPosition(unit.GlobalPosition);
            if (distance <= Math.Max(MinPickRadius, center.DistanceTo(feet)) && distance < nearestDistance)
            {
                nearest = unit;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    private Vector2? ScreenPosition(Node3D unit)
    {
        Camera3D camera = GetViewport().GetCamera3D();
        Vector3 center = unit.GlobalPosition + Vector3.Up * UnitCenterHeight;
        return camera.IsPositionBehind(center) ? null : camera.UnprojectPosition(center);
    }

    private (Vector3 Position, VehicleNode Vehicle, string PlaceId)? HitAt(Vector2 screenPosition)
    {
        Camera3D camera = GetViewport().GetCamera3D();
        Vector3 from = camera.ProjectRayOrigin(screenPosition);
        Vector3 to = from + camera.ProjectRayNormal(screenPosition) * camera.Far;
        var hit = camera.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, ~CityDecoration.ObstacleLayer));
        if (hit.Count == 0)
            return null;

        GodotObject collider = hit["collider"].AsGodotObject();
        string id = collider.HasMeta("id") ? collider.GetMeta("id").AsString() : null;
        Vector3 position = hit["position"].AsVector3();
        return (position, collider as VehicleNode ?? VehicleBehindGate(from, to, id), id);
    }

    /// <summary>In der Halle ist kein Fahrzeug zu treffen, dann zählt ein Klick auf Wache oder Halle für das dahinter.</summary>
    private VehicleNode VehicleBehindGate(Vector3 from, Vector3 to, string placeId)
    {
        if (_layout.BayGroups.All(site => site.BuildingId != placeId && site.HallId != placeId))
            return null;

        return _vehicles.Where(node => _commands.Traffic.IsInHall(node.Vehicle.Id))
            .Select(node => (Node: node, Distance: DistanceToBay(node, from, to)))
            .Where(entry => entry.Distance < GatePickRadius)
            .OrderBy(entry => entry.Distance)
            .Select(entry => entry.Node)
            .FirstOrDefault();
    }

    /// <summary>Abstand des Blickstrahls zum Streifen vom Fahrzeug bis vor sein Tor.</summary>
    private static float DistanceToBay(VehicleNode node, Vector3 from, Vector3 to)
    {
        Vector3 center = node.GlobalPosition + Vector3.Up * UnitCenterHeight;
        Vector3 gate = center - node.GlobalBasis.Z * (float)node.Vehicle.Type.Length;
        Vector3[] nearest = Geometry3D.GetClosestPointsBetweenSegments(center, gate, from, to);
        return nearest[0].DistanceTo(nearest[1]);
    }

    private static Rect2 FrameBetween(Vector2 a, Vector2 b) => new Rect2(a, b - a).Abs();
}
