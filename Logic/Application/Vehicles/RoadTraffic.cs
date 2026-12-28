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

        /// <summary>Nur wer so nah an einen Stellplatz soll, darf dort halten.</summary>
        private const double BayReach = 8;
        private const double SecondsUntilStraight = 1;
        private const double LargestSlip = 25;

        internal const double Acceleration = 3;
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

        /// <summary>Kleinste Lücke, aus der ein Fahrzeug noch ausscheren kann.</summary>
        private const double TightParkingGap = 7;

        /// <summary>Weiter weg als hier hilft ein Fahrzeug seinem Trupp kaum noch.</summary>
        private const double FarFromTarget = 40;
        private const double LookAheadMeters = 45;
        private const double PullOverMeters = 45;

        /// <summary>Umweg um den Block, der sich gegenüber dem Wenden in drei Zügen noch lohnt.</summary>
        private const double TurnPenalty = 70;
        private const double TurnClearance = 13;
        private const double NeverTurn = 5000;
        private const double ProgressMeters = 25;
        private const double SecondsUntilDetour = 40;
        private const double DetourFromGoal = 40;

        /// <summary>Ist die Straße vor dem Ziel ganz zugestellt, bleibt das Fahrzeug nach dieser Zeit stehen, statt ewig zu rangieren.</summary>
        private const double SecondsUntilStopping = 90;
        private const double CloseEnough = 100;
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

        public IEnumerable<Vehicle> Vehicles => _drivers.Values.Where(d => !d.IsPrivate).Select(d => d.Vehicle);

        /// <summary>Autos der Freiwilligen. Sie fahren im selben Verkehr, der Spieler führt sie aber nicht.</summary>
        public IEnumerable<Vehicle> PrivateCars => _drivers.Values.Where(d => d.IsPrivate).Select(d => d.Vehicle);

        /// <summary>Ist das Tor vor dem Stellplatz so weit offen, dass das Fahrzeug hindurchpasst?</summary>
        public Func<string, bool> IsGateOpen { get; set; } = _ => true;

        /// <summary>Befahrbares Gelände neben den Straßen. null, wenn Fahrzeuge auf der Straße bleiben sollen.</summary>
        public OpenGround Ground { get; set; }

        /// <summary>Fährt das Fahrzeug mit Sondersignal und hat deshalb Vorfahrt?</summary>
        public Func<string, bool> HasPriority { get; set; } = _ => false;

        /// <summary>Höchste Geschwindigkeit, die der übrige Verkehr vor dem Fahrzeug zulässt.</summary>
        public Func<string, double> SpeedLimitOf { get; set; } = _ => double.MaxValue;

        /// <param name="inHall">Der Stellplatz liegt in einer Fahrzeughalle hinter einem Tor.</param>
        public void Add(Vehicle vehicle, string roadNodeId, double headingDegrees, bool inHall = false)
        {
            var pose = new VehiclePose(_roads.PositionOf(roadNodeId), headingDegrees);
            RoadSegment segment = _roads.NearestTo(pose.Position).Segment;
            bool longExit = segment.IsDriveway && _roads.LengthOf(segment) > YardClearance;
            _drivers.Add(vehicle.Id, new Driver(vehicle, pose, segment.IsDriveway, inHall, longExit));
        }

        public void AddPrivateCar(Vehicle car, VehiclePose home) => _drivers.Add(car.Id, new Driver(car, home, true, false, false) { IsPrivate = true });

        /// <summary>
        /// Fährt ein privates Auto zwischen seiner Einfahrt zu Hause und einem Parkplatz mit Fahrgasse.
        /// </summary>
        /// <param name="homePlace">Stellplatz zu Hause, mit Blick zur Straße.</param>
        /// <param name="entrance">Einfahrt des Parkplatzes, die Fahrgasse führt von dort geradeaus nach Süden.</param>
        /// <param name="aisle">Stelle der Fahrgasse vor dem Stellplatz auf dem Parkplatz.</param>
        /// <param name="place">Stellplatz auf dem Parkplatz.</param>
        /// <param name="isGoingHome">Vom Parkplatz nach Hause statt umgekehrt.</param>
        public void DrivePrivately(string carId, VehiclePose homePlace, MapPoint entrance, MapPoint aisle, MapPoint place, bool isGoingHome)
        {
            const double radius = 4;
            const double toRoad = 11;
            MapPoint goal = isGoingHome ? homePlace.Position : place;
            Driver car = _drivers[carId];
            MapPoint start = car.Pose.Position;
            RoadPosition home = _roads.NearestTo(homePlace.Local(toRoad, 0), skipDriveways: true);
            RoadPosition parking = _roads.NearestTo(entrance, skipDriveways: true);
            var way = new List<DrivingPoint>();
            var legs = new List<RoadLeg>();
            if (isGoingHome)
            {
                // Rückwärts aus der Parkbucht, bis das Auto in der Fahrgasse nach Norden zeigt.
                double side = Math.Sign(start.X - aisle.X);
                double lane = aisle.X + DrivingPath.LaneOffset;
                for (int step = 0; step <= 6; step++)
                {
                    double angle = Math.PI / 2 * step / 6;
                    way.Add(new DrivingPoint(new MapPoint(lane + side * radius * (1 - Math.Sin(angle)), start.Z - radius * (1 - Math.Cos(angle))), step < 6 ? 2.5 : 0.5, true));
                }

                start = way[way.Count - 1].Position;
                legs.Add(new RoadLeg(new MapPoint(aisle.X, start.Z), _roads.PointAt(parking), false));
                legs.AddRange(_roads.FindPath(parking, home, 0, TurnPenalty));
                legs.Add(new RoadLeg(_roads.PointAt(home), goal, true));
                way.AddRange(DrivingPath.Build(start, legs, 0, rearAxle: VehicleMotion.RearAxleOf(car.Vehicle.Type)));
            }
            else
            {
                legs.Add(new RoadLeg(start, _roads.PointAt(home), true));
                legs.AddRange(_roads.FindPath(home, parking, car.Pose.HeadingDegrees, TurnPenalty));
                legs.Add(new RoadLeg(_roads.PointAt(parking), aisle, false));
                legs.Add(new RoadLeg(aisle, goal, true));
                way.AddRange(DrivingPath.Build(start, legs, car.Pose.HeadingDegrees, parkForward: true, rearAxle: VehicleMotion.RearAxleOf(car.Vehicle.Type)));
            }

            car.Goal = goal;
            Follow(car, way);
            car.State = MovementState.Moving;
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

        /// <summary>Wie das Fahrzeug gerade beschleunigt, bremst und blinkt.</summary>
        public VehicleMotion MotionOf(string vehicleId) => _drivers[vehicleId].Motion;

        public MovementState StateOf(string vehicleId) => _drivers[vehicleId].State;

        /// <summary>Gibt es nahe dem Ziel einen freien Halteplatz?</summary>
        public bool CanReach(string vehicleId, MapPoint target) =>
            FindSpot(_drivers[vehicleId], target, _ => true) != null || FindPlaceOnGround(_drivers[vehicleId], target).Count > 0;

        /// <summary>Halteplatz an der Straße, zu dem das Fahrzeug bei diesem Ziel führe. null, wenn keiner frei ist.</summary>
        public MapPoint? StopNear(string vehicleId, MapPoint target) =>
            FindSpot(_drivers[vehicleId], target, _ => true) is RoadPosition spot ? _roads.PointAt(spot) : (MapPoint?)null;

        /// <summary>Steht oder fährt das Fahrzeug gerade neben der Straße im Gelände?</summary>
        public bool IsOnGround(string vehicleId) => _drivers[vehicleId].IsOnGround;

        /// <summary>Fährt zum freien Halteplatz, der dem Ziel am nächsten liegt.</summary>
        public bool TryMove(string vehicleId, MapPoint target)
        {
            Driver driver = _drivers[vehicleId];
            driver.LastProgress = driver.Pose.Position;
            driver.SecondsWithoutProgress = 0;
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
            // Steht es schon dort, ist der Auftrag sofort erledigt.
            driver.State = driver.IsMoving ? MovementState.Moving : MovementState.Arrived;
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
            Unblocking.Resolve(driving, _drivers.Values, HasPriority, seconds);
            foreach (Driver driver in driving)
                HandleStandstill(driver, seconds);
            foreach (Driver driver in driving)
                Advance(driver, seconds);
        }

        /// <summary>Kommt ein Fahrzeug lange nicht voran, hält es vor der zugestellten Stelle. Klappt das Wenden zwischen anderen Fahrzeugen nicht, fährt es geradeaus weiter und um den Block.</summary>
        private void HandleStandstill(Driver driver, double seconds)
        {
            if (driver.Pose.Position.DistanceTo(driver.LastProgress) > ProgressMeters)
            {
                driver.LastProgress = driver.Pose.Position;
                driver.SecondsWithoutProgress = 0;
            }

            driver.SecondsWithoutProgress += seconds;
            if (driver.SecondsWithoutProgress > SecondsUntilStopping && driver.State == MovementState.Moving && !driver.GoalOnDriveway && !driver.IsOnGround
                && driver.Pose.Position.DistanceTo(driver.Goal) < CloseEnough)
            {
                driver.Goal = driver.Pose.Position;
                Follow(driver, new List<DrivingPoint> { new DrivingPoint(driver.Pose.Position, DrivingPath.CornerSpeed, false) });
                driver.MetersToBack = 0;
                driver.HoldsFor = null;
                driver.SecondsWithoutProgress = 0;
                return;
            }

            bool isTimeForDetour = Math.Floor(driver.SecondsWithoutProgress / SecondsUntilDetour)
                > Math.Floor((driver.SecondsWithoutProgress - seconds) / SecondsUntilDetour);
            if (!isTimeForDetour || driver.IsPrivate || driver.IsOnGround
                || driver.Pose.Position.DistanceTo(driver.Goal) < DetourFromGoal
                || !driver.Path.Skip(driver.NextPoint).TakeWhile(point => point.Position.DistanceTo(driver.Pose.Position) < DetourFromGoal).Any(point => point.Reverse))
                return;

            RoadPosition goal = _roads.NearestTo(driver.Goal);
            IReadOnlyList<RoadLeg> legs = _roads.FindPath(PositionOnRoad(driver.Pose), goal, driver.Pose.HeadingDegrees, NeverTurn);
            if (legs.Count == 0 || legs[0].IsAgainst(driver.Pose.HeadingDegrees))
                return;
            Follow(driver, DrivingPath.Build(driver.Pose.Position, legs, driver.Pose.HeadingDegrees, rearAxle: VehicleMotion.RearAxleOf(driver.Vehicle.Type)));
            driver.MetersToBack = 0;
            driver.HoldsFor = null;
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
            driver.IsRetracing = false;
            driver.Obstacle = null;
            driver.Path = new List<DrivingPoint>();
            if (!alreadyThere)
            {
                if (begun.Count > 0)
                    driver.Path.Add(new DrivingPoint(driver.Pose.Position, double.MaxValue, false));
                driver.Path.AddRange(begun);
                driver.Path.AddRange(DrivingPath.Build(start.Position, legs, start.HeadingDegrees, MetersBeforeTurn(driver, start), rearAxle: VehicleMotion.RearAxleOf(driver.Vehicle.Type)));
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
            points.AddRange(DrivingPath.Build(start.Position, legs, start.HeadingDegrees, MetersBeforeTurn(driver, start), access.Pose.Position, rearAxle: VehicleMotion.RearAxleOf(driver.Vehicle.Type)));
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
            way.AddRange(DrivingPath.Build(access.Pose.Position, _roads.FindPath(_roads.NearestTo(access.Pose.Position, skipDriveways: true), spot, course, TurnPenalty), course, rearAxle: VehicleMotion.RearAxleOf(driver.Vehicle.Type)));
            Follow(driver, way);
            return true;
        }

        private static void Follow(Driver driver, List<DrivingPoint> way)
        {
            driver.IsRetracing = false;
            driver.Obstacle = null;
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
            return !driver.IsPrivate && driver.Speed == 0 && driver.HomeOnDriveway && driver.Pose.Position.DistanceTo(driver.Home) < 1
                && _drivers.Values.Any(other => other != driver && !other.IsPrivate && other.IsMoving && other.Speed > 0
                    && other.Pose.Position.DistanceTo(driver.Pose.Position) < (driver.HasLongExit ? HallClearance : YardClearance));
        }

        private void Advance(Driver driver, double seconds)
        {
            driver.BlockedBy = null;
            if (driver.IsBacking || driver.HoldsFor != null)
            {
                driver.Speed = 0;
                if (driver.IsBacking)
                    Unblocking.StepBack(driver, _drivers.Values, seconds);
                return;
            }

            if (driver.Obstacle != null)
                Unblocking.PassObstacle(driver, _drivers.Values);
            double allowed = Math.Min(Math.Min(AllowedSpeed(driver), SpeedBehindOthers(driver)), Math.Min(driver.YieldSpeed, SpeedLimitOf(driver.Vehicle.Id)));
            driver.Motion.Approach(allowed, driver.Vehicle.Type, Grip, seconds);
            if (driver.Motion.IsShifting(driver.Path[driver.NextPoint].Reverse, seconds))
                return;

            double remaining = driver.Speed * seconds;
            MapPoint position = driver.Pose.Position;
            double heading = driver.Pose.HeadingDegrees;
            int nextPoint = driver.NextPoint;
            DrivingPoint towards = driver.Path[nextPoint];
            while (driver.IsMoving)
            {
                DrivingPoint next = driver.Path[driver.NextPoint];
                double distance = position.DistanceTo(next.Position);
                if (distance > 0.01)
                {
                    double course = Course(position, next.Position) + (next.Reverse ? 180 : 0);
                    double rolled = Math.Min(distance, remaining);
                    heading = next.Reverse
                        ? driver.Motion.HeadingInReverse(driver, position, heading, rolled)
                        : double.IsNaN(next.Heading) || distance > VehicleMotion.ManoeuvreMeters
                            ? VehicleMotion.HeadingAfter(heading, course, rolled, driver.Vehicle.Type)
                            : VehicleMotion.HeadingTowards(heading, next.Heading, rolled, distance, driver.Vehicle.Type);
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
                // Zum Wechsel zwischen vorwärts und rückwärts steht es erst.
                if (driver.IsMoving && driver.Path[driver.NextPoint].Reverse != next.Reverse)
                    break;
            }

            var pose = new VehiclePose(position, heading);
            driver.BlockedBy = Unblocking.BlockerOf(driver, pose, _drivers.Values);
            if (driver.BlockedBy != null && driver.SecondsStanding > SecondsUntilStraight)
            {
                // Dicht an dicht schwenkt beim Einlenken das Heck ins andere Fahrzeug. Mit gerader Lenkung kommt es oft trotzdem los.
                var straight = new VehiclePose(position, driver.Pose.HeadingDegrees);
                double slip = AngleBetween(Course(driver.Pose.Position, position) + (towards.Reverse ? 180 : 0), driver.Pose.HeadingDegrees);
                if (Math.Abs(slip) < LargestSlip && Unblocking.BlockerOf(driver, straight, _drivers.Values) == null)
                {
                    pose = straight;
                    driver.BlockedBy = null;
                }
            }

            if (driver.BlockedBy != null)
            {
                driver.NextPoint = nextPoint;
                driver.Speed = 0;
                return;
            }

            VehiclePose before = driver.Pose;
            driver.Pose = pose;
            Unblocking.Remember(driver, before, towards);
            driver.Motion.Turned(AngleBetween(before.HeadingDegrees, pose.HeadingDegrees));
            driver.Motion.LookAhead(driver.Pose, driver.Path, driver.NextPoint);
            if (driver.IsMoving)
                return;

            driver.Speed = 0;
            driver.Path = new List<DrivingPoint>();
            driver.NextPoint = 0;
            if (driver.State == MovementState.Moving)
                driver.State = MovementState.Arrived;
        }

        /// <summary>Anteil der üblichen Geschwindigkeit, den die Straße zulässt. Bei Regen unter 1.</summary>
        public double Grip { get; set; } = 1;

        /// <summary>Bremst rechtzeitig vor Kurven und dem Ziel, bleibt aber immer schnell genug, um anzukommen.</summary>
        private double AllowedSpeed(Driver driver)
        {
            double allowed = driver.Vehicle.Type.MaxSpeed * Grip;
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
                allowed = Math.Min(allowed, Math.Max(next.SpeedLimit, DrivingPath.ReverseSpeed));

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

        /// <summary>Freier Platz mit bequemem Abstand. Ist dort alles voll, rücken die Fahrzeuge wie an echten Einsatzstellen dichter auf.</summary>
        private RoadPosition? FindSpot(Driver driver, MapPoint target, Func<MapPoint, bool> isSuitable)
        {
            RoadPosition? roomy = FindSpot(driver, target, isSuitable, ParkingGap);
            if (roomy is RoadPosition spot && _roads.PointAt(spot).DistanceTo(target) < FarFromTarget)
                return roomy;
            return FindSpot(driver, target, isSuitable, TightParkingGap) ?? roomy;
        }

        private RoadPosition? FindSpot(Driver driver, MapPoint target, Func<MapPoint, bool> isSuitable, double parkingGap)
        {
            RoadPosition? best = null;
            bool isRoadNear = _spots.Any(spot => _roads.PointAt(spot).DistanceTo(target) < MaxDistanceToRoad);
            double bestDistance = isRoadNear ? MaxDistanceWhenCrowded : 0;
            foreach (RoadPosition spot in _spots)
            {
                MapPoint point = _roads.PointAt(spot);
                double distance = point.DistanceTo(target);
                // Zu einem Einsatz neben der Wache hält es auf der Straße, nicht auf dem eigenen Stellplatz hinter dem Tor.
                bool wrongBay = spot.Segment.IsDriveway && (distance > BayReach || point.DistanceTo(driver.Home) > StationSize);
                if (distance >= bestDistance || wrongBay || !isSuitable(point) || IsTaken(driver, spot, point, parkingGap))
                    continue;

                best = spot;
                bestDistance = distance;
            }

            return best;
        }

        private bool IsTaken(Driver driver, RoadPosition spot, MapPoint point, double parkingGap)
        {
            foreach (Driver other in _drivers.Values)
            {
                // Stellplätze in Zufahrten liegen nebeneinander, am Straßenrand stehen Fahrzeuge hintereinander.
                double needed = spot.Segment.IsDriveway || other.GoalOnDriveway || other.GoalOnGround
                    ? SideBySideDistance
                    : (driver.Vehicle.Type.Length + other.Vehicle.Type.Length) / 2 + parkingGap;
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

        internal static double ForwardDistance(VehiclePose pose, MapPoint point)
        {
            double radians = pose.HeadingDegrees * Math.PI / 180;
            return (point.X - pose.Position.X) * Math.Sin(radians) + (point.Z - pose.Position.Z) * Math.Cos(radians);
        }

        internal static double Course(MapPoint from, MapPoint to)
        {
            return Math.Atan2(to.X - from.X, to.Z - from.Z) * 180 / Math.PI;
        }

        internal static double AngleBetween(double from, double to)
        {
            double angle = (to - from) % 360;
            if (angle > 180) angle -= 360;
            if (angle < -180) angle += 360;
            return angle;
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
            public bool IsPrivate { get; set; }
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
            /// <summary>Geschwindigkeit, Beschleunigung und Lenkung.</summary>
            public VehicleMotion Motion { get; } = new VehicleMotion();

            public double Speed
            {
                get => Motion.Speed;
                set => Motion.Set(value);
            }

            /// <summary>Höchstens so schnell, um einem anderen Fahrzeug rechtzeitig Platz zu lassen.</summary>
            public double YieldSpeed { get; set; } = double.MaxValue;

            /// <summary>Fahrzeug, dem gerade Vorfahrt gewährt wird.</summary>
            public Driver YieldsTo { get; set; }
            public double SecondsYielding { get; set; }

            /// <summary>Fahrzeug, das der letzte Schritt berührt hätte.</summary>
            public Driver BlockedBy { get; set; }

            /// <summary>Stelle, von der aus es zuletzt spürbar vorankam.</summary>
            public MapPoint LastProgress { get; set; }
            public double SecondsWithoutProgress { get; set; }

            /// <summary>Stehendes Fahrzeug im Weg, an dem es nach dem Zurücksetzen vorbei will.</summary>
            public Driver Obstacle { get; set; }
            public int TimesSwung { get; set; }

            /// <summary>Weg mit einem Bogen um ein Hindernis und der Weg, von dem er abweicht.</summary>
            public List<DrivingPoint> SwungPath { get; set; }
            public List<DrivingPoint> SwungFrom { get; set; }

            public double SecondsStanding { get; set; }

            /// <summary>Hier begann der Halt. Wer sich nur zentimeterweise bewegt, steht noch.</summary>
            public MapPoint StoodAt { get; set; }

            /// <summary>So weit setzt das Fahrzeug noch zurück, um Platz zu machen.</summary>
            public double MetersToBack { get; set; }
            /// <summary>Wo es zuletzt zum ersten Mal zurücksetzen musste.</summary>
            public MapPoint BackedAt { get; set; }

            public int TimesBacked { get; set; }
            public bool IsBacking => MetersToBack > 0;

            /// <summary>Ist es beim Zurücksetzen zwischen zwei Punkten seiner Spur?</summary>
            public bool IsRetracing { get; set; }

            /// <summary>Nach dem Zurücksetzen wartet es, bis dieses Fahrzeug vorbei ist.</summary>
            public Driver HoldsFor { get; set; }
            public double SecondsHolding { get; set; }
            public List<TrailPoint> Trail { get; } = new List<TrailPoint>();
            public MovementState State { get; set; }
            public List<DrivingPoint> Path { get; set; } = new List<DrivingPoint>();
            public int NextPoint { get; set; }
            public bool IsMoving => NextPoint < Path.Count;
        }
    }
}
