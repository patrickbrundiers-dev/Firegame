using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Eine weitere verletzte Person am Einsatzort und die Trage, mit der sie zum Rettungswagen kommt.</summary>
public partial class PatientView : Node3D
{
    private const float LyingHeight = 0.13f;
    private const float StretcherDistance = 1.55f;

    /// <summary>Lage am Boden oder auf der Trage: Kopf nach vorn, Gesicht nach oben.</summary>
    private static readonly Basis OnBack = new(Vector3.Left, Vector3.Forward, Vector3.Up);

    private readonly Node3D _stretcher = Stretcher.Create();
    private FigureModel _figure;

    public static PatientView Create(int variant)
    {
        var view = new PatientView { Name = "Verletzter", _figure = FigureModel.CreateCivilian(variant) };
        view.AddChild(view._figure);
        view.AddChild(view._stretcher);
        return view;
    }

    /// <summary>Lage auf der Trage, die ein Trupp trägt.</summary>
    public static Transform3D PlaceOnStretcher(Transform3D stretcher) =>
        stretcher * new Transform3D(new Basis(Vector3.Up, Mathf.Pi) * OnBack, new Vector3(0, Stretcher.Height + LyingHeight, -0.85f));

    /// <summary>Die Trage rollt vor dem ersten Träger her.</summary>
    public static Transform3D PlaceOfStretcher(Transform3D bearer) => bearer.TranslatedLocal(new Vector3(0, 0, StretcherDistance));

    public static Transform3D PlaceOnGround(bool isSevere, float turn = 0.7f) =>
        isSevere ? new Transform3D(new Basis(Vector3.Up, turn) * OnBack, Vector3.Up * LyingHeight) : new Transform3D(new Basis(Vector3.Up, turn - 0.7f), Vector3.Zero);

    public void Show(Patient patient, MapPoint place, CrewTask carrying, IReadOnlyDictionary<string, FirefighterNode> units, float delta)
    {
        Visible = patient.State == PatientState.OnScene;
        if (!Visible)
            return;

        _stretcher.Visible = carrying != null;
        if (carrying != null)
        {
            _stretcher.GlobalTransform = PlaceOfStretcher(units[carrying.UnitIds[0]].FigureTransform);
            _figure.GlobalTransform = PlaceOnStretcher(_stretcher.GlobalTransform);
        }
        else
        {
            Transform3D ground = PlaceOnGround(patient.IsSevere, 0.7f + (float)place.X % 1.3f);
            _figure.GlobalTransform = new Transform3D(ground.Basis, place.ToWorld() + ground.Origin);
        }

        _figure.Animate(carrying != null || patient.IsSevere ? FigureActivity.Lie : FigureActivity.Sit, 0, delta);
    }

    /// <summary>Auftrag, der diese Person gerade auf der Trage zum Rettungswagen bringt.</summary>
    public static CrewTask CarrierOf(IncidentOperations operations, Patient patient) =>
        operations.Tasks.FirstOrDefault(task => task.CarriesStretcher && task.Patient == patient);
}
