using System;
using System.Collections.Generic;

namespace FireCommand.Domain.World
{
    /// <summary>Art einer Straße. Sie bestimmt nur das Aussehen, gefahren wird überall gleich.</summary>
    public enum RoadKind
    {
        /// <summary>Wohnstraße mit Tempo 30 und Parkstreifen.</summary>
        Side,
        /// <summary>Hauptstraße mit Radstreifen, an großen Kreuzungen mit Ampeln.</summary>
        Main,
        /// <summary>Altstadtgasse mit Kopfsteinpflaster.</summary>
        OldTown,
        /// <summary>Fußgängerzone, für Einsatzfahrzeuge frei.</summary>
        Pedestrian,
        /// <summary>Landstraße ohne Gehweg.</summary>
        Country
    }

    /// <summary>
    /// Straßennetz aus Knoten und beidseitig befahrbaren Abschnitten. Unabhängig von der
    /// sichtbaren Geometrie und vom NavMesh der Personen.
    /// </summary>
    public sealed class RoadGraph
    {
        private static readonly IReadOnlyList<string> NoRoute = Array.Empty<string>();

        private readonly Dictionary<string, MapPoint> _nodes = new Dictionary<string, MapPoint>();
        private readonly Dictionary<string, List<string>> _neighbours = new Dictionary<string, List<string>>();
        private readonly List<RoadSegment> _segments = new List<RoadSegment>();

        private readonly Dictionary<(string, string), RoadKind> _kinds = new Dictionary<(string, string), RoadKind>();

        public IReadOnlyList<RoadSegment> Segments => _segments;

        /// <summary>Legt die Art aller Abschnitte entlang dieser Knoten fest. Sie dürfen auch erst später verbunden werden.</summary>
        public void SetKind(RoadKind kind, params string[] nodes)
        {
            for (int i = 1; i < nodes.Length; i++)
                _kinds[Pair(nodes[i - 1], nodes[i])] = kind;
        }

        public RoadKind KindOf(RoadSegment segment) =>
            _kinds.TryGetValue(Pair(segment.FromId, segment.ToId), out RoadKind kind) ? kind : RoadKind.Side;

        private static (string, string) Pair(string a, string b) => string.CompareOrdinal(a, b) < 0 ? (a, b) : (b, a);

        public bool Contains(string nodeId) => _nodes.ContainsKey(nodeId);

        public MapPoint PositionOf(string nodeId) => _nodes[nodeId];

        public void AddNode(string id, MapPoint position)
        {
            if (string.IsNullOrEmpty(id))
                throw new ArgumentException("Knoten braucht eine ID.", nameof(id));
            if (_nodes.ContainsKey(id))
                throw new ArgumentException($"Knoten '{id}' existiert bereits.", nameof(id));

            _nodes.Add(id, position);
            _neighbours.Add(id, new List<string>());
        }

        /// <summary>
        /// Geschwungene Straße durch die Punkte, in kurze gerade Stücke zerlegt. Benannte Punkte werden Knoten,
        /// an denen weitere Straßen anschließen können. Bis dorthin verläuft die Straße gerade, damit Einmündungen sauber sitzen.
        /// </summary>
        public void AddCurve(RoadKind kind, string name, params (string Id, double X, double Z)[] points)
        {
            const double step = 7;
            const double straight = 13;
            string last = null;
            int count = 0;
            for (int i = 0; i < points.Length; i++)
            {
                var from = new MapPoint(points[i].X, points[i].Z);
                if (points[i].Id != null && !Contains(points[i].Id))
                    AddNode(points[i].Id, from);
                Append(points[i].Id, from);
                if (i == points.Length - 1)
                    break;

                var to = new MapPoint(points[i + 1].X, points[i + 1].Z);
                (string _, double x, double z) = points[Math.Max(i - 1, 0)];
                (string _, double nextX, double nextZ) = points[Math.Min(i + 2, points.Length - 1)];
                int parts = Math.Max(1, (int)Math.Round(from.DistanceTo(to) / step));
                for (int part = 1; part < parts; part++)
                {
                    double t = (double)part / parts;
                    var point = new MapPoint(Spline(x, from.X, to.X, nextX, t), Spline(z, from.Z, to.Z, nextZ, t));
                    if ((points[i].Id == null || point.DistanceTo(from) >= straight) && (points[i + 1].Id == null || point.DistanceTo(to) >= straight))
                        Append(null, point);
                }
            }

            void Append(string id, MapPoint point)
            {
                if (id == null)
                    AddNode(id = $"{name}-{++count}", point);
                if (last != null)
                {
                    Connect(last, id);
                    SetKind(kind, last, id);
                }

                last = id;
            }
        }

        /// <summary>Catmull-Rom-Kurve von b nach c.</summary>
        private static double Spline(double a, double b, double c, double d, double t) =>
            0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);

        /// <param name="isDriveway">Schmale Zufahrt statt zweispuriger Straße.</param>
        public void Connect(string fromId, string toId, bool isDriveway = false)
        {
            RequireNode(fromId, nameof(fromId));
            RequireNode(toId, nameof(toId));
            if (fromId == toId)
                throw new ArgumentException("Ein Abschnitt braucht zwei verschiedene Knoten.", nameof(toId));
            if (_neighbours[fromId].Contains(toId))
                throw new ArgumentException($"'{fromId}' und '{toId}' sind bereits verbunden.", nameof(toId));

            _neighbours[fromId].Add(toId);
            _neighbours[toId].Add(fromId);
            _segments.Add(new RoadSegment(fromId, toId, isDriveway));
        }

        /// <summary>
        /// Kürzeste Strecke einschließlich Start und Ziel. Leer, wenn keine Verbindung besteht.
        /// </summary>
        /// <param name="closed">Abschnitt, der nicht befahren werden darf.</param>
        public IReadOnlyList<string> FindRoute(string fromId, string toId, RoadSegment? closed = null)
        {
            RequireNode(fromId, nameof(fromId));
            RequireNode(toId, nameof(toId));

            var distance = new Dictionary<string, double> { [fromId] = 0 };
            var previous = new Dictionary<string, string>();
            var open = new List<string> { fromId };

            while (open.Count > 0)
            {
                string current = open[0];
                foreach (string candidate in open)
                {
                    if (distance[candidate] < distance[current])
                        current = candidate;
                }

                if (current == toId)
                    return BuildRoute(previous, fromId, toId);

                open.Remove(current);
                foreach (string next in _neighbours[current])
                {
                    if (closed?.Joins(current, next) == true)
                        continue;

                    double total = distance[current] + _nodes[current].DistanceTo(_nodes[next]);
                    if (distance.TryGetValue(next, out double known) && known <= total)
                        continue;

                    distance[next] = total;
                    previous[next] = current;
                    if (!open.Contains(next))
                        open.Add(next);
                }
            }

            return NoRoute;
        }

        public double LengthOf(RoadSegment segment) => _nodes[segment.FromId].DistanceTo(_nodes[segment.ToId]);

        public MapPoint PointAt(RoadPosition position)
        {
            MapPoint from = _nodes[position.Segment.FromId];
            MapPoint to = _nodes[position.Segment.ToId];
            double share = position.Meters / LengthOf(position.Segment);
            return new MapPoint(from.X + (to.X - from.X) * share, from.Z + (to.Z - from.Z) * share);
        }

        /// <summary>Stelle im Straßennetz, die dem Punkt am nächsten liegt.</summary>
        /// <param name="skipDriveways">Zufahrten nicht beachten.</param>
        public RoadPosition NearestTo(MapPoint point, bool skipDriveways = false)
        {
            if (_segments.Count == 0)
                throw new InvalidOperationException("Das Straßennetz ist leer.");

            RoadPosition nearest = default;
            double nearestDistance = double.MaxValue;
            foreach (RoadSegment segment in _segments)
            {
                if (skipDriveways && segment.IsDriveway)
                    continue;

                MapPoint from = _nodes[segment.FromId];
                MapPoint to = _nodes[segment.ToId];
                double length = LengthOf(segment);
                double along = ((point.X - from.X) * (to.X - from.X) + (point.Z - from.Z) * (to.Z - from.Z)) / length;
                var position = new RoadPosition(segment, Math.Clamp(along, 0, length));
                double distance = PointAt(position).DistanceTo(point);
                if (distance < nearestDistance)
                {
                    nearest = position;
                    nearestDistance = distance;
                }
            }

            return nearest;
        }

        /// <summary>
        /// Kürzeste Fahrstrecke zwischen zwei Stellen, ohne unterwegs umzukehren. Zeigt das erste Teilstück gegen
        /// die Blickrichtung, muss das Fahrzeug am Start wenden. Leer, wenn keine Verbindung besteht.
        /// </summary>
        /// <param name="headingDegrees">Blickrichtung des Fahrzeugs, 0 ist Norden, 90 ist Osten.</param>
        /// <param name="turnPenalty">So viele Meter Umweg sind besser als ein Wendemanöver.</param>
        public IReadOnlyList<RoadLeg> FindPath(RoadPosition from, RoadPosition to, double headingDegrees, double turnPenalty)
        {
            MapPoint start = PointAt(from);
            MapPoint end = PointAt(to);
            List<RoadLeg> best = null;
            double bestCost = double.MaxValue;
            if (from.Segment.Equals(to.Segment))
                Consider(new List<RoadLeg> { new RoadLeg(start, end, from.Segment.IsDriveway) });

            foreach (string first in new[] { from.Segment.FromId, from.Segment.ToId })
            {
                foreach (string last in new[] { to.Segment.FromId, to.Segment.ToId })
                {
                    IReadOnlyList<string> route = FindRoute(first, last, from.Segment);
                    if (route.Count == 0)
                        continue;

                    var legs = new List<RoadLeg> { new RoadLeg(start, _nodes[first], from.Segment.IsDriveway) };
                    for (int i = 1; i < route.Count; i++)
                        legs.Add(new RoadLeg(_nodes[route[i - 1]], _nodes[route[i]], SegmentBetween(route[i - 1], route[i]).IsDriveway));
                    legs.Add(new RoadLeg(_nodes[last], end, to.Segment.IsDriveway));
                    Consider(legs);
                }
            }

            return best ?? (IReadOnlyList<RoadLeg>)Array.Empty<RoadLeg>();

            void Consider(List<RoadLeg> legs)
            {
                legs.RemoveAll(leg => leg.Length < 0.01);
                double cost = legs.Count > 0 && legs[0].IsAgainst(headingDegrees) ? turnPenalty : 0;
                for (int i = 0; i < legs.Count; i++)
                {
                    if (i > 0 && legs[i].IsAgainst(legs[i - 1].HeadingDegrees))
                        return;
                    cost += legs[i].Length;
                }

                if (cost < bestCost)
                {
                    best = legs;
                    bestCost = cost;
                }
            }
        }

        private RoadSegment SegmentBetween(string a, string b)
        {
            return _segments.Find(segment => segment.Joins(a, b));
        }

        private static IReadOnlyList<string> BuildRoute(
            Dictionary<string, string> previous, string fromId, string toId)
        {
            var route = new List<string> { toId };
            while (route[route.Count - 1] != fromId)
                route.Add(previous[route[route.Count - 1]]);
            route.Reverse();
            return route;
        }

        private void RequireNode(string id, string parameterName)
        {
            if (id == null || !_nodes.ContainsKey(id))
                throw new ArgumentException($"Unbekannter Knoten '{id}'.", parameterName);
        }
    }

    /// <summary>Gerader Straßenabschnitt zwischen zwei Knoten.</summary>
    public readonly struct RoadSegment
    {
        public RoadSegment(string fromId, string toId, bool isDriveway)
        {
            IsDriveway = isDriveway;
            FromId = fromId;
            ToId = toId;
        }

        public string FromId { get; }

        public string ToId { get; }

        public bool IsDriveway { get; }

        public bool Joins(string a, string b) => (FromId == a && ToId == b) || (FromId == b && ToId == a);
    }

    /// <summary>Stelle auf der Mittellinie eines Abschnitts, gemessen in Metern ab dessen Anfang.</summary>
    public readonly struct RoadPosition
    {
        public RoadPosition(RoadSegment segment, double meters)
        {
            Segment = segment;
            Meters = meters;
        }

        public RoadSegment Segment { get; }

        public double Meters { get; }
    }

    /// <summary>Gerades Teilstück einer Fahrstrecke in Fahrtrichtung.</summary>
    public readonly struct RoadLeg
    {
        public RoadLeg(MapPoint from, MapPoint to, bool isDriveway)
        {
            From = from;
            To = to;
            IsDriveway = isDriveway;
        }

        public MapPoint From { get; }

        public MapPoint To { get; }

        public bool IsDriveway { get; }

        public double Length => From.DistanceTo(To);

        public double HeadingDegrees => Math.Atan2(To.X - From.X, To.Z - From.Z) * 180 / Math.PI;

        /// <summary>Führt das Teilstück entgegen der Blickrichtung?</summary>
        public bool IsAgainst(double headingDegrees) => Math.Cos((HeadingDegrees - headingDegrees) * Math.PI / 180) < -0.5;
    }
}
