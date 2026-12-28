using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;

namespace FireCommand.Application.Vehicles
{
    /// <summary>Statusmeldungen der Fahrzeuge, Nummern wie im deutschen Behördenfunk üblich.</summary>
    public enum RadioStatus
    {
        ReadyOnRadio = 1,
        ReadyAtStation = 2,
        OnTheWay = 3,
        AtIncident = 4,
        NotReady = 6,
        PatientAboard = 7
    }

    public static class RadioStatusReport
    {
        public static RadioStatus Of(string vehicleId, RoadTraffic traffic, ControlCenter center)
        {
            if (center.Heat.IsWrecked(vehicleId) || center.EmergencyRoom.IsCleaning(vehicleId))
                return RadioStatus.NotReady;
            if (center.PatientIn(vehicleId) != null)
                return RadioStatus.PatientAboard;

            // Ohne Leitstelle gibt es nur einen Einsatz, für den alle Fahrzeuge da sind.
            Incident incident = (center.AssignmentOf(vehicleId) ?? (center.HasCalls ? null : center.Focused))?.Incident;
            bool active = incident?.Phase == IncidentPhase.Active;
            if (active && traffic.IsMoving(vehicleId))
                return RadioStatus.OnTheWay;
            // Wer in der Halle steht und nicht alarmiert ist, bleibt einsatzbereit, auch wenn es nebenan brennt.
            bool waitsAtStation = center.AssignmentOf(vehicleId) == null && traffic.IsAtStation(vehicleId);
            if (active && !waitsAtStation && traffic.PoseOf(vehicleId).Position.DistanceTo(incident.Entrance) <= WaterSupply.MaxHoseLength)
                return RadioStatus.AtIncident;
            return traffic.IsAtStation(vehicleId) ? RadioStatus.ReadyAtStation : RadioStatus.ReadyOnRadio;
        }
    }
}
