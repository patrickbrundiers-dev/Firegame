using System.Linq;
using FireCommand.Game.Vehicles;
using Godot;

namespace FireCommand.Game.Units;

/// <summary>
/// Ablauf des Ein- oder Aussteigens an einer Fahrzeugtür, in Koordinaten des Fahrzeugs.
/// Reine Darstellung: Die Spiellogik kennt nur den Zustand davor und danach.
/// </summary>
public sealed class VehicleTransfer
{
    private const float DoorSeconds = 0.45f;
    private const float ClimbSeconds = 0.9f;
    private const float WalkSpeed = 2.6f;
    private const float SecondsBetweenPeople = 0.75f;
    private const float FloorHeight = 1.05f;
    private const float StepDistance = 0.45f;
    private const float SeatDistance = 0.55f;

    private readonly bool _isBoarding;
    private readonly Vector3 _beside;
    private readonly Vector3 _seat;
    private readonly float _delay;
    private readonly float _walkSeconds;
    private readonly Vector3 _start;
    private float _seconds;

    private VehicleTransfer(VehicleNode vehicle, bool isBoarding, Vector3 door, Vector3 start, float delay, float walkSeconds)
    {
        Vehicle = vehicle;
        _isBoarding = isBoarding;
        _beside = door + Vector3.Right * StepDistance;
        _seat = door + new Vector3(-SeatDistance, FloorHeight, 0);
        _start = start;
        _delay = delay;
        _walkSeconds = walkSeconds;
        vehicle.OpenDoors(delay + ClimbSeconds + (isBoarding ? walkSeconds : 0) + 0.3f);
    }

    public VehicleNode Vehicle { get; }

    public bool IsFinished => _seconds >= _delay + ClimbSeconds + _walkSeconds;

    public static VehicleTransfer Boarding(VehicleNode vehicle, Vector3 from)
    {
        Vector3 start = vehicle.ToLocal(from);
        Vector3 door = vehicle.DoorPlaces.OrderBy(place => place.DistanceTo(start)).First();
        return new VehicleTransfer(vehicle, true, door, start, 0, Mathf.Max(DoorSeconds, start.DistanceTo(door) / WalkSpeed));
    }

    public static VehicleTransfer Leaving(VehicleNode vehicle, int order)
    {
        int doors = vehicle.DoorPlaces.Count;
        float delay = DoorSeconds + order / doors * SecondsBetweenPeople;
        return new VehicleTransfer(vehicle, false, vehicle.DoorPlaces[order % doors], Vector3.Zero, delay, 0.8f);
    }

    /// <param name="unitPlace">Position der Einsatzkraft in der Welt, Ziel beim Aussteigen.</param>
    public (Vector3 Place, float Heading, FigureActivity Activity, float Speed, bool Visible) Advance(float delta, Vector3 unitPlace)
    {
        _seconds += delta;
        const float towardsVehicle = -Mathf.Pi / 2;
        if (_isBoarding)
        {
            if (_seconds < _walkSeconds)
                return Walk(_start, _beside, _seconds / _walkSeconds);
            float climbed = Mathf.Min(1, (_seconds - _walkSeconds) / ClimbSeconds);
            return (Climb(climbed), towardsVehicle, FigureActivity.Climb, 0, true);
        }

        if (_seconds < _delay)
            return (_seat, towardsVehicle, FigureActivity.Climb, 0, false);
        float left = (_seconds - _delay) / ClimbSeconds;
        return left < 1
            ? (Climb(1 - left), towardsVehicle, FigureActivity.Climb, 0, true)
            : Walk(_beside, Vehicle.ToLocal(unitPlace), Mathf.Min(1, (_seconds - _delay - ClimbSeconds) / _walkSeconds));
    }

    /// <summary>Erst an den Tritten hoch, dann in die Kabine.</summary>
    private Vector3 Climb(float share)
    {
        float up = Mathf.SmoothStep(0, 0.75f, share);
        float inward = Mathf.SmoothStep(0.35f, 1, share);
        return new Vector3(Mathf.Lerp(_beside.X, _seat.X, inward), _seat.Y * up, _beside.Z);
    }

    private static (Vector3, float, FigureActivity, float, bool) Walk(Vector3 from, Vector3 to, float share)
    {
        Vector3 way = to - from;
        float heading = way.LengthSquared() > 0.01f ? Mathf.Atan2(way.X, way.Z) : -Mathf.Pi / 2;
        return (from.Lerp(to, share), heading, FigureActivity.Idle, share < 1 ? WalkSpeed : 0, true);
    }
}
