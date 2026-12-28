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
    private const float BurntTyres = 0.09f;
    private const float BusTilt = 0.13f;
    private const float BeltLine = 0.96f;
    private const float SeatHeight = 0.53f;
    private const double ShareToOpenRoof = 0.5;

    /// <summary>Ab diesem Schaden sind Laub oder Plane verbrannt.</summary>
    private const float BurntAway = 0.45f;

    private const float TractorShift = -1.1f;
    private const float TrailerShift = -2.7f;

    /// <summary>Flache Körper lassen sich anklicken und trotzdem überqueren.</summary>
    private const float FlatHeight = 0.06f;

    private static readonly Material Wood = CityMaterials.Plain("unterbauholz", new Color(0.62f, 0.45f, 0.24f), 0.85f);
    private static readonly Material Seat = CityMaterials.Plain("autositz", new Color(0.17f, 0.18f, 0.20f), 0.9f);

    private static readonly Vector3 LostWheel = new(-0.78f, 0.32f, -1.4f);
    private static readonly Color Soot = new(0.05f, 0.05f, 0.05f);
    private static readonly Color[] Paints = { new(0.16f, 0.30f, 0.55f), new(0.72f, 0.72f, 0.70f), new(0.55f, 0.12f, 0.10f) };

    /// <summary>Baugrube, bezogen auf die Mitte des Einsatzorts.</summary>
    public static readonly Vector3 TrenchPlace = new(1.5f, 0, 0.2f);

    private StandardMaterial3D _paint;
    private ShaderMaterial _soot;
    private GlassDamage _glass;
    private Node3D _model;
    private Color _color;
    private Node3D _blocks;
    private Node3D _consumed;
    private Node3D _ash;
    private Node3D _cabin;
    private Garage _garage;
    private HazardLights _hazardLights;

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
            body.Position = incident.Scenario.IsCrash && incident.Scenario.Kind is not (IncidentKind.BusAccident or IncidentKind.PlaneCrash)
                ? incident.Area.Center.ToWorld() + CrashScene.CarOf(incident.Scenario.Kind, cell.Column).Place
                : new MapPoint(incident.SouthSideOf(cell).X, incident.Area.Center.Z).ToWorld();
            body.SetMeta("id", incident.Site.Id);
            objects.Add(body);
        }

        return objects;
    }

    /// <summary>Verrußt den Gegenstand mit fortschreitendem Brand. Ein ausgebranntes Auto sinkt auf die Felgen.</summary>
    public void ShowDamage(FireCell cell)
    {
        _garage?.Show(cell);
        if (cell.Damage == DamageLevel.None || _model == null)
            return;

        // Im Feuer fällt die Bordelektrik als Erstes aus.
        _hazardLights?.TurnOff();
        float burnt = Mathf.Min(1, (float)(1 - cell.Fuel) * 1.5f);
        if (_consumed != null)
            _consumed.Visible = burnt < BurntAway;
        if (_ash != null)
        {
            _ash.Visible = true;
            _ash.Scale = Vector3.One * Mathf.Min(1, 0.25f + burnt * 2);
        }

        _soot ??= SootOverlay.Cover(_model);
        SootOverlay.SetStrength(_soot, burnt);
        (_glass ??= new GlassDamage(_model)).Show(burnt);
        if (_paint == null)
            return;

        _paint.AlbedoColor = _color.Lerp(Soot, burnt);
        if (cell.Damage == DamageLevel.Gutted)
            _model.Position = Vector3.Down * BurntTyres;
    }

    /// <summary>Platz der eingeklemmten Person, sobald das Dach fehlt.</summary>
    public Transform3D? OpenSeat => _cabin == null ? null : GlobalTransform * new Transform3D(new Basis(Vector3.Up, Mathf.Pi), new Vector3(-0.37f, SeatHeight, 0.25f));

    /// <summary>Zeigt bei Autos Unterbau und abgenommenes Dach nach dem Stand der Befreiung.</summary>
    public void ShowRescue(TechnicalRescue rescue)
    {
        if (_model is not CarModel)
            return;

        if (_blocks == null && !rescue.IsImmediate && rescue.Stage > RescueStage.Stabilise)
            AddChild(_blocks = CreateBlocks());
        if (_cabin == null && !rescue.IsImmediate && (rescue.Stage == RescueStage.Done || (rescue.Stage == RescueStage.Free && rescue.Share > ShareToOpenRoof)))
            OpenRoof();
    }

    /// <summary>Vorn links fehlt das Rad, der Wagen hängt dort auf der Achse.</summary>
    private void LoseWheel()
    {
        var car = (CarModel)_model;
        car.DropWheel(LostWheel);
        car.Rotation = new Vector3(-0.045f, 0, 0.06f);
        var surfaces = new SurfaceBuilder();
        surfaces.Lathe(CityMaterials.Metal, LostWheel + Vector3.Right * 0.12f, Vector3.Left, 18, false,
            new Vector2(0.15f, 0), new Vector2(0.15f, 0.03f), new Vector2(0.06f, 0.035f), new Vector2(0.06f, 0.09f), new Vector2(0.005f, 0.09f));
        car.AddChild(surfaces.Build("Bremsscheibe"));
    }

    private void OpenRoof()
    {
        MeshInstance3D roof = ((CarModel)_model).CutRoof(BeltLine);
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

    private static SiteObject Create(Incident incident, int column)
    {
        var area = new Vector3((float)incident.Area.Width, FlatHeight, (float)incident.Area.Depth);
        switch (incident.Scenario.Kind)
        {
            case IncidentKind.VehicleFire or IncidentKind.ElectricCarFire:
                return CreateCar(column, 0, null);
            case IncidentKind.TrafficAccident or IncidentKind.RearEndCollision or IncidentKind.SidewalkCrash or IncidentKind.WildlifeCrash or IncidentKind.WallCrash or IncidentKind.TramCrash:
                (_, float angle, CrashSide side) = CrashScene.CarOf(incident.Scenario.Kind, column);
                SiteObject wreck = CreateCar(column, angle, side);
                if (CrashScene.HasLostWheel(incident.Scenario.Kind, column))
                    wreck.LoseWheel();
                if (incident.Scenario.Kind is IncidentKind.SidewalkCrash or IncidentKind.WildlifeCrash)
                    wreck.AddChild(wreck._hazardLights = HazardLights.CreateFor((CarModel)wreck._model));
                return wreck;
            case IncidentKind.BusAccident:
                SiteObject bus = Create(SiteModels.CreateBus(), new Vector3(SiteModels.BusLength, 3, 2.6f));
                bus._model.Rotation = new Vector3(BusTilt, 0, 0);
                return bus;
            case IncidentKind.BinFire:
                return Create(SiteModels.CreateBin(column), new Vector3(1.35f, 1.35f, 1.1f));
            case IncidentKind.ContainerFire:
                return Create(SiteModels.CreateContainer(column), new Vector3(6.06f, 2.6f, 2.44f));
            case IncidentKind.GarageFire:
                Garage garage = Garage.Create(column, incident.Fire.Columns);
                SiteObject body = Create(garage.Inside, new Vector3((float)incident.Area.Width / incident.Fire.Columns, Garage.Height, (float)incident.Area.Depth));
                body.AddChild(garage);
                body._garage = garage;
                return body;
            case IncidentKind.FieldFire:
                return Create(SiteModels.CreateBales(column), new Vector3(1.6f, 1.5f, 3.2f));
            case IncidentKind.TruckFire:
                return CreateTruckPart(column);
            case IncidentKind.ForestFire:
                return CreateWood(column, area.X / incident.Fire.Columns, area.Z);
            case IncidentKind.TrainFire:
                SiteObject train = Create(SiteModels.CreateTrainPart(column), new Vector3(SiteModels.RailPart, 3.4f, 2.9f));
                train.FirePlaces = new[] { new Vector3(-1.4f, 2.7f, 0.3f), new Vector3(1.4f, 2.7f, -0.2f) };
                return train;
            case IncidentKind.PlaneCrash:
                SiteObject plane = Create(SiteModels.CreatePlane(), new Vector3(6.2f, 1.6f, 2.2f));
                plane.FirePlaces = new[] { new Vector3(-1.9f, 0.9f, 0), new Vector3(0.4f, 1.4f, 0) };
                return plane;
            case IncidentKind.PersonUnderLoad:
                return Create(SiteModels.CreateLoad(), new Vector3(3, 0.8f, 2.4f));
            case IncidentKind.ScaffoldCollapse:
                return Create(SiteModels.CreateFallenScaffold(area.Z / 2), new Vector3(4.4f, 0.9f, 2.6f));
            case IncidentKind.BrokenGasPipe:
                return CreateDigging();
            case IncidentKind.TrappedChild:
                return Create(SiteModels.CreateClimbingFrame(), new Vector3(3.3f, 2.2f, 2.2f));
            case IncidentKind.AnimalRescue or IncidentKind.HangingBranch:
                return Create(SiteModels.CreateTree(), new Vector3(0.7f, 6, 0.7f));
            case IncidentKind.HazmatLeak:
                return Create(SiteModels.CreateBarrels(), new Vector3(1.4f, 1.1f, 1.2f));
            default:
                return Create(null, area);
        }
    }

    /// <summary>Zugmaschine im Westen, Auflieger im Osten. Der Auflieger ragt über die Sattelplatte.</summary>
    private static SiteObject CreateTruckPart(int column)
    {
        Node3D model = column == 0 ? SiteModels.CreateTractor() : SiteModels.CreateTrailer();
        float shift = column == 0 ? TractorShift : TrailerShift;
        model.Position = Vector3.Right * shift;
        SiteObject part = Create(model, new Vector3(column == 0 ? 5.9f : 13.6f, 3.6f, 2.5f));
        part.GetChild<Node3D>(0).Position += Vector3.Right * shift;
        part.FirePlaces = column == 0
            ? new[] { new Vector3(shift - 2.2f, 1.7f, 0.5f), new Vector3(shift - 0.6f, 2.6f, 0) }
            : new[] { new Vector3(shift - 4.5f, 3.4f, 0), new Vector3(shift + 2.5f, 3.4f, 0) };
        part._consumed = model.GetNodeOrNull<Node3D>("Plane");
        return part;
    }

    /// <summary>Waldrand: Am Boden brennt Reisig, darüber die Kronen.</summary>
    private static SiteObject CreateWood(int column, float width, float depth)
    {
        Node3D model = SiteModels.CreateWood(column, width, depth);
        SiteObject wood = Create(model, new Vector3(width - 0.2f, FlatHeight, depth));
        wood.FirePlaces = new[] { new Vector3(-width * 0.22f, 0.5f, depth * 0.3f), new Vector3(width * 0.2f, 0.5f, -depth * 0.1f), new Vector3(0, 3.4f, -depth * 0.2f) };
        wood._consumed = model.GetNode<Node3D>("Laub");
        var ash = new SurfaceBuilder();
        SiteProps.AddBlot(ash, CityMaterials.Ash, Vector3.Zero, width * 0.6f, depth * 0.56f, column + 3);
        wood.AddChild(wood._ash = ash.Build("Asche"));
        wood._ash.Position = Vector3.Up * 0.05f;
        wood._ash.Visible = false;
        return wood;
    }

    /// <summary>Baugrube mit dem Bagger daneben. Entzündetes Gas brennt an der Leitung.</summary>
    private static SiteObject CreateDigging()
    {
        var root = new Node3D { Name = "Baustelle" };
        Node3D excavator = SiteModels.CreateExcavator();
        excavator.Position = new Vector3(-2.0f, 0, 0);
        root.AddChild(excavator);
        Node3D trench = SiteModels.CreateTrench();
        trench.Position = TrenchPlace;
        root.AddChild(trench);
        SiteObject body = Create(root, new Vector3(5.6f, 0.5f, 2.6f));
        body.FirePlaces = new[] { TrenchPlace + Vector3.Up * 0.3f, TrenchPlace + new Vector3(0.3f, 0.7f, 0) };
        return body;
    }

    /// <param name="damaged">Getroffene Seite oder null für ein heiles Auto.</param>
    private static SiteObject CreateCar(int index, float angle, CrashSide? damaged)
    {
        Color color = Paints[index % Paints.Length];
        StandardMaterial3D paint = CarModel.Paint(color);
        SiteObject car = Create(damaged is { } side ? CarModel.CreateWreck(paint, index, side) : CarModel.Create(paint, index), new Vector3(CarModel.Width, CarModel.Height, CarModel.Length));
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
