using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Verletzte Person in der Verletztenablage mit der Farbe ihrer Sichtung und, sobald sie geholt wird, ihrer Trage.</summary>
public partial class PatientFigure : Node3D
{
    private const float LyingHeight = 0.13f;
    private const float StretcherDistance = 1.55f;
    private const float Turn = 0.7f;

    private static readonly Basis OnBack = new(Vector3.Left, Vector3.Forward, Vector3.Up);
    private static readonly Vector3 Beside = new(0.95f, 0, 0.7f);

    private readonly Patient _patient;
    private readonly FigureModel _figure;
    private readonly Node3D _stretcher = Stretcher.Create();
    private readonly Label3D _label = ParticleFactory.CreateLabel(string.Empty, Colors.White);

    /// <param name="figure">Aussehen der verletzten Person.</param>
    public PatientFigure(Patient patient, FigureModel figure)
    {
        _patient = patient;
        _figure = figure;
        AddChild(_figure);
        AddChild(_stretcher);
        AddChild(_label);
    }

    /// <summary>Beschriftet eine verletzte Person nach ihrer Sichtungskategorie.</summary>
    public static void Mark(Label3D label, Patient patient)
    {
        label.Text = patient.Category == null ? "Sichtung fehlt" : IncidentTexts.NameOf(patient.Category);
        label.Modulate = patient.Category switch
        {
            TriageCategory.Immediate => new Color(1, 0.32f, 0.27f),
            TriageCategory.Delayed => new Color(1, 0.86f, 0.25f),
            TriageCategory.Minor => new Color(0.45f, 0.95f, 0.45f),
            _ => Colors.White
        };
    }

    /// <summary>Eine verletzte Einsatzkraft liegt noch auf den Armen eines Kollegen.</summary>
    public void ShowInArms(Transform3D place, float delta)
    {
        Visible = true;
        _stretcher.Visible = false;
        _figure.GlobalTransform = place;
        _figure.Animate(FigureActivity.BeCarried, 0, delta);
        _label.GlobalPosition = place.Origin + Vector3.Up;
        Mark(_label, _patient);
    }

    /// <param name="place">Platz in der Ablage.</param>
    /// <param name="bearers">Trupp mit der Trage oder null.</param>
    /// <param name="bearer">Wo die erste Kraft dieses Trupps steht.</param>
    public void Show(Vector3 place, CrewTask bearers, Transform3D bearer, float delta)
    {
        Visible = _patient.State == PatientState.OnScene;
        if (!Visible)
            return;

        bool isCarried = bearers?.CarriesStretcher == true;
        _stretcher.Visible = bearers != null;
        if (bearers != null)
        {
            var beside = new Transform3D(new Basis(Vector3.Up, Turn), place + new Basis(Vector3.Up, Turn) * Beside);
            _stretcher.GlobalTransform = !isCarried && bearers.Phase == CrewTaskPhase.Working ? beside : bearer.TranslatedLocal(new Vector3(0, 0, StretcherDistance));
        }

        if (isCarried)
            _figure.GlobalTransform = _stretcher.GlobalTransform
                * new Transform3D(new Basis(Vector3.Up, Mathf.Pi) * OnBack, new Vector3(0, Stretcher.Height + LyingHeight, -0.85f));
        else
            _figure.GlobalTransform = _patient.CanSit
                ? new Transform3D(Basis.Identity, place)
                : new Transform3D(new Basis(Vector3.Up, Turn) * OnBack, place + Vector3.Up * LyingHeight);
        _figure.Animate(isCarried || !_patient.CanSit ? FigureActivity.Lie : FigureActivity.Sit, 0, delta);
        _label.GlobalPosition = (isCarried ? _stretcher.GlobalPosition : place) + Vector3.Up * 1.9f;
        Mark(_label, _patient);
    }
}
