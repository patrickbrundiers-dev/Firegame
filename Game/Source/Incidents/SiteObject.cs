using System.Collections.Generic;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Auto, Mülltonne, Container oder ein anderer Gegenstand an einem Einsatzort im Freien, samt Kollision.</summary>
public partial class SiteObject : StaticBody3D
{
    private const float WreckAngle = 0.28f;
    private const float BurntTyres = 0.09f;
    private const float BusTilt = 0.13f;

    /// <summary>Flache Körper lassen sich anklicken und trotzdem überqueren.</summary>
    private const float FlatHeight = 0.06f;

    private static readonly Color Soot = new(0.05f, 0.05f, 0.05f);
    private static readonly Color[] Paints = { new(0.16f, 0.30f, 0.55f), new(0.72f, 0.72f, 0.70f), new(0.55f, 0.12f, 0.10f) };

    private StandardMaterial3D _paint;
    private ShaderMaterial _soot;
    private Node3D _model;
    private Color _color;

    /// <summary>Flammen und Rauch, bezogen auf den Gegenstand.</summary>
    public Vector3[] FirePlaces { get; private set; }

    /// <summary>Ein Gegenstand je Einheit des Einsatzes. Leer bei Gebäuden und medizinischen Notfällen.</summary>
    public static List<SiteObject> CreateFor(Incident incident)
    {
        var objects = new List<SiteObject>();
        if (incident.Scenario.HasInterior || incident.Scenario.IsMedical)
            return objects;

        foreach (FireCell cell in incident.Fire.Cells)
        {
            SiteObject body = Create(incident, cell.Column);
            body.Position = new MapPoint(incident.SouthSideOf(cell).X, incident.Area.Center.Z).ToWorld();
            body.SetMeta("id", incident.Site.Id);
            objects.Add(body);
        }

        return objects;
    }

    /// <summary>Verrußt den Gegenstand mit fortschreitendem Brand. Ein ausgebranntes Auto sinkt auf die Felgen.</summary>
    public void ShowDamage(FireCell cell)
    {
        if (cell.Damage == DamageLevel.None || _model == null)
            return;

        float burnt = Mathf.Min(1, (float)(1 - cell.Fuel) * 1.5f);
        _soot ??= SootOverlay.Cover(_model);
        SootOverlay.SetStrength(_soot, burnt);
        if (_paint == null)
            return;

        _paint.AlbedoColor = _color.Lerp(Soot, burnt);
        if (cell.Damage == DamageLevel.Gutted)
            _model.Position = Vector3.Down * BurntTyres;
    }

    private static SiteObject Create(Incident incident, int column)
    {
        var area = new Vector3((float)incident.Area.Width, FlatHeight, (float)incident.Area.Depth);
        switch (incident.Scenario.Kind)
        {
            case IncidentKind.VehicleFire:
                return CreateCar(column, 0, isWreck: false);
            case IncidentKind.TrafficAccident:
                return CreateCar(column, column % 2 == 0 ? -WreckAngle : Mathf.Pi + WreckAngle * 2, isWreck: true);
            case IncidentKind.RearEndCollision:
                // Beide fahren nach Westen, das hintere Auto ist aufgefahren.
                return CreateCar(column, Mathf.Pi / 2, isWreck: column == 1);
            case IncidentKind.BusAccident:
                SiteObject bus = Create(SiteModels.CreateBus(), new Vector3(SiteModels.BusLength, 3, 2.6f));
                bus._model.Rotation = new Vector3(BusTilt, 0, 0);
                return bus;
            case IncidentKind.BinFire:
                return Create(SiteModels.CreateBin(column), new Vector3(1.35f, 1.35f, 1.1f));
            case IncidentKind.ContainerFire:
                return Create(SiteModels.CreateContainer(column), new Vector3(6.06f, 2.6f, 2.44f));
            case IncidentKind.FieldFire:
                return Create(SiteModels.CreateBales(column), new Vector3(1.6f, 1.5f, 3.2f));
            case IncidentKind.PersonUnderLoad:
                return Create(SiteModels.CreateLoad(), new Vector3(3, 0.8f, 2.4f));
            case IncidentKind.AnimalRescue:
                return Create(SiteModels.CreateTree(), new Vector3(0.7f, 6, 0.7f));
            case IncidentKind.HazmatLeak:
                return Create(SiteModels.CreateBarrels(), new Vector3(1.4f, 1.1f, 1.2f));
            default:
                return Create(null, area);
        }
    }

    private static SiteObject CreateCar(int index, float angle, bool isWreck)
    {
        Color color = Paints[index % Paints.Length];
        StandardMaterial3D paint = CarModel.Paint(color);
        SiteObject car = Create(isWreck ? CarModel.CreateWreck(paint, index) : CarModel.Create(paint, index), new Vector3(CarModel.Width, CarModel.Height, CarModel.Length));
        car.Rotation = new Vector3(0, angle, 0);
        car._color = color;
        car._paint = paint;
        car.FirePlaces = new[] { new Vector3(0, 1.2f, -1.4f), new Vector3(0, 1.6f, 0.4f) };
        return car;
    }

    /// <param name="model">Sichtbares Modell oder null, wenn es <see cref="SiteProps"/> zeigt.</param>
    private static SiteObject Create(Node3D model, Vector3 size)
    {
        float side = Mathf.Max(0, size.X / 2 - 0.8f);
        var body = new SiteObject { _model = model, FirePlaces = new[] { new Vector3(-side / 2, size.Y * 0.85f, 0), new Vector3(side / 2, size.Y * 0.85f, 0) } };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = Vector3.Up * (size.Y / 2) });
        if (model != null)
            body.AddChild(model);
        return body;
    }
}
