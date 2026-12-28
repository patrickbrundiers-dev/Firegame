using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    /// <summary>Aufträge für Trupps am Einsatzort.</summary>
    public enum SiteCommand
    {
        Explore,
        StartFireAttack,
        QuickAttack,
        AttackInside,
        AttackOutside,
        Shield,
        StandBy,
        HelpSquad,
        Ventilate,
        MopUp,
        RescueInside,
        RescueByLadder,
        RescueByCushion,
        Secure,
        FreeTrapped,
        /// <summary>Verschlossenes Tor aufschneiden.</summary>
        OpenGate,
        Work,
        Triage,
        Treat,
        LoadPatient,
        CordonOff
    }

    /// <summary>
    /// Sagt ohne Nebenwirkung, was einem Auftrag im Weg steht. Die Befehle selbst prüfen die Lage mit denselben Regeln.
    /// </summary>
    public sealed partial class IncidentOperations
    {
        /// <returns>Der erste Grund, aus dem keiner der Trupps den Auftrag annimmt, oder null.</returns>
        public RefusalReason? ObstacleTo(SiteCommand command, IReadOnlyCollection<string> unitIds)
        {
            if (ObstacleTo(command) is { } reason)
                return reason;

            RefusalReason? first = null;
            foreach (List<string> squad in SquadsOf(unitIds))
            {
                RefusalReason? obstacle = squad.All(id => _crew.VehicleOf(id) != null) ? RefusalReason.UnitAboard
                    : ObstacleByRole(KindForRole(command), squad[0]) ?? ObstacleFor(command, squad, unitIds);
                if (obstacle == null)
                    return null;
                first ??= obstacle;
            }

            return first;
        }

        /// <summary>Welcher Dienst den Auftrag übernimmt. Alles Übrige ist Arbeit der Trupps.</summary>
        private static CrewTaskKind KindForRole(SiteCommand command) => command switch
        {
            SiteCommand.Explore => CrewTaskKind.Explore,
            SiteCommand.Triage or SiteCommand.Treat or SiteCommand.LoadPatient => CrewTaskKind.Treat,
            SiteCommand.CordonOff => CrewTaskKind.CordonOff,
            _ => CrewTaskKind.AttackOutside
        };

        /// <summary>Was an der Lage selbst liegt, egal wer den Auftrag bekommt.</summary>
        private RefusalReason? ObstacleTo(SiteCommand command)
        {
            if (Incident.Phase != IncidentPhase.Active)
                return RefusalReason.NoIncident;

            bool burning = Incident.Fire.IsBurning;
            bool missing = Incident.Casualty?.State == CasualtyState.Located;
            return command switch
            {
                SiteCommand.Explore => null,
                SiteCommand.StartFireAttack when !burning => RefusalReason.NothingBurning,
                SiteCommand.QuickAttack when !burning => RefusalReason.NothingBurning,
                SiteCommand.QuickAttack when PumpForQuickAttack == null => RefusalReason.TooFarForQuickAttack,
                SiteCommand.AttackOutside when !burning && !Incident.Surroundings.IsBurning => RefusalReason.NothingBurning,
                SiteCommand.AttackInside or SiteCommand.RescueInside or SiteCommand.RescueByLadder or SiteCommand.RescueByCushion
                    or SiteCommand.FreeTrapped or SiteCommand.OpenGate or SiteCommand.Work when !Incident.IsExplored => RefusalReason.NotExplored,
                SiteCommand.RescueInside when !missing => RefusalReason.NobodyMissing,
                SiteCommand.RescueByLadder or SiteCommand.RescueByCushion when !NeedsDistributor || !missing => RefusalReason.NobodyMissing,
                SiteCommand.AttackInside or SiteCommand.RescueInside when Incident.IsUnsafe => RefusalReason.CollapseDanger,
                SiteCommand.AttackInside or SiteCommand.RescueInside when IsDefensive => RefusalReason.RetreatOrdered,
                SiteCommand.AttackInside when !burning => RefusalReason.NothingBurning,
                SiteCommand.Shield when !CanShield => RefusalReason.NothingToShield,
                SiteCommand.StandBy when !NeedsDistributor => RefusalReason.NothingBurning,
                SiteCommand.StandBy when IsDefensive => RefusalReason.RetreatOrdered,
                SiteCommand.HelpSquad when SquadInTrouble == null => RefusalReason.NobodyInTrouble,
                SiteCommand.Ventilate when !NeedsFan => RefusalReason.NoSmoke,
                SiteCommand.MopUp when burning => RefusalReason.StillBurning,
                SiteCommand.MopUp when !Incident.Fire.HasEmbers => RefusalReason.NoEmbers,
                SiteCommand.Secure when !Incident.HasFuelLeak => RefusalReason.NothingLeaking,
                SiteCommand.FreeTrapped when !IsSomeoneTrapped => RefusalReason.NobodyTrapped,
                SiteCommand.FreeTrapped when IsBurningAtCasualty => RefusalReason.BurningAtPerson,
                SiteCommand.OpenGate when GateToOpen == null => RefusalReason.NothingToDo,
                SiteCommand.QuickAttack or SiteCommand.AttackOutside or SiteCommand.Shield when Incident.IsLineLive => RefusalReason.LineLive,
                SiteCommand.Work when !Incident.IsLineLive && (burning || Incident.Fire.HasEmbers) => RefusalReason.StillBurning,
                SiteCommand.Work when ReadyWork == null => RefusalReason.NothingToDo,
                SiteCommand.Triage when !NeedsTriage => RefusalReason.NoPatient,
                SiteCommand.Treat or SiteCommand.LoadPatient when !IsPatientHere => RefusalReason.NoPatient,
                SiteCommand.LoadPatient when !Incident.Waiting.Any(patient => patient.IsReadyForTransport) => RefusalReason.PatientNotReady,
                SiteCommand.CordonOff when Incident.IsCordoned => RefusalReason.AlreadyCordoned,
                _ => null
            };
        }

        /// <summary>Meldet, was dem Auftrag an der Lage im Weg steht.</summary>
        /// <returns>true, wenn nichts dagegen spricht.</returns>
        private bool Allows(SiteCommand command, IEnumerable<string> unitIds)
        {
            RefusalReason? reason = ObstacleTo(command);
            return !RefuseAll(unitIds, reason != null, reason ?? default);
        }

        /// <summary>Was an diesem Trupp oder an den Fahrzeugen in seiner Nähe liegt.</summary>
        private RefusalReason? ObstacleFor(SiteCommand command, IReadOnlyList<string> squad, IReadOnlyCollection<string> selected)
        {
            switch (command)
            {
                case SiteCommand.StandBy or SiteCommand.RescueInside or SiteCommand.HelpSquad:
                    return ObstacleToEnter(squad);
                case SiteCommand.MopUp when !Incident.IsUnsafe && !Incident.Scenario.HasGates:
                    return !IsAirClear ? ObstacleToEnter(squad) : squad.Count < MinSquadSize ? RefusalReason.SquadIncomplete : null;
                case SiteCommand.AttackInside when ObstacleToEnter(squad) is { } reason:
                    return reason;
                case SiteCommand.StartFireAttack or SiteCommand.QuickAttack when PumpForAttack == null:
                    return RefusalReason.NoPumpNearby;
                case SiteCommand.AttackInside:
                case SiteCommand.MopUp:
                case SiteCommand.AttackOutside or SiteCommand.Shield when NeedsDistributor:
                    // Wer schon löscht und einen neuen Auftrag bekommt, macht seinen Platz am Verteiler frei.
                    return PumpForAttack == null ? RefusalReason.NoPumpNearby
                        : AttackersWithout(selected) >= HoseDistributor.Outlets ? RefusalReason.AllOutletsUsed : null;
                case SiteCommand.AttackOutside or SiteCommand.Shield or SiteCommand.Secure or SiteCommand.Ventilate
                    when Water.NearestPump(Incident.Entrance) == null:
                    return RefusalReason.NoPumpNearby;
                case SiteCommand.FreeTrapped:
                    return squad.Count < MinSquadSize ? RefusalReason.SquadIncomplete
                        : Water.NearestRescueTools(Incident.Entrance) == null ? RefusalReason.NoRescueToolsNearby : null;
                case SiteCommand.Work when NearestEquipment(Incident.Entrance) == null:
                    return RefusalReason.NoEquipmentNearby;
                case SiteCommand.RescueByLadder:
                case SiteCommand.RescueByCushion:
                    return ObstacleAtWindow(command == SiteCommand.RescueByLadder, selected.Count(id => _roster[id].IsFireService && !_roster[id].IsLeader));
                case SiteCommand.LoadPatient when Incident.Waiting.Where(patient => patient.IsReadyForTransport)
                    .All(patient => NearestAmbulance(Incident.PlaceOf(patient), squad[0]) == null):
                    return RefusalReason.NoAmbulanceNearby;
                default:
                    return null;
            }
        }

        /// <summary>Warum dieser Trupp nicht unter Atemschutz ins Gebäude darf.</summary>
        private RefusalReason? ObstacleToEnter(IReadOnlyList<string> squad) =>
            squad.Any(id => !_roster[id].HasBreathingApparatus) ? RefusalReason.NoBreathingApparatus
            : squad.Count < MinSquadSize ? RefusalReason.SquadIncomplete
            : squad.Any(id => _roster.AirOf(id) < MinAirToEnter) ? RefusalReason.AirLow : (RefusalReason?)null;

        private RefusalReason? ObstacleAtWindow(bool byLadder, int crewSize)
        {
            int floor = Incident.Casualty.Cell.Floor;
            MapPoint window = Incident.SouthSideOf(Incident.Casualty.Cell);
            return floor == 0 ? RefusalReason.PersonAtGroundFloor
                : floor > (byLadder ? HighestFloorForLadder : HighestFloorForCushion) ? RefusalReason.PersonOutOfReach
                : !Incident.Casualty.CanHelpItself ? RefusalReason.PersonTooWeak
                : byLadder && Water.NearestPump(window) == null ? RefusalReason.NoPumpNearby
                : !byLadder && NearestCushion(window) == null ? RefusalReason.NoCushionNearby
                : crewSize < MinSquadSize ? RefusalReason.SquadIncomplete
                : byLadder && floor > HighestFloorForShortLadder && crewSize < MostAtLadder ? RefusalReason.LadderNeedsFour : (RefusalReason?)null;
        }

        private int AttackersWithout(IReadOnlyCollection<string> unitIds)
        {
            HashSet<string> leaving = unitIds.Select(id => _roster[id].SquadId).ToHashSet();
            return _tasks.Count(task => !leaving.Contains(task.SquadId) && task.UsesNozzle && !task.IsQuick && _roster.AttackOf(task.SquadId)?.Goal is null or AttackGoal.Complete)
                + _roster.Attacks.Where(attack => attack.Owner == this && attack.Goal is AttackGoal.Inside or AttackGoal.Outside or AttackGoal.Shield)
                    .Sum(attack => attack.SquadIds.Count(id => !leaving.Contains(id)));
        }

        /// <summary>Warum diese Drehleiter die Person gerade nicht holen kann, oder null.</summary>
        public RefusalReason? ObstacleToLadderRescue(string vehicleId) =>
            Incident.Phase != IncidentPhase.Active ? RefusalReason.NoIncident
            : !_traffic.VehicleOf(vehicleId).Type.HasLadder ? RefusalReason.NoLadder
            : !Incident.IsExplored ? RefusalReason.NotExplored
            : Incident.Casualty?.State != CasualtyState.Located ? RefusalReason.NobodyMissing
            : _ladders.StateOf(vehicleId) != LadderState.Raised ? RefusalReason.LadderNotReady
            : _crew.CrewOf(vehicleId).Count == 0 ? RefusalReason.NoCrew
            : !LadderReachesCasualty(vehicleId) ? RefusalReason.PersonOutOfReach : (RefusalReason?)null;

        /// <summary>Warum diese Drehleiter gerade keinen Löschangriff beginnen kann, oder null.</summary>
        public RefusalReason? ObstacleToLadderAttack(string vehicleId) =>
            Incident.Phase != IncidentPhase.Active ? RefusalReason.NoIncident
            : !_traffic.VehicleOf(vehicleId).Type.HasLadder ? RefusalReason.NoLadder
            : !NeedsDistributor || !NeedsWater ? RefusalReason.NothingBurning : (RefusalReason?)null;

        /// <summary>Warum sich der Wasserwerfer gerade nicht einschalten lässt, oder null. Ausschalten geht immer.</summary>
        public RefusalReason? ObstacleToMonitor(string vehicleId) =>
            _monitors.Any(monitor => monitor.VehicleId == vehicleId) ? (RefusalReason?)null
            : Incident.IsLineLive ? RefusalReason.LineLive
            : Incident.Phase != IncidentPhase.Active ? RefusalReason.NoIncident
            : !_traffic.VehicleOf(vehicleId).Type.IsTanker ? RefusalReason.NoMonitor
            : !NeedsWater ? RefusalReason.NothingBurning
            : _traffic.IsMoving(vehicleId) ? RefusalReason.VehicleMoving
            : !MonitorReaches(vehicleId) ? RefusalReason.TooFarForMonitor : (RefusalReason?)null;
    }
}
