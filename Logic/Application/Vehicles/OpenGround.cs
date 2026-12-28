using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Vehicles
{
    /// <summary>Stelle, an der ein Fahrzeug von der Straße abbiegt oder auf sie zurückkehrt.</summary>
    internal readonly struct RoadAccess
    {
        public RoadAccess(RoadPosition road, VehiclePose pose, double cost)
        {
            Road = road;
            Pose = pose;
            Cost = cost;
        }

        public RoadPosition Road { get; }

        /// <summary>Lage auf der rechten Fahrspur.</summary>
        public VehiclePose Pose { get; }

        /// <summary>Meter, die auf der Straße bis hierher oder ab hier zu fahren sind.</summary>
        public double Cost { get; }
    }

    /// <summary>Rechteckiges Hindernis in beliebiger Richtung, etwa ein stehendes Fahrzeug.</summary>
    internal readonly struct GroundObstacle
    {
        public GroundObstacle(VehiclePose pose, double length, double width)
        {
            Pose = pose;
            HalfLength = length / 2;
            HalfWidth = width / 2;
        }

        private VehiclePose Pose { get; }
        private double HalfLength { get; }
        private double HalfWidth { get; }

        public double DistanceTo(MapPoint point)
        {
            double angle = Pose.HeadingDegrees * Math.PI / 180;
            double x = point.X - Pose.Position.X;
            double z = point.Z - Pose.Position.Z;
            double forward = Math.Max(0, Math.Abs(x * Math.Sin(angle) + z * Math.Cos(angle)) - HalfLength);
            double sideways = Math.Max(0, Math.Abs(x * Math.Cos(angle) - z * Math.Sin(angle)) - HalfWidth);
            return Math.Sqrt(forward * forward + sideways * sideways);
        }
    }

    /// <summary>
    /// Höfe, Wiesen und Grundstücke neben den Straßen. Sucht Fahrwege, die ein Fahrzeug mit seinem Wendekreis
    /// wirklich fahren kann, vorwärts wie rückwärts, um Gebäude, Bäume und stehende Fahrzeuge herum.
    /// </summary>
    public sealed class OpenGround
    {
        /// <summary>So weit neben der Straßenmitte beginnt das Gelände.</summary>
        internal const double DistanceFromRoad = 7;

        private const double DistanceFromDriveway = 3.5;
        private const double SideMargin = 0.35;
        private const double EdgeMargin = 3;
        private const double BucketSize = 8;
        private const double PlaceSearchRadius = 9;

        private const int Headings = 24;
        private const double TurnRadius = 7;
        private const double StepAngle = 360.0 / Headings;
        private const double ArcLength = TurnRadius * 2 * Math.PI / Headings;
        private const int MostSteps = 60000;
        private const double CostPerMeter = 1.5;
        private const double CostOfReversing = 1.5;
        private const double CostOfShifting = 6;
        private const double CostOfSteering = 0.15;
        private const double GoalRadius = 1.2;
        private const double LaneTolerance = 0.9;
        private const double AlongTolerance = 2.1;
        private const double AngleTolerance = 10;

        private const double GroundSpeed = 4;
        private const double SpeedInCurves = 3;
        private const double ReverseSpeed = 2;
        private const double ShiftSpeed = 0.5;

        private readonly CityLayout _layout;
        private readonly Dictionary<(int, int), List<MapArea>> _obstacles = new Dictionary<(int, int), List<MapArea>>();

        /// <param name="obstacles">Bäume, Laternen und andere feste Hindernisse neben den Gebäuden.</param>
        public OpenGround(CityLayout layout, IEnumerable<MapArea> obstacles)
        {
            _layout = layout;
            foreach (MapArea area in layout.Buildings.Select(building => building.Area)
                .Concat(layout.IncidentSites.Where(site => site.BuildingId == null).Select(site => site.Area))
                .Concat(layout.Hydrants.Select(hydrant => new MapArea(hydrant.Position, 0.5, 0.5)))
                .Concat(layout.Barriers).Concat(obstacles))
                Add(area);
        }

        /// <summary>Freier Stellplatz auf dem Gelände nahe dem Ziel mit allen möglichen Richtungen. Leer, wenn dort keiner ist.</summary>
        internal IReadOnlyList<VehiclePose> FindPlace(VehicleType type, MapPoint target, IReadOnlyList<GroundObstacle> parked)
        {
            if (!IsOffRoad(target, 0))
                return Array.Empty<VehiclePose>();

            for (double radius = 0; radius <= PlaceSearchRadius; radius += 1.5)
            {
                int directions = radius == 0 ? 1 : 12;
                for (int i = 0; i < directions; i++)
                {
                    double angle = 2 * Math.PI * i / directions;
                    var place = new MapPoint(target.X + Math.Cos(angle) * radius, target.Z + Math.Sin(angle) * radius);
                    List<VehiclePose> poses = Enumerable.Range(0, Headings).Select(step => new VehiclePose(place, step * StepAngle))
                        .Where(pose => IsFree(type, pose, parked, mayUseRoad: false)).ToList();
                    if (poses.Count > 0)
                        return poses;
                }
            }

            return Array.Empty<VehiclePose>();
        }

        /// <summary>Kürzester Weg über das Gelände direkt zu einem Stellplatz, null wenn keiner gefunden wird.</summary>
        internal List<DrivingPoint> FindWay(VehicleType type, VehiclePose from, MapPoint to, IReadOnlyList<GroundObstacle> parked)
        {
            Node end = Search(type, new[] { from }, parked, false,
                pose => CostPerMeter * Math.Max(0, pose.Position.DistanceTo(to) - GoalRadius),
                node => node.Pose.Position.DistanceTo(to) < GoalRadius && IsFree(type, node.Pose, parked, mayUseRoad: false));
            return end == null ? null : PointsTo(end);
        }

        /// <summary>Weg vom Gelände auf die Fahrspur einer Straße.</summary>
        internal (List<DrivingPoint> Way, RoadAccess Access)? FindWayToRoad(
            VehicleType type, VehiclePose from, IReadOnlyList<RoadAccess> roads, IReadOnlyList<GroundObstacle> parked)
        {
            Node end = SearchRoad(type, new[] { from }, roads, parked, backwards: false);
            return end == null ? ((List<DrivingPoint>, RoadAccess)?)null : (PointsTo(end), AccessAt(end, roads).Value);
        }

        /// <summary>
        /// Weg von der Straße zu einem Stellplatz. Gesucht wird vom Stellplatz aus rückwärts in der Zeit, damit die beste
        /// Stelle zum Abbiegen dabei mit herauskommt.
        /// </summary>
        internal (List<DrivingPoint> Way, RoadAccess Access)? FindWayFromRoad(
            VehicleType type, IReadOnlyList<VehiclePose> places, IReadOnlyList<RoadAccess> roads, IReadOnlyList<GroundObstacle> parked)
        {
            Node end = SearchRoad(type, places, roads, parked, backwards: true);
            if (end == null)
                return null;

            var way = new List<DrivingPoint>();
            for (Node node = end; node.Before != null; node = node.Before)
            {
                AddPoint(way, node.Middle, node.IsCurve, reverse: node.Forward);
                AddPoint(way, node.Before.Pose, node.IsCurve, reverse: node.Forward);
            }

            return (SlowForShifts(way), AccessAt(end, roads).Value);
        }

        private Node SearchRoad(
            VehicleType type, IReadOnlyList<VehiclePose> starts, IReadOnlyList<RoadAccess> roads, IReadOnlyList<GroundObstacle> parked, bool backwards)
        {
            if (roads.Count == 0)
                return null;
            return Search(type, starts, parked, backwards,
                pose => roads.Min(road => road.Cost + CostPerMeter * Math.Max(0, pose.Position.DistanceTo(road.Pose.Position) - AlongTolerance - LaneTolerance)),
                node => node.Before != null && node.Forward != backwards && AccessAt(node, roads) != null);
        }

        private static RoadAccess? AccessAt(Node node, IReadOnlyList<RoadAccess> roads)
        {
            foreach (RoadAccess road in roads)
            {
                double turn = (node.Pose.HeadingDegrees - road.Pose.HeadingDegrees) * Math.PI / 180;
                if (Math.Cos(turn) < Math.Cos(AngleTolerance * Math.PI / 180))
                    continue;

                double angle = road.Pose.HeadingDegrees * Math.PI / 180;
                double x = node.Pose.Position.X - road.Pose.Position.X;
                double z = node.Pose.Position.Z - road.Pose.Position.Z;
                if (Math.Abs(x * Math.Sin(angle) + z * Math.Cos(angle)) < AlongTolerance && Math.Abs(x * Math.Cos(angle) - z * Math.Sin(angle)) < LaneTolerance)
                    return new RoadAccess(road.Road, node.Pose, road.Cost);
            }

            return null;
        }

        /// <summary>Sucht mit den Bögen, die der Wendekreis zulässt, den billigsten Weg. Zurücksetzen und Schalten kosten mehr.</summary>
        private Node Search(
            VehicleType type, IEnumerable<VehiclePose> starts, IReadOnlyList<GroundObstacle> parked, bool backwards,
            Func<VehiclePose, double> costAhead, Func<Node, bool> isGoal)
        {
            var open = new SortedSet<Node>(Comparer<Node>.Create((a, b) => a.Estimate != b.Estimate ? a.Estimate.CompareTo(b.Estimate) : a.Number.CompareTo(b.Number)));
            var best = new Dictionary<(int, int, int), double>();
            int number = 0;
            foreach (VehiclePose start in starts)
                open.Add(new Node(start, null, default, true, false, 0, costAhead(start), number++));

            for (int step = 0; step < MostSteps && open.Count > 0; step++)
            {
                Node node = open.Min;
                open.Remove(node);
                if (isGoal(node))
                    return node;
                if (best.TryGetValue(KeyOf(node.Pose), out double known) && known < node.Cost)
                    continue;

                foreach (bool forward in new[] { true, false })
                {
                    for (int steering = -1; steering <= 1; steering++)
                    {
                        VehiclePose middle = Move(type, node.Pose, forward, steering, 0.5);
                        VehiclePose end = Move(type, node.Pose, forward, steering, 1);
                        double cost = node.Cost + ArcLength * (forward != backwards ? CostPerMeter : CostPerMeter * CostOfReversing)
                            + (node.Before != null && node.Forward != forward ? CostOfShifting : 0) + (steering != 0 ? CostOfSteering : 0);
                        (int, int, int) key = KeyOf(end);
                        if ((best.TryGetValue(key, out double other) && other <= cost) || !IsFree(type, end, parked, mayUseRoad: true))
                            continue;

                        best[key] = cost;
                        open.Add(new Node(end, node, middle, forward, steering != 0, cost, cost + costAhead(end), number++));
                    }
                }
            }

            return null;
        }

        /// <summary>Die Hinterachse rollt auf dem Bogen, die Front schwenkt weiter aus. So passt der Weg zum gefahrenen Platzbedarf.</summary>
        private static VehiclePose Move(VehicleType type, VehiclePose pose, bool forward, int steering, double share)
        {
            double distance = (forward ? 1 : -1) * ArcLength * share;
            if (steering == 0)
                return new VehiclePose(pose.Local(distance, 0), pose.HeadingDegrees);

            double turn = distance / TurnRadius;
            double axle = VehicleMotion.RearAxleOf(type);
            MapPoint rear = pose.Local(TurnRadius * Math.Sin(turn) - axle, steering * TurnRadius * (1 - Math.Cos(turn)));
            double heading = pose.HeadingDegrees + steering * turn * 180 / Math.PI;
            return new VehiclePose(new VehiclePose(rear, heading).Local(axle, 0), heading);
        }

        private static (int, int, int) KeyOf(VehiclePose pose) => (
            (int)Math.Round(pose.Position.X), (int)Math.Round(pose.Position.Z),
            (((int)Math.Round(pose.HeadingDegrees / StepAngle) % Headings) + Headings) % Headings);

        private static List<DrivingPoint> PointsTo(Node end)
        {
            var nodes = new List<Node>();
            for (Node node = end; node.Before != null; node = node.Before)
                nodes.Add(node);
            nodes.Reverse();
            var way = new List<DrivingPoint>();
            foreach (Node node in nodes)
            {
                AddPoint(way, node.Middle, node.IsCurve, reverse: !node.Forward);
                AddPoint(way, node.Pose, node.IsCurve, reverse: !node.Forward);
            }

            return SlowForShifts(way);
        }

        private static void AddPoint(List<DrivingPoint> way, VehiclePose place, bool isCurve, bool reverse) =>
            way.Add(new DrivingPoint(place.Position, reverse ? ReverseSpeed : isCurve ? SpeedInCurves : GroundSpeed, reverse, onGround: true, heading: place.HeadingDegrees));

        /// <summary>Zum Schalten zwischen vorwärts und rückwärts hält das Fahrzeug fast an.</summary>
        private static List<DrivingPoint> SlowForShifts(List<DrivingPoint> way)
        {
            for (int i = 0; i + 1 < way.Count; i++)
            {
                if (way[i].Reverse != way[i + 1].Reverse)
                    way[i] = new DrivingPoint(way[i].Position, ShiftSpeed, way[i].Reverse, onGround: true, heading: way[i].Heading);
            }

            return way;
        }

        /// <summary>Liegt der Punkt neben Straßen und Stellplätzen und innerhalb der Karte?</summary>
        private bool IsOffRoad(MapPoint point, double radius)
        {
            MapArea area = _layout.Area;
            if (point.X < area.West + EdgeMargin || point.X > area.East - EdgeMargin || point.Z < area.South + EdgeMargin || point.Z > area.North - EdgeMargin)
                return false;
            return _layout.Roads.Segments.All(segment =>
                DistanceTo(segment, point) > (segment.IsDriveway ? DistanceFromDriveway : radius > 0 ? _layout.RoadWidth / 2 + radius : DistanceFromRoad));
        }

        private double DistanceTo(RoadSegment segment, MapPoint point)
        {
            MapPoint from = _layout.Roads.PositionOf(segment.FromId);
            MapPoint to = _layout.Roads.PositionOf(segment.ToId);
            double length = from.DistanceTo(to);
            double along = Math.Clamp(((point.X - from.X) * (to.X - from.X) + (point.Z - from.Z) * (to.Z - from.Z)) / length, 0, length);
            return point.DistanceTo(new MapPoint(from.X + (to.X - from.X) * along / length, from.Z + (to.Z - from.Z) * along / length));
        }

        /// <summary>Passt das Fahrzeug so hin? Sein Grundriss ist mit Kreisen entlang der Längsachse abgedeckt.</summary>
        private bool IsFree(VehicleType type, VehiclePose pose, IReadOnlyList<GroundObstacle> parked, bool mayUseRoad)
        {
            int circles = (int)Math.Ceiling(type.Length / 2);
            double part = type.Length / circles;
            double radius = Math.Sqrt(type.Width * type.Width + part * part) / 2 + SideMargin;
            for (int i = 0; i < circles; i++)
            {
                MapPoint point = pose.Local((i + 0.5) * part - type.Length / 2, 0);
                if (IsBlocked(point, radius) || (!mayUseRoad && !IsOffRoad(point, radius)))
                    return false;
                foreach (GroundObstacle obstacle in parked)
                {
                    if (obstacle.DistanceTo(point) < radius)
                        return false;
                }
            }

            return true;
        }

        private bool IsBlocked(MapPoint point, double radius)
        {
            if (!_obstacles.TryGetValue(((int)Math.Floor(point.X / BucketSize), (int)Math.Floor(point.Z / BucketSize)), out List<MapArea> near))
                return false;
            foreach (MapArea area in near)
            {
                double x = Math.Max(0, Math.Abs(point.X - area.Center.X) - area.Width / 2);
                double z = Math.Max(0, Math.Abs(point.Z - area.Center.Z) - area.Depth / 2);
                if (x * x + z * z < radius * radius)
                    return true;
            }

            return false;
        }

        private void Add(MapArea area)
        {
            const double reach = 3;
            for (int x = (int)Math.Floor((area.West - reach) / BucketSize); x <= Math.Floor((area.East + reach) / BucketSize); x++)
            {
                for (int z = (int)Math.Floor((area.South - reach) / BucketSize); z <= Math.Floor((area.North + reach) / BucketSize); z++)
                {
                    if (!_obstacles.TryGetValue((x, z), out List<MapArea> near))
                        _obstacles.Add((x, z), near = new List<MapArea>());
                    near.Add(area);
                }
            }
        }

        private sealed class Node
        {
            public Node(VehiclePose pose, Node before, VehiclePose middle, bool forward, bool isCurve, double cost, double estimate, int number)
            {
                Pose = pose;
                Before = before;
                Middle = middle;
                Forward = forward;
                IsCurve = isCurve;
                Cost = cost;
                Estimate = estimate;
                Number = number;
            }

            public VehiclePose Pose { get; }
            public Node Before { get; }
            public VehiclePose Middle { get; }
            public bool Forward { get; }
            public bool IsCurve { get; }
            public double Cost { get; }
            public double Estimate { get; }
            public int Number { get; }
        }
    }
}
