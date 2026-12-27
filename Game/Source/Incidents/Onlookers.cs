using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Schaulustige an einem Einsatzort und das Absperrband, hinter das die Polizei sie schickt.</summary>
public partial class Onlookers : Node3D
{
    /// <summary>Name des Knotens mit dem Absperrband.</summary>
    public const string Tape = "Absperrband";

    private const int Count = 5;
    private const float Spacing = 1.6f;
    private const float StepsInFront = 3.2f;
    private const float WalkingSpeed = 1.2f;
    private const float TapeLength = 11;
    private const float TapeHeight = 0.95f;
    private const float StripeLength = 0.5f;
    private const float DistanceToTape = 1.2f;

    private static readonly float[] Distances = { 11, 14, 17, 21 };
    private static readonly float[] Directions = { 225, 135, 180, 250, 110, 270, 90, 315, 45, 0 };

    private readonly List<(FigureModel Figure, Vector3 Place)> _people = new();
    private Incident _incident;
    private Node3D _tape;
    private float _offset = -StepsInFront;

    public static Onlookers Create(Incident incident, CityLayout layout)
    {
        (Vector3 place, Vector3 away) = FindPlace(incident, layout);
        var onlookers = new Onlookers
        {
            Name = "Schaulustige",
            _incident = incident,
            Visible = false,
            // +Z zeigt vom Einsatzort weg.
            Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(away.X, away.Z)), place)
        };
        for (int i = 0; i < Count; i++)
        {
            FigureModel figure = FigureModel.CreateCivilian(i);
            figure.Rotation = new Vector3(0, Mathf.Pi + (i - (Count - 1) / 2f) * 0.12f, 0);
            onlookers.AddChild(figure);
            onlookers._people.Add((figure, new Vector3((i - (Count - 1) / 2f) * Spacing, 0, i % 2 * 0.7f)));
        }

        onlookers._tape = BuildTape();
        onlookers.AddChild(onlookers._tape);
        return onlookers;
    }

    public override void _Process(double delta)
    {
        Visible = _incident.Phase == IncidentPhase.Active && (_incident.HasOnlookers || _incident.IsCordoned);
        if (!Visible)
            return;

        // Solange niemand absperrt, stehen sie im Weg. Danach gehen sie hinter das Band zurück.
        _tape.Visible = _incident.IsCordoned;
        float target = _incident.IsCordoned ? 0 : -StepsInFront;
        float before = _offset;
        _offset = Mathf.MoveToward(_offset, target, WalkingSpeed * (float)delta);
        float speed = Mathf.IsEqualApprox(before, _offset) ? 0 : WalkingSpeed;
        foreach ((FigureModel figure, Vector3 place) in _people)
        {
            figure.Position = place + Vector3.Back * _offset;
            float facing = speed > 0 ? 0 : Mathf.Pi - place.X * 0.08f;
            figure.Rotation = new Vector3(0, Mathf.LerpAngle(figure.Rotation.Y, facing, 1 - Mathf.Exp(-6 * (float)delta)), 0);
            figure.Animate(FigureActivity.Idle, speed, (float)delta);
        }
    }

    /// <summary>Sucht neben der Straße einen freien Platz mit Blick auf den Einsatzort.</summary>
    private static (Vector3 Place, Vector3 Away) FindPlace(Incident incident, CityLayout layout)
    {
        MapPoint center = incident.Entrance;
        foreach (float distance in Distances)
        {
            foreach (float direction in Directions)
            {
                Vector3 away = Vector3.Forward.Rotated(Vector3.Down, Mathf.DegToRad(direction));
                Vector3 place = center.ToWorld() + away * distance;
                Vector3 along = away.Cross(Vector3.Up);
                IEnumerable<Vector3> spots = new[] { -0.5f, -0.25f, 0, 0.25f, 0.5f }
                    .SelectMany(share => new[] { place + along * TapeLength * share, place + along * TapeLength * share - away * (StepsInFront + 1) });
                if (spots.All(spot => IsFree(incident, layout, spot.ToMap())))
                    return (place, away);
            }
        }

        Vector3 west = Vector3.Left;
        return (center.ToWorld() + west * Distances[0], west);
    }

    private static bool IsFree(Incident incident, CityLayout layout, MapPoint point) =>
        GroundPlan.IsBesideRoad(layout, point) && !GroundPlan.Contains(incident.Area, point, 1.5) && point.DistanceTo(incident.PatientPlace) > 3
        && layout.Hydrants.All(hydrant => hydrant.Position.DistanceTo(point) > 1.5);

    private static Node3D BuildTape()
    {
        var surfaces = new SurfaceBuilder();
        const float z = -DistanceToTape;
        for (int post = 0; post <= 3; post++)
        {
            var foot = new Vector3((post / 3f - 0.5f) * TapeLength, 0, z);
            surfaces.Box(CityMaterials.Anthracite, foot + Vector3.Up * 0.04f, new Vector3(0.36f, 0.08f, 0.36f));
            surfaces.Box(CityMaterials.Red, foot + Vector3.Up * 0.55f, new Vector3(0.06f, 1.1f, 0.06f));
        }

        int stripes = Mathf.RoundToInt(TapeLength / StripeLength);
        for (int i = 0; i < stripes; i++)
        {
            // Zwischen den Pfosten hängt das Band leicht durch.
            float share = (i + 0.5f) / stripes;
            float sag = 0.10f * Mathf.Abs(Mathf.Sin(share * 3 * Mathf.Pi));
            surfaces.Box(i % 2 == 0 ? CityMaterials.Red : CityMaterials.White,
                new Vector3((share - 0.5f) * TapeLength, TapeHeight - sag, z), new Vector3(StripeLength, 0.08f, 0.012f));
        }

        MeshInstance3D tape = surfaces.Build(Tape);
        tape.Visible = false;
        return tape;
    }
}
