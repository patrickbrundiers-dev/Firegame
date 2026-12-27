using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.CameraControl;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>
/// Übersetzt Mausklicks in Auswahl und Bewegungsaufträge und zeichnet den Auswahlrahmen.
/// Funktioniert auch während der Pause.
/// </summary>
public partial class UnitCommandInput : Control
{
    private const float DragThreshold = 6;
    private const float MinPickRadius = 18;
    private const float UnitCenterHeight = 0.9f;

    private static readonly Color FrameColor = new(0.15f, 1f, 0.25f);

    private IReadOnlyCollection<FirefighterNode> _units;
    private UnitSelection _selection;
    private OrderService _orders;
    private StrategyCamera _strategyCamera;
    private Vector2? _dragStart;
    private Vector2 _dragEnd;
    private bool _dragging;

    public void Initialize(
        IReadOnlyCollection<FirefighterNode> units, UnitSelection selection,
        OrderService orders, StrategyCamera strategyCamera)
    {
        _units = units;
        _selection = selection;
        _orders = orders;
        _strategyCamera = strategyCamera;
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public override void _UnhandledInput(InputEvent input)
    {
        switch (input)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } left:
                HandleLeftButton(left);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } right:
                IssueMove(right.Position);
                break;
            case InputEventMouseMotion motion when _dragStart is { } start:
                _dragEnd = motion.Position;
                _dragging |= start.DistanceTo(_dragEnd) > DragThreshold;
                QueueRedraw();
                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }:
                _selection.Set(Array.Empty<string>());
                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.X }:
                _orders.Cancel(_selection.UnitIds);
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
            if (button.DoubleClick && UnitAt(button.Position) is { } focused)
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
        FirefighterNode unit = UnitAt(position);
        if (extend)
        {
            if (unit != null)
                _selection.Toggle(unit.Unit.Id);
            return;
        }

        _selection.Set(unit == null ? Array.Empty<string>() : new[] { unit.Unit.Id });
    }

    private void SelectInside(Rect2 frame, bool extend)
    {
        IEnumerable<string> inside = _units
            .Where(unit => ScreenPosition(unit) is { } position && frame.HasPoint(position))
            .Select(unit => unit.Unit.Id);
        if (extend)
            _selection.Add(inside);
        else
            _selection.Set(inside);
    }

    private void IssueMove(Vector2 screenPosition)
    {
        if (_selection.UnitIds.Count > 0 && GroundPointAt(screenPosition) is { } target)
            _orders.Move(_selection.UnitIds, target.ToMap());
    }

    private FirefighterNode UnitAt(Vector2 position)
    {
        FirefighterNode nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (FirefighterNode unit in _units)
        {
            if (ScreenPosition(unit) is not { } center)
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

    private Vector2? ScreenPosition(FirefighterNode unit)
    {
        Camera3D camera = GetViewport().GetCamera3D();
        Vector3 center = unit.GlobalPosition + Vector3.Up * UnitCenterHeight;
        return camera.IsPositionBehind(center) ? null : camera.UnprojectPosition(center);
    }

    private Vector3? GroundPointAt(Vector2 screenPosition)
    {
        Camera3D camera = GetViewport().GetCamera3D();
        Vector3 from = camera.ProjectRayOrigin(screenPosition);
        Vector3 to = from + camera.ProjectRayNormal(screenPosition) * camera.Far;
        var hit = camera.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to));
        return hit.Count > 0 ? hit["position"].AsVector3() : null;
    }

    private static Rect2 FrameBetween(Vector2 a, Vector2 b) => new Rect2(a, b - a).Abs();
}
