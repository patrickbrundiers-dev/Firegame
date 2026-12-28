using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Orders;
using FireCommand.Application.Vehicles;
using FireCommand.Core;
using FireCommand.Domain.Management;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Units
{
    /// <summary>Was jemand in der Wache gerade tut.</summary>
    public enum StationActivity
    {
        Resting,
        Walking,
        /// <summary>Nach dem Alarm auf dem Weg zum Spind.</summary>
        RunningToLocker,
        Dressing,
        /// <summary>Umgezogen und auf dem Weg zum Fahrzeug oder nach draußen.</summary>
        RunningOut,
        /// <summary>Legt nach dem Einsatz die Einsatzkleidung ab.</summary>
        Undressing
    }

    /// <summary>
    /// Leben in den Wachen: Ohne Einsatz hält sich das Personal in den Räumen auf. Nach dem Alarm läuft es zum Spind,
    /// zieht sich um und sitzt erst dann auf. Nach der Rückkehr geht es denselben Weg zurück.
    /// </summary>
    public sealed class StationLife : IStationCrew
    {
        private const double WalkSpeed = 1.3;
        private const double RunSpeed = 3;
        private const double SecondsToSitUp = 1.5;
        private const double SecondsToGetUp = 4;
        private const double ShortestRest = 18;
        private const double LongestRest = 75;
        private const double UndressingFactor = 1.3;
        private const double LevelBonus = 0.1;

        private readonly Dictionary<string, Person> _people = new Dictionary<string, Person>();
        private readonly Dictionary<string, MoveOrder> _comingHome = new Dictionary<string, MoveOrder>();
        private readonly Dictionary<string, StationQuarters> _halls = new Dictionary<string, StationQuarters>();
        private readonly OrderService _crewOrders;
        private readonly RoadTraffic _traffic;
        private readonly CrewService _crew;
        private readonly ICrewPlacement _placement;
        private readonly SeededRandom _random;

        /// <param name="without">Wachen, deren Personal nicht dort wohnt, etwa die einer Freiwilligen Feuerwehr.</param>
        public StationLife(
            CityLayout layout, Deployment deployment, OrderService crewOrders, RoadTraffic traffic, CrewService crew,
            ICrewPlacement placement, IReadOnlyCollection<string> without = null)
        {
            _crewOrders = crewOrders;
            _traffic = traffic;
            _crew = crew;
            _placement = placement;
            _random = new SeededRandom(deployment.Seed + 7919);
            // Feuerwache und Führungsdienst teilen sich ein Gebäude, also auch Räume und Spinde.
            var shared = new Dictionary<string, StationQuarters>();
            var lockers = new Dictionary<StationQuarters, int>();
            foreach (var members in deployment.Crew.GroupBy(unit => StationCatalog.OfSquad(unit.SquadId)))
            {
                StationSite site = layout.Stations.Single(station => station.Id == members.Key.Id);
                StationQuarters quarters = without != null && without.Contains(site.Id) ? null : StationQuarters.Of(site, layout);
                if (quarters == null)
                    continue;
                if (shared.TryGetValue(quarters.BuildingId, out StationQuarters known))
                    quarters = known;
                shared[quarters.BuildingId] = quarters;

                foreach (Vehicle vehicle in members.Key.Vehicles.Where(_ => site.HallId == quarters.BuildingId))
                    _halls[vehicle.Id] = quarters;
                lockers.TryGetValue(quarters, out int locker);
                foreach (Firefighter unit in members)
                {
                    var person = new Person(unit, quarters, quarters.Lockers[locker++ % quarters.Lockers.Count]);
                    _people.Add(unit.Id, person);
                    Settle(person);
                    person.Trail.AddRange(person.Spot.Way);
                    person.Place = person.PreviousPlace = person.Spot.Place;
                    person.Heading = person.Spot.Heading;
                }

                lockers[quarters] = locker;
            }

            _crew.Station = this;
        }

        /// <summary>Alle, die gerade in einer Wache sind.</summary>
        public IEnumerable<string> Inside => _people.Where(entry => entry.Value.IsInside).Select(entry => entry.Key);

        public bool IsInside(string unitId) => _people.TryGetValue(unitId, out Person person) && person.IsInside;

        public bool HasHall(string vehicleId) => _halls.ContainsKey(vehicleId);

        /// <summary>Hat in diesem Gebäude Personal seine Räume?</summary>
        public bool HasPeopleIn(string buildingId) => _people.Values.Any(person => person.Quarters.BuildingId == buildingId);

        /// <summary>Gebäude, in dem die Person ihre Räume hat.</summary>
        public string BuildingOf(string unitId) => _people[unitId].Quarters.BuildingId;

        /// <summary>Trägt die Person Einsatzkleidung? Draußen immer.</summary>
        public bool IsDressed(string unitId) => !_people.TryGetValue(unitId, out Person person) || !person.IsInside || person.IsDressed;

        /// <summary>Ist die Einsatzkleidung gerade zu sehen? Beim Umziehen wechselt sie auf halbem Weg.</summary>
        public bool WearsGear(string unitId)
        {
            Person person = _people[unitId];
            bool isLate = person.SecondsLeft < person.ChangeDuration * 0.45;
            return person.Activity switch
            {
                StationActivity.Dressing => isLate,
                StationActivity.Undressing => !isLate,
                _ => person.IsDressed
            };
        }

        public MapPoint PlaceOf(string unitId) => _people[unitId].Place;

        /// <summary>Platz vor dem letzten Schritt der Simulation, damit die Anzeige dazwischen gleiten kann.</summary>
        public MapPoint PreviousPlaceOf(string unitId) => _people[unitId].PreviousPlace;

        /// <summary>Blickrichtung in Grad, 0 ist Norden.</summary>
        public double HeadingOf(string unitId) => _people[unitId].Heading;

        /// <summary>Gehgeschwindigkeit in Metern je Sekunde, 0 im Stand.</summary>
        public double SpeedOf(string unitId) => _people[unitId].Speed;

        public StationActivity ActivityOf(string unitId) => _people[unitId].Activity;

        /// <summary>Beschäftigung am erreichten Platz, null unterwegs oder am Spind.</summary>
        public StationPastime? PastimeOf(string unitId)
        {
            Person person = _people[unitId];
            return person.Activity == StationActivity.Resting ? person.Spot.Pastime : (StationPastime?)null;
        }

        /// <summary>Restliche Sekunden beim Umziehen.</summary>
        public double SecondsToChange(string unitId) => _people[unitId].SecondsLeft;

        /// <summary>Lässt jemanden sich umziehen und in das Fahrzeug steigen. Steht es woanders, geht der Weg über den Ausgang.</summary>
        /// <param name="door">Platz neben dem Fahrzeug, wenn es in derselben Halle steht.</param>
        void IStationCrew.Board(string unitId, string vehicleId, MapPoint door)
        {
            Person person = _people[unitId];
            if (person.VehicleId == vehicleId)
                return;

            person.Call(vehicleId, null);
            person.Door = door;
        }

        /// <summary>Ruft Personen nach draußen. Sind alle umgezogen und vor der Tür, folgt der Auftrag.</summary>
        public void CallOut(IReadOnlyCollection<string> unitIds, Action<IReadOnlyList<string>> order)
        {
            var group = new Group(unitIds.ToList(), order);
            foreach (string unitId in unitIds)
            {
                // Wer schon auf dem Weg nach draußen ist, bekommt nur den neuen Auftrag.
                Person person = _people[unitId];
                if (person.IsLeaving && person.Group != null)
                    person.Join(group);
                else
                    person.Call(null, group);
            }
        }

        /// <summary>Der Alarm hat sich erledigt. Wer schon umgezogen ist, geht zum Spind zurück.</summary>
        public void StandDown(IEnumerable<string> unitIds)
        {
            foreach (string unitId in unitIds.Where(IsInside))
                _people[unitId].Dismiss();
        }

        /// <summary>Jemand ist aus einem Fahrzeug gestiegen. An der eigenen Wache geht er hinein.</summary>
        void IStationCrew.Welcome(string unitId, string vehicleId, MapPoint place)
        {
            if (!_people.TryGetValue(unitId, out Person person) || !_traffic.IsAtStation(vehicleId))
                return;

            if (_halls.TryGetValue(vehicleId, out StationQuarters hall) && hall == person.Quarters)
            {
                person.Enter(place);
                person.Path.Enqueue(person.Quarters.LaneBeside(place));
            }
            else if (StationCatalog.OfVehicle(vehicleId) == StationCatalog.OfSquad(person.Unit.SquadId))
            {
                _crewOrders.Move(new[] { unitId }, person.Quarters.Exit[person.Quarters.Exit.Count - 1]);
                _comingHome[unitId] = _crewOrders.LatestOrderOf(unitId);
            }
        }

        public void Tick(double seconds)
        {
            foreach ((string unitId, MoveOrder order) in _comingHome.Where(entry => entry.Value.IsFinished || _crewOrders.LatestOrderOf(entry.Key) != entry.Value).ToList())
            {
                _comingHome.Remove(unitId);
                if (order.Status != OrderStatus.Completed || _crewOrders.LatestOrderOf(unitId) != order || _crew.VehicleOf(unitId) != null)
                    continue;

                Person person = _people[unitId];
                person.Enter(person.Quarters.Exit[person.Quarters.Exit.Count - 1]);
                foreach (MapPoint point in person.Quarters.Exit.Reverse().Skip(1))
                    person.Path.Enqueue(point);
            }

            foreach (Person person in _people.Values.Where(person => person.IsInside).ToList())
            {
                person.PreviousPlace = person.Place;
                Advance(person, seconds);
            }
        }

        private void Advance(Person person, double seconds)
        {
            person.Speed = 0;
            if (person.Path.Count > 0)
            {
                person.Activity = person.IsCalled ? StationActivity.RunningOut : StationActivity.Walking;
                if (Walk(person, person.Path.Peek(), seconds))
                    person.Path.Dequeue();
                if (person.Path.Count == 0 && person.IsLeaving)
                    Leave(person);
                return;
            }

            if (person.IsCalled)
            {
                if (person.IsDressed)
                    HeadOut(person);
                else if (GetUp(person, seconds) && GoToLocker(person, StationActivity.RunningToLocker, seconds))
                    Change(person, StationActivity.Dressing, SecondsToDress(person.Unit), seconds);
            }
            else if (person.IsDressed)
            {
                if (GoToLocker(person, StationActivity.Walking, seconds))
                    Change(person, StationActivity.Undressing, SecondsToDress(person.Unit) * UndressingFactor, seconds);
            }
            else
            {
                Rest(person, seconds);
            }
        }

        /// <summary>Zeit zum Umziehen. Die Feuerwehr legt Hose, Jacke, Stiefel und Helm an, geübte Kräfte sind schneller.</summary>
        public static double SecondsToDress(Firefighter unit)
        {
            double seconds = unit.IsFireService || unit.IsLeader ? 14 : unit.IsMedical ? 5 : 4;
            return seconds * Math.Max(0.5, 1 - LevelBonus * unit.Level);
        }

        private static bool GetUp(Person person, double seconds)
        {
            if (person.Activity == StationActivity.Resting)
                person.SecondsLeft = person.Spot.Pastime switch
                {
                    StationPastime.Lie => SecondsToGetUp,
                    StationPastime.Sit => SecondsToSitUp,
                    _ => 0
                };
            if (person.Activity == StationActivity.Resting || person.IsGettingUp)
            {
                person.Activity = StationActivity.RunningToLocker;
                person.SecondsLeft -= seconds;
                person.IsGettingUp = person.SecondsLeft > 0;
            }

            return !person.IsGettingUp;
        }

        /// <returns>true am Spind.</returns>
        private static bool GoToLocker(Person person, StationActivity activity, double seconds)
        {
            if (person.Activity == StationActivity.Dressing || person.Activity == StationActivity.Undressing)
                return true;

            person.Activity = activity;
            if (person.Trail.Count > 0)
            {
                // Der letzte Punkt ist der erreichte Platz selbst, danach geht es Punkt für Punkt zurück.
                if (Walk(person, person.Trail[person.Trail.Count - 1], seconds))
                    person.Trail.RemoveAt(person.Trail.Count - 1);
                return false;
            }

            if (!Walk(person, person.Locker, seconds))
                return false;
            person.Heading = person.Quarters.LockerHeading;
            person.Speed = 0;
            return true;
        }

        private static void Change(Person person, StationActivity activity, double duration, double seconds)
        {
            // Wer beim Ablegen wieder alarmiert wird, zieht nur das bereits Abgelegte neu an.
            if (person.Activity != activity)
                person.SecondsLeft = person.Activity == StationActivity.Dressing || person.Activity == StationActivity.Undressing
                    ? Math.Max(0, duration * (1 - person.SecondsLeft / person.ChangeDuration))
                    : duration;
            person.Activity = activity;
            person.ChangeDuration = duration;
            person.SecondsLeft -= seconds;
            if (person.SecondsLeft > 0)
                return;

            person.SecondsLeft = 0;
            person.IsDressed = activity == StationActivity.Dressing;
            person.Activity = StationActivity.Walking;
        }

        private void HeadOut(Person person)
        {
            // Beim Ablegen der Kleidung unterbrochen: erst wieder anziehen.
            if (person.Activity == StationActivity.Undressing)
            {
                Change(person, StationActivity.Dressing, SecondsToDress(person.Unit), 0);
                person.IsDressed = false;
                return;
            }

            person.Activity = StationActivity.RunningOut;
            person.IsLeaving = true;
            if (person.VehicleId != null && _halls.TryGetValue(person.VehicleId, out StationQuarters hall) && hall == person.Quarters)
            {
                person.Path.Enqueue(person.Quarters.LaneBeside(person.Door));
                person.Path.Enqueue(person.Door);
                return;
            }

            foreach (MapPoint point in person.Quarters.Exit)
                person.Path.Enqueue(point);
        }

        private void Leave(Person person)
        {
            string unitId = person.Unit.Id;
            string vehicleId = person.VehicleId;
            Group group = person.Group;
            person.Release();
            if (vehicleId != null && _halls.TryGetValue(vehicleId, out StationQuarters hall) && hall == person.Quarters)
            {
                person.IsInside = false;
                _placement.Show(unitId, person.Place);
                if (!_crew.Arrive(unitId))
                {
                    person.IsInside = true;
                    person.Path.Enqueue(person.Quarters.LaneBeside(person.Place));
                }

                return;
            }

            person.IsInside = false;
            _placement.Show(unitId, person.Place);
            if (vehicleId != null)
                _crew.BoardFromOutside(unitId, vehicleId);
            else
                group?.Arrive(unitId);
        }

        private void Rest(Person person, double seconds)
        {
            IReadOnlyList<MapPoint> way = person.Spot.Way;
            int shared = 0;
            while (shared < person.Trail.Count && shared < way.Count && person.Trail[shared].DistanceTo(way[shared]) < 0.01)
                shared++;

            if (shared < person.Trail.Count || shared < way.Count)
            {
                person.Activity = StationActivity.Walking;
                bool back = shared < person.Trail.Count;
                if (!Walk(person, back ? person.Trail[person.Trail.Count - 1] : way[shared], seconds))
                    return;
                if (back)
                    person.Trail.RemoveAt(person.Trail.Count - 1);
                else
                    person.Trail.Add(way[shared]);
                if (person.Trail.Count == way.Count && !back && person.Trail.Count == shared + 1)
                {
                    person.Activity = StationActivity.Resting;
                    person.Heading = person.Spot.Heading;
                }

                return;
            }

            person.Activity = StationActivity.Resting;
            person.Heading = person.Spot.Heading;
            person.SecondsToRest -= seconds;
            if (person.SecondsToRest <= 0)
                Settle(person);
        }

        /// <summary>Sucht einen freien Platz in der eigenen Wache aus.</summary>
        private void Settle(Person person)
        {
            List<StationSpot> free = person.Quarters.Spots
                .Where(spot => _people.Values.All(other => other.Quarters != person.Quarters || other.Spot != spot)).ToList();
            if (free.Count > 0)
                person.Spot = free[(int)(_random.NextDouble() * free.Count)];
            person.SecondsToRest = ShortestRest + _random.NextDouble() * (LongestRest - ShortestRest);
        }

        /// <returns>true, wenn der Punkt erreicht ist.</returns>
        private static bool Walk(Person person, MapPoint target, double seconds)
        {
            double speed = person.IsCalled ? RunSpeed : WalkSpeed;
            double distance = person.Place.DistanceTo(target);
            if (distance > 0.01)
            {
                person.Heading = Math.Atan2(target.X - person.Place.X, target.Z - person.Place.Z) * 180 / Math.PI;
                person.Speed = speed;
            }

            if (distance <= speed * seconds)
            {
                person.Place = target;
                return true;
            }

            double share = speed * seconds / distance;
            person.Place = new MapPoint(
                person.Place.X + (target.X - person.Place.X) * share, person.Place.Z + (target.Z - person.Place.Z) * share);
            return false;
        }

        /// <summary>Gemeinsam nach draußen gerufene Personen.</summary>
        private sealed class Group
        {
            private readonly List<string> _missing;
            private readonly List<string> _here = new List<string>();
            private readonly Action<IReadOnlyList<string>> _order;

            public Group(List<string> unitIds, Action<IReadOnlyList<string>> order)
            {
                _missing = unitIds;
                _order = order;
            }

            public void Arrive(string unitId)
            {
                _here.Add(unitId);
                Drop(unitId);
            }

            /// <summary>Auf diese Person warten die anderen nicht mehr.</summary>
            public void Drop(string unitId)
            {
                if (_missing.Remove(unitId) && _missing.Count == 0 && _here.Count > 0)
                    _order(_here);
            }
        }

        private sealed class Person
        {
            public Person(Firefighter unit, StationQuarters quarters, MapPoint locker)
            {
                Unit = unit;
                Quarters = quarters;
                Locker = locker;
            }

            public Firefighter Unit { get; }
            public StationQuarters Quarters { get; }
            public MapPoint Locker { get; }
            public bool IsInside { get; set; } = true;
            public MapPoint Place { get; set; }
            public MapPoint PreviousPlace { get; set; }
            public double Heading { get; set; }
            public double Speed { get; set; }
            public StationActivity Activity { get; set; }
            public StationSpot Spot { get; set; }

            /// <summary>Zurückgelegte Wegpunkte seit dem Gang vor den Spinden, der Weg zurück führt über dieselben.</summary>
            public List<MapPoint> Trail { get; } = new List<MapPoint>();

            /// <summary>Weg zum Fahrzeug, zum Ausgang oder von dort herein.</summary>
            public Queue<MapPoint> Path { get; } = new Queue<MapPoint>();

            public double SecondsToRest { get; set; }
            public double SecondsLeft { get; set; }
            public double ChangeDuration { get; set; } = 1;
            public bool IsGettingUp { get; set; }
            public bool IsDressed { get; set; }
            public bool IsLeaving { get; set; }
            public string VehicleId { get; private set; }
            public Group Group { get; private set; }
            public MapPoint Door { get; set; }
            public bool IsCalled => VehicleId != null || Group != null;

            public void Call(string vehicleId, Group group)
            {
                Dismiss();
                VehicleId = vehicleId;
                Group = group;
            }

            public void Join(Group group)
            {
                Group old = Group;
                Group = group;
                old.Drop(Unit.Id);
            }

            /// <summary>Der Auftrag ist erfüllt, die Person verlässt die Wache.</summary>
            public void Release()
            {
                VehicleId = null;
                Group = null;
                IsLeaving = false;
            }

            /// <summary>Der Auftrag entfällt.</summary>
            public void Dismiss()
            {
                Group group = Group;
                bool wasLeaving = IsLeaving;
                Release();
                if (wasLeaving)
                {
                    Path.Clear();
                    Path.Enqueue(Quarters.LaneBeside(Place));
                }

                group?.Drop(Unit.Id);
            }

            public void Enter(MapPoint place)
            {
                IsInside = true;
                IsDressed = true;
                Place = PreviousPlace = place;
                Trail.Clear();
                Path.Clear();
                Activity = StationActivity.Walking;
            }
        }
    }
}
