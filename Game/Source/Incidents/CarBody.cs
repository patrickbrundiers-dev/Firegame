using System.Collections.Generic;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Auto an einem Einsatzort im Freien, aus einfachen Körpern samt Kollision.</summary>
public partial class CarBody : StaticBody3D
{
    private const float Length = 4.3f;
    private const float Width = 1.8f;
    private const float BodyHeight = 0.75f;
    private const float BodyBottom = 0.3f;
    private const float CabinHeight = 0.6f;
    private const float WreckAngle = 0.28f;

    private static readonly Color Soot = new(0.05f, 0.05f, 0.05f);
    private static readonly Color Glass = new(0.12f, 0.17f, 0.22f);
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
            cars.Add(Create(incident.Site.Id, position.ToWorld(), angle, Paints[cell.Column % Paints.Length]));
        }

        return cars;
    }

    /// <summary>Verrußt den Lack mit fortschreitendem Brand.</summary>
    public void ShowDamage(FireCell cell) => _paint.AlbedoColor = _color.Lerp(Soot, Mathf.Min(1, (float)(1 - cell.Fuel) * 3));

    private static CarBody Create(string siteId, Vector3 position, float angle, Color color)
    {
        var car = new CarBody
        {
            Position = position,
            Rotation = new Vector3(0, angle, 0),
            _color = color,
            _paint = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.35f, Metallic = 0.2f }
        };
        car.SetMeta("id", siteId);
        const float height = BodyBottom + BodyHeight + CabinHeight;
        car.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(Width, height, Length) },
            Position = Vector3.Up * (height / 2)
        });

        car.AddBox(new Vector3(Width, BodyHeight, Length), new Vector3(0, BodyBottom + BodyHeight / 2, 0), car._paint);
        var glass = new StandardMaterial3D { AlbedoColor = Glass, Roughness = 0.2f };
        car.AddBox(new Vector3(Width * 0.86f, CabinHeight, Length * 0.5f), new Vector3(0, BodyBottom + BodyHeight + CabinHeight / 2, 0.25f), glass);
        car.AddBox(new Vector3(Width * 0.88f, 0.08f, Length * 0.42f), new Vector3(0, height, 0.25f), car._paint);
        var rubber = new StandardMaterial3D { AlbedoColor = Soot };
        foreach (float side in new[] { -1f, 1f })
        {
            foreach (float end in new[] { -1f, 1f })
            {
                car.AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.33f, BottomRadius = 0.33f, Height = 0.22f },
                    Position = new Vector3(side * Width * 0.47f, 0.33f, end * Length * 0.31f),
                    RotationDegrees = new Vector3(0, 0, 90),
                    MaterialOverride = rubber
                });
            }
        }

        return car;
    }

    private void AddBox(Vector3 size, Vector3 position, Material material)
    {
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = position, MaterialOverride = material });
    }
}
