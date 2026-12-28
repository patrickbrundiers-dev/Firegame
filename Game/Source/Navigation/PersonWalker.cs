using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Orders;
using Godot;

namespace FireCommand.Game.Navigation;

/// <summary>Bewegt eine Person über die begehbare Fläche und meldet unerreichbare Ziele.</summary>
public partial class PersonWalker : Node3D
{
    private const float TargetTolerance = 1f;
    private const float HighestStep = 1f;

    /// <summary>Mittlere Wegpunkte gelten auch als erreicht, wenn die Person knapp daran vorbeigeht.</summary>
    private const float PointTolerance = 0.35f;

    /// <summary>Ab diesem Abstand weicht eine Person anderen vor ihr aus.</summary>
    private const float AvoidDistance = 1.3f;

    /// <summary>So nah am Ziel bleibt sie stehen, wenn dort schon jemand steht.</summary>
    private const float OccupiedTolerance = 0.75f;
    private const float BodyDistance = 0.55f;
    private const float LongestStep = 0.2f;

    /// <summary>Kommt sie so lange nicht voran, geht sie den direkten Weg, damit sich niemand für immer im Weg steht.</summary>
    private const float MaxSecondsAvoiding = 2.5f;
    private const string Group = "personen";

    private Vector3[] _path = Array.Empty<Vector3>();
    private int _nextPoint;
    private Vector3 _target;
    private uint _mapVersion;
    private float _nearest;
    private float _secondsStuck;

    public float MetersPerSecond { get; set; } = 4f;

    public MovementState State { get; private set; }

    /// <summary>Noch zu gehende Wegpunkte.</summary>
    public IEnumerable<Vector3> RemainingPath => new ArraySegment<Vector3>(_path, _nextPoint, _path.Length - _nextPoint);

    public override void _EnterTree() => AddToGroup(Group);

    /// <returns>false, wenn kein vollständiger Weg zum Ziel existiert. Die Person bleibt dann stehen.</returns>
    public bool MoveTo(Vector3 target)
    {
        Rid map = GetWorld3D().NavigationMap;
        _mapVersion = NavigationServer3D.MapGetIterationId(map);
        Vector3[] path = WalkableArea.PathBetween(map, GlobalPosition, target);
        // Wer dicht an einem Wartehaus aussteigt, hat dessen Dach näher als den Gehweg.
        if (path.Length > 0 && path[0].Y - GlobalPosition.Y > HighestStep && WalkableArea.GroundNear(map, GlobalPosition) is { } ground)
            path = WalkableArea.PathBetween(map, ground, target);
        if (path.Length == 0 || path[^1].DistanceTo(target) > TargetTolerance)
        {
            Halt(MovementState.Blocked);
            return false;
        }

        _target = target;
        _path = path;
        _nextPoint = 0;
        _nearest = float.MaxValue;
        _secondsStuck = 0;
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

        List<PersonWalker> others = GetTree().GetNodesInGroup(Group).OfType<PersonWalker>()
            .Where(other => other != this && other.IsVisibleInTree() && other.GlobalPosition.DistanceTo(GlobalPosition) < AvoidDistance + MetersPerSecond * (float)delta)
            .ToList();
        float remaining = MetersPerSecond * (float)delta;
        while (remaining > 0.0001f && State == MovementState.Moving)
        {
            float step = others.Count > 0 ? Mathf.Min(remaining, LongestStep) : remaining;
            remaining -= Advance(step, others);
        }
    }

    /// <returns>Zurückgelegte Strecke, höchstens <paramref name="step"/>.</returns>
    private float Advance(float step, List<PersonWalker> others)
    {
        Vector3 point = _path[_nextPoint];
        bool isLast = _nextPoint == _path.Length - 1;
        float distance = GlobalPosition.DistanceTo(point);
        if (isLast && distance < OccupiedTolerance && others.Any(other => other.State != MovementState.Moving && other.GlobalPosition.DistanceTo(point) < BodyDistance))
        {
            Halt(MovementState.Arrived);
            return step;
        }

        Vector3 way = GlobalPosition.DirectionTo(point);
        Vector3 aside = _secondsStuck > MaxSecondsAvoiding ? Vector3.Zero : Avoid(way, distance, others);
        if (aside == Vector3.Zero && distance <= step)
        {
            GlobalPosition = point;
            Reach();
            return distance;
        }

        if (aside == Vector3.Zero)
        {
            GlobalPosition += way * step;
        }
        else
        {
            Vector3 beside = GlobalPosition + (way + aside).Normalized() * step;
            GlobalPosition = NavigationServer3D.MapGetClosestPoint(GetWorld3D().NavigationMap, beside);
        }

        distance = GlobalPosition.DistanceTo(point);
        _secondsStuck = distance < _nearest - 0.01f ? Mathf.Max(0, _secondsStuck - step / MetersPerSecond) : _secondsStuck + step / MetersPerSecond;
        _nearest = Mathf.Min(_nearest, distance);
        if (!isLast && distance < PointTolerance && aside != Vector3.Zero)
            Reach();
        return step;
    }

    private void Reach()
    {
        _nextPoint++;
        _nearest = float.MaxValue;
        if (_nextPoint == _path.Length)
            Halt(MovementState.Arrived);
    }

    /// <summary>Schritt zur Seite, an allen vorbei, die vor der Person stehen oder ihr entgegenkommen.</summary>
    private Vector3 Avoid(Vector3 way, float distance, List<PersonWalker> others)
    {
        Vector3 right = way.Cross(Vector3.Up);
        Vector3 result = Vector3.Zero;
        foreach (PersonWalker other in others)
        {
            Vector3 toOther = (other.GlobalPosition - GlobalPosition) with { Y = 0 };
            float ahead = toOther.Dot(way);
            float apart = toOther.Length();
            if (ahead <= 0.05f || apart > AvoidDistance || ahead > distance + BodyDistance)
                continue;

            // Genau voreinander gehen beide nach rechts, wie auf dem Gehweg.
            float side = toOther.Dot(right) > 0.08f ? -1 : 1;
            float free = Mathf.Abs(toOther.Dot(right));
            if (free < BodyDistance + 0.15f)
                result += right * side * Mathf.Min(2.5f, (AvoidDistance - apart) / Mathf.Max(0.15f, apart - 0.2f));
        }

        return result;
    }

    private void Halt(MovementState state)
    {
        _path = Array.Empty<Vector3>();
        _nextPoint = 0;
        State = state;
    }
}
