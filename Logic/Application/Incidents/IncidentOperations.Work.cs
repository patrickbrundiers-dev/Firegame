using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    /// <summary>Technische Hilfe: Bäume, Öl, Türen, Keller, Gefahrstoffe und Ähnliches.</summary>
    public sealed partial class IncidentOperations
    {
        private const double PaceWithBestVehicle = 1.8;

        /// <summary>Nächster Arbeitsschritt, den Trupps jetzt angehen können. null, solange es brennt, jemand eingeklemmt ist oder nichts zu tun ist.</summary>
        public SiteWork ReadyWork =>
            Incident.Phase == IncidentPhase.Active && Incident.IsExplored && !Incident.Fire.IsBurning && !Incident.Fire.HasEmbers && !Incident.IsUnsafe
                ? Incident.OpenWork : null;

        /// <summary>Lässt Trupps den nächsten Arbeitsschritt erledigen. Danach machen sie mit dem folgenden weiter.</summary>
        public void Work(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds)
                && !RefuseAll(unitIds, !Incident.IsExplored, RefusalReason.NotExplored)
                && !RefuseAll(unitIds, Incident.Fire.IsBurning || Incident.Fire.HasEmbers, RefusalReason.StillBurning)
                && !RefuseAll(unitIds, ReadyWork == null, RefusalReason.NothingToDo))
                StartPerSquad(CrewTaskKind.Work, unitIds, Incident.Entrance);
        }

        /// <summary>Dieses Fahrzeug hat das passende Gerät und macht die Arbeit schneller.</summary>
        public static bool IsBestFor(WorkKind kind, VehicleType type) => kind switch
        {
            WorkKind.SweepChimney or WorkKind.SecureRoofPart or WorkKind.RescueAnimal => type.HasLadder,
            WorkKind.OpenDoor or WorkKind.ResetAlarm or WorkKind.SilenceDetector or WorkKind.RescueFromWater => false,
            _ => type.HasHeavyRescueTools
        };

        private string NearestEquipment(MapPoint point) => Water.NearestEquipment(point, type => IsBestFor(ReadyWork.Kind, type));

        /// <summary>Handgerät für den Arbeitsschritt oder null, wenn der Trupp Gerät vom Heck des Fahrzeugs braucht.</summary>
        private static Tool? ToolOf(WorkKind? kind) => kind switch
        {
            WorkKind.OpenDoor => Tool.LockKit,
            WorkKind.SawTree => Tool.Chainsaw,
            WorkKind.SpreadBinder or WorkKind.SweepBinder or WorkKind.CollectHazmat => Tool.Absorbent,
            _ => null
        };

        private void AdvanceWork(CrewTask task, double seconds)
        {
            SiteWork work = ReadyWork;
            if (work == null)
            {
                Finish(task);
                return;
            }

            bool hasBest = _traffic.Vehicles.Any(vehicle => IsBestFor(work.Kind, vehicle.Type) && Water.Reaches(vehicle.Id, task.Destination));
            if (work.Kind is WorkKind.SealLeak or WorkKind.CollectHazmat)
                _roster.Contaminate(task.UnitIds);
            work.Advance(seconds * Incident.WorkPace * (hasBest ? PaceWithBestVehicle : 1));
            if (!work.IsDone)
                return;

            WorkCompleted?.Invoke(work.Kind);
            if (Incident.OpenWork != null)
                return;

            foreach (CrewTask other in _tasks.Where(other => other.Kind == CrewTaskKind.Work).ToList())
                Finish(other);
        }

        /// <summary>Ein Arbeitsschritt ist erledigt.</summary>
        public event Action<WorkKind> WorkCompleted;
    }
}
