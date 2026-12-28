using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    /// <summary>Was passiert, wenn das Wasser knapp wird, verschlossene Tore und Trupps ohne Aufgabe.</summary>
    public sealed partial class IncidentOperations
    {
        private const double ShareOfLowTank = 0.25;

        /// <summary>So lange wartet ein Trupp am Feuer im Gebäude auf Wasser, dann geht er heraus.</summary>
        private const double MaxSecondsWithoutWater = 6;

        private const double SecondsToOpenGate = 14;
        private const double DistanceToGate = 1.3;

        private readonly HashSet<string> _reportedLowTanks = new HashSet<string>();

        /// <summary>Garage mit Feuer oder Glut, deren Tor noch zu ist. null, wenn keins zu öffnen ist.</summary>
        public FireCell GateToOpen => Incident.Fire.Cells
            .Where(cell => cell.HasLockedGate && (cell.State == FireCellState.Burning || cell.Embers > 0))
            .OrderByDescending(cell => cell.Intensity).FirstOrDefault();

        /// <summary>Gibt gerade ein Trupp Wasser ab?</summary>
        internal bool IsWaterOnFire => _tasks.Any(task => task.Kind == CrewTaskKind.AttackOutside && task.IsSpraying);

        private MapPoint PlaceAtGate
        {
            get
            {
                MapPoint side = Incident.SouthSideOf(GateToOpen);
                return new MapPoint(side.X, side.Z - DistanceToGate);
            }
        }

        /// <summary>Lässt einen Trupp das Tor der brennenden Garage mit dem Trennschleifer öffnen.</summary>
        public void OpenGate(IEnumerable<string> unitIds)
        {
            if (!IsActive(unitIds) || RefuseAll(unitIds, !Incident.IsExplored, RefusalReason.NotExplored)
                || RefuseAll(unitIds, GateToOpen == null, RefusalReason.NothingToDo))
                return;

            List<string> ids = unitIds.ToList();
            StartPerSquad(CrewTaskKind.OpenGate, ids.Where(id => _roster[id].SquadId == _roster[ids[0]].SquadId), PlaceAtGate);
        }

        private void CompleteGate(CrewTask task)
        {
            bool isProtected = IsProtectedAtGate(task) || IsPartOfAttack(task);
            Incident.Fire.OpenGate(task.Cell);
            bool isFlashing = task.Cell.IsFlashing;
            Finish(task);
            if (isFlashing && !isProtected)
            {
                Incident.EmergencyRetreats++;
                Hurt(task);
            }

            Notify(!isFlashing ? IncidentNotice.GateOpened : isProtected ? IncidentNotice.GateFlash : IncidentNotice.GateFlashUnprotected, task.SquadId);
        }

        /// <summary>Atemschutz und ein Rohr, das schon Wasser abgibt, halten die Flammen beim Öffnen zurück.</summary>
        private bool IsProtectedAtGate(CrewTask task) => HaveApparatus(task.UnitIds) && IsWaterOnFire;

        private bool IsPartOfAttack(CrewTask task) => _roster.AttackOf(task.SquadId) != null;

        /// <summary>Im Löschangriff geht ein Trupp ohne Deckung seitlich vom Tor vor. Das ist sicher, dauert aber doppelt so lange.</summary>
        private double PaceAtGate(CrewTask task) => IsPartOfAttack(task) && !IsProtectedAtGate(task) ? 0.5 : 1;

        /// <summary>Die Flammen treffen den am Tor. Allein kann sich niemand forttragen lassen, dann bleibt es beim Schrecken.</summary>
        private void Hurt(CrewTask task)
        {
            if (task.UnitIds.Count < MinSquadSize || Incident.AddHurtFirefighter(task.UnitIds[0]) is not { } patient)
                return;

            _roster.MarkHurt(patient.UnitId);
            patient.CarriedBy = task.UnitIds[1];
            _orders.Move(task.UnitIds, Incident.PlaceOf(patient));
            Notify(IncidentNotice.FirefighterHurt, task.SquadId);
        }

        private void BringHurtToSafety()
        {
            foreach (Patient patient in Incident.Patients.Where(patient => patient.CarriedBy != null))
            {
                if (_orders.LatestOrderOf(patient.CarriedBy)?.IsFinished != false || TaskOf(patient.CarriedBy) != null || patient.State != PatientState.OnScene)
                    patient.CarriedBy = null;
            }
        }

        /// <summary>Ohne Wasser bleibt kein Trupp bei einem Feuer im Gebäude. Der Rückzug ist kein Notfall, solange er rechtzeitig kommt.</summary>
        private void WatchForWater(CrewTask task, double seconds)
        {
            task.SecondsWithoutWater = task.IsWithoutWater ? task.SecondsWithoutWater + seconds : 0;
            if (task.Kind != CrewTaskKind.AttackInside || !task.IsInside || task.Phase == CrewTaskPhase.Leaving || task.SecondsWithoutWater < MaxSecondsWithoutWater)
                return;

            StartLeaving(task);
            Notify(IncidentNotice.RetreatNoWater, task.SquadId);
        }

        /// <summary>Der Maschinist meldet einmal, wenn der Tank zur Neige geht und nichts nachkommt.</summary>
        private void WatchTanks()
        {
            foreach (string pump in _tasks.Where(task => task.UsesNozzle).Select(task => task.SupplierId).Distinct())
            {
                double share = Water.LitersIn(pump) / _traffic.VehicleOf(pump).Type.TankLiters;
                if (share > ShareOfLowTank * 2)
                    _reportedLowTanks.Remove(pump);
                else if (share < ShareOfLowTank && share > 0 && !Water.Hydrants.ContainsKey(pump) && !Water.IsFed(pump) && _reportedLowTanks.Add(pump))
                    Notify(IncidentNotice.TankLow, pump);
            }
        }

        /// <summary>Wer im Löschangriff gerade nichts zu tun hat, wartet am Löschfahrzeug, statt am Einsatzort herumzustehen.</summary>
        /// <param name="place">Platz am Fahrzeug, von vorn gezählt.</param>
        internal void WaitAtVehicle(IReadOnlyList<string> unitIds, int place)
        {
            string pump = PumpForAttack;
            if (pump == null)
                return;

            for (int i = 0; i < unitIds.Count; i++)
                _orders.Move(new[] { unitIds[i] }, _crew.PlaceBeside(pump, place + i));
        }

        /// <summary>Löst einen Trupp vom Rohr, damit er das nächste Tor öffnet.</summary>
        internal void PutDownNozzle(IReadOnlyList<string> unitIds) => ReleaseTasks(unitIds);
    }
}
