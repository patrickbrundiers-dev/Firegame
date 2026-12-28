using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Fire;
using FireCommand.Application.Dispatch;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Vehicles;

namespace FireCommand.Application.Incidents
{
    /// <summary>Was im Einsatz als Nächstes sinnvoll ist.</summary>
    public enum GuideStep
    {
        /// <summary>Kein Einsatz oder schon ausgewertet.</summary>
        None,
        WaitForAlarm,
        AnswerCall,
        DispatchVehicles,
        /// <summary>Es fehlt noch ein Rettungswagen.</summary>
        DispatchAmbulance,
        /// <summary>Vor Ort fehlt ein Trupp mit Atemschutz.</summary>
        CallBackup,
        LoadPatient,
        BoardCrew,
        DriveToIncident,
        WaitForArrival,
        LeaveVehicle,
        Explore,
        SecureFuel,
        FreeTrapped,
        RescuePerson,
        /// <summary>Die Person kann selbst auf eine tragbare Leiter steigen.</summary>
        RescueByWindow,
        ConnectHydrant,
        /// <summary>Alle Trupps den Löschangriff aufbauen lassen.</summary>
        StartFireAttack,
        ExtinguishFire,
        /// <summary>Ein Strahlrohr reicht nicht, ein weiterer Trupp ist frei.</summary>
        ReinforceAttack,
        /// <summary>Das Feuer ist aus, der Rauch steht noch im Gebäude.</summary>
        Ventilate,
        /// <summary>Glutnester können wieder aufflammen.</summary>
        MopUp,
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

            ControlCenter center = commands.Center;
            if (!center.IsAnswered(operations))
                return GuideStep.AnswerCall;
            if (center.HasCalls)
            {
                List<Vehicle> sent = center.VehiclesAt(operations).ToList();
                if (sent.Count == 0)
                    return GuideStep.DispatchVehicles;
                GuideStep step = StepForPatient(commands, operations, sent);
                if (step != GuideStep.None)
                    return step;
            }

            string pump = operations.Water.NearestPump(incident.Entrance);
            if (pump == null)
                return StepToIncident(commands);
            if (operations.CompleteAttack != null)
                return incident.Fire.IsBurning && HasCrewWaitingInEngine(commands) ? GuideStep.StartFireAttack : GuideStep.WaitForCrews;
            if (SituationReport.Of(operations)?.Advice is TacticalAdvice.RescueByLadder or TacticalAdvice.RescueByCushion && FreeSquads(commands).Any())
                return GuideStep.RescueByWindow;
            if (operations.NeedsDistributor && incident.Fire.IsBurning
                && !IsRunning(operations, CrewTaskKind.AttackInside, CrewTaskKind.AttackOutside, CrewTaskKind.Shield)
                && (commands.Crew.CrewOf(pump).Count > 0 || FreeSquads(commands).Any()))
                return GuideStep.StartFireAttack;
            if (operations.Tasks.Count == 0 && commands.Crew.CrewOf(pump).Count > 0)
                return GuideStep.LeaveVehicle;
            if (incident.IsExplored)
                return StepAtIncident(commands);
            return IsRunning(operations, CrewTaskKind.Explore) ? GuideStep.WaitForCrews : GuideStep.Explore;
        }

        /// <summary>Ein später eingetroffenes Löschfahrzeug steht da, seine Mannschaft sitzt aber noch darin.</summary>
        private static bool HasCrewWaitingInEngine(TacticalCommands commands) =>
            commands.Center.HasCalls && commands.Center.VehiclesAt(commands.Operations).Any(vehicle => vehicle.Type.TankLiters > 0
                && (commands.Center.MissionOf(vehicle.Id) is VehicleMission.OnScene or VehicleMission.None)
                && !commands.Traffic.IsMoving(vehicle.Id) && commands.Crew.CrewOf(vehicle.Id).Count > 0);

        private static GuideStep StepToIncident(TacticalCommands commands)
        {
            if (commands.Center.HasCalls)
                return commands.Center.VehiclesAt(commands.Operations).Any(vehicle => vehicle.Type.TankLiters > 0)
                    ? GuideStep.WaitForArrival
                    : GuideStep.DispatchVehicles;

            var engines = commands.Traffic.Vehicles.Where(vehicle => vehicle.Type.TankLiters > 0).Select(vehicle => vehicle.Id).ToList();
            if (engines.Any(commands.Traffic.IsMoving))
                return GuideStep.WaitForArrival;
            return engines.Any(id => commands.Crew.CrewOf(id).Count >= 2) ? GuideStep.DriveToIncident : GuideStep.BoardCrew;
        }

        private static GuideStep StepForPatient(TacticalCommands commands, IncidentOperations operations, List<Vehicle> sent)
        {
            ControlCenter center = commands.Center;
            Patient patient = operations.Incident.Patient;
            if (patient?.State != PatientState.OnScene)
                return GuideStep.None;

            Vehicle ambulance = sent.Find(vehicle => vehicle.Type.CarriesPatients);
            if (ambulance == null)
                return GuideStep.DispatchAmbulance;

            bool doctorIsComing = patient.NeedsDoctor && sent.Any(vehicle => vehicle.Type.CarriesDoctor);
            bool isThere = center.MissionOf(ambulance.Id) != VehicleMission.Turnout && center.MissionOf(ambulance.Id) != VehicleMission.Driving;
            bool isOut = commands.Crew.CrewOf(ambulance.Id).Count == 0;
            if (patient.IsReadyForTransport && !operations.NeedsTriage && isThere && isOut && !doctorIsComing && !IsRunning(operations, CrewTaskKind.LoadPatient))
                return GuideStep.LoadPatient;
            return operations.Incident.Scenario.IsMedical ? isThere ? GuideStep.WaitForCrews : GuideStep.WaitForArrival : GuideStep.None;
        }

        private static GuideStep StepAtIncident(TacticalCommands commands)
        {
            IncidentOperations operations = commands.Operations;
            Incident incident = operations.Incident;
            Casualty person = incident.Casualty;
            bool attacking = IsRunning(operations, CrewTaskKind.AttackInside, CrewTaskKind.AttackOutside, CrewTaskKind.Shield);

            if (incident.HasFuelLeak && !IsRunning(operations, CrewTaskKind.Secure))
                return GuideStep.SecureFuel;
            if (person?.State == CasualtyState.Located && person.IsTrapped)
            {
                if (person.Cell.State == FireCellState.Burning)
                    return attacking ? GuideStep.WaitForCrews : GuideStep.ExtinguishFire;
                if (!IsRunning(operations, CrewTaskKind.FreeTrapped))
                    return GuideStep.FreeTrapped;
            }
            else if (person?.State == CasualtyState.Located && !incident.IsUnsafe && !operations.IsDefensive
                && !operations.IsWindowRescueRunning && !IsRunning(operations, CrewTaskKind.RescueInside))
            {
                return NeedsBackup(commands) ? GuideStep.CallBackup : GuideStep.RescuePerson;
            }

            if (!incident.Fire.IsBurning && incident.Surroundings.IsBurning)
                return attacking || operations.CompleteAttack != null ? GuideStep.WaitForCrews : GuideStep.ExtinguishFire;
            if (!incident.Fire.IsBurning)
                return incident.Fire.HasEmbers ? StepAfterFire(commands) : GuideStep.WaitForCrews;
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

        /// <summary>Für die Rettung fehlt ein Trupp mit Atemschutz, und es ist auch keiner unterwegs.</summary>
        private static bool NeedsBackup(TacticalCommands commands)
        {
            ControlCenter center = commands.Center;
            if (!center.HasCalls)
                return false;
            var here = new HashSet<string>(center.VehiclesAt(commands.Operations).Select(vehicle => vehicle.Id));
            return !center.Roster.Units.Any(unit => unit.IsFireService && unit.HasBreathingApparatus && here.Any(id => center.MembersOf(id).Contains(unit.Id)))
                && center.FreeVehicles.Any(vehicle => center.MembersOf(vehicle.Id).Any(id => center.Roster[id].HasBreathingApparatus));
        }

        private static GuideStep StepAfterFire(TacticalCommands commands)
        {
            IncidentOperations operations = commands.Operations;
            if (!FreeSquads(commands).Any())
                return GuideStep.WaitForCrews;
            if (operations.NeedsFan && !operations.Incident.IsUnsafe && !IsRunning(operations, CrewTaskKind.Ventilate))
                return GuideStep.Ventilate;
            return IsRunning(operations, CrewTaskKind.MopUp, CrewTaskKind.AttackInside, CrewTaskKind.AttackOutside)
                ? GuideStep.WaitForCrews
                : GuideStep.MopUp;
        }

        /// <summary>Trupps am Boden, die gerade keinen Auftrag haben.</summary>
        public static IEnumerable<string> FreeSquads(TacticalCommands commands)
        {
            return commands.Operations.Units.Where(unit => !commands.Center.Volunteers.IsAway(unit.Id)).GroupBy(unit => unit.SquadId)
                .Where(squad => squad.All(unit => unit.IsFireService
                    && (!commands.Center.HasCalls || commands.Center.AssignmentOfUnit(unit.Id) == commands.Operations)
                    && commands.Crew.VehicleOf(unit.Id) == null && commands.Operations.TaskOf(unit.Id) == null)
                    && commands.Center.Roster.AttackOf(squad.Key) == null)
                .Select(squad => squad.Key);
        }

        private static bool IsRunning(IncidentOperations operations, params CrewTaskKind[] kinds) =>
            operations.Tasks.Any(task => kinds.Contains(task.Kind));
    }
}
