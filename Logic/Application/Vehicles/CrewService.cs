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

    /// <summary>Verwaltet, wer in welchem Fahrzeug sitzt. Zum Einsteigen gehen die Kräfte zuerst zum Fahrzeug.</summary>
    public sealed class CrewService
    {
        private const double DoorDistance = 1.2;
        private const double PlaceSpacing = 1.3;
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

                Vehicle vehicle = _traffic.VehicleOf(vehicleId);
                int reserved = _boarding.Count(entry => entry.Value.VehicleId == vehicleId && entry.Key != unitId);
                int place = CrewOf(vehicleId).Count + reserved;
                if (place >= vehicle.Type.Seats)
                {
                    _feedback.Refuse(vehicleId, RefusalReason.VehicleFull);
                    return;
                }

                VehiclePose pose = _traffic.PoseOf(vehicleId);
                _crewOrders.Move(new[] { unitId }, PlaceBeside(vehicle, pose, reserved));
                _boarding[unitId] = new Boarding(vehicleId, pose.Position);
            }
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
                _placement.Show(unitId, PlaceBeside(_traffic.VehicleOf(vehicleId), _traffic.PoseOf(vehicleId), place++));
                Changed?.Invoke(unitId);
            }
        }

        private void OnCrewOrderChanged(MoveOrder order)
        {
            if (!order.IsFinished || !_boarding.TryGetValue(order.UnitId, out Boarding boarding))
                return;

            _boarding.Remove(order.UnitId);
            if (order.Status != OrderStatus.Completed)
                return;

            bool stillThere = !_traffic.IsMoving(boarding.VehicleId)
                && _traffic.PoseOf(boarding.VehicleId).Position.DistanceTo(boarding.VehiclePosition) < MaxVehicleShift;
            if (!stillThere)
            {
                _feedback.Refuse(order.UnitId, RefusalReason.VehicleLeft);
                return;
            }

            _aboard.Add(order.UnitId, boarding.VehicleId);
            _lastVehicle[order.UnitId] = boarding.VehicleId;
            _placement.Hide(order.UnitId);
            Changed?.Invoke(order.UnitId);
        }

        private static MapPoint PlaceBeside(Vehicle vehicle, VehiclePose pose, int index)
        {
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
