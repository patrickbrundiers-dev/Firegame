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
    private const float BeltLine = 0.96f;
    private const float SeatHeight = 0.53f;
    private const double ShareToOpenRoof = 0.5;

    private static readonly Material Wood = CityMaterials.Plain("unterbauholz", new Color(0.62f, 0.45f, 0.24f), 0.85f);
    private static readonly Material Seat = CityMaterials.Plain("autositz", new Color(0.17f, 0.18f, 0.20f), 0.9f);

    private static readonly Color Soot = new(0.05f, 0.05f, 0.05f);
    private static readonly Color[] Paints = { new(0.16f, 0.30f, 0.55f), new(0.72f, 0.72f, 0.70f), new(0.55f, 0.12f, 0.10f) };

    private StandardMaterial3D _paint;
    private ShaderMaterial _soot;
    private CarModel _model;
    private Node3D _blocks;
    private Node3D _cabin;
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

    /// <summary>Platz der eingeklemmten Person, sobald das Dach fehlt.</summary>
    public Transform3D? OpenSeat => _cabin == null ? null : GlobalTransform * new Transform3D(new Basis(Vector3.Up, Mathf.Pi), new Vector3(-0.37f, SeatHeight, 0.25f));

    /// <summary>Zeigt Unterbau und abgenommenes Dach nach dem Stand der Befreiung.</summary>
    public void ShowRescue(TechnicalRescue rescue)
    {
        if (_blocks == null && !rescue.IsImmediate && rescue.Stage > RescueStage.Stabilise)
            AddChild(_blocks = CreateBlocks());
        if (_cabin == null && !rescue.IsImmediate && (rescue.Stage == RescueStage.Done || (rescue.Stage == RescueStage.Free && rescue.Share > ShareToOpenRoof)))
            OpenRoof();
    }

    private void OpenRoof()
    {
        MeshInstance3D roof = _model.CutRoof(BeltLine);
        // Das Dach liegt hinter dem Wagen auf der Straße.
        roof.Position = new Vector3(0.4f, -BeltLine + 0.02f, CarModel.Length / 2 + 1.5f);
        roof.Rotation = new Vector3(0, 0.35f, 0);
        AddChild(roof);

        AddChild(_cabin = new Node3D());
        AddBox(_cabin, new Vector3(1.42f, 0.06f, 2.3f), new Vector3(0, 0.32f, 0.2f), CityMaterials.Dark);
        AddBox(_cabin, new Vector3(1.42f, 0.55f, 0.06f), new Vector3(0, 0.62f, -0.95f), CityMaterials.Dark);
        AddBox(_cabin, new Vector3(1.42f, 0.55f, 0.06f), new Vector3(0, 0.62f, 1.35f), CityMaterials.Dark);
        foreach (float x in new[] { -0.37f, 0.37f })
        {
            AddBox(_cabin, new Vector3(0.5f, 0.16f, 0.5f), new Vector3(x, 0.45f, 0.15f), Seat);
            AddBox(_cabin, new Vector3(0.48f, 0.62f, 0.13f), new Vector3(x, 0.80f, 0.48f), Seat);
        }

        AddBox(_cabin, new Vector3(1.25f, 0.16f, 0.5f), new Vector3(0, 0.45f, 0.95f), Seat);
        AddBox(_cabin, new Vector3(1.25f, 0.5f, 0.12f), new Vector3(0, 0.74f, 1.25f), Seat);
    }

    /// <summary>Stufenkeile und Holzklötze unter den Schwellern.</summary>
    private static Node3D CreateBlocks()
    {
        var blocks = new Node3D { Name = "Unterbau" };
        foreach (float x in new[] { -0.86f, 0.86f })
        {
            foreach (float z in new[] { -0.75f, 0.75f })
            {
                AddBox(blocks, new Vector3(0.62f, 0.08f, 0.16f), new Vector3(x, 0.04f, z), Wood);
                AddBox(blocks, new Vector3(0.16f, 0.08f, 0.44f), new Vector3(x * 0.97f, 0.12f, z), Wood);
                AddBox(blocks, new Vector3(0.40f, 0.07f, 0.14f), new Vector3(x * 0.95f, 0.195f, z), Wood);
            }
        }

        return blocks;
    }

    private static void AddBox(Node3D parent, Vector3 size, Vector3 position, Material material) =>
        parent.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = material }, Position = position });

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
