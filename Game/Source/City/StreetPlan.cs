using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>
/// Straßennetz für die Darstellung: durchgehende Straßenzüge zwischen Kreuzungen und die Kreuzungen selbst.
/// Gerechnet wird auf der Karte, X nach Osten und Y nach Norden.
/// </summary>
public sealed class StreetPlan
{
    /// <summary>Straßen am Kartenrand laufen sichtbar so weit weiter.</summary>
    private const float Extension = 260;

    /// <summary>Ab diesem Knick gilt ein Knoten als Ecke mit runder Bordsteinkante.</summary>
    private const float CornerAngle = 25;

    private readonly CityLayout _layout;
    private readonly Dictionary<string, List<RoadSegment>> _joining = new();

    public StreetPlan(CityLayout layout)
    {
        _layout = layout;
        foreach (RoadSegment segment in layout.Roads.Segments.Where(segment => !segment.IsDriveway))
        {
            foreach (string node in new[] { segment.FromId, segment.ToId })
            {
                if (!_joining.TryGetValue(node, out List<RoadSegment> list))
                    _joining.Add(node, list = new List<RoadSegment>());
                list.Add(segment);
            }
        }

        FindStreets();
        foreach (string node in _joining.Keys.Where(IsJunction))
            Junctions.Add(JunctionAt(node));
        foreach (Street street in Streets)
        {
            street.Begin = CutOf(street.FromId, street.Points[0], street.Points[1]);
            street.End = street.Length - CutOf(street.ToId, street.Points[^1], street.Points[^2]);
        }
    }

    public List<Street> Streets { get; } = new();
    public List<Junction> Junctions { get; } = new();

    /// <summary>Sackgassen enden in einem runden Wendeplatz.</summary>
    public IEnumerable<Vector2> DeadEnds => _joining.Where(entry => entry.Value.Count == 1 && !IsMapExit(entry.Key)).Select(entry => At(entry.Key));

    /// <summary>Straßenenden am Kartenrand samt Richtung nach außen.</summary>
    public IEnumerable<(Vector2 End, Vector2 Outward)> MapExits => _joining.Where(entry => entry.Value.Count == 1 && IsMapExit(entry.Key))
        .Select(entry => (At(entry.Key), (At(entry.Key) - At(OtherEnd(entry.Value[0], entry.Key))).Normalized()));

    private static string OtherEnd(RoadSegment segment, string node) => segment.FromId == node ? segment.ToId : segment.FromId;

    private Vector2 At(string node)
    {
        MapPoint point = _layout.Roads.PositionOf(node);
        return new Vector2((float)point.X, (float)point.Z);
    }

    private bool IsMapExit(string node) => !GroundPlan.Contains(_layout.Area, _layout.Roads.PositionOf(node), -12);

    private bool IsJunction(string node)
    {
        List<RoadSegment> joining = _joining[node];
        if (joining.Count != 2)
            return joining.Count > 2;
        Vector2 a = At(node) - At(OtherEnd(joining[0], node));
        Vector2 b = At(OtherEnd(joining[1], node)) - At(node);
        return Mathf.Abs(a.AngleTo(b)) > Mathf.DegToRad(CornerAngle);
    }

    private bool IsEnd(string node) => IsJunction(node) || _joining[node].Count == 1
        || _layout.Roads.KindOf(_joining[node][0]) != _layout.Roads.KindOf(_joining[node][1]);

    private void FindStreets()
    {
        var seen = new HashSet<RoadSegment>();
        // Ringe ohne Kreuzung kommen in dieser Stadt nicht vor.
        foreach (string start in _joining.Keys.Where(IsEnd))
        {
            foreach (RoadSegment first in _joining[start])
            {
                if (!seen.Add(first))
                    continue;

                var nodes = new List<string> { start };
                RoadSegment segment = first;
                string node = OtherEnd(first, start);
                while (!IsEnd(node))
                {
                    nodes.Add(node);
                    segment = _joining[node].First(next => !next.Equals(segment));
                    seen.Add(segment);
                    node = OtherEnd(segment, node);
                }

                nodes.Add(node);
                List<Vector2> points = nodes.Select(At).ToList();
                foreach (bool atStart in new[] { true, false })
                {
                    string id = atStart ? start : node;
                    if (_joining[id].Count > 1 || !IsMapExit(id))
                        continue;
                    int end = atStart ? 0 : points.Count - 1;
                    points[end] += (points[end] - points[atStart ? 1 : end - 1]).Normalized() * Extension;
                }

                Streets.Add(new Street(start, node, _layout.Roads.KindOf(first), points));
            }
        }
    }

    private Junction JunctionAt(string node)
    {
        Vector2 center = At(node);
        List<Arm> arms = _joining[node]
            .Select(segment => new Arm(_layout.Roads.KindOf(segment), (At(OtherEnd(segment, node)) - center).Normalized()))
            .OrderBy(arm => arm.Direction.Angle()).ToList();
        var junction = new Junction(node, center, arms);
        // Alle Lagen enden an derselben Stelle, sonst klafft zwischen Kreuzung und Straße eine Lücke.
        foreach (Layer layer in Enum.GetValues<Layer>())
            junction.OutlineOf(layer);
        return junction;
    }

    private float CutOf(string node, Vector2 at, Vector2 towards)
    {
        Junction junction = Junctions.Find(j => j.NodeId == node);
        return junction?.Arms.MaxBy(arm => arm.Direction.Dot((towards - at).Normalized())).Cut ?? 0;
    }

    /// <summary>Lagen einer Straße von oben nach unten.</summary>
    public enum Layer
    {
        Road,
        Curb,
        Sidewalk
    }

    /// <summary>Halbe Breite einer Lage und Halbmesser ihrer Bordsteinecken.</summary>
    public static (float Half, float Radius) SizeOf(RoadKind kind, Layer layer)
    {
        float road = kind switch
        {
            RoadKind.Side => 4.1f,
            RoadKind.Country => 4.4f,
            _ => 6
        };
        float edge = kind == RoadKind.Country ? 5.4f : 6;
        return layer switch
        {
            Layer.Road => (road, 6),
            Layer.Curb => (road + StreetBuilder.CurbWidth, 6 - StreetBuilder.CurbWidth),
            _ => (kind == RoadKind.Country ? edge : edge + GroundPlan.SidewalkWidth, 3)
        };
    }

    /// <summary>Straßenzug ohne Abzweig, in der Mitte vermessen.</summary>
    public sealed class Street
    {
        private readonly List<float> _lengths = new() { 0 };

        public Street(string fromId, string toId, RoadKind kind, List<Vector2> points)
        {
            FromId = fromId;
            ToId = toId;
            Kind = kind;
            Points = points;
            for (int i = 1; i < points.Count; i++)
                _lengths.Add(_lengths[i - 1] + points[i].DistanceTo(points[i - 1]));
            Length = _lengths[^1];
        }

        public string FromId { get; }
        public string ToId { get; }
        public RoadKind Kind { get; }
        public List<Vector2> Points { get; }
        public float Length { get; }

        /// <summary>Hier endet die Kreuzung am Anfang und beginnt die am Ende.</summary>
        public float Begin { get; set; }
        public float End { get; set; }

        /// <summary>Punkt neben der Mittellinie, positiv nach links in Laufrichtung.</summary>
        public Vector2 At(float along, float aside = 0)
        {
            (int part, float share) = PartAt(along);
            return Points[part].Lerp(Points[part + 1], share) + NormalAt(part, share) * aside;
        }

        public Vector2 DirectionAt(float along)
        {
            int part = PartAt(along).Part;
            return (Points[part + 1] - Points[part]).Normalized();
        }

        /// <summary>Stützstellen von einer Stelle zur anderen samt aller Knicke dazwischen.</summary>
        public IEnumerable<float> Steps(float from, float to) =>
            new[] { from }.Concat(_lengths.Where(at => at > from + 0.01f && at < to - 0.01f)).Append(to);

        private (int Part, float Share) PartAt(float along)
        {
            int part = 0;
            while (part < Points.Count - 2 && _lengths[part + 1] < along)
                part++;
            return (part, Mathf.Clamp((along - _lengths[part]) / (_lengths[part + 1] - _lengths[part]), 0, 1));
        }

        /// <summary>An Knicken zeigt die Senkrechte in die Winkelhalbierende, damit die Ränder durchlaufen.</summary>
        private Vector2 NormalAt(int part, float share)
        {
            Vector2 Left(int index) => (Points[index + 1] - Points[index]).Normalized().Orthogonal() * -1;
            Vector2 own = Left(part);
            Vector2? other = share < 0.0005f && part > 0 ? Left(part - 1) : share > 0.9995f && part < Points.Count - 2 ? Left(part + 1) : null;
            if (other == null)
                return own;
            Vector2 middle = (own + other.Value).Normalized();
            return middle / middle.Dot(own);
        }
    }

    public sealed class Arm
    {
        public Arm(RoadKind kind, Vector2 direction)
        {
            Kind = kind;
            Direction = direction;
        }

        public RoadKind Kind { get; }
        public Vector2 Direction { get; }
        public Vector2 Left => new(-Direction.Y, Direction.X);

        /// <summary>So weit reicht die Kreuzung in diese Straße hinein.</summary>
        public float Cut { get; set; }
    }

    /// <summary>Kreuzung, Einmündung oder Ecke.</summary>
    public sealed class Junction
    {
        private const int ArcSteps = 7;

        public Junction(string nodeId, Vector2 center, List<Arm> arms)
        {
            NodeId = nodeId;
            Center = center;
            Arms = arms;
        }

        public string NodeId { get; }
        public Vector2 Center { get; }

        /// <summary>Gegen den Uhrzeigersinn geordnet.</summary>
        public List<Arm> Arms { get; }

        /// <summary>Umriss gegen den Uhrzeigersinn, von der Mitte aus überall einsehbar.</summary>
        public List<Vector2> OutlineOf(Layer layer)
        {
            var corners = new List<(Arm From, Arm To, List<Vector2> Points)>();
            for (int i = 0; i < Arms.Count; i++)
                corners.Add((Arms[i], Arms[(i + 1) % Arms.Count], CornerBetween(Arms[i], Arms[(i + 1) % Arms.Count], layer)));

            var outline = new List<Vector2>();
            foreach ((Arm from, Arm to, List<Vector2> points) in corners)
            {
                outline.Add(Center + from.Direction * from.Cut + from.Left * SizeOf(from.Kind, layer).Half);
                outline.AddRange(points);
                outline.Add(Center + to.Direction * to.Cut - to.Left * SizeOf(to.Kind, layer).Half);
            }

            return outline;
        }

        private List<Vector2> CornerBetween(Arm from, Arm to, Layer layer)
        {
            float angle = Mathf.PosMod(from.Direction.AngleTo(to.Direction), Mathf.Tau);
            (float halfFrom, float radius) = SizeOf(from.Kind, layer);
            (float halfTo, _) = SizeOf(to.Kind, layer);
            var points = new List<Vector2>();
            if (angle < Mathf.DegToRad(168))
            {
                // Mittelpunkt des Bogens: gleich weit von beiden Straßenrändern entfernt.
                Vector2 a = from.Left;
                Vector2 b = -to.Left;
                float det = a.X * b.Y - a.Y * b.X;
                float da = halfFrom + radius;
                float db = halfTo + radius;
                var middle = new Vector2((da * b.Y - db * a.Y) / det, (a.X * db - b.X * da) / det);
                from.Cut = Mathf.Max(from.Cut, middle.Dot(from.Direction));
                to.Cut = Mathf.Max(to.Cut, middle.Dot(to.Direction));
                float start = (-a).Angle();
                float sweep = (-a).AngleTo(-b);
                for (int step = 0; step <= ArcSteps; step++)
                    points.Add(Center + middle + Vector2.FromAngle(start + sweep * step / ArcSteps) * radius);
            }
            else if (angle > Mathf.DegToRad(192))
            {
                float start = from.Left.Angle();
                float sweep = angle - Mathf.Pi;
                for (int step = 0; step <= ArcSteps; step++)
                    points.Add(Center + Vector2.FromAngle(start + sweep * step / ArcSteps) * Mathf.Lerp(halfFrom, halfTo, (float)step / ArcSteps));
            }

            return points;
        }
    }
}
