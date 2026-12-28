using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Orders;
using FireCommand.Application.Vehicles;
using FireCommand.Core;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Units
{
    /// <summary>Wo eine freiwillige Einsatzkraft zwischen Alarm und Heimkehr gerade ist.</summary>
    public enum VolunteerState
    {
        /// <summary>Zu Hause oder bei der Arbeit im Dorf.</summary>
        Home,

        /// <summary>Beim laufenden Alarm verhindert.</summary>
        Absent,

        /// <summary>Der Melder hat ausgelöst, gleich geht es zum Auto.</summary>
        Alerted,

        /// <summary>Mit dem eigenen Auto unterwegs zum Gerätehaus.</summary>
        DrivingToStation,
        WalkingToStation,
        Changing,

        /// <summary>Umgezogen, am Gerätehaus oder im Einsatz.</summary>
        OnDuty,

        /// <summary>Hängt nach dem Einsatz die Schutzkleidung zurück.</summary>
        ChangingBack,
        WalkingToCar,
        DrivingHome
    }

    /// <summary>
    /// Der Weg der Freiwilligen bei einem Alarm: Melder, Fahrt mit dem eigenen Auto, Fußweg zum Gerätehaus, Umziehen.
    /// Nach dem Einsatz geht es genauso zurück.
    /// </summary>
    public sealed class VolunteerTurnout
    {
        private const double ShortestReaction = 4;
        private const double LongestReaction = 13;
        private const double ShortestChange = 9;
        private const double LongestChange = 14;

        /// <summary>So lange wartet ein Fahrzeug mit Mindestbesatzung noch auf Nachzügler.</summary>
        private const double SecondsForLatecomers = 12;
        /// <summary>Zwei Trupps genügen zum Ausrücken, kleine Fahrzeuge fahren mit einem.</summary>
        private const int Relay = 4;
        private const double BesideCar = 1.5;

        private readonly Dictionary<string, Volunteer> _volunteers = new Dictionary<string, Volunteer>();
        private readonly Dictionary<string, double> _secondsReady = new Dictionary<string, double>();
        private readonly RoadTraffic _traffic;
        private readonly OrderService _orders;
        private readonly ICrewPlacement _placement;
        private readonly SeededRandom _random;
        private readonly MapPoint _carDoor;
        private readonly MapPoint _hallDoor;
        private readonly MapPoint _entrance;
        private readonly MapArea _parking;

        public VolunteerTurnout(
            CityLayout layout, IEnumerable<Firefighter> crew, RoadTraffic traffic, OrderService orders, ICrewPlacement placement, ulong seed)
        {
            _traffic = traffic;
            _orders = orders;
            _placement = placement;
            _random = new SeededRandom(seed ^ 0x5EED);
            List<Firefighter> units = crew.Where(unit => VolunteerService.Includes(unit.Id)).ToList();
            if (units.Count == 0)
                return;

            MapArea station = layout.Buildings.Single(building => building.Id == layout.Stations.Single(s => s.Id == VillageDistrict.StationId).BuildingId).Area;
            _carDoor = new MapPoint(station.West - 1.3, station.Center.Z);
            _hallDoor = new MapPoint(station.Center.X - 0.8, station.North + 1.4);
            MapArea parking = layout.Grounds.Single(ground => ground.Id == VillageDistrict.AlarmParking).Area;
            _parking = parking;
            _entrance = new MapPoint(parking.Center.X, parking.North);
            List<MapPoint> places = AlarmParkingPlan.Places(parking).ToList();
            List<VehiclePose> homes = VillageDistrict.CarPlaces(layout).Select(place => new VehiclePose(place.Position, place.HeadingDegrees)).ToList();
            for (int i = 0; i < units.Count; i++)
            {
                // Wer zuerst losfährt, ist nicht immer derselbe, aber jeder hat seinen festen Platz.
                VehiclePose home = homes[i % homes.Count];
                var car = new Vehicle($"car.{units[i].Id}", units[i].Name, PrivateCar);
                _traffic.AddPrivateCar(car, home);
                _volunteers.Add(units[i].Id, new Volunteer(units[i], car.Id, home, places[i], parking.Center.X));
                _placement.Hide(units[i].Id);
            }
        }

        public static readonly VehicleType PrivateCar = new VehicleType("PKW", seats: 5, maxSpeed: 13, length: 4.4, width: 1.8);

        /// <summary>Wartet das Fahrzeug dieser Einsatzkraft noch am Gerätehaus?</summary>
        public Func<string, bool> IsNeeded { get; set; } = _ => true;

        public IEnumerable<string> UnitIds => _volunteers.Keys;

        /// <summary>null bei Einsatzkräften, die immer auf der Wache sind.</summary>
        public VolunteerState? StateOf(string unitId) => _volunteers.TryGetValue(unitId, out Volunteer volunteer) ? volunteer.State : null;

        /// <summary>Noch nicht oder nicht mehr im Dienst und deshalb nicht zu führen.</summary>
        public bool IsAway(string unitId) => StateOf(unitId) is { } state && state != VolunteerState.OnDuty;

        /// <summary>Nur im eigentlichen Dienst trägt eine Freiwillige oder ein Freiwilliger Schutzkleidung.</summary>
        public bool WearsCivilianClothes(string unitId) => IsAway(unitId);

        /// <summary>Nachts sind mehr Freiwillige zu Hause als tagsüber.</summary>
        public bool IsNight { get; set; }

        /// <summary>Bei erhöhter Alarmstufe lässt jeder alles stehen und liegen.</summary>
        public bool IsFullAlarm { get; set; }

        private double ShareAbsent => IsFullAlarm ? 0 : IsNight ? 0.12 : 0.35;

        /// <summary>Alarmiert die Besatzung eines Fahrzeugs. Wer schon da ist, bleibt gleich im Dienst.</summary>
        public void Alarm(string vehicleId, IEnumerable<string> unitIds)
        {
            List<Volunteer> called = unitIds.Where(_volunteers.ContainsKey).Select(id => _volunteers[id]).ToList();
            _secondsReady.Remove(vehicleId);
            foreach (Volunteer volunteer in called)
            {
                if (volunteer.State == VolunteerState.Absent)
                    volunteer.State = VolunteerState.Home;
                if (volunteer.State != VolunteerState.Home)
                {
                    CallBack(volunteer);
                    continue;
                }

                bool isAbsent = VolunteerService.MayBeAbsent(volunteer.Unit) && _random.NextDouble() < ShareAbsent;
                volunteer.State = isAbsent ? VolunteerState.Absent : VolunteerState.Alerted;
                volunteer.Seconds = Between(ShortestReaction, LongestReaction);
            }
        }

        /// <summary>Wer nach dem letzten Einsatz noch am Gerätehaus oder auf dem Heimweg ist, kommt so schnell es geht zurück.</summary>
        private void CallBack(Volunteer volunteer)
        {
            if (volunteer.State == VolunteerState.WalkingToCar)
            {
                _orders.Move(new[] { volunteer.Unit.Id }, _carDoor);
                volunteer.State = VolunteerState.WalkingToStation;
            }
            else if (volunteer.State is VolunteerState.ChangingBack or VolunteerState.DrivingHome)
            {
                volunteer.IsCalledAgain = true;
            }
        }

        /// <summary>Muss das Fahrzeug noch auf Kräfte warten, die unterwegs sind?</summary>
        /// <param name="aboard">So viele sitzen schon im Fahrzeug.</param>
        /// <param name="seconds">Zeit seit der letzten Frage.</param>
        public bool MustWait(string vehicleId, IReadOnlyCollection<string> unitIds, int aboard, double seconds)
        {
            bool someoneComes = unitIds.Any(id => StateOf(id) is { } state
                && (_volunteers[id].IsCalledAgain || state is VolunteerState.Alerted or VolunteerState.DrivingToStation or VolunteerState.WalkingToStation or VolunteerState.Changing));
            if (!someoneComes)
                return false;

            if (aboard < Math.Min(Relay, unitIds.Count(id => StateOf(id) != VolunteerState.Absent)))
                return true;
            _secondsReady.TryGetValue(vehicleId, out double waited);
            _secondsReady[vehicleId] = waited + seconds;
            return waited < SecondsForLatecomers;
        }

        /// <summary>Entlässt die Kräfte nach dem Einsatz oder wenn ihr Fahrzeug schon weg ist.</summary>
        public void Release(IEnumerable<string> unitIds)
        {
            foreach (Volunteer volunteer in unitIds.Where(_volunteers.ContainsKey).Select(id => _volunteers[id]))
            {
                if (volunteer.State == VolunteerState.Absent)
                    volunteer.State = VolunteerState.Home;
                if (volunteer.State != VolunteerState.OnDuty)
                    continue;

                volunteer.State = VolunteerState.ChangingBack;
                volunteer.IsInside = false;
                _orders.Move(new[] { volunteer.Unit.Id }, _hallDoor);
            }
        }

        public void Tick(double seconds)
        {
            foreach (Volunteer volunteer in _volunteers.Values)
                Advance(volunteer, seconds);
        }

        private void Advance(Volunteer volunteer, double seconds)
        {
            string id = volunteer.Unit.Id;
            volunteer.Seconds -= seconds;
            switch (volunteer.State)
            {
                case VolunteerState.Alerted when volunteer.Seconds <= 0:
                    _traffic.DrivePrivately(volunteer.CarId, volunteer.HomePlace, _entrance, volunteer.Aisle, volunteer.Parking, isGoingHome: false);
                    volunteer.State = VolunteerState.DrivingToStation;
                    break;
                case VolunteerState.DrivingToStation when !_traffic.IsMoving(volunteer.CarId):
                    _placement.Show(id, BesideOf(volunteer, _carDoor));
                    _orders.Move(new[] { id }, _carDoor);
                    volunteer.State = VolunteerState.WalkingToStation;
                    break;
                case VolunteerState.WalkingToStation when HasArrived(id):
                    _placement.Hide(id);
                    volunteer.Seconds = Between(ShortestChange, LongestChange);
                    volunteer.State = VolunteerState.Changing;
                    break;
                case VolunteerState.Changing when volunteer.Seconds <= 0:
                    if (!IsNeeded(id))
                    {
                        // Das Fahrzeug ist schon ohne ihn oder sie ausgerückt.
                        volunteer.State = VolunteerState.ChangingBack;
                        volunteer.IsInside = true;
                        volunteer.Seconds = ShortestChange;
                        break;
                    }

                    _placement.Show(id, _hallDoor);
                    volunteer.State = VolunteerState.OnDuty;
                    break;
                case VolunteerState.ChangingBack:
                    ChangeBack(volunteer);
                    break;
                case VolunteerState.WalkingToCar when HasArrived(id):
                    _placement.Hide(id);
                    if (!IsParkingClear)
                        break;
                    _traffic.DrivePrivately(volunteer.CarId, volunteer.HomePlace, _entrance, volunteer.Aisle, volunteer.Parking, isGoingHome: true);
                    volunteer.State = VolunteerState.DrivingHome;
                    break;
                case VolunteerState.DrivingHome when !_traffic.IsMoving(volunteer.CarId):
                    volunteer.State = volunteer.IsCalledAgain ? VolunteerState.Alerted : VolunteerState.Home;
                    volunteer.IsCalledAgain = false;
                    volunteer.Seconds = ShortestReaction;
                    break;
            }
        }

        /// <summary>Beim Ausparken braucht ein Auto die ganze Fahrgasse, deshalb fährt eines nach dem anderen los.</summary>
        private bool IsParkingClear => _volunteers.Values.All(other => !_traffic.IsMoving(other.CarId) || !IsOnParking(_traffic.PoseOf(other.CarId).Position));

        private bool IsOnParking(MapPoint point) => Math.Abs(point.X - _parking.Center.X) < _parking.Width / 2 && point.Z > _parking.South && point.Z < _parking.North + 4;

        private void ChangeBack(Volunteer volunteer)
        {
            string id = volunteer.Unit.Id;
            if (!volunteer.IsInside)
            {
                if (!HasArrived(id))
                    return;
                _placement.Hide(id);
                volunteer.IsInside = true;
                volunteer.Seconds = Between(ShortestChange, LongestChange);
                return;
            }

            if (volunteer.IsCalledAgain)
            {
                // Beim Ausziehen kommt der nächste Alarm: gleich wieder in die Schutzkleidung.
                volunteer.IsCalledAgain = false;
                volunteer.State = VolunteerState.Changing;
                return;
            }

            if (volunteer.Seconds > 0)
                return;
            _placement.Show(id, _carDoor);
            _orders.Move(new[] { id }, BesideOf(volunteer, _carDoor));
            volunteer.State = VolunteerState.WalkingToCar;
        }

        /// <summary>Platz neben der Fahrertür oder der Beifahrertür, je nachdem, was näher am Gerätehaus liegt.</summary>
        private MapPoint BesideOf(Volunteer volunteer, MapPoint towards)
        {
            VehiclePose car = _traffic.PoseOf(volunteer.CarId);
            return new[] { car.Local(0, -BesideCar), car.Local(0, BesideCar) }.OrderBy(place => place.DistanceTo(towards)).First();
        }

        /// <summary>Auch wer nicht durchkommt, soll den Alarm nicht aufhalten.</summary>
        private bool HasArrived(string unitId) => _orders.LatestOrderOf(unitId)?.IsFinished != false;

        private double Between(double from, double to) => from + _random.NextDouble() * (to - from);

        private sealed class Volunteer
        {
            public Volunteer(Firefighter unit, string carId, VehiclePose homePlace, MapPoint parking, double aisleX)
            {
                Unit = unit;
                CarId = carId;
                HomePlace = homePlace;
                Parking = parking;
                Aisle = new MapPoint(aisleX, parking.Z);
            }

            public Firefighter Unit { get; }
            public string CarId { get; }
            public VehiclePose HomePlace { get; }

            /// <summary>Fester Platz auf dem Alarmparkplatz und die Stelle der Fahrgasse davor.</summary>
            public MapPoint Parking { get; }
            public MapPoint Aisle { get; }
            public VolunteerState State { get; set; }

            /// <summary>Verbleibende Zeit bis zum nächsten Schritt.</summary>
            public double Seconds { get; set; }

            public bool IsInside { get; set; }

            /// <summary>Auf dem Heimweg erreicht sie schon der nächste Alarm.</summary>
            public bool IsCalledAgain { get; set; }
        }
    }
}
