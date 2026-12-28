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

    private const int CountInTown = 5;
    private const int CountInCountry = 2;
    private const float Spacing = 1.05f;
    private const float RowDistance = 0.95f;
    private const float WalkingSpeed = 1.2f;
    private const float TapeHeight = 0.95f;
    private const float StripeLength = 0.5f;
    private const float DistanceToTape = 1.0f;

    /// <summary>Näher heran geht niemand, weiter weg ist nichts mehr zu sehen.</summary>
    private const float NearestPlace = 13;
    private const float FarthestPlace = 55;
    private const float BestDistance = 18;

    private const float LengthOfBay = 8;
    private const float WidthOfBay = 2.15f;

    /// <summary>Ohne Absperrung rücken sie auf dem Gehweg näher heran.</summary>
    private const float StepsCloser = 4;

    private readonly List<(FigureModel Figure, Vector3 Place)> _people = new();
    private Incident _incident;
    private Node3D _tape;
    private float _stepsInFront;
    private float _offset;

    /// <param name="parkedCars">Wo Autos am Straßenrand parken, verläuft der Gehweg hinter den Buchten.</param>
    public static Onlookers Create(Incident incident, CityLayout layout, IReadOnlyList<MapPoint> parkedCars)
    {
        var onlookers = new Onlookers { Name = "Schaulustige", _incident = incident, Visible = false };
        Stand? stand = FindStand(incident, layout, parkedCars);
        if (stand is not { } found)
        {
            // Fernab von Weg und Straße bleibt niemand stehen.
            onlookers.AddChild(onlookers._tape = new Node3D { Name = Tape, Visible = false });
            return onlookers;
        }

        // +Z zeigt vom Einsatzort weg.
        onlookers.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(found.Away.X, found.Away.Z)), found.Place);
        onlookers._stepsInFront = found.StepsCloser;
        onlookers._offset = -found.StepsCloser;
        for (int i = 0; i < found.Count; i++)
        {
            FigureModel figure = FigureModel.CreateCivilian(i);
            int row = i / found.PerRow;
            int inRow = Math.Min(found.PerRow, found.Count - row * found.PerRow);
            float x = (i % found.PerRow - (inRow - 1) / 2f) * Spacing + (row % 2) * 0.2f;
            onlookers.AddChild(figure);
            onlookers._people.Add((figure, new Vector3(x, 0, row * RowDistance + (i % 2) * 0.18f)));
        }

        onlookers._tape = BuildTape(found.TapeLength);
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
        float target = _incident.IsCordoned ? 0 : -_stepsInFront;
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

    /// <summary>Platz einer Gruppe.</summary>
    /// <param name="Away">Richtung vom Einsatzort weg, längs oder quer zur Straße.</param>
    private readonly record struct Stand(Vector3 Place, Vector3 Away, int Count, int PerRow, float TapeLength, float StepsCloser);

    /// <summary>
    /// Leute bleiben auf dem Gehweg stehen, außerorts am Straßenrand und nur einzelne. In Vorgärten, auf Feldern und auf der Fahrbahn steht niemand.
    /// </summary>
    private static Stand? FindStand(Incident incident, CityLayout layout, IReadOnlyList<MapPoint> parkedCars)
    {
        const double step = 1.5;
        Vector3 scene = incident.Area.Center.ToWorld();
        Stand? best = null;
        float lowest = float.MaxValue;
        foreach (RoadSegment segment in layout.Roads.Segments.Where(segment => !segment.IsDriveway))
        {
            RoadKind kind = layout.Roads.KindOf(segment);
            bool isCountry = kind == RoadKind.Country;
            float curb = StreetPlan.SizeOf(kind, StreetPlan.Layer.Curb).Half;
            float edge = StreetPlan.SizeOf(kind, StreetPlan.Layer.Sidewalk).Half;
            Vector3 from = layout.Roads.PositionOf(segment.FromId).ToWorld();
            Vector3 way = layout.Roads.PositionOf(segment.ToId).ToWorld() - from;
            Vector3 along = way.Normalized();
            Vector3 left = Vector3.Up.Cross(along);
            for (double meters = step; meters < way.Length() - step; meters += step)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 outward = left * side;
                    // Zwischen Bordstein und Gehweg können Parkbuchten liegen.
                    float walkway = isCountry ? edge - curb : GroundPlan.SidewalkWidth;
                    Vector3 middle = from + along * (float)meters + outward * (edge - walkway / 2);
                    float distance = DistanceTo(incident.Area, middle.ToMap());
                    if (distance is < NearestPlace or > FarthestPlace)
                        continue;
                    MapPoint beside = middle.ToMap();
                    if (parkedCars.Any(car => car.DistanceTo(beside) < LengthOfBay))
                        middle += outward * WidthOfBay;

                    Vector3 view = (scene - middle).Normalized();
                    bool isAcross = Mathf.Abs(view.Dot(outward)) > 0.8f;
                    // Schräg gegenüber oder längs der Straße: Die Gruppe steht quer auf dem Gehweg, das Band sperrt ihn ab.
                    Vector3 away = isAcross ? outward * -Mathf.Sign(view.Dot(outward)) : along * -Mathf.Sign(view.Dot(along));
                    var stand = isAcross
                        ? new Stand(middle, away, isCountry ? CountInCountry : CountInTown, CountInTown, CountInTown * Spacing + 1.2f, 0)
                        : new Stand(middle, away, isCountry ? CountInCountry : CountInTown, isCountry ? 1 : 2, walkway + (isCountry ? 1.2f : 0.1f), StepsCloser);
                    // Quer hinter dem Einsatzort liegt meist ein Haus dazwischen, dort sieht niemand etwas.
                    float effort = Mathf.Abs(distance - BestDistance) + (isAcross ? 6 : 0) + (view.Dot(outward) > 0 && isAcross ? 12 : 0);
                    if (effort < lowest && IsFree(incident, layout, stand))
                        (lowest, best) = (effort, stand);
                }
            }
        }

        return best;
    }

    private static float DistanceTo(MapArea area, MapPoint point)
    {
        double x = Math.Max(0, Math.Max(area.West - point.X, point.X - area.East));
        double z = Math.Max(0, Math.Max(area.South - point.Z, point.Z - area.North));
        return (float)Math.Sqrt(x * x + z * z);
    }

    /// <summary>Weder Fahrbahn, Einfahrt noch Hydrant liegen im Platz der Gruppe, auch nicht dort, wo sie ohne Absperrung steht.</summary>
    private static bool IsFree(Incident incident, CityLayout layout, Stand stand)
    {
        Vector3 across = Vector3.Up.Cross(stand.Away);
        float half = (Math.Min(stand.PerRow, stand.Count) - 1) * Spacing / 2;
        float depth = (stand.Count - 1) / stand.PerRow * RowDistance;
        return new[] { -half, half }.SelectMany(x => new[] { -stand.StepsCloser, 0, depth }.Select(z => (stand.Place + across * x + stand.Away * z).ToMap()))
            .All(spot => IsOffRoad(layout, spot) && DistanceTo(incident.Area, spot) > NearestPlace - StepsCloser && spot.DistanceTo(incident.PatientPlace) > 6
                && layout.Buildings.All(building => !GroundPlan.Contains(building.Area, spot, 0.6))
                && layout.Hydrants.All(hydrant => hydrant.Position.DistanceTo(spot) > 1.5));
    }

    internal static bool IsOffRoad(CityLayout layout, MapPoint point)
    {
        foreach (RoadSegment segment in layout.Roads.Segments)
        {
            float half = segment.IsDriveway ? (float)layout.DrivewayWidth / 2 : StreetPlan.SizeOf(layout.Roads.KindOf(segment), StreetPlan.Layer.Road).Half;
            if (GroundPlan.DistanceTo(layout, segment, point) < half + 0.15)
                return false;
        }

        return true;
    }

    private static Node3D BuildTape(float length)
    {
        var surfaces = new SurfaceBuilder();
        const float z = -DistanceToTape;
        int spans = Math.Max(1, Mathf.RoundToInt(length / 3.5f));
        for (int post = 0; post <= spans; post++)
        {
            var foot = new Vector3((post / (float)spans - 0.5f) * length, 0, z);
            surfaces.Box(CityMaterials.Anthracite, foot + Vector3.Up * 0.04f, new Vector3(0.36f, 0.08f, 0.36f));
            surfaces.Box(CityMaterials.Red, foot + Vector3.Up * 0.55f, new Vector3(0.06f, 1.1f, 0.06f));
        }

        int stripes = Mathf.RoundToInt(length / StripeLength);
        for (int i = 0; i < stripes; i++)
        {
            // Zwischen den Pfosten hängt das Band leicht durch.
            float share = (i + 0.5f) / stripes;
            float sag = 0.10f * Mathf.Abs(Mathf.Sin(share * spans * Mathf.Pi));
            surfaces.Box(i % 2 == 0 ? CityMaterials.Red : CityMaterials.White,
                new Vector3((share - 0.5f) * length, TapeHeight - sag, z), new Vector3(length / stripes, 0.08f, 0.012f));
        }

        MeshInstance3D tape = surfaces.Build(Tape);
        tape.Visible = false;
        return tape;
    }
}
