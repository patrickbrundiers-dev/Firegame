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
    private const float BurntTyres = 0.09f;

    private static readonly Color Soot = new(0.05f, 0.05f, 0.05f);
    private static readonly Color[] Paints = { new(0.16f, 0.30f, 0.55f), new(0.72f, 0.72f, 0.70f), new(0.55f, 0.12f, 0.10f) };

    private StandardMaterial3D _paint;
    private ShaderMaterial _soot;
    private Node3D _model;
    private Color _color;

    /// <summary>Ein Auto je Einheit des Einsatzes. Leer bei Gebäuden und medizinischen Notfällen.</summary>
    public static List<CarBody> CreateFor(Incident incident)
    {
        var cars = new List<CarBody>();
        if (incident.Scenario.HasInterior || incident.Scenario.IsMedical)
            return cars;

        bool crashed = incident.Scenario.Kind == IncidentKind.TrafficAccident;
        foreach (FireCell cell in incident.Fire.Cells)
        {
            var position = new MapPoint(incident.SouthSideOf(cell).X, incident.Area.Center.Z);
            float angle = !crashed ? 0 : cell.Column % 2 == 0 ? -WreckAngle : Mathf.Pi + WreckAngle * 2;
            cars.Add(Create(incident.Site.Id, position.ToWorld(), angle, cell.Column, crashed));
        }

        return cars;
    }

    /// <summary>Verrußt das Auto mit fortschreitendem Brand. Ausgebrannt sinkt es auf die Felgen.</summary>
    public void ShowDamage(FireCell cell)
    {
        if (cell.Damage == DamageLevel.None)
            return;

        float burnt = Mathf.Min(1, (float)(1 - cell.Fuel) * 1.5f);
        _paint.AlbedoColor = _color.Lerp(Soot, burnt);
        _soot ??= SootOverlay.Cover(_model);
        SootOverlay.SetStrength(_soot, burnt);
        if (cell.Damage == DamageLevel.Gutted)
            _model.Position = Vector3.Down * BurntTyres;
    }

    private static CarBody Create(string siteId, Vector3 position, float angle, int index, bool crashed)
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

        car._model = crashed ? CarModel.CreateWreck(car._paint, index) : CarModel.Create(car._paint, index);
        car.AddChild(car._model);
        return car;
    }
}
