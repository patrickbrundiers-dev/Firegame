using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Fire;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>
/// Weg eines Trupps im Haus. Jeder neue Abschnitt beginnt dort, wo der Trupp gerade steht. Die Simulation gibt nur
/// zehnmal je Sekunde vor, wie weit er ist; dazwischen gleitet er gleichmäßig weiter.
/// </summary>
public sealed class SquadWalk
{
    private const float SecondBehind = 1.15f;
    private const float AdvanceSpeed = 1.1f;
    private const float RetreatSpeed = 1.8f;
    private const float FastestWalk = 5;
    private const float SecondsToFollow = 0.18f;
    private const float TurnSpeed = 1.6f;

    private readonly InteriorPlan _plan;
    private readonly float _lane;
    private List<Vector3> _way = new();
    private float _length;
    private float _done;
    private float _speed;
    private float _startOfPart;
    private float _shareAtStart;
    private float _behind = SecondBehind;
    private Leg _leg;

    public SquadWalk(InteriorPlan plan, float lane)
    {
        _plan = plan;
        _lane = lane;
    }

    /// <summary>Der Trupp hat den Raum betreten und steht nicht mehr auf Flur oder Treppe.</summary>
    private bool IsInRoom => _leg.Phase == CrewTaskPhase.Working;

    /// <param name="target">Brandstelle oder Person im Raum, bezogen auf die Mitte des Gebäudes.</param>
    /// <param name="index">Nummer des Ziels. Mit ihr wechselt der Trupp die Stelle.</param>
    /// <param name="distance">Abstand, den der Erste zum Ziel hält.</param>
    public void Follow(CrewTask task, Vector3 target, int index, float distance, float delta)
    {
        bool works = task.Phase == CrewTaskPhase.Working;
        var leg = new Leg(task.Phase, task.Cell, task.Phase == CrewTaskPhase.Entering ? task.CameFrom : null, works && task.IsAtDoor, works ? index : -1);
        if (leg != _leg)
            Begin(leg, task, target, distance);

        float wanted = works
            ? _length
            : Mathf.Lerp(_startOfPart, _length, _shareAtStart >= 1 ? 1 : ((float)task.WayShare - _shareAtStart) / (1 - _shareAtStart));
        float fastest = !works ? FastestWalk : task.IsAtDoor ? RetreatSpeed : AdvanceSpeed;
        Glide(wanted, fastest, delta);
        // Auf dem Rückweg geht der Zweite voran, denn er steht näher an der Tür.
        bool turnsBack = _leg.Phase == CrewTaskPhase.Leaving || (_leg.Phase == CrewTaskPhase.Entering && _leg.From != null && _done < _length * 0.3f);
        _behind = Mathf.MoveToward(_behind, turnsBack ? -SecondBehind : SecondBehind, TurnSpeed * delta);
    }

    /// <param name="member">0 für den Truppführer am Rohr, 1 für den Truppmann.</param>
    public Vector3 PlaceOf(int member) => InteriorPlan.Along(_way, Mathf.Clamp(_done - member * _behind, 0, _length));

    private void Begin(Leg leg, CrewTask task, Vector3 target, float distance)
    {
        Vector3 here = _way.Count == 0 ? Vector3.Zero : PlaceOf(0);
        bool wasInRoom = IsInRoom;
        bool isFirst = _way.Count == 0;
        Leg before = _leg;
        _leg = leg;
        _startOfPart = 0;
        _shareAtStart = 0;
        if (leg.Phase == CrewTaskPhase.Working)
        {
            if (isFirst || before.Phase != CrewTaskPhase.Working)
                Continue(_plan.Route(null, leg.Cell, _lane), isFirst);
            // Bis zur jetzigen Stelle bleibt der Weg bestehen, auf ihm folgt der Truppmann.
            _way = InteriorPlan.Until(_way, _done);
            if (leg.IsAtDoor)
                _way.AddRange(_plan.ToDoor(leg.Cell, here == Vector3.Zero ? _way[^1] : here, _lane));
            else
                _way.AddRange(_plan.InRoom(leg.Cell, _way[^1], target, distance, _lane));
        }
        else
        {
            List<Vector3> route = leg.Phase == CrewTaskPhase.Leaving ? _plan.Route(leg.Cell, null, _lane) : _plan.Route(leg.From, leg.Cell, _lane);
            if (isFirst)
            {
                _way = route;
                _done = _length = 0;
                _length = InteriorPlan.LengthOf(route);
                _done = (float)task.WayShare * _length;
                return;
            }

            if (wasInRoom)
            {
                _way = new List<Vector3> { here };
                _way.AddRange(_plan.ToDoor(before.Cell, here, _lane));
                _way.AddRange(route.Skip(1));
                _done = 0;
            }
            else
            {
                // Wer unterwegs umkehrt, steigt dort in den Rückweg ein, wo er gerade ist.
                _way = route;
                _done = _startOfPart = InteriorPlan.NearestOn(route, here);
            }

            _speed = 0;
            _shareAtStart = (float)task.WayShare;
            _behind = wasInRoom || leg.Phase == CrewTaskPhase.Leaving ? -SecondBehind : _behind;
        }

        _length = InteriorPlan.LengthOf(_way);
    }

    /// <summary>Kommt der Trupp gerade erst im Raum an, bleibt sein Weg von der Haustür erhalten.</summary>
    private void Continue(List<Vector3> route, bool isFirst)
    {
        if (!isFirst)
            return;
        _way = route;
        _done = _length = InteriorPlan.LengthOf(route);
    }

    /// <summary>Nähert sich einem Ziel ohne Sprünge in der Geschwindigkeit.</summary>
    private void Glide(float wanted, float fastest, float delta)
    {
        if (delta <= 0)
            return;

        // Gedämpfte Feder, gelöst für einen Zeitschritt beliebiger Länge.
        float omega = 2 / SecondsToFollow;
        float x = omega * delta;
        float decay = 1 / (1 + x + 0.48f * x * x + 0.235f * x * x * x);
        float change = Mathf.Clamp(_done - wanted, -fastest * SecondsToFollow, fastest * SecondsToFollow);
        float temp = (_speed + omega * change) * delta;
        _speed = (_speed - omega * temp) * decay;
        float next = _done - change + (change + temp) * decay;
        _done = wanted >= _done ? Mathf.Clamp(next, _done, Mathf.Max(wanted, _done)) : next;
    }

    private readonly record struct Leg(CrewTaskPhase Phase, FireCell Cell, FireCell From, bool IsAtDoor, int Index);
}
