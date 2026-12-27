using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;

namespace FireCommand.Application.Incidents
{
    /// <summary>Was im Einsatz als Nächstes sinnvoll ist.</summary>
    public enum GuideStep
    {
        /// <summary>Kein Einsatz oder schon ausgewertet.</summary>
        None,
        WaitForAlarm,
        BoardCrew,
        DriveToIncident,
        WaitForArrival,
        LeaveVehicle,
        Explore,
        SecureFuel,
        FreeTrapped,
        RescuePerson,
        ConnectHydrant,
        ExtinguishFire,
        /// <summary>Ein Strahlrohr reicht nicht, ein weiterer Trupp ist frei.</summary>
        ReinforceAttack,
        WaitForCrews
    }

    /// <summary>
    /// Leitet aus der Lage einen Vorschlag für neue Spieler ab. Der Vorschlag ist nur ein Hinweis,
    /// ausgeführt wird nichts.
    /// </summary>
    public static class IncidentGuide
    {
        private const double LowTankShare = 0.5;

        public static GuideStep NextStep(TacticalCommands commands)
        {
            IncidentOperations operations = commands.Operations;
            Incident incident = operations.Incident;
            if (incident.Phase == IncidentPhase.Waiting)
                return GuideStep.WaitForAlarm;
            if (incident.Phase == IncidentPhase.Closed)
                return GuideStep.None;

            string pump = operations.Water.NearestPump(incident.Entrance);
            if (pump == null)
                return StepToIncident(commands);
            if (operations.Tasks.Count == 0 && commands.Crew.CrewOf(pump).Count > 0)
                return GuideStep.LeaveVehicle;
            if (incident.IsExplored)
                return StepAtIncident(commands);
            return IsRunning(operations, CrewTaskKind.Explore) ? GuideStep.WaitForCrews : GuideStep.Explore;
        }

        private static GuideStep StepToIncident(TacticalCommands commands)
        {
            var engines = commands.Traffic.Vehicles.Where(vehicle => vehicle.Type.TankLiters > 0).Select(vehicle => vehicle.Id).ToList();
            if (engines.Any(commands.Traffic.IsMoving))
                return GuideStep.WaitForArrival;
            return engines.Any(id => commands.Crew.CrewOf(id).Count >= 2) ? GuideStep.DriveToIncident : GuideStep.BoardCrew;
        }

        private static GuideStep StepAtIncident(TacticalCommands commands)
        {
            IncidentOperations operations = commands.Operations;
            Incident incident = operations.Incident;
            Casualty person = incident.Casualty;
            bool attacking = IsRunning(operations, CrewTaskKind.AttackInside, CrewTaskKind.AttackOutside);

            if (incident.HasFuelLeak && !IsRunning(operations, CrewTaskKind.Secure))
                return GuideStep.SecureFuel;
            if (person?.State == CasualtyState.Located && person.IsTrapped)
            {
                if (person.Cell.State == FireCellState.Burning)
                    return attacking ? GuideStep.WaitForCrews : GuideStep.ExtinguishFire;
                if (!IsRunning(operations, CrewTaskKind.FreeTrapped))
                    return GuideStep.FreeTrapped;
            }
            else if (person?.State == CasualtyState.Located && !IsRunning(operations, CrewTaskKind.RescueInside))
            {
                return GuideStep.RescuePerson;
            }

            if (!incident.Fire.IsBurning)
                return GuideStep.WaitForCrews;
            if (!attacking)
                return GuideStep.ExtinguishFire;

            string pump = operations.Tasks.First(task => task.UsesNozzle).SupplierId;
            bool tankLow = operations.Water.LitersIn(pump) < commands.Traffic.VehicleOf(pump).Type.TankLiters * LowTankShare;
            bool supplied = operations.Water.Hydrants.Count > 0 || IsRunning(operations, CrewTaskKind.ConnectHydrant);
            if (tankLow && !supplied && FreeSquads(commands).Any())
                return GuideStep.ConnectHydrant;

            bool spreading = incident.Fire.Cells.Count(cell => cell.State == FireCellState.Burning) > 1;
            bool alone = operations.Tasks.Count(task => task.UsesNozzle) == 1;
            return spreading && alone && FreeSquads(commands).Any() ? GuideStep.ReinforceAttack : GuideStep.WaitForCrews;
        }

        /// <summary>Trupps am Boden, die gerade keinen Auftrag haben.</summary>
        public static IEnumerable<string> FreeSquads(TacticalCommands commands)
        {
            return commands.Operations.Units.GroupBy(unit => unit.SquadId)
                .Where(squad => squad.All(unit => commands.Crew.VehicleOf(unit.Id) == null && commands.Operations.TaskOf(unit.Id) == null))
                .Select(squad => squad.Key);
        }

        private static bool IsRunning(IncidentOperations operations, params CrewTaskKind[] kinds) =>
            operations.Tasks.Any(task => kinds.Contains(task.Kind));
    }
}
