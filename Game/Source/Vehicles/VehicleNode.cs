using FireCommand.Application.Vehicles;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Vehicles;

/// <summary>Sichtbares Einsatzfahrzeug aus einfachen Körpern, ohne Vorbild eines echten Herstellers.</summary>
public partial class VehicleNode : AnimatableBody3D
{
    /// <summary>Eigene Kollisionsebene, damit Mausklicks Fahrzeuge erkennen.</summary>
    public const uint ClickLayer = 2;

    private const float BlinkSeconds = 0.25f;
    private const float RestAngle = 2f;
    private const float LadderBaseHeight = 2.6f;
    private const float FacadeHeight = 10f;
    private const float BasketClearance = 1.2f;
    private const int ExtensionCount = 3;

    private static readonly Color Red = new(0.62f, 0.04f, 0.03f);
    private static readonly Color White = new(0.80f, 0.80f, 0.78f);
    private static readonly Color Dark = new(0.04f, 0.05f, 0.07f);
    private static readonly Color Metal = new(0.45f, 0.47f, 0.50f);
    private static readonly Color Yellow = new(0.75f, 0.85f, 0.05f);
    private static readonly Color Blue = new(0.05f, 0.20f, 1f);
    private static readonly Color SelectionGreen = new(0.15f, 1f, 0.25f);

    private readonly Node3D _selectionFrame = new() { Visible = false };
    private StandardMaterial3D[] _beacons;
    private Node3D _turntable;
    private Node3D _ladder;
    private Node3D[] _extensions;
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
            _beacons[i].EmissionEnergyMultiplier = lit ? 4 : 0;
        }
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
        _outriggers.Scale = new Vector3(Mathf.Lerp(0.7f, 1, support), 1, 1);

        Vector3 local = _turntable.Transform.Origin;
        Vector3 toTarget = progress > 0 ? ToLocal(target.ToWorld(FacadeHeight)) - local : Vector3.Forward;
        float distance = new Vector2(toTarget.X, toTarget.Z).Length();
        float bearing = Mathf.Atan2(-toTarget.X, -toTarget.Z);
        float elevation = Mathf.Atan2(FacadeHeight - LadderBaseHeight, distance);
        float reach = Mathf.Sqrt(distance * distance + Mathf.Pow(FacadeHeight - LadderBaseHeight, 2));

        _turntable.Rotation = new Vector3(0, Mathf.LerpAngle(0, bearing, raise), 0);
        _ladder.Rotation = new Vector3(Mathf.Lerp(-Mathf.DegToRad(RestAngle), elevation, raise), 0, 0);
        float extension = Mathf.Max(0, reach - BasketClearance - LadderLength) * extend;
        for (int i = 0; i < ExtensionCount; i++)
            _extensions[i].Position = new Vector3(0, 0.08f * (i + 1), -extension * (i + 1) / ExtensionCount);
    }

    private static float Phase(double progress, double from, double to)
    {
        return Mathf.SmoothStep(0, 1, (float)Mathf.Clamp((progress - from) / (to - from), 0, 1));
    }

    private void BuildModel()
    {
        _length = (float)Vehicle.Type.Length;
        var width = (float)Vehicle.Type.Width;
        float front = -_length / 2;
        bool hasLadder = Vehicle.Type.HasLadder;
        const float cabLength = 2.6f;

        AddBox(this, new Vector3(0, 0.75f, 0), new Vector3(width - 0.3f, 0.4f, _length - 0.4f), Dark);
        AddBox(this, new Vector3(0, 1.75f, front + cabLength / 2), new Vector3(width, 1.9f, cabLength), Red);
        AddBox(this, new Vector3(0, 2.1f, front + cabLength / 2 - 0.02f), new Vector3(width - 0.2f, 0.8f, cabLength + 0.02f), Dark);
        AddBox(this, new Vector3(0, 2.1f, front + cabLength / 2 + 0.1f), new Vector3(width + 0.02f, 0.65f, cabLength - 0.9f), Dark);
        AddBox(this, new Vector3(0, 0.75f, front + 0.1f), new Vector3(width, 0.45f, 0.3f), White);

        float bodyLength = _length - cabLength - 0.15f;
        float bodyHeight = hasLadder ? 1.0f : 2.1f;
        float bodyCenter = front + cabLength + 0.15f + bodyLength / 2;
        AddBox(this, new Vector3(0, 0.95f + bodyHeight / 2, bodyCenter), new Vector3(width, bodyHeight, bodyLength), Red);
        AddBox(this, new Vector3(0, 1.15f, bodyCenter), new Vector3(width + 0.03f, 0.18f, bodyLength), Yellow);
        AddBox(this, new Vector3(0, 0.95f + bodyHeight / 2, _length / 2), new Vector3(width - 0.3f, bodyHeight - 0.3f, 0.05f), Metal);

        if (!hasLadder)
        {
            for (int i = 0; i < 3; i++)
            {
                float at = bodyCenter + (i - 1) * bodyLength / 3.1f;
                AddBox(this, new Vector3(0, 2.1f, at), new Vector3(width + 0.04f, 1.4f, bodyLength / 3.6f), Metal);
            }
        }

        foreach (float axle in new[] { front + 1.5f, _length / 2 - 2.2f })
        {
            foreach (float side in new[] { -1f, 1f })
            {
                MeshInstance3D wheel = AddMesh(this, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.35f },
                    new Vector3(side * (width / 2 - 0.12f), 0.5f, axle), Dark);
                wheel.RotationDegrees = new Vector3(0, 0, 90);
            }
        }

        _beacons = new StandardMaterial3D[2];
        for (int i = 0; i < 2; i++)
        {
            MeshInstance3D beacon = AddBox(this,
                new Vector3((i * 2 - 1) * 0.8f, 2.82f, front + 0.9f), new Vector3(0.6f, 0.24f, 0.35f), Blue);
            _beacons[i] = (StandardMaterial3D)beacon.MaterialOverride;
            _beacons[i].EmissionEnabled = true;
            _beacons[i].Emission = Blue;
            _beacons[i].EmissionEnergyMultiplier = 0;
        }

        if (hasLadder)
            BuildLadder(width);
        BuildSelectionFrame(width);

        AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(width, 3, _length) },
            Position = Vector3.Up * 1.5f
        });
    }

    private void BuildLadder(float width)
    {
        _turntable = new Node3D { Position = new Vector3(0, LadderBaseHeight - 0.3f, _length / 2 - 1.5f) };
        AddChild(_turntable);
        AddMesh(_turntable, new CylinderMesh { TopRadius = 0.8f, BottomRadius = 0.9f, Height = 0.5f }, Vector3.Down * 0.2f, Metal);

        _ladder = new Node3D { Position = Vector3.Up * 0.35f };
        _turntable.AddChild(_ladder);
        AddLadderPart(_ladder, 1f, LadderLength);

        _extensions = new Node3D[ExtensionCount];
        for (int i = 0; i < ExtensionCount; i++)
        {
            _extensions[i] = new Node3D();
            _ladder.AddChild(_extensions[i]);
            AddLadderPart(_extensions[i], 0.85f - 0.15f * i, LadderLength);
        }

        AddBox(_extensions[^1], new Vector3(0, 0.15f, -LadderLength - 0.4f), new Vector3(1.4f, 0.9f, 0.8f), White);

        _outriggers = new Node3D { Visible = false };
        AddChild(_outriggers);
        foreach (float at in new[] { -0.6f, _length / 2 - 0.6f })
        {
            AddBox(_outriggers, new Vector3(0, 0.6f, at), new Vector3(width + 1.6f, 0.2f, 0.25f), Metal);
            foreach (float side in new[] { -1f, 1f })
                AddBox(_outriggers, new Vector3(side * (width / 2 + 0.7f), 0.3f, at), new Vector3(0.4f, 0.6f, 0.4f), Yellow);
        }
    }

    private static void AddLadderPart(Node3D parent, float width, float length)
    {
        foreach (float side in new[] { -1f, 1f })
            AddBox(parent, new Vector3(side * width / 2, 0, -length / 2), new Vector3(0.1f, 0.3f, length), Metal);
        for (float at = 0.3f; at < length; at += 0.6f)
            AddBox(parent, new Vector3(0, 0, -at), new Vector3(width, 0.06f, 0.06f), Metal);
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
        MeshInstance3D bar = AddBox(_selectionFrame, position, size, SelectionGreen);
        ((StandardMaterial3D)bar.MaterialOverride).ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
    }

    private static MeshInstance3D AddBox(Node3D parent, Vector3 position, Vector3 size, Color color)
    {
        return AddMesh(parent, new BoxMesh { Size = size }, position, color);
    }

    private static MeshInstance3D AddMesh(Node3D parent, Mesh mesh, Vector3 position, Color color)
    {
        var part = new MeshInstance3D
        {
            Mesh = mesh,
            Position = position,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.5f }
        };
        parent.AddChild(part);
        return part;
    }
}
