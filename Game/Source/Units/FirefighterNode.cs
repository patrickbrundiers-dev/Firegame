using FireCommand.Application.Orders;
using FireCommand.Domain.Units;
using FireCommand.Game.Navigation;
using Godot;

namespace FireCommand.Game.Units;

/// <summary>Sichtbare Einsatzkraft mit Auswahlring. Blickt in Laufrichtung oder zu ihrer Aufgabe.</summary>
public partial class FirefighterNode : PersonWalker
{
    private const float TurnPerSecond = 10f;
    private static readonly Color Ring = new(0.10f, 0.95f, 0.25f);

    private MeshInstance3D _ring;
    private FigureModel _figure;
    private float _heading;
    private Vector3? _focus;

    public Firefighter Unit { get; private set; }

    public bool IsSelected
    {
        get => _ring.Visible;
        set => _ring.Visible = value;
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
            _figure = FigureModel.CreateFirefighter(unit.HasBreathingApparatus, phase),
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

    /// <summary>Tätigkeit, die im Stand zu sehen ist.</summary>
    /// <param name="focus">Punkt, zu dem sich die Einsatzkraft wendet, oder null.</param>
    public void ShowActivity(FigureActivity activity, Vector3? focus)
    {
        Activity = activity;
        _focus = focus;
        _figure.HoldsNozzle = activity == FigureActivity.Spray;
        _figure.WearsMask = Unit.HasBreathingApparatus && activity is FigureActivity.Spray or FigureActivity.BraceHose;
    }

    public FigureActivity Activity { get; private set; }

    /// <summary>Ungefähre Mündung des Strahlrohrs in der Welt.</summary>
    public Vector3 NozzleTip => _figure.ToGlobal(new Vector3(-0.2f, 1.15f, 0.75f));

    public override void _Process(double delta)
    {
        Vector3 before = GlobalPosition;
        base._Process(delta);
        if (!Visible)
            return;

        bool moving = State == MovementState.Moving;
        Vector3 direction = moving ? GlobalPosition - before : (_focus ?? GlobalPosition) - GlobalPosition;
        if (new Vector2(direction.X, direction.Z).LengthSquared() > 0.0001f)
            _heading = Mathf.LerpAngle(_heading, Mathf.Atan2(direction.X, direction.Z), 1 - Mathf.Exp(-TurnPerSecond * (float)delta));
        _figure.Rotation = new Vector3(0, _heading, 0);
        _figure.Animate(Activity, moving ? MetersPerSecond : 0, (float)delta);
    }
}
