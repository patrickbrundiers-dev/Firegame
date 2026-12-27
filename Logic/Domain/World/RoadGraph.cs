using System;
using System.Collections.Generic;

namespace FireCommand.Domain.World
{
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

        public IReadOnlyList<RoadSegment> Segments => _segments;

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

        public void Connect(string fromId, string toId)
        {
            RequireNode(fromId, nameof(fromId));
            RequireNode(toId, nameof(toId));
            if (fromId == toId)
                throw new ArgumentException("Ein Abschnitt braucht zwei verschiedene Knoten.", nameof(toId));
            if (_neighbours[fromId].Contains(toId))
                throw new ArgumentException($"'{fromId}' und '{toId}' sind bereits verbunden.", nameof(toId));

            _neighbours[fromId].Add(toId);
            _neighbours[toId].Add(fromId);
            _segments.Add(new RoadSegment(fromId, toId));
        }

        /// <summary>
        /// Kürzeste Strecke einschließlich Start und Ziel. Leer, wenn keine Verbindung besteht.
        /// </summary>
        public IReadOnlyList<string> FindRoute(string fromId, string toId)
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
        public RoadSegment(string fromId, string toId)
        {
            FromId = fromId;
            ToId = toId;
        }

        public string FromId { get; }

        public string ToId { get; }
    }
}
