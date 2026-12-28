using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Orders;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Vehicles
{
    /// <summary>Lage eines Fahrzeugs. Richtung in Grad, 0 ist Norden, 90 ist Osten.</summary>
    public readonly struct VehiclePose
    {
        public VehiclePose(MapPoint position, double headingDegrees)
        {
            Position = position;
            HeadingDegrees = headingDegrees;
        }

        public MapPoint Position { get; }

        public double HeadingDegrees { get; }

        /// <summary>Punkt relativ zum Fahrzeug, in Metern nach vorn und nach rechts.</summary>
        public MapPoint Local(double forward, double right)
        {
            double radians = HeadingDegrees * Math.PI / 180;
            double sin = Math.Sin(radians);
            double cos = Math.Cos(radians);
            return new MapPoint(
                Position.X + sin * forward + cos * right,
                Position.Z + cos * forward - sin * right);
        }
    }

    /// <summary>
    /// Fährt Fahrzeuge über das Straßennetz zu freien Halteplätzen, hält Abstand zu Vorausfahrenden und
    /// lässt an Engstellen einen nach dem anderen fahren.
    /// Unabhängig vom NavMesh der Personen.
    /// </summary>
    public sealed class RoadTraffic : IUnitNavigator
    {
        public const double MaxDistanceToRoad = 30;

        /// <summary>So weit weg darf ein Fahrzeug halten, wenn am Ziel schon andere stehen.</summary>
        private const double MaxDistanceWhenCrowded = 75;

        private const double StationRadius = 8;

        /// <summary>Stellplätze anderer Wachen bleiben frei.</summary>
        private const double StationSize = 30;

        internal const double Acceleration = 3;
        private const double TurnDegreesPerSecond = 80;

        /// <summary>Kürzere Fahrzeuge folgen einer Kurve schneller, sonst rutscht ein Streifenwagen quer um die Ecke.</summary>
        private const double LengthForTurnRate = 8;
        private const double SpotSpacing = 2;
        private const double CrossingClearance = 14;
        private const double DrivewayClearance = 9;
        private const double GapBetweenVehicles = 3;
        private const double SideBySideDistance = 4;

        /// <summary>So lange lässt ein Fahrzeug am Stellplatz den Nachbarn erst hinaus- oder hineinfahren.</summary>
        private const double YardClearance = 16;

        /// <summary>Aus der Halle ist der Weg zur Straße länger, bis dahin muss der Nachbar an der Ausfahrt vorbei sein.</summary>
        private const double HallClearance = 28;

        /// <summary>Lücke zwischen parkenden Fahrzeugen, groß genug zum Vorbeifahren und Einscheren.</summary>
        private const double ParkingGap = 14;
        private const double LookAheadMeters = 45;
        private const double PullOverMeters = 45;

        /// <summary>Umweg um den Block, der sich gegenüber dem Wenden in drei Zügen noch lohnt.</summary>
        private const double TurnPenalty = 70;
        private const double TurnClearance = 13;
        private const double LaneWidth = 3.5;

        /// <summary>So weit um das Ziel kommt eine Straße zum Abbiegen infrage.</summary>
        private const double RoadAccessRadius = 70;
        private const double RoadAccessSpacing = 4;
        private const double ShortestApproach = 8;

        /// <summary>Bis dahin fährt ein Fahrzeug über das Gelände, ohne erst zur Straße zurückzukehren.</summary>
        private const double LongestWayOverGround = 60;
        private const double HomeRadius = 12;
        private const double LongestCurvePart = 4;
        private const double MinMetersBeforeTurn = 12;
        private const double MaxMetersBeforeTurn = 40;

        private readonly RoadGraph _roads;
        private readonly List<RoadPosition> _spots;
        private readonly Dictionary<string, Driver> _drivers = new Dictionary<string, Driver>();

        public RoadTraffic(RoadGraph roads)
        {
            _roads = roads;
            _spots = FindSpots(roads);
        }

        public IEnumerable<Vehicle> Vehicles => _drivers.Values.Select(d => d.Vehicle);

        /// <summary>Ist das Tor vor dem Stellplatz so weit offen, dass das Fahrzeug hindurchpasst?</summary>
        public Func<string, bool> IsGateOpen { get; set; } = _ => true;

        /// <summary>Befahrbares Gelände neben den Straßen. null, wenn Fahrzeuge auf der Straße bleiben sollen.</summary>
        public OpenGround Ground { get; set; }

        /// <summary>Fährt das Fahrzeug mit Sondersignal und hat deshalb Vorfahrt?</summary>
        public Func<string, bool> HasPriority { get; set; } = _ => false;

        /// <param name="inHall">Der Stellplatz liegt in einer Fahrzeughalle hinter einem Tor.</param>
        public void Add(Vehicle vehicle, string roadNodeId, double headingDegrees, bool inHall = false)
        {
            var pose = new VehiclePose(_roads.PositionOf(roadNodeId), headingDegrees);
            RoadSegment segment = _roads.NearestTo(pose.Position).Segment;
            bool longExit = segment.IsDriveway && _roads.LengthOf(segment) > YardClearance;
            _drivers.Add(vehicle.Id, new Driver(vehicle, pose, segment.IsDriveway, inHall, longExit));
        }

        public Vehicle VehicleOf(string vehicleId) => _drivers[vehicleId].Vehicle;

        public VehiclePose PoseOf(string vehicleId) => _drivers[vehicleId].Pose;

        /// <summary>Lage vor dem letzten Schritt, zum Glätten der Darstellung.</summary>
        public VehiclePose PreviousPoseOf(string vehicleId) => _drivers[vehicleId].PreviousPose;

        public MapPoint PositionOfNode(string roadNodeId) => _roads.PositionOf(roadNodeId);

        public bool IsMoving(string vehicleId) => _drivers[vehicleId].IsMoving;

        /// <summary>Stellplatz des Fahrzeugs an seiner Wache.</summary>
        public MapPoint HomeOf(string vehicleId) => _drivers[vehicleId].Home;

        /// <summary>Steht das Fahrzeug an seiner Wache, auch auf dem Stellplatz daneben?</summary>
        public bool IsAtStation(string vehicleId)
        {
            Driver driver = _drivers[vehicleId];
            return !driver.IsMoving && driver.Pose.Position.DistanceTo(driver.Home) < StationRadius;
        }

        /// <summary>Steht das Fahrzeug auf seinem Stellplatz in der Halle? Auch, wenn es dort noch auf das Tor wartet.</summary>
        public bool IsInHall(string vehicleId)
        {
            Driver driver = _drivers[vehicleId];
            return driver.HomeInHall && driver.Speed == 0 && driver.Pose.Position.DistanceTo(driver.Home) < 1;
        }

        /// <summary>Noch zu fahrende Wegpunkte.</summary>
        public IEnumerable<MapPoint> RemainingPath(string vehicleId)
        {
            Driver driver = _drivers[vehicleId];
            return driver.Path.Skip(driver.NextPoint).Select(p => p.Position);
        }

        public MovementState StateOf(string vehicleId) => _drivers[vehicleId].State;

        /// <summary>Gibt es nahe dem Ziel einen freien Halteplatz?</summary>
        public bool CanReach(string vehicleId, MapPoint target) =>
            FindSpot(_drivers[vehicleId], target, _ => true) != null || FindPlaceOnGround(_drivers[vehicleId], target).Count > 0;

        /// <summary>Steht oder fährt das Fahrzeug gerade neben der Straße im Gelände?</summary>
        public bool IsOnGround(string vehicleId) => _drivers[vehicleId].IsOnGround;

        /// <summary>Fährt zum freien Halteplatz, der dem Ziel am nächsten liegt.</summary>
        public bool TryMove(string vehicleId, MapPoint target)
        {
            Driver driver = _drivers[vehicleId];
            if (TryDriveOverGround(driver, target))
            {
                driver.State = MovementState.Moving;
                return true;
            }

            if (!(FindSpot(driver, target, _ => true) is RoadPosition spot))
            {
                driver.State = MovementState.Blocked;
                return false;
            }

            Drive(driver, spot);
            driver.State = MovementState.Moving;
            return true;
        }

        /// <summary>Beendet den Auftrag. Ein fahrendes Fahrzeug hält am nächsten freien Platz voraus.</summary>
        public void Stop(string vehicleId)
        {
            Driver driver = _drivers[vehicleId];
            driver.State = MovementState.Idle;
            if (!driver.IsMoving)
                return;
            // Im Gelände fährt es langsam genug, um sofort zu stehen.
            if (driver.IsOnGround)
            {
                driver.Goal = driver.Pose.Position;
                driver.GoalOnDriveway = false;
                driver.GoalOnGround = true;
                driver.Path = new List<DrivingPoint>();
                driver.NextPoint = 0;
                driver.Speed = 0;
                return;
            }

            double brakingDistance = driver.Speed * driver.Speed / (2 * Acceleration) + driver.Vehicle.Type.Length;
            VehiclePose start = PoseAfter(BegunManoeuvre(driver), driver.Pose);
            MapPoint ahead = start.Local(brakingDistance + PullOverMeters / 2, 0);
            RoadPosition? spot = FindSpot(driver, ahead, p =>
            {
                double forward = ForwardDistance(start, p);
                return forward > brakingDistance && forward < PullOverMeters + brakingDistance;
            });

            // Ohne freien Platz voraus rollt das Fahrzeug bis zum ursprünglichen Ziel.
            if (spot != null)
                Drive(driver, spot.Value);
        }

        public void Advance(double seconds)
        {
            foreach (Driver driver in _drivers.Values)
                driver.PreviousPose = driver.Pose;
            List<Driver> driving = _drivers.Values.Where(driver => driver.IsMoving && !MustWaitInYard(driver)).ToList();
            RightOfWay.Settle(driving, HasPriority, seconds);
            foreach (Driver driver in driving)
                Advance(driver, seconds);
        }

        private void Drive(Driver driver, RoadPosition spot)
        {
            bool leavesGround = driver.IsOnGround;
            driver.Goal = _roads.PointAt(spot);
            driver.GoalOnDriveway = spot.Segment.IsDriveway;
            driver.GoalOnGround = false;
            if (leavesGround && DriveBackToRoad(driver, spot))
                return;

            List<DrivingPoint> begun = BegunManoeuvre(driver);
            VehiclePose start = PoseAfter(begun, driver.Pose);
            IReadOnlyList<RoadLeg> legs = _roads.FindPath(PositionOnRoad(start), spot, start.HeadingDegrees, TurnPenalty);
            bool alreadyThere = !driver.IsMoving && legs.Sum(leg => leg.Length) < 1;
            driver.Path = new List<DrivingPoint>();
            if (!alreadyThere)
            {
                if (begun.Count > 0)
                    driver.Path.Add(new DrivingPoint(driver.Pose.Position, double.MaxValue, false));
                driver.Path.AddRange(begun);
                driver.Path.AddRange(DrivingPath.Build(start.Position, legs, start.HeadingDegrees, MetersBeforeTurn(driver, start)));
            }

            driver.NextPoint = Math.Min(1, driver.Path.Count);
        }

        /// <summary>Fährt neben die Straße, wenn das Ziel dort liegt und das Fahrzeug hinkommt.</summary>
        private bool TryDriveOverGround(Driver driver, MapPoint target)
        {
            IReadOnlyList<VehiclePose> places = FindPlaceOnGround(driver, target);
            if (places.Count == 0)
                return false;

            MapPoint place = places[0].Position;
            List<GroundObstacle> parked = ParkedBeside(driver);
            VehicleType type = driver.Vehicle.Type;
            List<DrivingPoint> way = null;
            if ((driver.IsOnGround || driver.Speed < 1) && !IsAtHome(driver) && driver.Pose.Position.DistanceTo(place) < LongestWayOverGround)
                way = Ground.FindWay(type, driver.Pose, place, parked);
            if (way == null && !driver.IsOnGround)
                way = WayFromRoad(driver, places, parked);
            if (way == null || way.Count == 0)
                return false;

            driver.Goal = way[way.Count - 1].Position;
            MapPoint before = way.Count > 1 ? way[way.Count - 2].Position : driver.Pose.Position;
            driver.GoalHeading = Course(before, driver.Goal);
            driver.GoalOnDriveway = false;
            driver.GoalOnGround = true;
            Follow(driver, way);
            return true;
        }

        private List<DrivingPoint> WayFromRoad(Driver driver, IReadOnlyList<VehiclePose> places, List<GroundObstacle> parked)
        {
            List<DrivingPoint> begun = BegunManoeuvre(driver);
            VehiclePose start = PoseAfter(begun, driver.Pose);
            RoadPosition here = PositionOnRoad(start);
            var accesses = new List<RoadAccess>();
            foreach (RoadPosition road in RoadsNear(places[0].Position))
            {
                IReadOnlyList<RoadLeg> route = _roads.FindPath(here, road, start.HeadingDegrees, TurnPenalty);
                if (route.Count == 0 || route[route.Count - 1].Length < ShortestApproach)
                    continue;
                double cost = route.Sum(leg => leg.Length) + (route[0].IsAgainst(start.HeadingDegrees) ? TurnPenalty : 0);
                accesses.Add(new RoadAccess(road, OnLane(road, route[route.Count - 1].HeadingDegrees), cost));
            }

            if (!(Ground.FindWayFromRoad(driver.Vehicle.Type, places, accesses, parked) is var (way, access)))
                return null;

            var points = new List<DrivingPoint>();
            if (begun.Count > 0)
                points.Add(new DrivingPoint(driver.Pose.Position, double.MaxValue, false));
            points.AddRange(begun);
            IReadOnlyList<RoadLeg> legs = _roads.FindPath(here, access.Road, start.HeadingDegrees, TurnPenalty);
            points.AddRange(DrivingPath.Build(start.Position, legs, start.HeadingDegrees, MetersBeforeTurn(driver, start), access.Pose.Position));
            points.AddRange(way);
            return points;
        }

        private bool DriveBackToRoad(Driver driver, RoadPosition spot)
        {
            var accesses = new List<RoadAccess>();
            foreach (RoadPosition road in RoadsNear(driver.Pose.Position))
            {
                foreach (double heading in HeadingsOf(road))
                {
                    IReadOnlyList<RoadLeg> route = _roads.FindPath(road, spot, heading, TurnPenalty);
                    if (route.Count > 0 && route[0].Length > ShortestApproach && !route[0].IsAgainst(heading))
                        accesses.Add(new RoadAccess(road, OnLane(road, heading), route.Sum(leg => leg.Length)));
                }
            }

            if (!(Ground.FindWayToRoad(driver.Vehicle.Type, driver.Pose, accesses, ParkedBeside(driver)) is var (way, access)))
                return false;

            double course = access.Pose.HeadingDegrees;
            way.AddRange(DrivingPath.Build(access.Pose.Position, _roads.FindPath(_roads.NearestTo(access.Pose.Position, skipDriveways: true), spot, course, TurnPenalty), course));
            Follow(driver, way);
            return true;
        }

        private static void Follow(Driver driver, List<DrivingPoint> way)
        {
            driver.Path = way;
            driver.NextPoint = 0;
        }

        private IReadOnlyList<VehiclePose> FindPlaceOnGround(Driver driver, MapPoint target) =>
            Ground == null || target.DistanceTo(driver.Home) < HomeRadius
                ? Array.Empty<VehiclePose>()
                : Ground.FindPlace(driver.Vehicle.Type, target, ParkedBeside(driver));

        private static bool IsAtHome(Driver driver) => driver.HomeOnDriveway && driver.Pose.Position.DistanceTo(driver.Home) < 1;

        private List<GroundObstacle> ParkedBeside(Driver driver) => _drivers.Values.Where(other => other != driver)
            .Where(other => !other.IsMoving || other.GoalOnGround)
            .Select(other => new GroundObstacle(
                other.IsMoving ? new VehiclePose(other.Goal, other.GoalHeading) : other.Pose, other.Vehicle.Type.Length, other.Vehicle.Type.Width)).ToList();

        private IEnumerable<RoadPosition> RoadsNear(MapPoint place)
        {
            foreach (RoadSegment segment in _roads.Segments.Where(segment => !segment.IsDriveway))
            {
                for (double at = RoadAccessSpacing / 2; at < _roads.LengthOf(segment); at += RoadAccessSpacing)
                {
                    var road = new RoadPosition(segment, at);
                    if (_roads.PointAt(road).DistanceTo(place) < RoadAccessRadius)
                        yield return road;
                }
            }
        }

        private double[] HeadingsOf(RoadPosition road)
        {
            double course = Course(_roads.PositionOf(road.Segment.FromId), _roads.PositionOf(road.Segment.ToId));
            return new[] { course, course + 180 };
        }

        private VehiclePose OnLane(RoadPosition road, double heading) =>
            new VehiclePose(new VehiclePose(_roads.PointAt(road), heading).Local(0, DrivingPath.LaneOffset), heading);

        /// <summary>
        /// Wer auf der Fahrbahn oder am Straßenrand an einer Zufahrt vorbeikommt, ist noch auf der Straße und nicht in
        /// der Zufahrt. Am Rand zählt das nur, wenn das Fahrzeug in Richtung der Straße steht.
        /// </summary>
        private RoadPosition PositionOnRoad(VehiclePose pose)
        {
            RoadPosition road = _roads.NearestTo(pose.Position, skipDriveways: true);
            double course = Course(_roads.PositionOf(road.Segment.FromId), _roads.PositionOf(road.Segment.ToId));
            bool isAligned = Math.Abs(Math.Sin((course - pose.HeadingDegrees) * Math.PI / 180)) < 0.5;
            double width = isAligned ? DrivingPath.ParkingOffset + 0.5 : LaneWidth;
            return _roads.PointAt(road).DistanceTo(pose.Position) < width ? road : _roads.NearestTo(pose.Position);
        }

        private static VehiclePose PoseAfter(List<DrivingPoint> manoeuvre, VehiclePose pose)
        {
            if (manoeuvre.Count == 0)
                return pose;
            DrivingPoint last = manoeuvre[manoeuvre.Count - 1];
            MapPoint before = manoeuvre.Count > 1 ? manoeuvre[manoeuvre.Count - 2].Position : pose.Position;
            return before.DistanceTo(last.Position) > 0.01
                ? new VehiclePose(last.Position, Course(before, last.Position) + (last.Reverse ? 180 : 0))
                : pose;
        }

        /// <summary>Eine angefangene Kurve oder Wende fährt das Fahrzeug auch bei neuem Ziel erst zu Ende.</summary>
        private static List<DrivingPoint> BegunManoeuvre(Driver driver)
        {
            // Wer schon rückwärts in die Zufahrt einbiegt, beendet nur den Bogen und fährt dann gleich wieder hinaus.
            int end = driver.Path.FindLastIndex(point => !point.Reverse);
            if (driver.NextPoint > end)
                end = driver.Path.Count;
            var begun = new List<DrivingPoint>();
            MapPoint position = driver.Pose.Position;
            foreach (DrivingPoint point in driver.Path.Take(end).Skip(driver.NextPoint))
            {
                // Die Punkte einer Kurve liegen dicht beieinander, davor und danach folgt ein längeres gerades Stück.
                if (point.SpeedLimit > DrivingPath.CornerSpeed || point.Position.DistanceTo(position) > LongestCurvePart)
                    break;
                begun.Add(point);
                position = point.Position;
            }

            return begun;
        }

        /// <summary>Sucht eine Stelle zum Wenden, an der kein anderes Fahrzeug steht. Wer schon rollt, braucht erst Platz zum Bremsen.</summary>
        private double MetersBeforeTurn(Driver driver, VehiclePose start)
        {
            RoadPosition here = PositionOnRoad(start);
            string aheadId = new[] { here.Segment.FromId, here.Segment.ToId }
                .OrderByDescending(id => ForwardDistance(start, _roads.PositionOf(id))).First();
            double room = Math.Min(MaxMetersBeforeTurn, ForwardDistance(start, _roads.PositionOf(aheadId)));
            double needed = driver.Speed < 1 ? 0 : MinMetersBeforeTurn + driver.Speed * driver.Speed / (2 * Acceleration);
            for (double meters = needed; meters <= room; meters = Math.Max(MinMetersBeforeTurn, meters + SpotSpacing))
            {
                MapPoint place = start.Local(meters, 0);
                if (_drivers.Values.All(other => other == driver || other.IsMoving || other.Pose.Position.DistanceTo(place) > TurnClearance))
                    return meters;
            }

            return needed;
        }

        /// <summary>Aus nebeneinander liegenden Toren fährt nur einer zugleich, auch wenn die Wege auseinandergehen.</summary>
        private bool MustWaitInYard(Driver driver)
        {
            if (IsInHall(driver.Vehicle.Id) && !IsGateOpen(driver.Vehicle.Id))
                return true;
            return driver.Speed == 0 && driver.HomeOnDriveway && driver.Pose.Position.DistanceTo(driver.Home) < 1
                && _drivers.Values.Any(other => other != driver && other.IsMoving && other.Speed > 0
                    && other.Pose.Position.DistanceTo(driver.Pose.Position) < (driver.HasLongExit ? HallClearance : YardClearance));
        }

        private void Advance(Driver driver, double seconds)
        {
            double allowed = Math.Min(Math.Min(AllowedSpeed(driver), SpeedBehindOthers(driver)), driver.YieldSpeed);
            driver.Speed = driver.Speed < allowed
                ? Math.Min(allowed, driver.Speed + Acceleration * seconds)
                : allowed;

            double remaining = driver.Speed * seconds;
            MapPoint position = driver.Pose.Position;
            double heading = driver.Pose.HeadingDegrees;
            while (driver.IsMoving)
            {
                DrivingPoint next = driver.Path[driver.NextPoint];
                double distance = position.DistanceTo(next.Position);
                if (distance > 0.01)
                {
                    double course = Course(position, next.Position) + (next.Reverse ? 180 : 0);
                    double turnRate = TurnDegreesPerSecond * Math.Max(1, LengthForTurnRate / driver.Vehicle.Type.Length);
                    heading = TurnTowards(heading, course, turnRate * seconds);
                }

                if (distance > remaining)
                {
                    double share = remaining / distance;
                    position = new MapPoint(
                        position.X + (next.Position.X - position.X) * share,
                        position.Z + (next.Position.Z - position.Z) * share);
                    break;
                }

                position = next.Position;
                remaining -= distance;
                driver.NextPoint++;
            }

            driver.Pose = new VehiclePose(position, heading);
            if (driver.IsMoving)
                return;

            driver.Speed = 0;
            driver.Path = new List<DrivingPoint>();
            driver.NextPoint = 0;
            if (driver.State == MovementState.Moving)
                driver.State = MovementState.Arrived;
        }

        /// <summary>Bremst rechtzeitig vor Kurven und dem Ziel, bleibt aber immer schnell genug, um anzukommen.</summary>
        private static double AllowedSpeed(Driver driver)
        {
            double allowed = driver.Vehicle.Type.MaxSpeed;
            double distance = 0;
            MapPoint from = driver.Pose.Position;
            for (int i = driver.NextPoint; i < driver.Path.Count && distance < LookAheadMeters; i++)
            {
                DrivingPoint point = driver.Path[i];
                distance += from.DistanceTo(point.Position);
                from = point.Position;
                double limit = Math.Min(point.SpeedLimit, driver.Vehicle.Type.MaxSpeed);
                allowed = Math.Min(allowed, Math.Sqrt(limit * limit + 2 * Acceleration * distance));
            }

            DrivingPoint next = driver.Path[driver.NextPoint];
            if (next.Reverse)
                allowed = Math.Min(allowed, next.SpeedLimit);

            // Beim Wenden langsam fahren, bis das Fahrzeug in Fahrtrichtung zeigt.
            double course = Course(driver.Pose.Position, next.Position) + (next.Reverse ? 180 : 0);
            if (Math.Abs(AngleBetween(driver.Pose.HeadingDegrees, course)) > 45)
                allowed = Math.Min(allowed, 2);
            return Math.Max(allowed, 0.5);
        }

        private double SpeedBehindOthers(Driver driver)
        {
            double allowed = double.MaxValue;
            foreach (Driver other in _drivers.Values)
            {
                if (other == driver || !other.IsMoving)
                    continue;
                if (!IsBehind(driver, other))
                    continue;

                double gap = ForwardDistance(driver.Pose, other.Pose.Position) - MinDistance(driver, other);
                allowed = Math.Min(allowed, Math.Sqrt(other.Speed * other.Speed + 2 * Acceleration * Math.Max(0, gap)));
                if (gap <= 0)
                    allowed = Math.Min(allowed, other.Speed * 0.8);
            }

            return allowed;
        }

        /// <summary>Folgt der Fahrer dem anderen in derselben Spur?</summary>
        internal static bool IsBehind(Driver driver, Driver other)
        {
            if (Math.Abs(AngleBetween(driver.Pose.HeadingDegrees, other.Pose.HeadingDegrees)) > 60)
                return false;

            double forward = ForwardDistance(driver.Pose, other.Pose.Position);
            double sideways = Math.Sqrt(Math.Max(0,
                Math.Pow(driver.Pose.Position.DistanceTo(other.Pose.Position), 2) - forward * forward));
            return forward > 0 && sideways <= 2;
        }

        private RoadPosition? FindSpot(Driver driver, MapPoint target, Func<MapPoint, bool> isSuitable)
        {
            RoadPosition? best = null;
            bool isRoadNear = _spots.Any(spot => _roads.PointAt(spot).DistanceTo(target) < MaxDistanceToRoad);
            double bestDistance = isRoadNear ? MaxDistanceWhenCrowded : 0;
            foreach (RoadPosition spot in _spots)
            {
                MapPoint point = _roads.PointAt(spot);
                double distance = point.DistanceTo(target);
                bool foreignBay = spot.Segment.IsDriveway && point.DistanceTo(driver.Home) > StationSize;
                if (distance >= bestDistance || foreignBay || !isSuitable(point) || IsTaken(driver, spot, point))
                    continue;

                best = spot;
                bestDistance = distance;
            }

            return best;
        }

        private bool IsTaken(Driver driver, RoadPosition spot, MapPoint point)
        {
            foreach (Driver other in _drivers.Values)
            {
                // Stellplätze in Zufahrten liegen nebeneinander, am Straßenrand stehen Fahrzeuge hintereinander.
                double needed = spot.Segment.IsDriveway || other.GoalOnDriveway || other.GoalOnGround
                    ? SideBySideDistance
                    : (driver.Vehicle.Type.Length + other.Vehicle.Type.Length) / 2 + ParkingGap;
                if (other != driver && other.Goal.DistanceTo(point) < needed)
                    return true;
            }

            return false;
        }

        private static double MinDistance(Driver a, Driver b)
        {
            return (a.Vehicle.Type.Length + b.Vehicle.Type.Length) / 2 + GapBetweenVehicles;
        }

        /// <summary>Halteplätze: überall am Straßenrand außer an Einmündungen, dazu das Ende jeder Zufahrt.</summary>
        private static List<RoadPosition> FindSpots(RoadGraph roads)
        {
            var spots = new List<RoadPosition>();
            var blocked = new List<(MapPoint Point, double Clearance)>();
            foreach (RoadSegment segment in roads.Segments)
            {
                foreach (string node in new[] { segment.FromId, segment.ToId })
                {
                    List<RoadSegment> joining = roads.Segments.Where(s => s.FromId == node || s.ToId == node).ToList();
                    if (joining.Any(s => s.IsDriveway) && joining.Count > 1)
                        blocked.Add((roads.PositionOf(node), DrivewayClearance));
                    else if (joining.Count > 2)
                        blocked.Add((roads.PositionOf(node), CrossingClearance));
                }
            }

            foreach (RoadSegment segment in roads.Segments)
            {
                double length = roads.LengthOf(segment);
                if (segment.IsDriveway)
                {
                    spots.Add(new RoadPosition(segment, length));
                    continue;
                }

                for (double at = 0; at <= length; at += SpotSpacing)
                {
                    var spot = new RoadPosition(segment, at);
                    MapPoint point = roads.PointAt(spot);
                    if (blocked.All(b => b.Point.DistanceTo(point) >= b.Clearance))
                        spots.Add(spot);
                }
            }

            return spots;
        }

        private static double ForwardDistance(VehiclePose pose, MapPoint point)
        {
            double radians = pose.HeadingDegrees * Math.PI / 180;
            return (point.X - pose.Position.X) * Math.Sin(radians) + (point.Z - pose.Position.Z) * Math.Cos(radians);
        }

        internal static double Course(MapPoint from, MapPoint to)
        {
            return Math.Atan2(to.X - from.X, to.Z - from.Z) * 180 / Math.PI;
        }

        private static double AngleBetween(double from, double to)
        {
            double angle = (to - from) % 360;
            if (angle > 180) angle -= 360;
            if (angle < -180) angle += 360;
            return angle;
        }

        private static double TurnTowards(double from, double to, double maxChange)
        {
            double heading = from + Math.Clamp(AngleBetween(from, to), -maxChange, maxChange);
            return (heading % 360 + 360) % 360;
        }

        internal sealed class Driver
        {
            public Driver(Vehicle vehicle, VehiclePose pose, bool onDriveway, bool inHall, bool longExit)
            {
                HomeInHall = inHall;
                HasLongExit = longExit;
                Vehicle = vehicle;
                Home = pose.Position;
                Pose = pose;
                PreviousPose = pose;
                Goal = pose.Position;
                GoalOnDriveway = onDriveway;
                HomeOnDriveway = onDriveway;
            }

            public Vehicle Vehicle { get; }
            public MapPoint Home { get; }
            public VehiclePose Pose { get; set; }
            public VehiclePose PreviousPose { get; set; }
            public MapPoint Goal { get; set; }
            public bool GoalOnDriveway { get; set; }
            public bool GoalOnGround { get; set; }
            public double GoalHeading { get; set; }
            public bool IsOnGround => IsMoving ? Path[NextPoint].OnGround : GoalOnGround;
            public bool HomeOnDriveway { get; }
            public bool HomeInHall { get; }
            public bool HasLongExit { get; }
            public double Speed { get; set; }

            /// <summary>Höchstens so schnell, um einem anderen Fahrzeug rechtzeitig Platz zu lassen.</summary>
            public double YieldSpeed { get; set; } = double.MaxValue;

            /// <summary>Fahrzeug, dem gerade Vorfahrt gewährt wird.</summary>
            public Driver YieldsTo { get; set; }
            public double SecondsYielding { get; set; }
            public MovementState State { get; set; }
            public List<DrivingPoint> Path { get; set; } = new List<DrivingPoint>();
            public int NextPoint { get; set; }
            public bool IsMoving => NextPoint < Path.Count;
        }
    }
}
