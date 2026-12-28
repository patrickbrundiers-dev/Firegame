using FireCommand.Application.Orders;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Game.Navigation;
using FireCommand.Game.Vehicles;
using FireCommand.Game.Incidents;
using Godot;

namespace FireCommand.Game.Units;

/// <summary>Sichtbare Einsatzkraft mit Auswahlring. Blickt in Laufrichtung oder zu ihrer Aufgabe.</summary>
public partial class FirefighterNode : PersonWalker
{
    private const float TurnPerSecond = 10f;
    private static readonly Color Ring = new(0.10f, 0.95f, 0.25f);

    private MeshInstance3D _ring;
    private const float SeatBlendPerSecond = 6f;
    private const float MattressHeight = 0.62f;
    private const float HalfBody = 0.45f;

    private FigureModel _figure;
    private FigureModel _otherClothes;
    private bool _wearsCivilianClothes;
    private FigureModel _offDuty;
    private bool _wearsGear = true;
    private float _heading;
    private float _speed;
    private Vector3? _focus;
    private VehicleTransfer _transfer;

    public Firefighter Unit { get; private set; }

    /// <summary>Hält sich in der Wache auf und wird von dort aus bewegt.</summary>
    public bool IsIndoors { get; private set; }

    /// <summary>Trägt die Figur gerade Einsatzkleidung?</summary>
    public bool WearsGear => _wearsGear;

    public bool IsSelected
    {
        get => _ring.Visible;
        set => _ring.Visible = value;
    }

    /// <summary>Freiwillige kommen in Alltagskleidung und ziehen sich erst am Gerätehaus um.</summary>
    public bool WearsCivilianClothes
    {
        get => _wearsCivilianClothes;
        set
        {
            if (value == _wearsCivilianClothes)
                return;

            _wearsCivilianClothes = value;
            EndTransfer();
            if (_otherClothes == null)
            {
                _otherClothes = FigureModel.CreateCivilian(Unit.Id[^1]);
                AddChild(_otherClothes);
            }

            (_figure, _otherClothes) = (_otherClothes, _figure);
            _figure.Visible = true;
            _otherClothes.Visible = false;
        }
    }

    public static FirefighterNode Create(Firefighter unit, Vector3 position)
    {
        double phase = unit.Id.GetHashCode() % 100 / 10.0;
        var node = new FirefighterNode
        {
            Unit = unit,
            Name = unit.Id.Replace('.', '_'),
            Position = position,
            ProcessMode = ProcessModeEnum.Pausable,
            _figure = unit.IsMedical
                ? FigureModel.CreateMedic(unit.Id[^1], phase)
                : unit.IsPolice ? FigureModel.CreatePoliceOfficer(unit.Id[^1], phase)
                : FigureModel.CreateFirefighter(unit.HasBreathingApparatus, phase, VestOf(unit.Role)),
            _heading = Mathf.Pi / 2
        };
        node.AddChild(node._figure);
        node._figure.Rotation = new Vector3(0, node._heading, 0);
        node._ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.62f, OuterRadius = 0.72f, Rings = 40, RingSegments = 6 },
            Position = Vector3.Up * 0.08f,
            Scale = new Vector3(1, 0.4f, 1),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = Ring, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
            Visible = false
        };
        node.AddChild(node._ring);
        return node;
    }

    /// <summary>Kennzeichnung der Führungskräfte über der Einsatzjacke.</summary>
    private static Color? VestOf(CrewRole role) => role switch
    {
        CrewRole.IncidentCommander => new Color(0.95f, 0.78f, 0.05f),
        CrewRole.GroupLeader => new Color(0.10f, 0.28f, 0.72f),
        _ => null
    };

    /// <summary>Tätigkeit, die im Stand zu sehen ist.</summary>
    /// <param name="focus">Punkt, zu dem sich die Einsatzkraft wendet, oder null.</param>
    public void ShowActivity(FigureActivity activity, Vector3? focus)
    {
        Activity = activity;
        _focus = focus;
        _figure.HoldsNozzle = activity == FigureActivity.Spray;
        _figure.WearsMask = Unit.HasBreathingApparatus && activity is FigureActivity.Spray or FigureActivity.BraceHose;
    }

    /// <summary>Gerät, das der Trupp vom Fahrzeug geholt hat, null mit leeren Händen.</summary>
    /// <param name="gear">Material für den Aufbau. Solange es getragen wird, ist das Gerät nicht zu sehen.</param>
    public void Carry(Tool? tool, bool isSecond, SetupGear? gear = null)
    {
        if (!_wearsCivilianClothes)
            _figure.Carry(tool, isSecond, gear);
    }

    public FigureActivity Activity { get; private set; }

    /// <summary>Lage der Figur auf einer Leiter. Für die Spiellogik steht die Einsatzkraft solange an deren Fuß. null am Boden.</summary>
    public Transform3D? OnLadder { get; set; }

    /// <summary>Zeigt die Person in ihrer Wache.</summary>
    /// <param name="heading">Blickrichtung im Bogenmaß, 0 blickt nach Süden.</param>
    /// <param name="isVisible">false, solange das Gebäude geschlossen ist.</param>
    public void StayInside(Vector3 place, float heading, float speed, FigureActivity activity, bool wearsGear, bool isVisible)
    {
        bool wasVisible = Visible && IsIndoors;
        IsIndoors = true;
        GlobalPosition = place;
        Visible = isVisible;
        (Activity, _speed) = (activity, speed);
        Wear(wearsGear);
        if (_transfer != null || !isVisible)
            return;

        float delta = wasVisible ? (float)GetProcessDeltaTime() : 1;
        _heading = Mathf.LerpAngle(_heading, heading, 1 - Mathf.Exp(-TurnPerSecond * delta));
        bool lies = activity == FigureActivity.Lie;
        Vector3 seat = lies ? new Vector3(0, MattressHeight, 0) - new Vector3(Mathf.Sin(heading), 0, Mathf.Cos(heading)) * HalfBody : Vector3.Zero;
        Quaternion turn = lies
            ? Quaternion.FromEuler(new Vector3(-Mathf.Pi / 2, heading + Mathf.Pi, 0))
            : Quaternion.FromEuler(new Vector3(0, _heading, 0));
        float share = speed > 0 && _figure.Position.Y < 0.05f ? 1 : 1 - Mathf.Exp(-SeatBlendPerSecond * delta);
        FigureModel figure = _wearsGear ? _figure : _offDuty;
        figure.Position = figure.Position.Lerp(seat, share);
        figure.Quaternion = figure.Quaternion.Normalized().Slerp(turn, share);
    }

    /// <summary>Die Person ist draußen und bewegt sich wieder selbst.</summary>
    public void GoOutside()
    {
        if (!IsIndoors)
            return;

        IsIndoors = false;
        Wear(true);
        Activity = FigureActivity.Idle;
        if (_transfer == null)
            _figure.Position = Vector3.Zero;
    }

    private void Wear(bool gear)
    {
        if (gear == _wearsGear)
            return;

        _wearsGear = gear;
        if (!gear && _offDuty == null)
        {
            _offDuty = FigureModel.CreateOffDuty(Unit, Unit.Id.GetHashCode() % 100 / 10.0);
            AddChild(_offDuty);
        }

        (FigureModel from, FigureModel to) = gear ? (_offDuty, _figure) : (_figure, _offDuty);
        if (_transfer == null)
            to.Transform = from.Transform;
        from.Visible = false;
        to.Visible = true;
    }

    /// <summary>Lage der Figur in der Welt, beim Ein- und Aussteigen abweichend von der Position der Einsatzkraft.</summary>
    public Transform3D FigureTransform => _figure.GlobalTransform;

    /// <summary>Zeigt das Einsteigen. Für die Spiellogik sitzt die Einsatzkraft bereits im Fahrzeug.</summary>
    public void ShowBoarding(VehicleNode vehicle)
    {
        EndTransfer();
        _transfer = VehicleTransfer.Boarding(vehicle, GlobalPosition);
        _figure.Reparent(vehicle);
    }

    /// <summary>Zeigt das Aussteigen zum Platz neben dem Fahrzeug.</summary>
    /// <param name="order">Reihenfolge, in der die Besatzung aussteigt.</param>
    public void ShowLeaving(VehicleNode vehicle, int order)
    {
        EndTransfer();
        _transfer = VehicleTransfer.Leaving(vehicle, order);
        _figure.Reparent(vehicle);
        ShowTransfer(0);
    }

    /// <summary>Mündung des Strahlrohrs in der Welt.</summary>
    public Vector3 NozzleTip => _figure.NozzleEnds.Tip;

    public HosePort HoseEnd
    {
        get
        {
            if (!_figure.HoldsNozzle)
                return HoseGrip.In(_figure.GlobalTransform);
            (Vector3 tip, Vector3 rear) = _figure.NozzleEnds;
            return new HosePort(rear, (rear - tip).Normalized());
        }
    }

    /// <summary>So hält der zweite im Trupp die Leitung hinter dem Strahlrohr.</summary>
    public HosePort HelpingGrip => new HosePort(new Vector3(-0.16f, 0.95f, 0.30f), new Vector3(0, -0.2f, -1)).In(_figure.GlobalTransform);

    /// <summary>Griff an der Leitung ohne Strahlrohr: beim Kuppeln am Boden, sonst in der Hand.</summary>
    private HosePort HoseGrip => Activity switch
    {
        FigureActivity.Kneel => new HosePort(new Vector3(0, 0.28f, 0.45f), new Vector3(0, -0.4f, -1)),
        _ => new HosePort(new Vector3(-0.27f, 0.82f, 0.05f), new Vector3(0, -0.6f, -1))
    };

    public override void _Process(double delta)
    {
        Vector3 before = GlobalPosition;
        base._Process(delta);
        if (_transfer != null)
        {
            ShowTransfer((float)delta);
            return;
        }

        if (!Visible)
            return;

        if (IsIndoors)
        {
            (_wearsGear ? _figure : _offDuty).Animate(Activity, _speed, (float)delta);
            return;
        }

        _figure.Visible = !IsOnWater;
        bool moving = State == MovementState.Moving;
        Vector3 direction = moving ? GlobalPosition - before : (_focus ?? GlobalPosition) - GlobalPosition;
        if (new Vector2(direction.X, direction.Z).LengthSquared() > 0.0001f)
            _heading = Mathf.LerpAngle(_heading, Mathf.Atan2(direction.X, direction.Z), 1 - Mathf.Exp(-TurnPerSecond * (float)delta));
        _figure.Position = Vector3.Zero;
        _figure.Rotation = new Vector3(0, _heading, 0);
        if (OnLadder is { } place)
        {
            _figure.GlobalTransform = place;
            _figure.Animate(FigureActivity.Climb, 0, (float)delta);
            return;
        }

        _figure.Animate(Activity, moving ? MetersPerSecond : 0, (float)delta);
    }

    /// <summary>Sitzt im Boot oder taucht, dort steht dann eine eigene Figur.</summary>
    public bool IsOnWater { get; set; }

    private void ShowTransfer(float delta)
    {
        (Vector3 place, float heading, FigureActivity activity, float speed, bool visible) = _transfer.Advance(delta, GlobalPosition);
        _figure.Visible = visible;
        _figure.Position = place;
        _figure.Rotation = new Vector3(0, heading, 0);
        _figure.HoldsNozzle = false;
        _figure.Animate(activity, speed, delta);
        if (_transfer.IsFinished)
        {
            _heading = heading + _transfer.Vehicle.Rotation.Y;
            EndTransfer();
        }
    }

    private void EndTransfer()
    {
        if (_transfer == null)
            return;

        _transfer = null;
        _figure.Reparent(this);
        _figure.Position = Vector3.Zero;
        _figure.Visible = true;
    }
}
