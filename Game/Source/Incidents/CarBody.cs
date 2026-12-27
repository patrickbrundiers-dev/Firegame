using System.Collections.Generic;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Auto an einem Einsatzort im Freien, samt Kollision.</summary>
public partial class CarBody : StaticBody3D
{
    private const float WreckAngle = 0.28f;

    private static readonly Color Soot = new(0.05f, 0.05f, 0.05f);
    private static readonly Color[] Paints = { new(0.16f, 0.30f, 0.55f), new(0.72f, 0.72f, 0.70f), new(0.55f, 0.12f, 0.10f) };

    private StandardMaterial3D _paint;
    private Color _color;

    /// <summary>Ein Auto je Einheit des Einsatzes. Leer, wenn der Einsatz in einem Gebäude liegt.</summary>
    public static List<CarBody> CreateFor(Incident incident)
    {
        var cars = new List<CarBody>();
        if (incident.Scenario.HasInterior)
            return cars;

        bool crashed = incident.Scenario.Kind == IncidentKind.TrafficAccident;
        foreach (FireCell cell in incident.Fire.Cells)
        {
            var position = new MapPoint(incident.SouthSideOf(cell).X, incident.Area.Center.Z);
            float angle = !crashed ? 0 : cell.Column % 2 == 0 ? -WreckAngle : Mathf.Pi + WreckAngle * 2;
            cars.Add(Create(incident.Site.Id, position.ToWorld(), angle, cell.Column));
        }

        return cars;
    }

    /// <summary>Verrußt den Lack mit fortschreitendem Brand.</summary>
    public void ShowDamage(FireCell cell) => _paint.AlbedoColor = _color.Lerp(Soot, Mathf.Min(1, (float)(1 - cell.Fuel) * 3));

    private static CarBody Create(string siteId, Vector3 position, float angle, int index)
    {
        Color color = Paints[index % Paints.Length];
        var car = new CarBody
        {
            Position = position,
            Rotation = new Vector3(0, angle, 0),
            _color = color,
            _paint = CarModel.Paint(color)
        };
        car.SetMeta("id", siteId);
        car.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(CarModel.Width, CarModel.Height, CarModel.Length) },
            Position = Vector3.Up * (CarModel.Height / 2)
        });

        car.AddChild(CarModel.Create(car._paint, index));
        return car;
    }
}
