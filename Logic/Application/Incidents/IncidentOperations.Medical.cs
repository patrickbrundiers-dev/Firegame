using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    /// <summary>Rettungsdienst: Sichten, Versorgen und Transport in der Reihenfolge der Dringlichkeit.</summary>
    public sealed partial class IncidentOperations
    {
        private const double SecondsToAssess = 5;

        /// <summary>Liegt hier jemand, um den sich der Rettungsdienst kümmern kann?</summary>
        public bool IsPatientHere => Incident.Phase == IncidentPhase.Active && Incident.Waiting.Any();

        /// <summary>Verletzte warten noch auf die Sichtung.</summary>
        public bool NeedsTriage => Incident.Phase == IncidentPhase.Active && Incident.Unassessed != null;

        /// <summary>Lässt einen Trupp alle Verletzten der Reihe nach sichten.</summary>
        public void Triage(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds) && !RefuseAll(unitIds, !NeedsTriage, RefusalReason.NoPatient))
                StartPerSquad(CrewTaskKind.Triage, unitIds, Incident.PlaceOf(Incident.Unassessed));
        }

        /// <summary>Lässt Rettungskräfte versorgen, jeden Trupp die dringendste Person, um die sich noch niemand kümmert.</summary>
        public void Treat(IEnumerable<string> unitIds)
        {
            if (!IsActive(unitIds) || RefuseAll(unitIds, !IsPatientHere, RefusalReason.NoPatient))
                return;

            foreach (List<string> squad in SquadsOf(unitIds))
            {
                Patient patient = PatientToTreat(squad) ?? Incident.Patient;
                StartPerSquad(CrewTaskKind.Treat, squad, Incident.PlaceOf(patient), patient: patient);
            }
        }

        /// <summary>Bringt die dringendste transportfähige Person in den nächsten freien Rettungswagen.</summary>
        public void LoadPatient(IEnumerable<string> unitIds)
        {
            if (!IsActive(unitIds) || RefuseAll(unitIds, !IsPatientHere, RefusalReason.NoPatient)
                || RefuseAll(unitIds, !Incident.Waiting.Any(patient => patient.IsReadyForTransport), RefusalReason.PatientNotReady))
                return;

            foreach (List<string> squad in SquadsOf(unitIds))
            {
                Patient patient = Incident.Waiting.FirstOrDefault(p => p.IsReadyForTransport && !IsCaredForByOthers(p, squad[0], CrewTaskKind.LoadPatient));
                if (patient != null)
                    StartPerSquad(CrewTaskKind.LoadPatient, squad, Incident.PlaceOf(patient), patient: patient);
            }
        }

        /// <summary>
        /// Wen dieser Trupp als Nächstes versorgen sollte, sonst null. Ein Notarzt geht zuerst zu denen, die ihn brauchen,
        /// auch wenn dort schon jemand behandelt.
        /// </summary>
        internal Patient PatientToTreat(IReadOnlyList<string> squad)
        {
            bool isDoctor = squad.Any(IsDoctor);
            return Incident.Waiting.Where(patient => !patient.IsReadyForTransport || (isDoctor && patient.NeedsDoctor))
                .Where(patient => !IsCaredForByOthers(patient, squad[0], CrewTaskKind.LoadPatient))
                .OrderBy(patient => isDoctor && patient.NeedsDoctor ? 0 : 1)
                .ThenBy(patient => IsCaredForByOthers(patient, squad[0], CrewTaskKind.Treat) ? 1 : 0)
                .FirstOrDefault();
        }

        private bool IsDoctor(string unitId) => _roster[unitId].Role == CrewRole.Doctor;

        private List<List<string>> SquadsOf(IEnumerable<string> unitIds) =>
            unitIds.GroupBy(id => _roster[id].SquadId).Select(squad => squad.ToList()).ToList();

        private bool IsCaredForByOthers(Patient patient, string unitId, CrewTaskKind kind) =>
            _tasks.Any(task => task.Kind == kind && task.Patient == patient && !task.UnitIds.Contains(unitId));

        private void AssessPatients(CrewTask task, double seconds)
        {
            Patient next = Incident.Unassessed;
            if (next != null && !Countdown(task, seconds * Incident.WorkPace))
                return;

            if (Incident.Scenario.IsMedical && !Incident.IsExplored)
                Explore();
            next?.Assess();
            if (NeedsTriage)
            {
                task.Destination = Incident.PlaceOf(Incident.Unassessed);
                task.Phase = CrewTaskPhase.Approaching;
                _orders.Move(task.UnitIds, task.Destination);
                return;
            }

            Finish(task);
            if (next != null)
                Notify(IncidentNotice.TriageDone, task.SquadId);
        }

        private void TreatPatient(CrewTask task, double seconds)
        {
            Patient patient = task.Patient;
            if (patient.State != PatientState.OnScene)
            {
                Finish(task);
                return;
            }

            if (Incident.Scenario.IsMedical && !Incident.IsExplored)
                Explore();
            patient.Treat(seconds * Incident.WorkPace * (task.HasEquipment ? 1 : PaceWithoutTools), task.UnitIds.Any(IsDoctor));
            if (!patient.IsReadyForTransport)
                return;

            // Alle Helfer an dieser Person hören zugleich auf, gemeldet wird nur einmal.
            foreach (CrewTask other in _tasks.Where(t => t.Kind == CrewTaskKind.Treat && t.Patient == patient && t.Phase == CrewTaskPhase.Working).ToList())
                Finish(other);
            Notify(patient.NeedsDoctor ? IncidentNotice.DoctorNeeded : IncidentNotice.PatientTreated, task.SquadId);
        }

        private void LoadPatient(CrewTask task, double seconds)
        {
            if (task.Patient.State != PatientState.OnScene)
            {
                Finish(task);
            }
            else if (_traffic.IsMoving(task.SupplierId) || !CanTakePatient(task.SupplierId))
            {
                Finish(task);
                _feedback.Refuse(task.UnitIds[0], RefusalReason.NoAmbulanceNearby);
            }
            else if (!Countdown(task, seconds))
            {
                return;
            }
            else if (!task.CarriesStretcher)
            {
                task.CarriesStretcher = true;
                task.Phase = CrewTaskPhase.Approaching;
                double toRear = _traffic.VehicleOf(task.SupplierId).Type.Length / 2 + DistanceBehindAmbulance;
                _orders.Move(task.UnitIds, _traffic.PoseOf(task.SupplierId).Local(-toRear, 0));
            }
            else
            {
                task.Patient.Load();
                Finish(task);
                PatientLoaded?.Invoke(task.SupplierId, task.Patient);
                Notify(IncidentNotice.PatientLoaded, task.SupplierId);
            }
        }

        private string NearestAmbulance(MapPoint point, string bearer)
        {
            return _traffic.Vehicles.Where(v => v.Type.CarriesPatients && !_traffic.IsMoving(v.Id) && CanTakePatient(v.Id))
                .Select(v => v.Id)
                .Where(id => !_tasks.Any(task => task.Kind == CrewTaskKind.LoadPatient && task.SupplierId == id && !task.UnitIds.Contains(bearer)))
                .Where(id => DistanceTo(id, point) <= MaxDistanceToAmbulance)
                .OrderBy(id => DistanceTo(id, point))
                .FirstOrDefault();
        }
    }
}
