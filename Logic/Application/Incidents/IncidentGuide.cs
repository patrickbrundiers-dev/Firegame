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
        /// <summary>Technische Hilfe leisten.</summary>
        Work,
        WaitForCrews
    }

    /// <summary>
    /// Leitet aus der Lage einen Vorschlag für neue Spieler ab. Der Vorschlag ist nur ein Hinweis,
    /// ausgeführt wird nichts.
    /// </summary>
    public static class IncidentGuide
    {
        private const double LowTankShare = 0.5;

        /// <summary>Von hier aus geht der Trupp zu Fuß. Ist die Straße vor dem Haus voll, stehen spätere Fahrzeuge weiter weg.</summary>
        private const double SiteRadius = 130;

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

                // Nur Polizei oder Rettungsdienst vor Ort: Ein Löschfahrzeug auf seiner Wache hilft auch dann nicht, wenn sie gleich nebenan liegt.
                if (!operations.Units.Any(unit => unit.IsFireService && center.AssignmentOfUnit(unit.Id) == operations)
                    && !sent.Any(vehicle => vehicle.Type.TankLiters > 0 || vehicle.Type.HasRescueTools)
                    && center.FreeVehicles.Any(vehicle => vehicle.Type.TankLiters > 0))
                    return GuideStep.DispatchVehicles;
            }

            string pump = operations.Water.NearestPump(incident.Entrance);
            if (pump == null)
            {
                GuideStep step = StepToIncident(commands);
                if (step != GuideStep.None)
                    return step;
            }

            // Solange die Oberleitung unter Spannung steht, darf niemand Wasser geben. Das Erden geht deshalb allem anderen vor.
            if (incident.IsLineLive && incident.IsExplored && !IsRunning(operations, CrewTaskKind.Work) && FreeSquads(commands).Any())
                return GuideStep.Work;

            // Kann keiner der Trupps im Löschangriff die Glutnester ablöschen, springt ein freier Trupp ein.
            if (operations.CompleteAttack != null && !incident.Fire.IsBurning && !incident.Surroundings.IsBurning && incident.Fire.HasEmbers
                && !operations.Tasks.Any(task => task.UsesNozzle || task.Kind is CrewTaskKind.MopUp or CrewTaskKind.Ventilate) && FreeSquads(commands).Any())
                return StepAfterFire(commands);
            if (operations.CompleteAttack != null)
                return incident.Fire.IsBurning && HasCrewWaitingInEngine(commands) ? GuideStep.StartFireAttack : GuideStep.WaitForCrews;
            if (SituationReport.Of(operations)?.Advice is TacticalAdvice.RescueByLadder or TacticalAdvice.RescueByCushion && FreeSquads(commands).Any())
                return GuideStep.RescueByWindow;
            // Hinter einem verschlossenen Tor hilft ein Rohr allein nicht, die Trupps müssen Hand in Hand arbeiten.
            if (operations.GateToOpen != null && incident.Fire.IsBurning && pump != null)
                return GuideStep.StartFireAttack;
            if (operations.NeedsDistributor && incident.Fire.IsBurning
                && !IsRunning(operations, CrewTaskKind.AttackInside, CrewTaskKind.AttackOutside, CrewTaskKind.Shield)
                && (pump != null && commands.Crew.CrewOf(pump).Count > 0 || FreeSquads(commands).Any()))
                return GuideStep.StartFireAttack;
            GuideStep stepForSeated = StepForSeatedCrew(commands);
            if (stepForSeated != GuideStep.None)
                return stepForSeated;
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
                return StepWithoutPump(commands);

            var engines = commands.Traffic.Vehicles.Where(vehicle => vehicle.Type.TankLiters > 0).Select(vehicle => vehicle.Id).ToList();
            if (engines.Any(commands.Traffic.IsMoving))
                return GuideStep.WaitForArrival;
            return engines.Any(id => commands.Crew.CrewOf(id).Count >= 2) ? GuideStep.DriveToIncident : GuideStep.BoardCrew;
        }

        /// <summary>Ein Löschfahrzeug fehlt noch. None, wenn die Arbeit trotzdem weitergehen kann.</summary>
        private static GuideStep StepWithoutPump(TacticalCommands commands)
        {
            ControlCenter center = commands.Center;
            Incident incident = commands.Operations.Incident;
            List<Vehicle> engines = center.VehiclesAt(commands.Operations).Where(vehicle => vehicle.Type.TankLiters > 0).ToList();
            if (engines.Any(vehicle => IsUnderway(commands, vehicle)))
                return GuideStep.WaitForArrival;
            bool isBurning = incident.Fire.IsBurning || incident.Surroundings.IsBurning;
            if (!isBurning && commands.Operations.Water.NearestEquipment(incident.Entrance, type => type.HasRescueTools) != null)
                return GuideStep.None;
            if (engines.Any(vehicle => HasWaitingFireCrew(commands, vehicle)))
                return GuideStep.DriveToIncident;
            if (engines.Count == 0 && center.FreeVehicles.Any(vehicle => vehicle.Type.TankLiters > 0))
                return GuideStep.DispatchVehicles;

            // Das Löschfahrzeug steht leer da, die Trupps sind mit anderen Fahrzeugen unterwegs.
            if (FreeSquads(commands).Any())
                return GuideStep.BoardCrew;
            List<Vehicle> waiting = center.VehiclesAt(commands.Operations).Where(vehicle => HasWaitingFireCrew(commands, vehicle)).ToList();
            if (!isBurning && waiting.Any(vehicle => vehicle.Type.HasRescueTools && !IsAtIncident(commands, vehicle)))
                return GuideStep.DriveToIncident;
            return waiting.Count > 0 || engines.Count > 0 ? GuideStep.None : GuideStep.DispatchVehicles;
        }

        private static bool IsUnderway(TacticalCommands commands, Vehicle vehicle) =>
            commands.Center.MissionOf(vehicle.Id) == VehicleMission.Turnout || commands.Traffic.IsMoving(vehicle.Id);

        /// <summary>Noch arbeitet niemand von der Feuerwehr, die Trupps sitzen in stehenden Fahrzeugen. Der Gruppenführer zählt nicht.</summary>
        private static GuideStep StepForSeatedCrew(TacticalCommands commands)
        {
            IncidentOperations operations = commands.Operations;
            if (operations.Units.Any(unit => unit.IsFireService && operations.TaskOf(unit.Id) is CrewTask task && task.Kind != CrewTaskKind.Lead)
                || FreeSquads(commands).Any())
                return GuideStep.None;

            IEnumerable<Vehicle> vehicles = commands.Center.HasCalls ? commands.Center.VehiclesAt(operations) : commands.Traffic.Vehicles;
            List<Vehicle> waiting = vehicles.Where(vehicle => HasWaitingFireCrew(commands, vehicle)).ToList();
            if (waiting.Count == 0)
                return GuideStep.None;
            return waiting.Any(vehicle => IsAtIncident(commands, vehicle)) ? GuideStep.LeaveVehicle : GuideStep.DriveToIncident;
        }

        /// <summary>Steht das Fahrzeug, und sitzen darin noch Trupps der Feuerwehr?</summary>
        public static bool HasWaitingFireCrew(TacticalCommands commands, Vehicle vehicle) =>
            !IsUnderway(commands, vehicle)
            && commands.Crew.CrewOf(vehicle.Id).Any(id => commands.Center.Roster[id].IsFireService);

        /// <param name="operations">Einsatz, um den es geht. Fehlt er, zählt der gerade geführte.</param>
        public static bool IsAtIncident(TacticalCommands commands, Vehicle vehicle, IncidentOperations operations = null) =>
            commands.Traffic.PoseOf(vehicle.Id).Position.DistanceTo((operations ?? commands.Operations).Incident.Entrance) < SiteRadius;

        private static GuideStep StepForPatient(TacticalCommands commands, IncidentOperations operations, List<Vehicle> sent)
        {
            ControlCenter center = commands.Center;
            Patient patient = operations.Incident.Patient;
            if (patient?.State != PatientState.OnScene)
                return GuideStep.None;

            Vehicle ambulance = sent.Where(vehicle => vehicle.Type.CarriesPatients)
                .OrderBy(vehicle => center.MissionOf(vehicle.Id) is VehicleMission.Turnout or VehicleMission.Driving).FirstOrDefault();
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

            if (operations.ReadyWork != null)
                return !IsRunning(operations, CrewTaskKind.Work) && FreeSquads(commands).Any() ? GuideStep.Work : GuideStep.WaitForCrews;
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
            return commands.Operations.Units.Where(unit => !commands.Center.IsAway(unit.Id)).GroupBy(unit => unit.SquadId)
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
