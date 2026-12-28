using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Orders;
using FireCommand.Domain.World;

namespace FireCommand.Application.Dispatch
{
    /// <summary>Abschnitt einer Fahrt im Pendelverkehr.</summary>
    public enum ShuttleStep
    {
        /// <summary>Schläuche abkuppeln und aufsitzen.</summary>
        GettingReady,
        ToHydrant,
        Filling,
        Returning
    }

    /// <summary>
    /// Wasser für Einsatzorte ohne Hydranten: Das Tanklöschfahrzeug speist das Löschfahrzeug am Verteiler. Ist es leer und
    /// kein Hydrant mit Schläuchen erreichbar, holt es von sich aus im Pendelverkehr Nachschub.
    /// </summary>
    public sealed partial class ControlCenter
    {
        private const double FillLitersPerSecond = 20;

        /// <summary>Fast leer lohnt die Fahrt zum Hydranten.</summary>
        private const double ShareToFetch = 0.05;

        /// <summary>Schickt Tanklöschfahrzeuge sofort zum Hydranten und danach wieder an den Einsatzort.</summary>
        public void FetchWater(IEnumerable<string> vehicleIds)
        {
            foreach (string id in vehicleIds.ToList())
            {
                IncidentOperations operations = AssignmentOf(id) ?? Focused;
                if (!_traffic.VehicleOf(id).Type.IsTanker)
                    _feedback.Refuse(id, RefusalReason.NoTanker);
                else if (operations.Incident.Phase != IncidentPhase.Active)
                    _feedback.Refuse(id, RefusalReason.NoIncident);
                else if (!IsManned(id) && !Man(id))
                    _feedback.Refuse(id, RefusalReason.NoCrew);
                else if (HydrantToFill(id) == null)
                    _feedback.Refuse(id, RefusalReason.NoHydrantFree);
                else
                    _assignments[id].Begin(VehicleMission.Shuttle, operations);
            }
        }

        /// <summary>Warum dieses Tanklöschfahrzeug gerade kein Wasser holen kann, oder null. Eine fehlende Besatzung sitzt von selbst auf.</summary>
        public RefusalReason? ObstacleToFetchWater(string id) =>
            !_traffic.VehicleOf(id).Type.IsTanker ? RefusalReason.NoTanker
            : (AssignmentOf(id) ?? Focused).Incident.Phase != IncidentPhase.Active ? RefusalReason.NoIncident
            : HydrantToFill(id) == null ? RefusalReason.NoHydrantFree : (RefusalReason?)null;

        public ShuttleStep ShuttleStepOf(string vehicleId) => _assignments[vehicleId].Step;

        private void SupplyWater(string id, Assignment assignment)
        {
            IncidentOperations operations = assignment.Operations;
            if (operations.Incident.Phase != IncidentPhase.Active || !operations.NeedsWater || operations.Monitors.Any(monitor => monitor.VehicleId == id && monitor.IsSpraying)
                || Water.TryFeed(id))
                return;

            bool isEmpty = Water.LitersIn(id) <= _traffic.VehicleOf(id).Type.TankLiters * ShareToFetch;
            bool isSupplied = Water.Hydrants.ContainsKey(id) || operations.HydrantForAttack != null
                || (operations.PumpForAttack is { } pump && Water.Hydrants.ContainsKey(pump));
            // Wer gerade löscht, bleibt dabei. Der Spieler kann den Trupp trotzdem schicken.
            bool isIdle = MembersOf(id).All(unitId => Roster.TaskOf(unitId) == null);
            if (isEmpty && !isSupplied && isIdle && HydrantToFill(id) != null)
                assignment.Begin(VehicleMission.Shuttle, operations);
        }

        private void Shuttle(string id, Assignment assignment)
        {
            if (assignment.Operations.Incident.Phase != IncidentPhase.Active && assignment.Step != ShuttleStep.Returning)
            {
                assignment.Begin(VehicleMission.OnScene, assignment.Operations);
                return;
            }

            OrderStatus? status = _vehicleOrders.LatestOrderOf(id)?.Status;
            switch (assignment.Step)
            {
                case ShuttleStep.GettingReady:
                    if (!IsReadyToDrive(id))
                        break;
                    if (HydrantToFill(id) is not { } hydrant)
                    {
                        assignment.Begin(VehicleMission.OnScene, assignment.Operations);
                        break;
                    }

                    _vehicleOrders.Move(new[] { id }, PlaceAt(id, hydrant));
                    assignment.Step = ShuttleStep.ToHydrant;
                    break;
                case ShuttleStep.ToHydrant:
                    if (status == OrderStatus.Completed)
                        assignment.Step = ShuttleStep.Filling;
                    else if (status is OrderStatus.Cancelled or OrderStatus.Failed)
                        assignment.Begin(VehicleMission.OnScene, assignment.Operations);
                    break;
                case ShuttleStep.Filling:
                    if (!Water.FillUp(id, FillLitersPerSecond * SecondsBetweenAttempts))
                        break;
                    _vehicleOrders.Move(new[] { id }, StopFor(id, assignment.Operations));
                    assignment.Step = ShuttleStep.Returning;
                    break;
                case ShuttleStep.Returning:
                    if (status is OrderStatus.Completed or OrderStatus.Cancelled or OrderStatus.Failed)
                        assignment.Begin(VehicleMission.OnScene, assignment.Operations);
                    break;
            }
        }

        private MapPoint PlaceAt(string vehicleId, Hydrant hydrant) =>
            _traffic.CanReach(vehicleId, hydrant.Position) ? hydrant.Position : _roads.PointAt(_roads.NearestTo(hydrant.Position, skipDriveways: true));

        /// <summary>Nächster Hydrant ohne Schlauch, zu dem kein anderes Fahrzeug unterwegs ist.</summary>
        private Hydrant HydrantToFill(string vehicleId) => _hydrants.Where(hydrant => Water.Hydrants.Values.All(used => used.Id != hydrant.Id))
            .OrderBy(hydrant => _traffic.PoseOf(vehicleId).Position.DistanceTo(hydrant.Position)).FirstOrDefault();
    }
}
