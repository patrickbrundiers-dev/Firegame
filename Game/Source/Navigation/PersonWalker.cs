using System;
using System.Collections.Generic;
using FireCommand.Application.Orders;
using Godot;

namespace FireCommand.Game.Navigation;

/// <summary>Bewegt eine Person über die begehbare Fläche und meldet unerreichbare Ziele.</summary>
public partial class PersonWalker : Node3D
{
    private const float TargetTolerance = 1f;

    private Vector3[] _path = Array.Empty<Vector3>();
    private int _nextPoint;
    private Vector3 _target;
    private uint _mapVersion;

    public float MetersPerSecond { get; set; } = 4f;

    public MovementState State { get; private set; }

    /// <summary>Noch zu gehende Wegpunkte.</summary>
    public IEnumerable<Vector3> RemainingPath => new ArraySegment<Vector3>(_path, _nextPoint, _path.Length - _nextPoint);

    /// <returns>false, wenn kein vollständiger Weg zum Ziel existiert. Die Person bleibt dann stehen.</returns>
    public bool MoveTo(Vector3 target)
    {
        Rid map = GetWorld3D().NavigationMap;
        _mapVersion = NavigationServer3D.MapGetIterationId(map);
        Vector3[] path = NavigationServer3D.MapGetPath(map, GlobalPosition, target, true);
        if (path.Length == 0 || path[^1].DistanceTo(target) > TargetTolerance)
        {
            Halt(MovementState.Blocked);
            return false;
        }

        _target = target;
        _path = path;
        _nextPoint = 0;
        State = MovementState.Moving;
        return true;
    }

    public void Stop() => Halt(MovementState.Idle);

    public override void _Process(double delta)
    {
        if (State != MovementState.Moving)
            return;

        // Hat sich die begehbare Fläche geändert, kann der alte Weg versperrt sein.
        bool mapChanged = NavigationServer3D.MapGetIterationId(GetWorld3D().NavigationMap) != _mapVersion;
        if (mapChanged && !MoveTo(_target))
            return;

        float remaining = MetersPerSecond * (float)delta;
        while (_nextPoint < _path.Length)
        {
            Vector3 point = _path[_nextPoint];
            float distance = GlobalPosition.DistanceTo(point);
            if (distance > remaining)
            {
                GlobalPosition = GlobalPosition.MoveToward(point, remaining);
                return;
            }

            GlobalPosition = point;
            remaining -= distance;
            _nextPoint++;
        }

        Halt(MovementState.Arrived);
    }

    private void Halt(MovementState state)
    {
        _path = Array.Empty<Vector3>();
        _nextPoint = 0;
        State = state;
    }
}
