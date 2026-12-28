using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Bewohner vor dem brennenden Haus: winkt, bis ihn der erkundende Trupp befragt hat, und geht dann aus dem Weg.</summary>
public partial class Witness : Node3D
{
    private const float WalkingSpeed = 1.3f;
    private const double FarthestFromHouse = 5.5;
    private const double NearestToHouse = 1;
    private const float SecondsToTurn = 0.2f;

    private Incident _incident;
    private FigureModel _figure;
    private Label3D _label;
    private Vector3 _retreat;

    public static Witness Create(Incident incident, CityLayout layout)
    {
        var witness = new Witness { Name = "Zeuge", _incident = incident, Visible = false };
        // Weit genug weg von Flammen und Scherben, aber auf dem Weg des Trupps. Danach macht er seitlich Platz.
        witness.Position = PlaceBefore(incident, layout, -1.8);
        witness._retreat = PlaceBefore(incident, layout, -7.5);
        witness._figure = FigureModel.CreateCivilian(incident.Scenario.Id.Length + 1);
        witness.AddChild(witness._figure);
        witness._label = ParticleFactory.CreateLabel("Zeuge winkt", UiStyle.Warning);
        witness._label.Position = Vector3.Up * 2.5f;
        witness.AddChild(witness._label);
        return witness;
    }

    /// <summary>Steht das Haus dicht an der Straße, bleibt er auf dem Gehweg.</summary>
    /// <param name="aside">Abstand zur Eingangsachse, nach Westen negativ.</param>
    private static Vector3 PlaceBefore(Incident incident, CityLayout layout, double aside)
    {
        MapPoint entrance = incident.Entrance;
        double distance = FarthestFromHouse;
        while (distance > NearestToHouse && !Onlookers.IsOffRoad(layout, new MapPoint(entrance.X + aside, entrance.Z - distance)))
            distance -= 0.5;
        return new MapPoint(entrance.X + aside, entrance.Z - distance).ToWorld();
    }

    public override void _Process(double delta)
    {
        Visible = _incident.HasWitness && _incident.Phase == IncidentPhase.Active;
        if (!Visible)
            return;

        var seconds = (float)delta;
        bool waits = _incident.IsWitnessWaiting;
        _label.Visible = waits;
        Vector3 before = Position;
        if (!waits)
            Position = Position.MoveToward(_retreat, WalkingSpeed * seconds);
        bool walks = !Position.IsEqualApprox(before);
        // Wartend zur Straße, danach zum Haus.
        Vector3 look = walks ? Position - before : waits ? Vector3.Back : Vector3.Forward;
        _figure.Rotation = new Vector3(0, Mathf.LerpAngle(_figure.Rotation.Y, Mathf.Atan2(look.X, look.Z), 1 - Mathf.Exp(-seconds / SecondsToTurn)), 0);
        _figure.Animate(waits ? FigureActivity.Wave : FigureActivity.Idle, walks ? WalkingSpeed : 0, seconds);
    }
}
