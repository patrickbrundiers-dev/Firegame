using System;

namespace FireCommand.Application.Vehicles
{
    public enum RefusalReason
    {
        NoCrew,
        /// <summary>Führungskräfte erkunden und leiten an, sie nehmen kein Rohr vor.</summary>
        LeaderDoesNotWork,
        NotLeader,
        NoMonitor,
        NoTanker,
        NoHydrantFree,
        TooFarForMonitor,
        NoRoadNearby,
        LadderRaised,
        VehicleMoving,
        VehicleFull,
        /// <summary>Das Fahrzeug gehört zu einer anderen Organisation.</summary>
        OtherService,
        VehicleLeft,
        NoLadder,
        NoBuildingInReach,
        /// <summary>Kein Löschfahrzeug mit freiem Schnellangriff nah genug.</summary>
        TooFarForQuickAttack,
        UnitAboard,
        UnitInside,
        HosesConnected,
        NoIncident,
        NotExplored,
        /// <summary>Die Oberleitung über dem Brand ist noch nicht geerdet.</summary>
        LineLive,
        AlreadyExplored,
        NobodyMissing,
        NobodyInTrouble,
        NothingBurning,
        NoBreathingApparatus,
        SquadIncomplete,
        AirLow,
        NoPumpNearby,
        AllOutletsUsed,
        LadderNotReady,
        LadderBusy,
        PersonOutOfReach,
        NothingLeaking,
        CollapseDanger,
        NotFireCrew,
        NotMedicalCrew,
        NotPoliceCrew,
        AlreadyCordoned,
        NoPatient,
        PatientNotReady,
        NoAmbulanceNearby,
        PatientAboard,
        VehicleBusy,
        VehicleWrecked,
        NobodyTrapped,
        NoRescueToolsNearby,
        /// <summary>Kein Fahrzeug der Feuerwehr mit Werkzeug in der Nähe.</summary>
        NoEquipmentNearby,
        NothingToDo,
        /// <summary>Die Besatzung hat laut Dienstplan frei.</summary>
        OffDuty,
        /// <summary>Hat Gefahrstoff an der Kleidung und darf noch nicht einsteigen.</summary>
        Contaminated,
        BurningAtPerson,
        NoSmoke,
        StillBurning,
        NoEmbers,
        /// <summary>Der Spieler hat alle Trupps aus dem Gebäude befohlen.</summary>
        RetreatOrdered,
        NothingToShield,
        /// <summary>Im Erdgeschoss braucht es weder Leiter noch Sprungpolster.</summary>
        PersonAtGroundFloor,
        /// <summary>Die Person kann nicht selbst auf die Leiter steigen oder springen.</summary>
        PersonTooWeak,
        LadderNeedsFour,
        NoCushionNearby
    }

    /// <summary>Meldet dem Spieler, warum ein Befehl nicht ausgeführt wird.</summary>
    public sealed class CommandFeedback
    {
        /// <summary>ID der Einsatzkraft oder des Fahrzeugs und der Grund.</summary>
        public event Action<string, RefusalReason> Refused;

        public void Refuse(string id, RefusalReason reason) => Refused?.Invoke(id, reason);
    }
}
