using System;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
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
    private const float FacadeHeight = 10f;
    private const float BasketClearance = 1.3f;
    private const int ExtensionCount = 3;
    private const float NestingStep = 0.03f;
    private const float BeaconEnergy = 9f;
    private const float BeaconLightEnergy = 2.5f;

    private static readonly Color Blue = new(0.05f, 0.20f, 1f);
    private static readonly Color SelectionGreen = new(0.15f, 1f, 0.25f);

    private readonly Node3D _selectionFrame = new() { Visible = false };
    private StandardMaterial3D[] _beacons;
    private OmniLight3D _beaconLight;
    private Node3D _turntable;
    private Node3D _ladder;
    private Node3D[] _extensions;
    private Node3D _basket;
    private Node3D _outriggers;
    private float _length;

    public Vehicle Vehicle { get; private set; }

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

    /// <param name="fraction">Anteil zwischen vorheriger und aktueller Lage.</param>
    public void ShowPose(VehiclePose previous, VehiclePose current, double fraction)
    {
        var share = (float)fraction;
        Position = previous.Position.ToWorld().Lerp(current.Position.ToWorld(), share);
        float heading = Mathf.LerpAngle(
            Mathf.DegToRad((float)previous.HeadingDegrees), Mathf.DegToRad((float)current.HeadingDegrees), share);
        Rotation = new Vector3(0, -heading, 0);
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

    /// <param name="progress">0 eingefahren, 1 in Stellung.</param>
    /// <param name="target">Punkt an der Fassade. Ohne Bedeutung bei eingefahrener Leiter.</param>
    public void ShowLadder(double progress, MapPoint target)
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
        Vector3 toTarget = progress > 0 ? ToLocal(target.ToWorld(FacadeHeight)) - local : Vector3.Forward;
        float distance = new Vector2(toTarget.X, toTarget.Z).Length();
        float bearing = Mathf.Atan2(-toTarget.X, -toTarget.Z);
        float elevation = Mathf.Atan2(FacadeHeight - LadderBaseHeight, distance);
        float reach = Mathf.Sqrt(distance * distance + Mathf.Pow(FacadeHeight - LadderBaseHeight, 2));

        _turntable.Rotation = new Vector3(0, Mathf.LerpAngle(0, bearing, raise), 0);
        _ladder.Rotation = new Vector3(Mathf.Lerp(-Mathf.DegToRad(RestAngle), elevation, raise), 0, 0);
        _basket.Rotation = new Vector3(-_ladder.Rotation.X, 0, 0);
        float extension = Mathf.Max(0, reach - BasketClearance - LadderLength) * extend;
        for (int i = 0; i < ExtensionCount; i++)
            _extensions[i].Position = new Vector3(0, NestingStep * (i + 1), -extension * (i + 1) / ExtensionCount);
    }

    private static float Phase(double progress, double from, double to)
    {
        return Mathf.SmoothStep(0, 1, (float)Mathf.Clamp((progress - from) / (to - from), 0, 1));
    }

    private void BuildModel()
    {
        _length = (float)Vehicle.Type.Length;
        var width = (float)Vehicle.Type.Width;
        var model = GD.Load<PackedScene>(ModelOf(Vehicle.Type)).Instantiate<Node3D>();
        Mesh MeshOf(string name) => model.GetNode<MeshInstance3D>(name).Mesh;

        AddMesh(this, MeshOf("Aufbau"), Vector3.Zero);
        _beacons = new StandardMaterial3D[2];
        for (int i = 0; i < _beacons.Length; i++)
        {
            _beacons[i] = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.02f, 0.10f, 0.75f), Roughness = 0.15f, EmissionEnabled = true, Emission = Blue, EmissionEnergyMultiplier = 0
            };
            AddMesh(this, MeshOf($"Blaulicht{i}"), Vector3.Zero).MaterialOverride = _beacons[i];
        }

        _beaconLight = new OmniLight3D
        {
            Position = new Vector3(0, 3.6f, -_length / 2 + 0.6f), LightColor = Blue, OmniRange = 14, Visible = false
        };
        AddChild(_beaconLight);

        if (Vehicle.Type.HasLadder)
            BuildLadder(MeshOf);
        model.Free();
        BuildSelectionFrame(width);

        AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(width, 3, _length) },
            Position = Vector3.Up * 1.5f
        });
    }

    private static string ModelOf(VehicleType type)
    {
        string name = type.HasLadder ? "dlk" : type.HasRescueTools ? "hlf20" : "lf10";
        return $"res://Assets/Fahrzeuge/{name}.glb";
    }

    private void BuildLadder(Func<string, Mesh> meshOf)
    {
        _turntable = new Node3D { Position = new Vector3(0, LadderBaseHeight, _length / 2 - 1.5f) };
        AddChild(_turntable);
        AddMesh(_turntable, meshOf("Drehkranz"), Vector3.Zero);

        _ladder = new Node3D();
        _turntable.AddChild(_ladder);
        AddMesh(_ladder, meshOf("Leiter"), Vector3.Zero);

        _extensions = new Node3D[ExtensionCount];
        for (int i = 0; i < ExtensionCount; i++)
        {
            _extensions[i] = new Node3D();
            _ladder.AddChild(_extensions[i]);
            AddMesh(_extensions[i], meshOf($"Leiterteil{i + 1}"), Vector3.Zero);
        }

        // Der Korb bleibt an der Leiterspitze waagerecht.
        _basket = AddMesh(_extensions[^1], meshOf("Korb"), new Vector3(0, 0.05f, -LadderLength));
        _outriggers = AddMesh(this, meshOf("Stuetzen"), Vector3.Zero);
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
