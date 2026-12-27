using System;
using Godot;

namespace FireCommand.Game.Navigation;

public enum WalkState
{
    Idle,
    Moving,
    Arrived,
    Unreachable
}

/// <summary>Bewegt eine Person über die begehbare Fläche und meldet unerreichbare Ziele.</summary>
public partial class PersonWalker : Node3D
{
    private const float TargetTolerance = 1f;

    private Vector3[] _path = Array.Empty<Vector3>();
    private int _nextPoint;

    public float MetersPerSecond { get; set; } = 4f;

    public WalkState State { get; private set; }

    /// <returns>false, wenn kein vollständiger Weg zum Ziel existiert. Die Person bleibt dann stehen.</returns>
    public bool MoveTo(Vector3 target)
    {
        Vector3[] path = NavigationServer3D.MapGetPath(GetWorld3D().NavigationMap, GlobalPosition, target, true);
        if (path.Length == 0 || path[^1].DistanceTo(target) > TargetTolerance)
        {
            _path = Array.Empty<Vector3>();
            State = WalkState.Unreachable;
            return false;
        }

        _path = path;
        _nextPoint = 0;
        State = WalkState.Moving;
        return true;
    }

    public override void _Process(double delta)
    {
        if (State != WalkState.Moving)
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

        State = WalkState.Arrived;
    }
}
