using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Orders;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Vehicles
{
    /// <summary>Blendet Einsatzkräfte beim Ein- und Aussteigen aus und ein. Wird von der Engine-Seite umgesetzt.</summary>
    public interface ICrewPlacement
    {
        void Hide(string unitId);

        void Show(string unitId, MapPoint position);
    }

    /// <summary>Personal, das sich in der Wache aufhält und vor dem Aufsitzen umziehen muss.</summary>
    public interface IStationCrew
    {
        bool IsInside(string unitId);

        /// <summary>Steht das Fahrzeug in einer Halle, in der sich das Personal bewegen kann?</summary>
        bool HasHall(string vehicleId);

        void Board(string unitId, string vehicleId, MapPoint door);

        void Welcome(string unitId, string vehicleId, MapPoint place);
    }

    /// <summary>Verwaltet, wer in welchem Fahrzeug sitzt. Zum Einsteigen gehen die Kräfte zuerst zum Fahrzeug.</summary>
    public sealed class CrewService
    {
        private const double DoorDistance = 1.2;
        private const double PlaceSpacing = 1.3;

        /// <summary>Von der Mitte eines Stellplatzes in der Halle bis vor das Tor.</summary>
        private const double DistanceToGate = 8.8;
        private const int PlacesAcrossGate = 3;
        private const double MaxVehicleShift = 1;

        private readonly OrderService _crewOrders;
        private readonly RoadTraffic _traffic;
        private readonly ICrewPlacement _placement;
        private readonly CommandFeedback _feedback;
        private readonly Dictionary<string, string> _aboard = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _lastVehicle = new Dictionary<string, string>();
        private readonly Dictionary<string, Boarding> _boarding = new Dictionary<string, Boarding>();

        public CrewService(
            OrderService crewOrders, RoadTraffic traffic, ICrewPlacement placement, CommandFeedback feedback)
        {
            _crewOrders = crewOrders;
            _traffic = traffic;
            _placement = placement;
            _feedback = feedback;
            _crewOrders.StatusChanged += OnCrewOrderChanged;
        }

        /// <summary>Leben in den Wachen, null in einem Einzeleinsatz.</summary>
        public IStationCrew Station { get; set; }

        /// <summary>Wird ausgelöst, wenn eine Einsatzkraft ein- oder ausgestiegen ist.</summary>
        public event Action<string> Changed;

        /// <summary>ID des Fahrzeugs, in dem die Einsatzkraft sitzt, sonst null.</summary>
        public string VehicleOf(string unitId) => _aboard.TryGetValue(unitId, out string vehicleId) ? vehicleId : null;

        /// <summary>Fahrzeug, mit dem die Einsatzkraft zuletzt unterwegs war, sonst null.</summary>
        public string LastVehicleOf(string unitId) => _lastVehicle.TryGetValue(unitId, out string vehicleId) ? vehicleId : null;

        public IReadOnlyList<string> CrewOf(string vehicleId)
        {
            return _aboard.Where(entry => entry.Value == vehicleId).Select(entry => entry.Key).OrderBy(id => id).ToList();
        }

        /// <summary>Ist noch jemand auf dem Weg zu diesem Fahrzeug?</summary>
        public bool IsBoarding(string vehicleId) => _boarding.Values.Any(entry => entry.VehicleId == vehicleId);

        internal Func<string, bool> IsContaminated { get; set; } = _ => false;

        public void Board(IEnumerable<string> unitIds, string vehicleId)
        {
            if (_traffic.IsMoving(vehicleId))
            {
                _feedback.Refuse(vehicleId, RefusalReason.VehicleMoving);
                return;
            }

            foreach (string unitId in unitIds)
            {
                if (_aboard.ContainsKey(unitId))
                {
                    _feedback.Refuse(unitId, RefusalReason.UnitAboard);
                    continue;
                }

                if (IsContaminated(unitId))
                {
                    _feedback.Refuse(unitId, RefusalReason.Contaminated);
                    continue;
                }

                bool isInside = Station?.IsInside(unitId) == true;
                if (isInside && _boarding.TryGetValue(unitId, out Boarding current) && current.VehicleId == vehicleId)
                    continue;

                Vehicle vehicle = _traffic.VehicleOf(vehicleId);
                int reserved = _boarding.Count(entry => entry.Value.VehicleId == vehicleId && entry.Key != unitId);
                int place = CrewOf(vehicleId).Count + reserved;
                if (place >= vehicle.Type.Seats)
                {
                    _feedback.Refuse(vehicleId, RefusalReason.VehicleFull);
                    return;
                }

                VehiclePose pose = _traffic.PoseOf(vehicleId);
                if (isInside)
                    Station.Board(unitId, vehicleId, PlaceFor(vehicleId, reserved));
                else
                    _crewOrders.Move(new[] { unitId }, PlaceFor(vehicleId, reserved));
                _boarding[unitId] = new Boarding(vehicleId, pose.Position);
            }
        }

        /// <summary>Wer in der Wache bleiben oder etwas anderes tun soll, steigt nicht mehr ein.</summary>
        public void CallOff(string unitId) => _boarding.Remove(unitId);

        /// <summary>Jemand kommt umgezogen aus der Wache und geht zu einem Fahrzeug, das woanders steht.</summary>
        internal void BoardFromOutside(string unitId, string vehicleId)
        {
            _boarding.Remove(unitId);
            Board(new[] { unitId }, vehicleId);
        }

        /// <summary>Lässt die ganze Besatzung auf der rechten Fahrzeugseite aussteigen.</summary>
        public void Leave(string vehicleId)
        {
            if (_traffic.IsMoving(vehicleId))
            {
                _feedback.Refuse(vehicleId, RefusalReason.VehicleMoving);
                return;
            }

            int place = 0;
            foreach (string unitId in CrewOf(vehicleId))
            {
                _aboard.Remove(unitId);
                MapPoint beside = PlaceFor(vehicleId, place++);
                _placement.Show(unitId, beside);
                Station?.Welcome(unitId, vehicleId, beside);
                Changed?.Invoke(unitId);
            }
        }

        /// <summary>Eine einzelne Führungskraft steigt aus, die übrige Besatzung bleibt sitzen.</summary>
        /// <param name="place">Platz neben dem Fahrzeug, von vorn gezählt.</param>
        internal void LeaveAlone(string unitId, int place)
        {
            if (!_aboard.TryGetValue(unitId, out string vehicleId) || _traffic.IsMoving(vehicleId))
                return;

            _aboard.Remove(unitId);
            _placement.Show(unitId, PlaceFor(vehicleId, place));
            Changed?.Invoke(unitId);
        }

        private void OnCrewOrderChanged(MoveOrder order)
        {
            if (!order.IsFinished || !_boarding.ContainsKey(order.UnitId) || Station?.IsInside(order.UnitId) == true)
                return;

            if (order.Status == OrderStatus.Completed)
                Arrive(order.UnitId);
            else
                _boarding.Remove(order.UnitId);
        }

        /// <summary>Die Einsatzkraft steht am Fahrzeug und steigt ein.</summary>
        /// <returns>false, wenn das Fahrzeug nicht mehr dort steht.</returns>
        internal bool Arrive(string unitId)
        {
            if (!_boarding.Remove(unitId, out Boarding boarding))
                return false;

            bool stillThere = !_traffic.IsMoving(boarding.VehicleId)
                && _traffic.PoseOf(boarding.VehicleId).Position.DistanceTo(boarding.VehiclePosition) < MaxVehicleShift;
            if (!stillThere)
            {
                _feedback.Refuse(unitId, RefusalReason.VehicleLeft);
                return false;
            }

            _aboard.Add(unitId, boarding.VehicleId);
            _lastVehicle[unitId] = boarding.VehicleId;
            _placement.Hide(unitId);
            Changed?.Invoke(unitId);
            return true;
        }

        /// <summary>Warteplatz neben einem stehenden Fahrzeug, von vorn gezählt.</summary>
        internal MapPoint PlaceBeside(string vehicleId, int index) => PlaceFor(vehicleId, index);

        /// <summary>Neben dem Fahrzeug. Steht es in einer Halle ohne eigenes Personal, treffen sich alle vor dem Tor.</summary>
        private MapPoint PlaceFor(string vehicleId, int index)
        {
            Vehicle vehicle = _traffic.VehicleOf(vehicleId);
            VehiclePose pose = _traffic.PoseOf(vehicleId);
            if (_traffic.IsInHall(vehicleId) && Station?.HasHall(vehicleId) != true)
                return pose.Local(DistanceToGate + index / PlacesAcrossGate * PlaceSpacing, (index % PlacesAcrossGate - 1) * PlaceSpacing);

            double forward = vehicle.Type.Length / 2 - 1 - index * PlaceSpacing;
            return pose.Local(forward, vehicle.Type.Width / 2 + DoorDistance);
        }

        private readonly struct Boarding
        {
            public Boarding(string vehicleId, MapPoint vehiclePosition)
            {
                VehicleId = vehicleId;
                VehiclePosition = vehiclePosition;
            }

            public string VehicleId { get; }
            public MapPoint VehiclePosition { get; }
        }
    }
}
