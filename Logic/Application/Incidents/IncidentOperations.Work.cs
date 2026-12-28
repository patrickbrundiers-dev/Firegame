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
        private const int LegsOfSearch = 8;
        private const int LanesOfSearch = 3;

        /// <summary>Nächster Arbeitsschritt, den Trupps jetzt angehen können. null, solange es brennt, jemand eingeklemmt ist oder nichts zu tun ist.</summary>
        public SiteWork ReadyWork =>
            Incident.Phase == IncidentPhase.Active && Incident.IsExplored && ((!Incident.Fire.IsBurning && !Incident.Fire.HasEmbers) || Incident.IsLineLive) && !Incident.IsUnsafe
                ? Incident.OpenWork : null;

        /// <summary>Lässt Trupps den nächsten Arbeitsschritt erledigen. Danach machen sie mit dem folgenden weiter.</summary>
        public void Work(IEnumerable<string> unitIds)
        {
            if (Allows(SiteCommand.Work, unitIds))
                StartPerSquad(CrewTaskKind.Work, unitIds, Incident.Entrance);
        }

        /// <summary>Dieses Fahrzeug hat das passende Gerät und macht die Arbeit schneller.</summary>
        public static bool IsBestFor(WorkKind kind, VehicleType type) => kind switch
        {
            WorkKind.SweepChimney or WorkKind.SecureRoofPart or WorkKind.RescueAnimal or WorkKind.SawBranch => type.HasLadder,
            WorkKind.OpenDoor or WorkKind.ResetAlarm or WorkKind.SilenceDetector or WorkKind.RescueFromWater or WorkKind.CoolBattery
                or WorkKind.EarthLine or WorkKind.SearchArea => false,
            _ => type.HasHeavyRescueTools
        };

        private string NearestEquipment(MapPoint point) => Water.NearestEquipment(point, type => IsBestFor(ReadyWork.Kind, type));

        /// <summary>Handgerät für den Arbeitsschritt oder null, wenn der Trupp Gerät vom Heck des Fahrzeugs braucht.</summary>
        private static Tool? ToolOf(WorkKind? kind) => kind switch
        {
            WorkKind.OpenDoor => Tool.LockKit,
            WorkKind.SawTree or WorkKind.SawBranch => Tool.Chainsaw,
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
            if (work.Kind == WorkKind.SearchArea)
                WalkOn(task, work);
            work.Advance(seconds * Incident.WorkPace * (hasBest ? PaceWithBestVehicle : 1));
            if (!work.IsDone)
                return;

            WorkCompleted?.Invoke(work.Kind);
            if (Incident.OpenWork != null)
                return;

            foreach (CrewTask other in _tasks.Where(other => other.Kind == CrewTaskKind.Work).ToList())
                Finish(other);
        }

        /// <summary>Suchkette: Die Trupps gehen nebeneinander von West nach Ost durch das Gelände.</summary>
        private void WalkOn(CrewTask task, SiteWork work)
        {
            var leg = (int)(work.Progress * LegsOfSearch);
            if (task.LegOfSearch == leg)
                return;

            task.LegOfSearch = leg;
            int lane = _tasks.Where(other => other.Kind == CrewTaskKind.Work).TakeWhile(other => other != task).Count() % LanesOfSearch;
            MapArea area = Incident.Area;
            _orders.Move(task.UnitIds, new MapPoint(
                area.West + (leg + 0.5) * area.Width / LegsOfSearch, area.South + (lane + 0.5) * area.Depth / LanesOfSearch));
        }

        /// <summary>Ein Arbeitsschritt ist erledigt.</summary>
        public event Action<WorkKind> WorkCompleted;
    }
}
