using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.World;

namespace FireCommand.Application.Dispatch
{
    /// <summary>Uhrzeit, Wetter, Dienstzeiten, Alarmstufe und Dekontamination.</summary>
    public sealed partial class ControlCenter
    {
        private const int BurningRoomsForAlarmLevel = 4;
        private const int PatientsForAlarmLevel = 4;
        private const int IncidentsForAlarmLevel = 4;

        private readonly HashSet<IncidentOperations> _causesOfAlarmLevel = new HashSet<IncidentOperations>();
        private double _shiftSeconds;

        public ShiftConditions Conditions { get; }

        public Weather Weather { get; }

        /// <summary>Uhrzeit im Spiel, 0 bis 24.</summary>
        public double Hour => Conditions.HourAfter(_shiftSeconds);

        /// <summary>Erhöhte Alarmstufe: Fahrzeuge außerhalb ihrer Dienstzeit und alle Freiwilligen kommen, kleine Notrufe übernehmen die Nachbarn.</summary>
        public bool IsAlarmLevelRaised => _causesOfAlarmLevel.Count > 0;

        /// <summary>Reicht die Lage für eine höhere Alarmstufe? Entscheiden kann das nur, wer am Einsatzort führt.</summary>
        public bool CanRaiseAlarmLevel => HasCalls && !IsAlarmLevelRaised && IsMajorSituation
            && Active.Any(operations => operations.CommandLevel != CommandLevel.None);

        private IEnumerable<IncidentOperations> Active => _operations.Where(operations => operations.Incident.Phase == IncidentPhase.Active);

        private bool IsMajorSituation
        {
            get
            {
                List<Incident> known = Active.Where(IsAnswered).Select(operations => operations.Incident).ToList();
                return known.Count >= IncidentsForAlarmLevel || known.Any(incident => incident.Fire.HasCollapsed)
                    || known.Sum(incident => incident.Fire.Cells.Count(cell => cell.State == FireCellState.Burning)) >= BurningRoomsForAlarmLevel
                    || known.Sum(incident => incident.Patients.Count(patient => patient.State == PatientState.OnScene)) >= PatientsForAlarmLevel;
            }
        }

        /// <summary>Gilt, bis alle Einsätze abgeschlossen sind, die jetzt laufen.</summary>
        public void RaiseAlarmLevel()
        {
            if (!CanRaiseAlarmLevel)
                return;

            _causesOfAlarmLevel.UnionWith(Active);
            Volunteers.IsFullAlarm = true;
            Notified?.Invoke(Focused, IncidentNotice.AlarmLevelRaised, null);
        }

        /// <summary>Hat die Besatzung laut Dienstplan gerade Dienst? Bei erhöhter Alarmstufe kommt jeder.</summary>
        public bool IsOnDuty(string vehicleId) => IsAlarmLevelRaised || DutyHours.IsOnDuty(vehicleId, Hour);

        private void TickConditions(double seconds)
        {
            _shiftSeconds += seconds;
            Weather.Tick(seconds);
            _traffic.Grip = Weather.Grip;
            Volunteers.IsNight = DutyHours.IsNight(Hour);
            foreach (IncidentOperations operations in _operations)
                operations.Incident.Fire.SetWeather(Weather.PushEast, Weather.Rain);
            if (_causesOfAlarmLevel.Count > 0 && _causesOfAlarmLevel.All(operations => operations.Incident.Phase == IncidentPhase.Closed))
            {
                _causesOfAlarmLevel.Clear();
                Volunteers.IsFullAlarm = false;
                Notified?.Invoke(Focused, IncidentNotice.AlarmLevelLowered, null);
            }

            Roster.Decontaminate(seconds, HasAirSupply);
        }
    }
}
