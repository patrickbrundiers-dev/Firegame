using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application
{
    /// <summary>Sagt der Oberfläche vorab, welche Befehle für die Auswahl gerade gehen. Ändert dabei nichts.</summary>
    public sealed partial class TacticalCommands
    {
        /// <returns>Grund, aus dem gerade niemand aus der Auswahl den Auftrag annimmt, oder null.</returns>
        public RefusalReason? ObstacleTo(SiteCommand command)
        {
            // Ein zweites Mal zu erkunden bringt nichts Neues.
            if (command == SiteCommand.Explore && Operations.Incident.IsExplored)
                return RefusalReason.AlreadyExplored;
            if (command is SiteCommand.Triage or SiteCommand.Treat or SiteCommand.LoadPatient)
                return ObstacleTo(command, CrewsOf(type => type.IsMedical));
            if (command == SiteCommand.CordonOff)
                return ObstacleTo(command, CrewsOf(type => type.IsPolice));

            List<string> units = SquadsOrLeaders(SelectedUnits);
            if (units.Count > 0 || command != SiteCommand.StartFireAttack)
                return ObstacleTo(command, units);

            // Bei Fahrzeugen sitzt die Besatzung für den Löschangriff erst noch ab.
            return Operations.ObstacleTo(command, units) ?? (Operations.CanReachFire ? (RefusalReason?)null : RefusalReason.NoPumpNearby);
        }

        private RefusalReason? ObstacleTo(SiteCommand command, List<string> units) =>
            Operations.ObstacleTo(command, units) ?? (units.Count == 0 ? RefusalReason.NoCrew : (RefusalReason?)null);

        /// <summary>Warum gerade keins der ausgewählten Fahrzeuge losfahren kann, oder null.</summary>
        /// <param name="target">Mit Ziel zählt auch, ob dort ein Halteplatz frei ist.</param>
        public RefusalReason? ObstacleToDrive(MapPoint? target = null) => ObstacleOf(SelectedVehicles, id => ObstacleToDrive(id)
            ?? (target is { } place && !Traffic.CanReach(id, place) ? RefusalReason.NoRoadNearby : (RefusalReason?)null));

        public RefusalReason? ObstacleToLeave() => ObstacleOf(SelectedVehicles, id =>
            Operations.RescueLadder == id ? RefusalReason.LadderBusy
            : Traffic.IsMoving(id) ? RefusalReason.VehicleMoving
            : Crew.CrewOf(id).Count == 0 ? RefusalReason.NoCrew : (RefusalReason?)null);

        public RefusalReason? ObstacleToLadder() => ObstacleOf(SelectedLadders, id =>
            Center.All.Any(operations => operations.RescueLadder == id) ? RefusalReason.LadderBusy
            : LadderAttackOf(id) != null ? (RefusalReason?)null : Ladders.ObstacleToToggle(id));

        public RefusalReason? ObstacleToLadderRescue() => ObstacleOf(SelectedLadders.Take(1), Operations.ObstacleToLadderRescue);

        public RefusalReason? ObstacleToLadderAttack() => ObstacleOf(SelectedLadders, id =>
            LadderAttackOf(id) != null ? null : Operations.ObstacleToLadderAttack(id));

        public RefusalReason? ObstacleToMonitor() => ObstacleOf(SelectedTankers, Operations.ObstacleToMonitor);

        public RefusalReason? ObstacleToFetchWater() => ObstacleOf(SelectedTankers, id => Center.ObstacleToFetchWater(id));

        /// <summary>Warum niemand aus der Auswahl in dieses Fahrzeug einsteigen kann, oder null.</summary>
        public RefusalReason? ObstacleToBoard(string vehicleId) => Traffic.IsMoving(vehicleId)
            ? RefusalReason.VehicleMoving
            : ObstacleOf(SelectedUnits, id => !IsOwnVehicle(id, vehicleId) ? RefusalReason.OtherService
                : Crew.VehicleOf(id) != null ? RefusalReason.UnitAboard
                : Center.Roster.IsContaminated(id) ? RefusalReason.Contaminated
                : Crew.CrewOf(vehicleId).Count >= Traffic.VehicleOf(vehicleId).Type.Seats ? RefusalReason.VehicleFull : (RefusalReason?)null);

        /// <summary>Läuft bei der Auswahl etwas, das sich abbrechen lässt?</summary>
        public bool CanCancel =>
            SelectedUnits.Any(id => Center.Roster.TaskOf(id) != null || Center.Roster.AttackOf(Center.Roster[id].SquadId) != null || IsRunning(CrewOrders.LatestOrderOf(id)))
            || SelectedVehicles.Any(id => LadderAttackOf(id) != null || IsRunning(VehicleOrders.LatestOrderOf(id)));

        private static bool IsRunning(MoveOrder order) => order != null && order.Status is not (OrderStatus.Completed or OrderStatus.Failed or OrderStatus.Cancelled);

        private IEnumerable<string> SelectedLadders => SelectedVehicles.Where(id => Traffic.VehicleOf(id).Type.HasLadder);

        private IEnumerable<string> SelectedTankers => SelectedVehicles.Where(id => Traffic.VehicleOf(id).Type.IsTanker);

        private RefusalReason? ObstacleToDrive(string id) =>
            Crew.CrewOf(id).Count == 0 ? RefusalReason.NoCrew
            : Center.PatientIn(id) != null ? RefusalReason.PatientAboard
            : Center.Heat.IsWrecked(id) ? RefusalReason.VehicleWrecked
            : Operations.Water.HasHoses(id) ? RefusalReason.HosesConnected
            : Ladders.StateOf(id) != LadderState.Stowed ? RefusalReason.LadderRaised : (RefusalReason?)null;

        private bool IsOwnVehicle(string unitId, string vehicleId)
        {
            VehicleType type = Traffic.VehicleOf(vehicleId).Type;
            Firefighter unit = Center.Roster.Units.FirstOrDefault(other => other.Id == unitId);
            return unit == null || (unit.IsMedical == type.IsMedical && unit.IsPolice == type.IsPolice);
        }

        /// <summary>Ein Befehl geht, sobald einer aus der Auswahl ihn ausführen kann.</summary>
        private static RefusalReason? ObstacleOf(IEnumerable<string> ids, Func<string, RefusalReason?> obstacleOf)
        {
            RefusalReason? first = null;
            foreach (string id in ids)
            {
                RefusalReason? reason = obstacleOf(id);
                if (reason == null)
                    return null;
                first ??= reason;
            }

            return first;
        }
    }
}
