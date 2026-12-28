using FireCommand.Game.Units;
using FireCommand.Game.Vehicles;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>
/// Maschinist: Er fährt das Löschfahrzeug, steigt an der Fahrertür aus und bedient hinten die Pumpe. Für die Spiellogik
/// gehört er zum Fahrzeug, deshalb lässt er sich nicht auswählen.
/// </summary>
public partial class PumpOperator : Node3D
{
    private const float MetersPerSecond = 1.9f;
    private const float TurnPerSecond = 8;
    private const float SecondsBetweenChecks = 14;
    private const float SecondsOfCheck = 5;

    private readonly FigureModel _figure = FigureModel.CreateFirefighter(withApparatus: false, phase: 0.4);
    private float _walked;
    private float _heading;
    private float _seconds;

    public static PumpOperator Create()
    {
        var node = new PumpOperator { Name = "Maschinist", Visible = false };
        node.AddChild(node._figure);
        return node;
    }

    /// <param name="isNeeded">Wird die Pumpe gebraucht? Sonst geht er zurück zur Fahrertür.</param>
    /// <param name="isStanding">false, sobald das Fahrzeug fährt. Dann sitzt er am Steuer.</param>
    public void Show(VehicleNode vehicle, bool isNeeded, bool isStanding, float delta)
    {
        float side = (float)vehicle.Vehicle.Type.Width / 2 + 0.55f;
        float rear = (float)vehicle.Vehicle.Type.Length / 2 + 0.6f;
        // Das Fahrzeug blickt nach -Z: Fahrertür links vorn, außen am Fahrzeug entlang, Pumpenstand im Heck.
        Vector3[] way = { new(-side, 0, -rear + 1.9f), new(-side, 0, rear), new(-0.65f, 0, rear) };
        float first = way[0].DistanceTo(way[1]);
        float whole = first + way[1].DistanceTo(way[2]);
        float before = _walked;
        _walked = isStanding ? Mathf.Clamp(_walked + (isNeeded ? 1 : -1) * MetersPerSecond * delta, 0, whole) : 0;
        Visible = _walked > 0;
        if (!Visible)
            return;

        bool isWalking = !Mathf.IsEqualApprox(before, _walked);
        bool isOnSide = _walked < first;
        Vector3 place = isOnSide ? way[0].MoveToward(way[1], _walked) : way[1].MoveToward(way[2], _walked - first);
        Vector3 ahead = !isWalking ? Vector3.Forward : (isOnSide ? Vector3.Back : Vector3.Right) * (isNeeded ? 1 : -1);
        _heading = Mathf.LerpAngle(_heading, Mathf.Atan2(ahead.X, ahead.Z), 1 - Mathf.Exp(-TurnPerSecond * delta));
        _figure.GlobalTransform = vehicle.GlobalTransform * new Transform3D(new Basis(Vector3.Up, _heading), place);

        // Am Pumpenstand greift er ab und zu an die Armaturen und behält sonst die Anzeigen im Blick.
        _seconds = isWalking ? 0 : (_seconds + delta) % SecondsBetweenChecks;
        _figure.Animate(!isWalking && _seconds < SecondsOfCheck ? FigureActivity.TakeOut : FigureActivity.Idle, isWalking ? MetersPerSecond : 0, delta);
    }
}
