using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Vehicles;

/// <summary>Sichtbares Einsatzfahrzeug. Die Modelle sind eigene Entwürfe ohne Vorbild eines echten Herstellers.</summary>
public partial class VehicleNode : AnimatableBody3D
{
    /// <summary>Eigene Kollisionsebene, damit Mausklicks Fahrzeuge erkennen.</summary>
    public const uint ClickLayer = 2;

    private const float BlinkSeconds = 0.25f;
    private const float RestAngle = 0.3f;
    private const float LadderBaseHeight = 2.55f;
    private const float BasketClearance = 1.3f;
    private const int ExtensionCount = 3;
    private const float NestingStep = 0.03f;
    private const float BeaconEnergy = 9f;
    private const float BeaconLightEnergy = 2.5f;
    private const float MaxSteering = 0.6f;
    private const float SteeringPerSecond = 1.6f;
    private const float DoorAngle = 1.2f;
    private const float DoorsPerSecond = 2.2f;

    /// <summary>Ab so vielen Litern ist es ein Tanklöschfahrzeug.</summary>
    private const int LargeTank = 3000;

    private const string CrewVan = "MTW";
    private const string LogisticsTruck = "GW-L";

    private static readonly Color Blue = new(0.05f, 0.20f, 1f);
    private static readonly Color SelectionGreen = new(0.15f, 1f, 0.25f);

    private readonly Node3D _selectionFrame = new() { Visible = false };
    private StandardMaterial3D[] _beacons;
    private OmniLight3D _beaconLight;
    private Headlights _headlights;
    private OmniLight3D _floodlight;
    private Node3D _turntable;
    private Node3D _ladder;
    private Node3D[] _extensions;
    private Node3D _basket;
    private Node3D _outriggers;
    private readonly List<Node3D> _steeredWheels = new();
    private readonly List<(Node3D Wheel, float Direction)> _wheels = new();
    private readonly List<Node3D> _doors = new();
    private float _length;
    private float _wheelbase;
    private float _wheelRadius;
    private ShaderMaterial _soot;
    private GlassDamage _glass;
    private WaterGauge _gauge;
    private float _steering;
    private float _roll;
    private float _doorOpening;
    private double _doorSeconds;
    private Node3D _body;
    private BodySway _sway;
    private VehicleLamps _lamps;

    public Vehicle Vehicle { get; private set; }

    /// <summary>Gefederter Aufbau. Anbauteile gehören hierhin, damit sie sich beim Bremsen und in Kurven mitneigen.</summary>
    public Node3D Body => _body;

    /// <summary>Ungefähre Höhe des Aufbaus.</summary>
    private float Height => Vehicle.Type.CarriesDoctor || Vehicle.Type.IsPolice ? 1.9f : Vehicle.Type.IsCommand ? 2.5f : IsVan ? 2.1f : 3;

    /// <summary>Höhe des Kabinenbodens über der Straße.</summary>
    public float FloorHeight => Vehicle.Type.IsFireService && !IsVan ? 1.05f : 0.45f;

    private bool IsVan => Vehicle.Type.Name == CrewVan || Vehicle.Type.IsCommand;

    /// <summary>Länge eines Leiterteils, vom Drehkranz bis zur Fahrzeugfront.</summary>
    private float LadderLength => _length - 1.5f;

    public bool IsSelected
    {
        get => _selectionFrame.Visible;
        set => _selectionFrame.Visible = value;
    }

    public static VehicleNode Create(Vehicle vehicle)
    {
        var node = new VehicleNode
        {
            Vehicle = vehicle,
            Name = vehicle.Id.Replace('.', '_'),
            CollisionLayer = ClickLayer,
            CollisionMask = 0,
            SyncToPhysics = false
        };
        node.BuildModel();
        return node;
    }

    /// <summary>Türen der rechten Seite, von vorn nach hinten, als Punkte neben dem Fahrzeug in Metern.</summary>
    public IReadOnlyList<Vector3> DoorPlaces => _doors
        .Select(door => new Vector3((float)Vehicle.Type.Width / 2, 0, door.Position.Z + 0.5f)).ToList();

    /// <summary>Standfläche im Korb der Drehleiter in der Welt.</summary>
    public Transform3D BasketPlace => _basket.GlobalTransform.TranslatedLocal(new Vector3(0, -0.41f, -0.58f));

    /// <summary>Drehkranz, an dem die Leiter beginnt, in der Welt.</summary>
    public Vector3 LadderFoot => _turntable.GlobalPosition;

    /// <summary>Anteil, zu dem die Türen offen stehen.</summary>
    public float DoorOpening => _doorOpening;

    /// <summary>Hält die Türen der rechten Seite mindestens so lange offen.</summary>
    public void OpenDoors(double seconds) => _doorSeconds = Math.Max(_doorSeconds, seconds);

    /// <param name="fraction">Anteil zwischen vorheriger und aktueller Lage.</param>
    /// <param name="delta">Vergangene Spielzeit in Sekunden für Räder und Türen.</param>
    public void ShowPose(VehiclePose previous, VehiclePose current, double fraction, double delta = 0)
    {
        var share = (float)fraction;
        Vector3 positionBefore = Position;
        float headingBefore = -Rotation.Y;
        Position = previous.Position.ToWorld().Lerp(current.Position.ToWorld(), share);
        float heading = Mathf.LerpAngle(
            Mathf.DegToRad((float)previous.HeadingDegrees), Mathf.DegToRad((float)current.HeadingDegrees), share);
        Rotation = new Vector3(0, -heading, 0);
        TurnWheels(Position - positionBefore, Mathf.AngleDifference(headingBefore, heading), (float)delta);
        MoveDoors(delta);
    }

    /// <summary>Lässt den Aufbau federn und schaltet Bremslichter und Blinker.</summary>
    public void ShowMotion(VehicleMotion motion, double simulationStep, bool isDark, double delta)
    {
        _body.Rotation = _sway.Advance(motion, simulationStep, delta);
        _lamps.Show(motion, isDark && motion.Speed > 0, delta);
    }

    /// <summary>Zeigt den Füllstand über dem ausgewählten Löschfahrzeug und bei laufender Pumpe auch, wenn er zur Neige geht.</summary>
    public void ShowWater(double liters, bool isPumping)
    {
        double capacity = Vehicle.Type.TankLiters;
        bool isShown = capacity > 0 && Visible && (IsSelected || (isPumping && liters < capacity / 4));
        if (_gauge == null && !isShown)
            return;

        if (_gauge == null)
            AddChild(_gauge = WaterGauge.Create(Height));
        _gauge.Visible = isShown;
        if (isShown)
            _gauge.Show(liters, capacity);
    }

    /// <summary>Verrußt das Fahrzeug, je länger es in der Hitze stand.</summary>
    /// <param name="damage">0 unbeschädigt, 1 ausgebrannt.</param>
    public void ShowDamage(double damage)
    {
        if (damage < 0.01)
            return;

        _soot ??= SootOverlay.Cover(this);
        SootOverlay.SetStrength(_soot, (float)damage);
        (_glass ??= new GlassDamage(this)).Show((float)damage);
    }

    public void ShowBeacons(bool on, double time)
    {
        for (int i = 0; i < _beacons.Length; i++)
        {
            bool lit = on && (int)(time / BlinkSeconds) % 2 == i % 2;
            _beacons[i].EmissionEnergyMultiplier = lit ? BeaconEnergy : 0;
        }

        _beaconLight.Visible = on;
        _beaconLight.LightEnergy = (int)(time / BlinkSeconds) % 2 == 0 ? BeaconLightEnergy : BeaconLightEnergy * 0.35f;
    }

    /// <param name="driving">Abblendlicht für die Fahrt im Dunkeln.</param>
    /// <param name="onScene">Umfeldbeleuchtung rund um das Fahrzeug an der Einsatzstelle.</param>
    public void ShowLights(bool driving, bool onScene)
    {
        _headlights.Visible = driving || onScene;
        _floodlight.Visible = onScene && Vehicle.Type.IsFireService;
    }

    /// <param name="progress">0 eingefahren, 1 in Stellung.</param>
    /// <param name="target">Fenster in der Welt. Ohne Bedeutung bei eingefahrener Leiter.</param>
    public void ShowLadder(double progress, Vector3 target)
    {
        if (_turntable == null)
            return;

        // Erst abstützen, dann aufrichten und drehen, zuletzt ausfahren.
        float support = Phase(progress, 0, 0.25);
        float raise = Phase(progress, 0.2, 0.7);
        float extend = Phase(progress, 0.65, 1);
        _outriggers.Visible = support > 0;
        _outriggers.Scale = new Vector3(Mathf.Lerp(0.66f, 1, support), 1, 1);

        Vector3 local = _turntable.Transform.Origin;
        Vector3 toTarget = progress > 0 ? ToLocal(target) - local : Vector3.Forward;
        float distance = new Vector2(toTarget.X, toTarget.Z).Length();
        float bearing = Mathf.Atan2(-toTarget.X, -toTarget.Z);
        float elevation = Mathf.Atan2(toTarget.Y, distance);
        float reach = toTarget.Length();

        _turntable.Rotation = new Vector3(0, Mathf.LerpAngle(0, bearing, raise), 0);
        _ladder.Rotation = new Vector3(Mathf.Lerp(-Mathf.DegToRad(RestAngle), elevation, raise), 0, 0);
        _basket.Rotation = new Vector3(-_ladder.Rotation.X, 0, 0);
        float extension = Mathf.Max(0, reach - BasketClearance - LadderLength) * extend;
        for (int i = 0; i < ExtensionCount; i++)
            _extensions[i].Position = new Vector3(0, NestingStep * (i + 1), -extension * (i + 1) / ExtensionCount);
    }

    /// <summary>Rollt die Räder über die gefahrene Strecke und lenkt so weit ein, wie sich das Fahrzeug dabei dreht.</summary>
    private void TurnWheels(Vector3 travel, float turned, float delta)
    {
        if (delta <= 0)
            return;

        float distance = travel.Dot(-Basis.Z);
        float wanted = Mathf.Abs(distance) < 0.001f ? _steering : Mathf.Clamp(Mathf.Atan(_wheelbase * turned / distance), -MaxSteering, MaxSteering);
        _steering = Mathf.MoveToward(_steering, wanted, SteeringPerSecond * delta);
        _roll = Mathf.PosMod(_roll + distance / _wheelRadius, Mathf.Tau);
        foreach (Node3D wheel in _steeredWheels)
            wheel.Rotation = new Vector3(0, -_steering, 0);
        foreach ((Node3D wheel, float direction) in _wheels)
            wheel.Rotation = new Vector3(-_roll * direction, wheel.Rotation.Y, 0);
    }

    private void MoveDoors(double delta)
    {
        _doorSeconds = Math.Max(0, _doorSeconds - delta);
        _doorOpening = Mathf.MoveToward(_doorOpening, _doorSeconds > 0 ? 1 : 0, DoorsPerSecond * (float)delta);
        float angle = Mathf.SmoothStep(0, 1, _doorOpening) * DoorAngle;
        foreach (Node3D door in _doors)
            door.Rotation = new Vector3(0, angle, 0);
    }

    private static float Phase(double progress, double from, double to)
    {
        return Mathf.SmoothStep(0, 1, (float)Mathf.Clamp((progress - from) / (to - from), 0, 1));
    }

    private void BuildModel()
    {
        _length = (float)Vehicle.Type.Length;
        var width = (float)Vehicle.Type.Width;
        ShadedModel model = ShadedModel.Load(ModelOf(Vehicle.Type));
        model.Attach(this, "Aufbau");
        AddWheels(model);
        foreach (string door in new[] { "TuerVorn", "TuerHinten" }.Where(model.Has))
            _doors.Add(model.Attach(this, door));

        _beacons = new StandardMaterial3D[2];
        for (int i = 0; i < _beacons.Length; i++)
        {
            _beacons[i] = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.02f, 0.10f, 0.75f), Roughness = 0.15f, EmissionEnabled = true, Emission = Blue, EmissionEnergyMultiplier = 0
            };
            model.Attach(this, $"Blaulicht{i}").MaterialOverride = _beacons[i];
        }

        _beaconLight = new OmniLight3D
        {
            Position = new Vector3(0, Height + 0.5f, -_length / 2 + 0.6f), LightColor = Blue, OmniRange = 14, Visible = false
        };
        AddChild(_beaconLight);
        AddChild(_headlights = Headlights.Create(_length / 2, IsVan || !Vehicle.Type.IsFireService ? 0.75f : 0.95f));
        AddChild(_floodlight = new OmniLight3D
        {
            Position = Vector3.Up * (Height + 2.2f), LightColor = new Color(0.92f, 0.95f, 1f), LightEnergy = 1.6f, OmniRange = 19, OmniAttenuation = 0.9f, Visible = false
        });

        if (Vehicle.Type.HasLadder)
            BuildLadder(model);
        BuildSelectionFrame(width);

        AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(width, Height, _length) },
            Position = Vector3.Up * (Height / 2)
        });
        SpringBody();
    }

    /// <summary>Hängt alles außer Rädern, Stützen und Auswahlrahmen an einen gefederten Aufbau.</summary>
    private void SpringBody()
    {
        _body = new Node3D { Name = "Federung" };
        foreach (Node3D part in GetChildren().OfType<Node3D>().ToList())
        {
            if (part is CollisionShape3D || part == _selectionFrame || part == _outriggers || _steeredWheels.Contains(part) || _wheels.Any(wheel => wheel.Wheel.GetParent() == part))
                continue;
            RemoveChild(part);
            _body.AddChild(part);
        }

        AddChild(_body);
        _sway = new BodySway(_length > 5.5f);
        _body.AddChild(_lamps = VehicleLamps.CreateFor(_body.GetNode<MeshInstance3D>("Aufbau")));
    }

    private static string ModelOf(VehicleType type)
    {
        string name = type switch
        {
            { IsCommand: true } => "elw",
            { Name: CrewVan } => "mtw",
            { Name: LogisticsTruck } => "gwl",
            { IsPolice: true } => "streifenwagen",
            { CarriesPatients: true } => "rtw",
            { CarriesDoctor: true } => "nef",
            { HasLadder: true } => "dlk",
            { CarriesAirSupply: true } => "gw",
            { HasHeavyRescueTools: true } => "rw",
            { HasRescueTools: true } => "hlf20",
            { TankLiters: >= LargeTank } => "tlf",
            _ => "lf10"
        };
        return $"res://Assets/Fahrzeuge/{name}";
    }

    /// <summary>Das Modell enthält nur die rechten Räder, links stehen dieselben umgedreht.</summary>
    private void AddWheels(ShadedModel model)
    {
        var places = new List<float>();
        foreach (string axle in new[] { "RadVorn", "RadHinten" })
        {
            foreach (float side in new[] { 1f, -1f })
            {
                var hub = new Node3D();
                AddChild(hub);
                MeshInstance3D wheel = model.Attach(hub, axle);
                hub.Position = new Vector3(wheel.Position.X * side, wheel.Position.Y, wheel.Position.Z);
                wheel.Position = Vector3.Zero;
                wheel.Rotation = new Vector3(0, side > 0 ? 0 : Mathf.Pi, 0);
                _wheels.Add((wheel, side));
                if (axle == "RadVorn")
                    _steeredWheels.Add(hub);
                places.Add(hub.Position.Z);
                _wheelRadius = hub.Position.Y;
            }
        }

        _wheelbase = places[^1] - places[0];
    }

    private void BuildLadder(ShadedModel model)
    {
        _turntable = new Node3D { Position = new Vector3(0, LadderBaseHeight, _length / 2 - 1.5f) };
        AddChild(_turntable);
        model.Attach(_turntable, "Drehkranz", Vector3.Zero);

        _ladder = new Node3D();
        _turntable.AddChild(_ladder);
        model.Attach(_ladder, "Leiter", Vector3.Zero);

        _extensions = new Node3D[ExtensionCount];
        for (int i = 0; i < ExtensionCount; i++)
        {
            _extensions[i] = new Node3D();
            _ladder.AddChild(_extensions[i]);
            model.Attach(_extensions[i], $"Leiterteil{i + 1}", Vector3.Zero);
        }

        // Der Korb bleibt an der Leiterspitze waagerecht.
        _basket = model.Attach(_extensions[^1], "Korb", new Vector3(0, 0.05f, -LadderLength));
        _outriggers = model.Attach(this, "Stuetzen", Vector3.Zero);
        _outriggers.Visible = false;
    }

    private void BuildSelectionFrame(float width)
    {
        AddChild(_selectionFrame);
        float halfWidth = width / 2 + 0.4f;
        float halfLength = _length / 2 + 0.4f;
        foreach (float side in new[] { -1f, 1f })
        {
            AddSelectionBar(new Vector3(side * halfWidth, 0.12f, 0), new Vector3(0.18f, 0.05f, halfLength * 2));
            AddSelectionBar(new Vector3(0, 0.12f, side * halfLength), new Vector3(halfWidth * 2, 0.05f, 0.18f));
        }
    }

    private void AddSelectionBar(Vector3 position, Vector3 size)
    {
        MeshInstance3D bar = AddMesh(_selectionFrame, new BoxMesh { Size = size }, position);
        bar.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        bar.MaterialOverride = new StandardMaterial3D { AlbedoColor = SelectionGreen, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
    }

    private static MeshInstance3D AddMesh(Node3D parent, Mesh mesh, Vector3 position)
    {
        var part = new MeshInstance3D { Mesh = mesh, Position = position };
        parent.AddChild(part);
        return part;
    }
}
