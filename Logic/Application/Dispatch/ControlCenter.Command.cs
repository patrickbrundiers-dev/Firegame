using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;

namespace FireCommand.Application.Dispatch
{
    /// <summary>
    /// Gruppenführer und Einsatzleiter handeln am Einsatzort von sich aus: absitzen, erkunden, führen. Ein Befehl des Spielers
    /// geht vor, bis er ihnen die Führung wieder überlässt oder das Fahrzeug neu ausrückt.
    /// </summary>
    public sealed partial class ControlCenter
    {
        private const double SecondsBetweenDecisions = 1;

        private readonly HashSet<string> _leaders;
        private readonly HashSet<string> _ledByPlayer = new HashSet<string>();
        private double _secondsToDecision;

        /// <summary>Überlässt Führungskräften wieder selbst, was sie tun.</summary>
        internal void ReturnLead(IEnumerable<string> unitIds) => _ledByPlayer.ExceptWith(unitIds.ToList());

        /// <summary>Führungskräfte, deren Fahrzeug am Einsatzort steht und die selbstständig handeln.</summary>
        private IEnumerable<string> LeadersAt(IncidentOperations operations) =>
            _leaders.Where(id => !_ledByPlayer.Contains(id) && PlaceOfDuty(id) == operations);

        private IncidentOperations PlaceOfDuty(string unitId)
        {
            if (!_homeVehicle.TryGetValue(unitId, out string vehicleId))
                return null;

            IncidentOperations operations = AssignmentOf(vehicleId) ?? (HasCalls ? null : Focused);
            bool hasArrived = MissionOf(vehicleId) is VehicleMission.None or VehicleMission.OnScene
                && !_traffic.IsMoving(vehicleId) && !_traffic.IsAtStation(vehicleId);
            return hasArrived && operations?.Incident.Phase == IncidentPhase.Active && !operations.Incident.Scenario.IsMedical
                && _traffic.PoseOf(vehicleId).Position.DistanceTo(operations.Incident.Entrance) < SiteRadius ? operations : null;
        }

        private void LeadOnScene(double seconds)
        {
            _secondsToDecision -= seconds;
            if (_secondsToDecision > 0)
                return;

            _secondsToDecision = SecondsBetweenDecisions;
            foreach (IncidentOperations operations in _operations.Where(o => o.Incident.Phase == IncidentPhase.Active))
            {
                foreach (var squad in LeadersAt(operations).GroupBy(id => Roster[id].SquadId).ToList())
                {
                    List<string> units = squad.OrderBy(id => id).ToList();
                    for (int i = 0; i < units.Count; i++)
                        _crew.LeaveAlone(units[i], i);
                    bool isFree = units.All(id => _crew.VehicleOf(id) == null && Roster.TaskOf(id) == null
                        && _crewOrders.LatestOrderOf(id)?.IsFinished != false);
                    if (isFree)
                        operations.TakeCommand(units, _homeVehicle[units[0]]);
                }
            }
        }
    }
}
