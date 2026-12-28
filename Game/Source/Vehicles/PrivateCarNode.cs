using FireCommand.Application.Vehicles;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Vehicles;

/// <summary>Eigenes Auto einer freiwilligen Einsatzkraft. Es lässt sich nicht anwählen und fährt von allein.</summary>
public partial class PrivateCarNode : Node3D
{
    private const float HalfLength = 2.1f;

    private Headlights _headlights;

    public string Id { get; private set; }

    /// <param name="index">Bestimmt Farbe und Bauform, damit jede Einsatzkraft ihr eigenes Auto hat.</param>
    public static PrivateCarNode Create(string id, int index)
    {
        var node = new PrivateCarNode { Id = id, Name = id.Replace('.', '_') };
        node.AddChild(CarModel.Create(CarModel.Paint(CityBuilder.CarColors[index % CityBuilder.CarColors.Length]), index));
        node.AddChild(node._headlights = Headlights.Create(HalfLength, 0.65f));
        return node;
    }

    public void ShowHeadlights(bool on) => _headlights.Visible = on;

    /// <param name="fraction">Anteil zwischen vorheriger und aktueller Lage.</param>
    public void ShowPose(VehiclePose previous, VehiclePose current, double fraction)
    {
        Position = previous.Position.ToWorld().Lerp(current.Position.ToWorld(), (float)fraction);
        float heading = Mathf.LerpAngle(
            Mathf.DegToRad((float)previous.HeadingDegrees), Mathf.DegToRad((float)current.HeadingDegrees), (float)fraction);
        Rotation = new Vector3(0, -heading, 0);
    }
}
