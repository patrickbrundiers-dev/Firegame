using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.CameraControl;
using FireCommand.Application.Selection;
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
    private const float UnitCenterHeight = 0.9f;

    private static readonly Color FrameColor = new(0.15f, 1f, 0.25f);

    private IReadOnlyCollection<FirefighterNode> _units;
    private IReadOnlyCollection<VehicleNode> _vehicles;
    private TacticalCommands _commands;
    private StrategyCamera _strategyCamera;
    private CityLayout _layout;
    private ContextMenu _menu;
    private Vector2? _dragStart;
    private Vector2 _dragEnd;
    private bool _dragging;

    public void Initialize(
        IReadOnlyCollection<FirefighterNode> units, IReadOnlyCollection<VehicleNode> vehicles,
        TacticalCommands commands, StrategyCamera strategyCamera, CityLayout layout, ContextMenu menu)
    {
        _units = units;
        _vehicles = vehicles;
        _commands = commands;
        _strategyCamera = strategyCamera;
        _layout = layout;
        _menu = menu;
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    private UnitSelection Selection => _commands.Selection;

    public override void _UnhandledInput(InputEvent input)
    {
        if (_menu.Visible && input is InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            _menu.Close();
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
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }:
                Selection.Set(Array.Empty<string>());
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
        }
    }

    public override void _Draw()
    {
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

        Incident incident = _commands.Operations.Incident;
        if (hit.Vehicle != null)
            _commands.Board(hit.Vehicle.Vehicle.Id);
        else if (HydrantAt(screenPosition) is { } hydrant && SelectedUnits.Any())
            _commands.ToggleHydrant(hydrant);
        else if (hit.PlaceId == (incident.Site.BuildingId ?? incident.Site.Id) && incident.Phase == IncidentPhase.Active)
            OpenIncidentMenu(screenPosition);
        else
            _commands.Move(hit.Position.ToMap());
    }

    private IEnumerable<string> SelectedUnits => _units.Select(unit => unit.Unit.Id).Where(Selection.Contains);

    private void OpenIncidentMenu(Vector2 position)
    {
        IncidentScenario scenario = _commands.Operations.Incident.Scenario;
        if (SelectedUnits.Any() && scenario.Kind == IncidentKind.TrafficAccident)
        {
            _menu.Open(position,
                ("Lage erkunden", _commands.Explore),
                ("Brandschutz sicherstellen", _commands.Secure),
                ("Person befreien (Rettungsgerät)", _commands.FreeTrapped),
                ("Feuer löschen", _commands.AttackOutside));
        }
        else if (SelectedUnits.Any() && !scenario.HasInterior)
        {
            _menu.Open(position,
                ("Lage erkunden", _commands.Explore),
                ("Feuer löschen", _commands.AttackOutside));
        }
        else if (SelectedUnits.Any())
        {
            _menu.Open(position,
                ("Lage erkunden", _commands.Explore),
                ("Person retten (Atemschutz)", _commands.RescueInside),
                ("Innenangriff (Atemschutz)", _commands.AttackInside),
                ("Außenangriff", _commands.AttackOutside));
        }
        else if (scenario.HasInterior)
        {
            _menu.Open(position,
                ("Drehleiter auf- oder abbauen", _commands.ToggleLadder),
                ("Person über Drehleiter retten", _commands.RescueWithLadder));
        }
        else
        {
            _commands.Move(_commands.Operations.Incident.Entrance);
        }
    }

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
        return (hit["position"].AsVector3(), collider as VehicleNode, id);
    }

    private static Rect2 FrameBetween(Vector2 a, Vector2 b) => new Rect2(a, b - a).Abs();
}
