using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Core;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Vehicles
{
    /// <summary>
    /// Autos der Anwohner. Sie fahren endlos durch die Stadt, halten Abstand, warten an Kreuzungen und Ampeln, machen
    /// Einsatzfahrzeugen Platz und stauen sich vor einer Einsatzstelle. Sie weichen immer aus, blockieren also nie einen Einsatz.
    /// </summary>
    public sealed class CivilTraffic
    {
        /// <summary>So weit um eine Einsatzstelle fährt kein Auto mehr hinein.</summary>
        public const double ClosedRadius = 70;

        private const double LaneOffset = DrivingPath.LaneOffset;

        /// <summary>So weit rückt ein Auto zur Seite. Ein Löschfahrzeug passt dann in der eigenen Spur vorbei.</summary>
        private const double SideStep = 2.8;
        private const double SideStepPerMeter = 0.45;
        private const double SideStepSpeed = 3;
        private const double Braking = 3;
        private const double HardestBraking = 5;
        private const double SampleMeters = 2;
        private const double Margin = 0.35;
        private const double StandingGap = 2.5;
        private const double PathAhead = 130;
        private const double StopLine = 14;
        private const double AskAt = 22;
        private const double JunctionSize = 11;
        private const double SirenRange = 60;
        private const double EmergencyPath = 45;
        private const double SecondsAfterSiren = 2;
        private const double SecondsUntilMakingWay = 3;

        /// <summary>Danach fährt ein Einsatzfahrzeug weiter, auch wenn das Auto davor noch nicht weg ist.</summary>
        private const double MostSecondsBlocked = 8;
        private const double PersonRadius = 1.3;

        /// <summary>Steckt ein Auto so lange fest, ohne dass eine Ampel oder Sperrung der Grund ist, fährt es anderswo weiter.</summary>
        private const double SecondsUntilRelocated = 60;

        private const double MostSecondsTouching = 1.5;

        private static readonly VehicleType CarType = new VehicleType("PKW", seats: 5, maxSpeed: 17, length: 4.4, width: 1.8);

        private readonly RoadGraph _roads;
        private readonly RoadTraffic _traffic;
        private readonly SeededRandom _random;
        private readonly Dictionary<string, List<string>> _network = new Dictionary<string, List<string>>();
        private readonly HashSet<string> _junctions = new HashSet<string>();
        private readonly Dictionary<string, Car> _holders = new Dictionary<string, Car>();
        private readonly List<Car> _cars = new List<Car>();
        private readonly List<Emergency> _emergencies = new List<Emergency>();
        private readonly Dictionary<string, double> _blockedSeconds = new Dictionary<string, double>();
        private readonly List<StopLine> _holds = new List<StopLine>();
        private readonly List<MapPoint> _closed = new List<MapPoint>();

        /// <param name="count">So viele Autos sind unterwegs.</param>
        public CivilTraffic(RoadGraph roads, RoadTraffic traffic, int count, ulong seed)
        {
            _roads = roads;
            _traffic = traffic;
            _random = new SeededRandom(seed);
            BuildNetwork();
            for (int i = 0; i < count && _network.Count > 0; i++)
            {
                var car = new Car(i);
                if (Place(car))
                    _cars.Add(car);
            }
        }

        public int Count => _cars.Count;

        /// <summary>Darf ein Auto mit dieser Fahrtrichtung in die Kreuzung einfahren? Hier schließen Ampeln an.</summary>
        public Func<string, double, bool> MayEnter { get; set; } = (node, heading) => true;

        /// <summary>Personen, vor denen Autos anhalten, wenn sie auf der Fahrbahn stehen.</summary>
        public Func<IEnumerable<MapPoint>> People { get; set; } = () => Enumerable.Empty<MapPoint>();

        /// <summary>Haltlinien, vor denen Autos gerade warten müssen, etwa an der Ampel vor einer Wache.</summary>
        public Func<IEnumerable<StopLine>> Holds { get; set; } = () => Enumerable.Empty<StopLine>();

        public VehiclePose PoseOf(int car) => _cars[car].Pose;

        public VehiclePose PreviousPoseOf(int car) => _cars[car].PreviousPose;

        public VehicleMotion MotionOf(int car) => _cars[car].Motion;

        /// <summary>Macht das Auto gerade einem Einsatzfahrzeug Platz?</summary>
        public bool IsMakingWay(int car) => _cars[car].SecondsMakingWay > 0;

        /// <summary>Steht das Auto vor einer gesperrten Einsatzstelle?</summary>
        public bool IsQueuing(int car) => _cars[car].IsQueuing;

        /// <summary>Sperrt die Umgebung dieser Einsatzstellen. Autos, die schon darin sind, fahren anderswo weiter.</summary>
        public void Close(IReadOnlyList<MapPoint> sites)
        {
            List<MapPoint> added = sites.Where(site => !_closed.Contains(site)).ToList();
            if (added.Count == 0 && sites.Count == _closed.Count)
                return;
            _closed.Clear();
            _closed.AddRange(sites);
            foreach (Car car in _cars.Where(car => added.Any(site => site.DistanceTo(car.Pose.Position) < ClosedRadius)))
                Place(car);
        }

        /// <summary>So schnell darf ein Einsatzfahrzeug hinter den Autos in seiner Spur höchstens fahren.</summary>
        public double SpeedBehindCars(string vehicleId)
        {
            VehiclePose pose = _traffic.PoseOf(vehicleId);
            if (_blockedSeconds.TryGetValue(vehicleId, out double blocked) && blocked > MostSecondsBlocked)
                return double.MaxValue;

            double allowed = double.MaxValue;
            double length = _traffic.VehicleOf(vehicleId).Type.Length;
            foreach (Car car in _cars)
            {
                if (!IsInLaneAhead(pose, length, car, out double gap))
                    continue;
                allowed = Math.Min(allowed, Math.Sqrt(car.Motion.Speed * car.Motion.Speed + 2 * Braking * Math.Max(0, gap - StandingGap)));
            }

            // Ein Auto, das noch quer in der Kreuzung steht, lässt es erst heraus.
            Emergency emergency = _emergencies.Find(e => e.Id == vehicleId);
            if (emergency == null || !emergency.IsMoving)
                return allowed;
            double meters = MetersToCarInJunction(emergency);
            return meters < double.MaxValue ? Math.Min(allowed, Math.Sqrt(2 * Braking * Math.Max(0, meters - StandingGap))) : allowed;
        }

        /// <summary>So weit ist es auf dem Weg des Einsatzfahrzeugs bis zu einem Auto, das in einer Kreuzung steht.</summary>
        private double MetersToCarInJunction(Emergency emergency)
        {
            double closest = double.MaxValue;
            foreach (Car car in _cars.Where(car => car.HasEntered))
            {
                double meters = 0;
                for (int i = 1; i < emergency.Ahead.Count; i++)
                {
                    meters += emergency.Ahead[i].Position.DistanceTo(emergency.Ahead[i - 1].Position);
                    if (!RightOfWay.Overlap(CarType, car.Pose, emergency.Type, emergency.Ahead[i], Margin))
                        continue;
                    closest = Math.Min(closest, meters);
                    break;
                }
            }

            return closest;
        }

        public void Advance(double seconds)
        {
            foreach (Car car in _cars)
                car.PreviousPose = car.Pose;
            LookAtEmergencies(seconds);
            List<MapPoint> people = People().ToList();
            _holds.Clear();
            _holds.AddRange(Holds());
            foreach (Car car in _cars)
                Drive(car, people, seconds);
        }

        private bool IsInLaneAhead(VehiclePose pose, double length, Car car, out double gap)
        {
            double angle = pose.HeadingDegrees * Math.PI / 180;
            double x = car.Pose.Position.X - pose.Position.X;
            double z = car.Pose.Position.Z - pose.Position.Z;
            double forward = x * Math.Sin(angle) + z * Math.Cos(angle);
            double sideways = Math.Abs(x * Math.Cos(angle) - z * Math.Sin(angle));
            gap = forward - (length + CarType.Length) / 2;
            return forward > 0 && forward < 45 && sideways < 2.2 && Math.Cos(angle - car.Pose.HeadingDegrees * Math.PI / 180) > 0.5;
        }

        /// <summary>Merkt sich einmal je Schritt, wohin die Einsatzfahrzeuge als Nächstes fahren.</summary>
        private void LookAtEmergencies(double seconds)
        {
            _emergencies.Clear();
            foreach (Vehicle vehicle in _traffic.Vehicles.Concat(_traffic.PrivateCars))
            {
                VehiclePose pose = _traffic.PoseOf(vehicle.Id);
                if (_cars.All(car => car.Pose.Position.DistanceTo(pose.Position) > EmergencyPath + 40))
                    continue;

                bool isMoving = _traffic.IsMoving(vehicle.Id);
                var emergency = new Emergency(vehicle.Id, vehicle.Type, pose, _traffic.MotionOf(vehicle.Id).Speed, isMoving && _traffic.HasPriority(vehicle.Id), isMoving);
                emergency.Ahead.Add(pose);
                if (isMoving)
                {
                    double driven = 0;
                    MapPoint from = pose.Position;
                    foreach (MapPoint point in _traffic.RemainingPath(vehicle.Id))
                    {
                        double length = from.DistanceTo(point);
                        if (length < 0.05)
                            continue;
                        double heading = RoadTraffic.Course(from, point);
                        for (double at = Math.Min(SampleMeters, length); ; at = Math.Min(at + SampleMeters, length))
                        {
                            emergency.Ahead.Add(new VehiclePose(Between(from, point, at / length), heading));
                            if (at >= length || driven + at > EmergencyPath)
                                break;
                        }

                        driven += length;
                        from = point;
                        if (driven > EmergencyPath)
                            break;
                    }
                }

                // Auch ein Auto quer in der Kreuzung hält auf. Warten beide aufeinander, fährt nach einer Weile das Einsatzfahrzeug.
                double toCar = isMoving ? MetersToCarInJunction(emergency) : double.MaxValue;
                foreach (Car car in _cars)
                {
                    if (IsInLaneAhead(pose, vehicle.Type.Length, car, out double gap))
                        toCar = Math.Min(toCar, gap);
                }

                _blockedSeconds.TryGetValue(vehicle.Id, out double blocked);
                bool isBlocked = isMoving && emergency.Speed < 0.3 && toCar < StandingGap + 2;
                // Ein freigegebenes Fahrzeug bleibt es, bis kein Auto mehr davor steht.
                bool isStillClose = blocked > MostSecondsBlocked && toCar < 8;
                _blockedSeconds[vehicle.Id] = isBlocked ? blocked + seconds : isStillClose ? blocked : 0;
                emergency.IsImpatient = _blockedSeconds[vehicle.Id] > SecondsUntilMakingWay;
                emergency.IsReleased = _blockedSeconds[vehicle.Id] > MostSecondsBlocked;
                _emergencies.Add(emergency);
            }
        }

        private void Drive(Car car, List<MapPoint> people, double seconds)
        {
            Extend(car);
            car.IsQueuing = false;
            car.WaitsForSignal = false;
            List<Sample> ahead = SamplesAhead(car);
            double free = Math.Min(SpeedOnPath(car), Math.Min(SpeedBehindOthers(car, ahead), SpeedBeforePeople(car, ahead, people)));
            double byRules = Math.Min(SpeedAtJunction(car), SpeedBeforeClosure(ahead, car));
            double allowed = MakeWay(car, ahead, free, byRules, SpeedBeforeHold(ahead, car), seconds);

            car.Motion.Approach(allowed < 0.2 ? 0 : allowed, CarType, _traffic.Grip, seconds);
            double meters = car.Motion.Speed * seconds;
            Move(car, meters);
            car.Motion.LookAhead(car.Pose, car.Path, car.NextPoint);

            car.SecondsStanding = car.Motion.Speed < 0.1 && !car.IsQueuing && !car.WaitsForSignal ? car.SecondsStanding + seconds : 0;
            bool isTouching = _emergencies.Any(e => RightOfWay.Overlap(CarType, car.Pose, e.Type, e.Pose, 0));
            car.SecondsTouching = isTouching ? car.SecondsTouching + seconds : 0;
            if (car.SecondsStanding > SecondsUntilRelocated || car.SecondsTouching > MostSecondsTouching)
                Place(car);
        }

        /// <summary>Rollt auf der eigenen Linie weiter und rückt dabei, wenn nötig, zur Seite.</summary>
        private static void Move(Car car, double meters)
        {
            if (meters <= 0)
                return;

            double left = meters;
            while (left > 0 && car.NextPoint < car.Path.Count)
            {
                MapPoint next = car.Path[car.NextPoint].Position;
                double distance = car.OnPath.DistanceTo(next);
                if (distance > 0.01)
                    car.Course = RoadTraffic.Course(car.OnPath, next);
                if (distance > left)
                {
                    car.OnPath = Between(car.OnPath, next, left / distance);
                    break;
                }

                car.OnPath = next;
                left -= distance;
                car.NextPoint++;
            }

            double most = meters * SideStepPerMeter;
            car.Offset += Math.Max(-most, Math.Min(most, car.WantedOffset - car.Offset));
            MapPoint place = new VehiclePose(car.OnPath, car.Course).Local(0, car.Offset);
            double course = place.DistanceTo(car.Pose.Position) > 0.005 ? RoadTraffic.Course(car.Pose.Position, place) : car.Pose.HeadingDegrees;
            double heading = VehicleMotion.HeadingAfter(car.Pose.HeadingDegrees, course, meters, CarType);
            double before = car.Pose.HeadingDegrees;
            car.Pose = new VehiclePose(place, heading);
            car.Motion.Turned(RoadTraffic.AngleBetween(before, heading));
        }

        private static double SpeedOnPath(Car car)
        {
            double allowed = car.Speeds[Math.Min(car.NextPoint, car.Speeds.Count - 1)];
            double distance = 0;
            MapPoint from = car.OnPath;
            for (int i = car.NextPoint; i < car.Path.Count && distance < 45; i++)
            {
                distance += from.DistanceTo(car.Path[i].Position);
                from = car.Path[i].Position;
                double limit = Math.Min(car.Path[i].SpeedLimit, car.Speeds[i]);
                allowed = Math.Min(allowed, Math.Sqrt(limit * limit + 2 * Braking * 0.7 * distance));
            }

            return allowed;
        }

        /// <summary>Immer nur ein Auto fährt in eine Kreuzung, und nie eines, wenn dort gleich ein Einsatzfahrzeug kommt.</summary>
        private double SpeedAtJunction(Car car)
        {
            while (car.Junctions.Count > 0)
            {
                (string node, double heading) = car.Junctions.Peek();
                MapPoint center = _roads.PositionOf(node);
                double distance = center.DistanceTo(car.Pose.Position);
                bool isHolder = _holders.TryGetValue(node, out Car holder) && holder == car;
                if (isHolder)
                {
                    car.HasEntered |= distance < StopLine - 3;
                    if (car.HasEntered && distance > StopLine)
                    {
                        _holders.Remove(node);
                        car.Junctions.Dequeue();
                        car.HasEntered = false;
                        continue;
                    }

                    return double.MaxValue;
                }

                double brakingDistance = car.Motion.Speed * car.Motion.Speed / (2 * Braking);
                double room = distance - StopLine;
                if (room > brakingDistance + AskAt - StopLine)
                    return double.MaxValue;

                bool isEmergencyNear = _emergencies.Any(e => e.IsMoving && e.Ahead.Any(pose => pose.Position.DistanceTo(center) < JunctionSize)
                    && !IsFollowing(e, car));
                bool mayEnter = MayEnter(node, heading);
                if (holder == null && mayEnter && !isEmergencyNear)
                {
                    _holders[node] = car;
                    continue;
                }

                car.WaitsForSignal = !mayEnter;
                // Wer nicht mehr rechtzeitig halten kann, fährt durch.
                if (room < -2)
                {
                    if (holder == null)
                        _holders[node] = car;
                    return double.MaxValue;
                }

                return Math.Sqrt(2 * Braking * Math.Max(0, room));
            }

            return double.MaxValue;
        }

        /// <summary>Fährt das Einsatzfahrzeug hinter dem Auto in dieselbe Richtung? Dann räumt das Auto die Kreuzung lieber zügig.</summary>
        private static bool IsFollowing(Emergency emergency, Car car) =>
            Math.Cos((emergency.Pose.HeadingDegrees - car.Pose.HeadingDegrees) * Math.PI / 180) > 0.7
            && RoadTraffic.ForwardDistance(emergency.Pose, car.Pose.Position) > 0
            && car.Motion.Speed > 3 && !emergency.HasSiren;

        private double SpeedBehindOthers(Car car, List<Sample> ahead)
        {
            double allowed = double.MaxValue;
            foreach (Car other in _cars)
            {
                if (other != car && GapTo(ahead, CarType, other.Pose) is double gap)
                    allowed = Math.Min(allowed, SpeedForGap(car, gap, other.Pose, other.Motion.Speed));
            }

            foreach (Emergency emergency in _emergencies)
            {
                // Schert es dicht vor dem Auto ein, bremst das Auto. Kommt es von hinten, fährt das Auto weiter.
                if (GapTo(ahead, emergency.Type, emergency.Pose) is double gap && (gap > 0 || IsAhead(car, emergency) || LetsPass(car, emergency)))
                    allowed = Math.Min(allowed, SpeedForGap(car, gap, emergency.Pose, emergency.Speed));
            }

            return allowed;
        }

        /// <summary>Zwängt sich ein lange aufgehaltenes Einsatzfahrzeug vorn am Auto vorbei, bleibt das Auto stehen.</summary>
        private static bool LetsPass(Car car, Emergency emergency) =>
            emergency.IsReleased && RoadTraffic.ForwardDistance(car.Pose, emergency.Pose.Position) > 0;

        private static bool IsAhead(Car car, Emergency emergency) =>
            Math.Cos((emergency.Pose.HeadingDegrees - car.Pose.HeadingDegrees) * Math.PI / 180) > 0.5
            && RoadTraffic.ForwardDistance(car.Pose, emergency.Pose.Position) > 0;

        private static double SpeedForGap(Car car, double gap, VehiclePose other, double otherSpeed)
        {
            bool sameWay = Math.Cos((other.HeadingDegrees - car.Pose.HeadingDegrees) * Math.PI / 180) > 0.7;
            double carry = sameWay ? otherSpeed * otherSpeed * 0.8 : 0;
            return Math.Sqrt(carry + 2 * Braking * Math.Max(0, gap - StandingGap));
        }

        private static double? GapTo(List<Sample> ahead, VehicleType type, VehiclePose pose)
        {
            double reach = ahead[ahead.Count - 1].Meters + 12;
            if (pose.Position.DistanceTo(ahead[0].Pose.Position) > reach)
                return null;
            foreach (Sample sample in ahead)
            {
                if (RightOfWay.Overlap(CarType, sample.Pose, type, pose, Margin))
                    return sample.Meters;
            }

            return null;
        }

        private static double SpeedBeforePeople(Car car, List<Sample> ahead, List<MapPoint> people)
        {
            double allowed = double.MaxValue;
            double reach = ahead[ahead.Count - 1].Meters + 4;
            foreach (MapPoint person in people)
            {
                if (person.DistanceTo(car.Pose.Position) > reach)
                    continue;
                foreach (Sample sample in ahead)
                {
                    double forward = RoadTraffic.ForwardDistance(sample.Pose, person);
                    double distance = sample.Pose.Position.DistanceTo(person);
                    double sideways = Math.Sqrt(Math.Max(0, distance * distance - forward * forward));
                    if (forward < 0 || forward > CarType.Length / 2 + 1 || sideways > CarType.Width / 2 + PersonRadius)
                        continue;
                    allowed = Math.Min(allowed, Math.Sqrt(2 * Braking * Math.Max(0, sample.Meters - 1.5)));
                    break;
                }
            }

            return allowed;
        }

        private double SpeedBeforeHold(List<Sample> ahead, Car car)
        {
            const double front = 2.2;
            const double gap = 0.8;
            car.IsInExit = false;
            foreach (StopLine hold in _holds)
            {
                if (RoadTraffic.AngleBetween(car.Pose.HeadingDegrees, hold.HeadingDegrees) is < 45 and > -45)
                {
                    var line = new VehiclePose(hold.Position, hold.HeadingDegrees);
                    double beyond = RoadTraffic.ForwardDistance(line, car.Pose.Position);
                    car.IsInExit |= beyond > -front && beyond < hold.MetersToClear && hold.Position.DistanceTo(car.Pose.Position) < hold.MetersToClear + 2;
                }

                // Wer schon über der Linie ist oder nicht mehr rechtzeitig halten kann, fährt weiter.
                double room = RoadTraffic.ForwardDistance(car.Pose, hold.Position) - front;
                if (room < -0.3 || car.Motion.Speed * car.Motion.Speed > 2 * HardestBraking * Math.Max(0.3, room))
                    continue;
                foreach (Sample sample in ahead)
                {
                    double forward = RoadTraffic.ForwardDistance(sample.Pose, hold.Position);
                    if (forward > front + gap + SampleMeters || forward < 0 || hold.Position.DistanceTo(sample.Pose.Position) > front + gap + SampleMeters + 0.5
                        || RoadTraffic.AngleBetween(sample.Pose.HeadingDegrees, hold.HeadingDegrees) is > 45 or < -45)
                        continue;
                    car.WaitsForSignal = true;
                    return Math.Sqrt(2 * Braking * Math.Max(0, sample.Meters + forward - front - gap));
                }
            }

            return double.MaxValue;
        }

        /// <summary>Vor einer gesperrten Einsatzstelle stellt sich das Auto gleich an den Rand, damit die Mitte frei bleibt.</summary>
        private double SpeedBeforeClosure(List<Sample> ahead, Car car)
        {
            car.IsNearClosure = false;
            foreach (MapPoint site in _closed)
            {
                double now = site.DistanceTo(car.Pose.Position);
                foreach (Sample sample in ahead)
                {
                    double distance = site.DistanceTo(sample.Pose.Position);
                    if (distance > ClosedRadius || distance > now)
                        continue;
                    car.IsNearClosure = true;
                    if (sample.Meters < 3)
                        car.IsQueuing = true;
                    return Math.Sqrt(2 * Braking * Math.Max(0, sample.Meters - 1));
                }
            }

            return double.MaxValue;
        }

        /// <summary>
        /// Kommt ein Einsatzfahrzeug, rückt das Auto an den rechten Rand und hält. Steht es dem Weg selbst im Weg,
        /// fährt es erst noch vor, bis es frei ist. Dafür darf es auch über die Haltlinie.
        /// </summary>
        /// <param name="free">Geschwindigkeit, bei der es niemanden anfährt.</param>
        /// <param name="byRules">Geschwindigkeit, die Ampel, Vorfahrt und Sperrung zulassen.</param>
        /// <param name="byHold">Geschwindigkeit vor der Ampel einer Wache. Auch beim Platzmachen rollt es dort nicht in die Ausfahrt.</param>
        private double MakeWay(Car car, List<Sample> ahead, double free, double byRules, double byHold, double seconds)
        {
            bool isInTheWay = false;
            bool hearsSiren = false;
            double beforeCrossing = double.MaxValue;
            foreach (Emergency emergency in _emergencies)
            {
                if (!emergency.IsMoving || emergency.Pose.Position.DistanceTo(car.Pose.Position) > SirenRange)
                    continue;
                if (!emergency.HasSiren && !emergency.IsImpatient && DrivesBehind(emergency, car))
                    continue; // Ohne Signal fährt es einfach hinterher.

                double closest = emergency.Ahead.Min(pose => pose.Position.DistanceTo(car.Pose.Position));
                bool comes = RoadTraffic.ForwardDistance(emergency.Pose, car.Pose.Position) > -6 && closest < 7;
                hearsSiren |= comes && (emergency.HasSiren || emergency.IsImpatient);
                isInTheWay |= !IsAhead(car, emergency) && emergency.Ahead.Skip(1).Any(pose => RightOfWay.Overlap(CarType, car.Pose, emergency.Type, pose, Margin));

                // Der eigene Weg kreuzt den des Einsatzfahrzeugs weiter vorn: davor warten.
                bool sameWay = Math.Cos((emergency.Pose.HeadingDegrees - car.Pose.HeadingDegrees) * Math.PI / 180) > 0.7;
                if (sameWay && RoadTraffic.ForwardDistance(car.Pose, emergency.Pose.Position) > 0)
                    continue;
                foreach (Sample sample in ahead)
                {
                    if (sample.Meters < 0.5 || !emergency.Ahead.Any(pose => RightOfWay.Overlap(CarType, sample.Pose, emergency.Type, pose, Margin)))
                        continue;
                    beforeCrossing = Math.Min(beforeCrossing, Math.Sqrt(2 * Braking * Math.Max(0, sample.Meters - StandingGap)));
                    break;
                }
            }

            car.SecondsMakingWay = hearsSiren ? SecondsAfterSiren : Math.Max(0, car.SecondsMakingWay - seconds);
            bool isInJunction = car.Junctions.Count > 0 && car.HasEntered;
            car.WantedOffset = (car.SecondsMakingWay > 0 || car.IsNearClosure) && !isInJunction && !car.IsInExit ? SideStep : 0;
            if (isInTheWay)
                return Math.Min(free, Math.Max(SideStepSpeed, isInJunction ? 5 : 0));
            if (car.IsInExit && !isInJunction)
                return Math.Min(free, beforeCrossing);
            if (car.SecondsMakingWay > 0 && !isInJunction)
            {
                bool isAside = car.Offset > SideStep - 0.3;
                return Math.Min(Math.Min(free, byHold), Math.Min(beforeCrossing, isAside ? 0 : SideStepSpeed + 2));
            }

            return isInJunction ? Math.Min(free, byHold) : Math.Min(Math.Min(free, byRules), Math.Min(byHold, beforeCrossing));
        }

        /// <summary>
        /// Fährt das Auto auf dem Weg des Einsatzfahrzeugs in dieselbe Richtung voraus, auch weit vorn oder hinter der nächsten Kurve?
        /// </summary>
        private bool DrivesBehind(Emergency emergency, Car car)
        {
            if (IsInLaneAhead(emergency.Pose, emergency.Type.Length, car, out _))
                return true;
            if (IsAhead(car, emergency))
                return false;
            int meeting = emergency.Ahead.FindIndex(1, pose => RightOfWay.Overlap(CarType, car.Pose, emergency.Type, pose, Margin));
            return meeting > 0 && Math.Cos((emergency.Ahead[meeting].HeadingDegrees - car.Pose.HeadingDegrees) * Math.PI / 180) > 0.7;
        }

        private static List<Sample> SamplesAhead(Car car)
        {
            double range = car.Motion.Speed * car.Motion.Speed / (2 * Braking) + 12;
            var samples = new List<Sample> { new Sample(car.Pose, 0) };
            double driven = 0;
            MapPoint from = car.OnPath;
            for (int i = car.NextPoint; i < car.Path.Count && driven < range; i++)
            {
                MapPoint to = car.Path[i].Position;
                double length = from.DistanceTo(to);
                if (length < 0.05)
                    continue;
                double heading = RoadTraffic.Course(from, to);
                int steps = Math.Max(1, (int)Math.Ceiling(length / SampleMeters));
                for (int step = 1; step <= steps && driven + length * step / steps < range + SampleMeters; step++)
                {
                    var onPath = new VehiclePose(Between(from, to, (double)step / steps), heading);
                    samples.Add(new Sample(new VehiclePose(onPath.Local(0, car.Offset), heading), driven + length * step / steps));
                }

                driven += length;
                from = to;
            }

            return samples;
        }

        /// <summary>Straßen ohne Zufahrten, Fußgängerzonen und Sackgassen. Darin kann ein Auto ohne Wenden ewig weiterfahren.</summary>
        private void BuildNetwork()
        {
            foreach (RoadSegment road in _roads.Segments.Where(road => !road.IsDriveway && _roads.KindOf(road) != RoadKind.Pedestrian))
            {
                Neighbours(road.FromId).Add(road.ToId);
                Neighbours(road.ToId).Add(road.FromId);
            }

            for (string end = DeadEnd(); end != null; end = DeadEnd())
            {
                foreach (string neighbour in _network[end])
                    _network[neighbour].Remove(end);
                _network.Remove(end);
            }

            foreach (string node in _network.Keys)
            {
                if (_roads.Segments.Count(road => !road.IsDriveway && (road.FromId == node || road.ToId == node)) > 2)
                    _junctions.Add(node);
            }

            List<string> Neighbours(string id)
            {
                if (!_network.TryGetValue(id, out List<string> list))
                    _network.Add(id, list = new List<string>());
                return list;
            }

            string DeadEnd() => _network.FirstOrDefault(entry => entry.Value.Count < 2).Key;
        }

        /// <summary>Setzt ein Auto auf eine freie, nicht gesperrte Straße.</summary>
        private bool Place(Car car)
        {
            foreach (string node in _holders.Where(entry => entry.Value == car).Select(entry => entry.Key).ToList())
                _holders.Remove(node);

            List<string> nodes = _network.Keys.ToList();
            for (int attempt = 0; attempt < 200; attempt++)
            {
                string from = nodes[_random.NextInt(0, nodes.Count)];
                string to = _network[from][_random.NextInt(0, _network[from].Count)];
                var leg = new RoadLeg(_roads.PositionOf(from), _roads.PositionOf(to), false);
                if (leg.Length < 5 || (_junctions.Contains(from) && leg.Length < 36) || (_junctions.Contains(to) && leg.Length < 36))
                    continue;

                var middle = new VehiclePose(Between(leg.From, leg.To, 0.5), leg.HeadingDegrees);
                var pose = new VehiclePose(middle.Local(0, LaneOffset), leg.HeadingDegrees);
                if (_closed.Any(site => site.DistanceTo(pose.Position) < ClosedRadius + 15)
                    || _cars.Any(other => other != car && other.Pose.Position.DistanceTo(pose.Position) < 25)
                    || _traffic.Vehicles.Any(vehicle => _traffic.PoseOf(vehicle.Id).Position.DistanceTo(pose.Position) < 30))
                    continue;

                car.Restart(pose, from, to);
                return true;
            }

            return false;
        }

        /// <summary>Hängt so lange zufällige Straßen an, bis wieder genug Weg vor dem Auto liegt.</summary>
        private void Extend(Car car)
        {
            double left = 0;
            MapPoint at = car.OnPath;
            for (int i = car.NextPoint; i < car.Path.Count && left < PathAhead; i++)
            {
                left += at.DistanceTo(car.Path[i].Position);
                at = car.Path[i].Position;
            }

            if (left >= PathAhead / 2 && car.Path.Count > 0)
                return;

            MapPoint start = car.Path.Count > 0 ? car.Path[car.Path.Count - 1].Position : car.OnPath;
            MapPoint endOfLast = _roads.PositionOf(car.To);
            MapPoint beginOfLast = Between(_roads.PositionOf(car.From), endOfLast, 0.5);
            double heading = RoadTraffic.Course(beginOfLast, endOfLast);
            var legs = new List<RoadLeg> { new RoadLeg(beginOfLast, endOfLast, false) };
            var speeds = new List<double> { SpeedOf(car.From, car.To) };
            for (double length = legs[0].Length; length < PathAhead || legs.Count < 2;)
            {
                string next = ChooseNext(car.From, car.To);
                if (_junctions.Contains(car.To))
                    car.Junctions.Enqueue((car.To, RoadTraffic.Course(_roads.PositionOf(car.From), _roads.PositionOf(car.To))));
                legs.Add(new RoadLeg(_roads.PositionOf(car.To), _roads.PositionOf(next), false));
                speeds.Add(SpeedOf(car.To, next));
                length += legs[legs.Count - 1].Length;
                car.From = car.To;
                car.To = next;
            }

            RoadLeg last = legs[legs.Count - 1];
            var halfway = new VehiclePose(Between(last.From, last.To, 0.5), last.HeadingDegrees);
            legs[legs.Count - 1] = new RoadLeg(last.From, halfway.Position, false);
            List<DrivingPoint> added = DrivingPath.Build(start, legs, heading, leaveAt: halfway.Local(0, LaneOffset), leaveSpeed: double.MaxValue);
            car.Path.RemoveRange(0, car.NextPoint);
            car.Speeds.RemoveRange(0, car.NextPoint);
            car.NextPoint = 0;
            int nearest = 0;
            foreach (DrivingPoint point in added.Skip(1))
            {
                while (nearest < legs.Count - 1 && DistanceTo(legs[nearest + 1], point.Position) <= DistanceTo(legs[nearest], point.Position))
                    nearest++;
                car.Path.Add(point);
                car.Speeds.Add(speeds[nearest]);
            }
        }

        private string ChooseNext(string from, string at)
        {
            List<string> choices = _network[at].Where(id => id != from && Turn(from, at, id) < 120).ToList();
            if (choices.Count == 0)
                choices = _network[at].Where(id => id != from).ToList();
            List<string> open = choices.Where(id => !IsClosed(at, id)).ToList();
            if (open.Count > 0)
                choices = open;
            return choices[_random.NextInt(0, choices.Count)];
        }

        private double Turn(string from, string at, string to) => Math.Abs(RoadTraffic.AngleBetween(
            RoadTraffic.Course(_roads.PositionOf(from), _roads.PositionOf(at)), RoadTraffic.Course(_roads.PositionOf(at), _roads.PositionOf(to))));

        private bool IsClosed(string from, string to)
        {
            var road = new RoadLeg(_roads.PositionOf(from), _roads.PositionOf(to), false);
            return _closed.Any(site => DistanceTo(road, site) < ClosedRadius);
        }

        private double SpeedOf(string from, string to)
        {
            RoadKind kind = _roads.KindOf(new RoadSegment(from, to, false));
            return kind == RoadKind.Main ? 12 : kind == RoadKind.Country ? 16 : kind == RoadKind.OldTown ? 5 : 8;
        }

        private static double DistanceTo(RoadLeg leg, MapPoint point)
        {
            double length = leg.Length;
            if (length < 0.01)
                return leg.From.DistanceTo(point);
            double along = ((point.X - leg.From.X) * (leg.To.X - leg.From.X) + (point.Z - leg.From.Z) * (leg.To.Z - leg.From.Z)) / (length * length);
            return Between(leg.From, leg.To, Math.Max(0, Math.Min(1, along))).DistanceTo(point);
        }

        private static MapPoint Between(MapPoint from, MapPoint to, double share) =>
            new MapPoint(from.X + (to.X - from.X) * share, from.Z + (to.Z - from.Z) * share);

        private sealed class Car
        {
            public Car(int index)
            {
                Index = index;
            }

            public int Index { get; }
            public VehicleMotion Motion { get; } = new VehicleMotion();
            public VehiclePose Pose { get; set; }
            public VehiclePose PreviousPose { get; set; }

            /// <summary>Stelle auf der Mitte der Fahrspur, neben der das Auto gerade fährt.</summary>
            public MapPoint OnPath { get; set; }
            public double Course { get; set; }
            public double Offset { get; set; }
            public double WantedOffset { get; set; }

            /// <summary>Letzte Straße, bis zu deren Mitte der Weg schon feststeht.</summary>
            public string From { get; set; }
            public string To { get; set; }
            public List<DrivingPoint> Path { get; } = new List<DrivingPoint>();
            public List<double> Speeds { get; } = new List<double>();
            public int NextPoint { get; set; }
            public Queue<(string Node, double Heading)> Junctions { get; } = new Queue<(string, double)>();
            public bool HasEntered { get; set; }
            public bool IsQueuing { get; set; }
            public bool IsNearClosure { get; set; }
            public bool WaitsForSignal { get; set; }

            /// <summary>Steht es zwischen den Haltlinien vor einer Wache, aus der gerade jemand ausrückt?</summary>
            public bool IsInExit { get; set; }
            public double SecondsMakingWay { get; set; }
            public double SecondsStanding { get; set; }
            public double SecondsTouching { get; set; }

            public void Restart(VehiclePose pose, string from, string to)
            {
                Pose = PreviousPose = pose;
                OnPath = pose.Position;
                Course = pose.HeadingDegrees;
                Offset = WantedOffset = 0;
                From = from;
                To = to;
                Path.Clear();
                Speeds.Clear();
                NextPoint = 0;
                Junctions.Clear();
                HasEntered = false;
                SecondsStanding = SecondsMakingWay = SecondsTouching = 0;
                Motion.Set(0);
            }
        }

        /// <summary>Fahrzeug, dem Autos Platz machen, mit den Lagen auf seinem nächsten Wegstück.</summary>
        private sealed class Emergency
        {
            public Emergency(string id, VehicleType type, VehiclePose pose, double speed, bool hasSiren, bool isMoving)
            {
                Id = id;
                Type = type;
                Pose = pose;
                Speed = speed;
                HasSiren = hasSiren;
                IsMoving = isMoving;
            }

            public string Id { get; }
            public VehicleType Type { get; }
            public VehiclePose Pose { get; }
            public double Speed { get; }
            public bool HasSiren { get; }
            public bool IsMoving { get; }

            /// <summary>Steht es schon länger hinter einem Auto?</summary>
            public bool IsImpatient { get; set; }

            /// <summary>Darf es trotz des Autos davor weiterfahren?</summary>
            public bool IsReleased { get; set; }
            public List<VehiclePose> Ahead { get; } = new List<VehiclePose>();
        }

        private readonly struct Sample
        {
            public Sample(VehiclePose pose, double meters)
            {
                Pose = pose;
                Meters = meters;
            }

            public VehiclePose Pose { get; }
            public double Meters { get; }
        }
    }
}
