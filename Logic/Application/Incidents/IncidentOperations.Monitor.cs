using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;

namespace FireCommand.Application.Incidents
{
    /// <summary>Laufender Wasserwerfer auf dem Dach eines Tanklöschfahrzeugs.</summary>
    public sealed class WaterMonitor
    {
        internal WaterMonitor(string vehicleId) => VehicleId = vehicleId;

        public string VehicleId { get; }

        /// <summary>Teil des Brandes, auf den der Strahl zeigt.</summary>
        public FireCell Cell { get; internal set; }

        public bool IsSpraying { get; internal set; }

        /// <summary>Der Werfer bleibt zu, solange ein eigener Trupp im Gebäude ist.</summary>
        public bool IsHeld { get; internal set; }

        internal bool ReportedEmptyTank { get; set; }
    }

    /// <summary>
    /// Wasserwerfer: viel Wasser aus großer Entfernung, ohne dass ein Trupp ans Feuer muss. Er leert den Tank in wenigen
    /// Minuten und ruht, solange jemand im Gebäude ist.
    /// </summary>
    public sealed partial class IncidentOperations
    {
        private const double MonitorLitersPerSecond = 20;
        private const double MonitorRange = 55;

        /// <summary>Der harte Strahl reißt durch die Fenster, vieles davon läuft aber ungenutzt ab.</summary>
        private const double MonitorEffect = 0.35;

        private readonly List<WaterMonitor> _monitors = new List<WaterMonitor>();

        public IReadOnlyList<WaterMonitor> Monitors => _monitors;

        /// <summary>Schaltet den Wasserwerfer eines Tanklöschfahrzeugs ein oder aus.</summary>
        public void ToggleMonitor(string vehicleId)
        {
            if (_monitors.RemoveAll(monitor => monitor.VehicleId == vehicleId) > 0)
                return;

            if (!RefuseIf(Incident.Phase != IncidentPhase.Active, vehicleId, RefusalReason.NoIncident)
                && !RefuseIf(!_traffic.VehicleOf(vehicleId).Type.IsTanker, vehicleId, RefusalReason.NoMonitor)
                && !RefuseIf(!NeedsWater, vehicleId, RefusalReason.NothingBurning)
                && !RefuseIf(_traffic.IsMoving(vehicleId), vehicleId, RefusalReason.VehicleMoving)
                && !RefuseIf(!MonitorReaches(vehicleId), vehicleId, RefusalReason.TooFarForMonitor))
                _monitors.Add(new WaterMonitor(vehicleId));
        }

        private bool MonitorReaches(string vehicleId) => DistanceTo(vehicleId, Incident.Area.Center) <= MonitorRange;

        private void AdvanceMonitors(double seconds)
        {
            _monitors.RemoveAll(monitor => !NeedsWater || Incident.Phase != IncidentPhase.Active
                || _traffic.IsMoving(monitor.VehicleId) || !MonitorReaches(monitor.VehicleId));
            foreach (WaterMonitor monitor in _monitors)
            {
                bool isHeld = _tasks.Any(task => task.IsInside);
                if (isHeld && !monitor.IsHeld)
                    Notify(IncidentNotice.MonitorHeld, monitor.VehicleId);
                monitor.IsHeld = isHeld;
                monitor.IsSpraying = false;
                monitor.Cell = TargetFromOutside(monitor.Cell, _monitors.Where(other => other != monitor).Select(other => other.Cell).ToList());
                if (isHeld || monitor.Cell == null)
                    continue;

                Water.ManPump(monitor.VehicleId);
                double liters = Water.Deliver(monitor.VehicleId, MonitorLitersPerSecond * seconds);
                LitersUsed += liters;
                monitor.IsSpraying = liters > 0;
                Incident.Fire.ApplyWater(monitor.Cell, liters * MonitorEffect, throughWindow: true);
                bool isDry = !monitor.IsSpraying && Water.IsDry(monitor.VehicleId);
                if (isDry && !monitor.ReportedEmptyTank)
                    Notify(IncidentNotice.TankEmpty, monitor.VehicleId);
                monitor.ReportedEmptyTank = isDry;
            }
        }
    }
}
