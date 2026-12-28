using System;
using System.Collections.Generic;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    public enum CrewTaskKind
    {
        Explore,
        /// <summary>Leitung vom Fahrzeug zum Hydranten legen.</summary>
        ConnectHydrant,
        /// <summary>Verteiler vor das Gebäude setzen.</summary>
        PlaceDistributor,
        /// <summary>Leitung vom Fahrzeug zum Verteiler legen.</summary>
        LayMainLine,
        /// <summary>Leitungen für die Strahlrohre ab dem Verteiler legen.</summary>
        LayAttackLines,
        /// <summary>Verschlossenes Tor mit dem Trennschleifer öffnen.</summary>
        OpenGate,
        AttackOutside,
        AttackInside,
        RescueInside,
        /// <summary>Als Sicherheitstrupp mit Atemschutz vor dem Eingang bereitstehen.</summary>
        StandBy,
        /// <summary>Riegelstellung: unversehrte Teile neben dem Brand von außen kühlen.</summary>
        Shield,
        /// <summary>Person über Steckleiter oder Schiebleiter aus dem Fenster holen.</summary>
        RescueByLadder,
        /// <summary>Person in das Sprungpolster springen lassen.</summary>
        RescueByCushion,
        /// <summary>Als Sicherheitstrupp einen Trupp in Not herausholen.</summary>
        HelpSquad,
        /// <summary>Lüfter vor den Eingang stellen.</summary>
        Ventilate,
        /// <summary>Glutnester im Gebäude suchen und ablöschen.</summary>
        MopUp,
        /// <summary>Brandschutz an einer Unfallstelle sicherstellen.</summary>
        Secure,
        /// <summary>Eingeklemmte Person mit Rettungsgerät befreien.</summary>
        FreeTrapped,
        /// <summary>Patienten versorgen.</summary>
        Treat,
        /// <summary>Alle Verletzten sichten und nach Dringlichkeit einteilen.</summary>
        Triage,
        /// <summary>Patienten in den Rettungswagen bringen.</summary>
        LoadPatient,
        /// <summary>Die Polizei hält Schaulustige zurück und sperrt ab.</summary>
        CordonOff,
        /// <summary>Technische Hilfe: der nächste offene Arbeitsschritt.</summary>
        Work,
        /// <summary>Der Führungstrupp richtet am Einsatzleitwagen die Führungsstelle ein.</summary>
        SetUpCommandPost,
        /// <summary>Eine Führungskraft leitet die Trupps an.</summary>
        Lead
    }

    public enum NozzleUse
    {
        /// <summary>Voller Strahl auf eine Brandstelle.</summary>
        Seat,
        /// <summary>Kurze Sprühstöße in die Rauchschicht.</summary>
        SmokeCooling
    }

    /// <summary>Fortschritt einer Rettung durch das Fenster.</summary>
    public enum WindowRescueStage
    {
        None,
        /// <summary>Leiter aufrichten oder Sprungpolster aufblasen.</summary>
        SettingUp,
        /// <summary>Eine Einsatzkraft steigt zur Person hinauf.</summary>
        Climbing,
        /// <summary>Die Person kommt herunter.</summary>
        ComingDown
    }

    public enum CrewTaskPhase
    {
        /// <summary>Auf dem Weg zum Ausgangspunkt im Freien.</summary>
        Approaching,
        /// <summary>Nimmt an einem Zwischenhalt Material oder eine Leitung auf.</summary>
        Equipping,
        /// <summary>Im Gebäude auf dem Weg zur Zielwohnung.</summary>
        Entering,
        Working,
        /// <summary>Im Gebäude auf dem Weg nach draußen.</summary>
        Leaving,
        Finished
    }

    /// <summary>Gemeinsamer Auftrag eines Trupps am Einsatzort.</summary>
    public sealed class CrewTask
    {
        internal CrewTask(IncidentOperations owner, CrewTaskKind kind, string squadId, IReadOnlyList<string> unitIds, string supplierId, Hydrant hydrant)
        {
            Owner = owner;
            Kind = kind;
            SquadId = squadId;
            UnitIds = unitIds;
            SupplierId = supplierId;
            Hydrant = hydrant;
        }

        /// <summary>Zwischenhalte vor dem eigentlichen Ziel, etwa am Fahrzeug.</summary>
        internal Queue<(MapPoint Place, double Seconds)> Stops { get; } = new Queue<(MapPoint, double)>();

        /// <summary>Ort, zu dem der Trupp gerade geht oder an dem er arbeitet.</summary>
        public MapPoint CurrentPlace => Stops.Count > 0 ? Stops.Peek().Place : Destination;

        internal MapPoint Destination { get; set; }

        /// <summary>Hier arbeitet der zweite im Trupp, während der erste am Ziel bleibt. null, wenn beide dasselbe Ziel haben.</summary>
        internal MapPoint? PlaceOfSecond { get; set; }

        /// <summary>Der zweite im Trupp zieht die Leitung, der erste trägt das Gerät dazu. Allein muss einer beides tun.</summary>
        public string HoseCarrierId => UnitIds.Count > 1 ? UnitIds[1] : UnitIds[0];

        /// <summary>Der Trupp hat am Zwischenhalt aufgenommen, was er braucht, und zieht eine Leitung hinter sich her.</summary>
        public bool HasEquipment { get; internal set; }

        /// <summary>Gerät, das der Trupp für diese Aufgabe am Fahrzeug holt oder schon bei sich hat, sonst null.</summary>
        public Tool? Tool { get; internal set; }

        /// <summary>Fahrzeug, an dem der Trupp das Gerät holt. null, wenn er es schon bei sich hat oder keines in der Nähe ist.</summary>
        public string ToolVehicleId { get; internal set; }

        /// <summary>Holt der Trupp gerade sein Gerät?</summary>
        public bool IsFetching => ToolVehicleId != null && !HasEquipment;

        /// <summary>Der Weg an die Fahrzeugseite war versperrt, der Trupp versucht es am Heck.</summary>
        internal bool TriesRear { get; set; }

        /// <summary>Teilstück des Suchgebiets, in dem der Trupp gerade geht.</summary>
        internal int LegOfSearch { get; set; } = -1;

        /// <summary>Das Ziel war nicht zu erreichen.</summary>
        internal bool HasFailed { get; set; }

        /// <summary>Einsatz, zu dem der Auftrag gehört.</summary>
        public IncidentOperations Owner { get; }

        public CrewTaskKind Kind { get; }
        public string SquadId { get; }
        public IReadOnlyList<string> UnitIds { get; }

        /// <summary>Fahrzeug, das Wasser oder Rettungsgerät liefert, sonst null.</summary>
        public string SupplierId { get; }

        public Hydrant Hydrant { get; }

        /// <summary>Haus, Baum oder Auto neben dem Brand, das der Trupp gerade kühlt oder löscht, sonst null.</summary>
        public Exposure Exposure { get; internal set; }

        /// <summary>Person, die der Trupp versorgt oder trägt, sonst null.</summary>
        public Patient Patient { get; internal set; }

        public CrewTaskPhase Phase { get; internal set; }

        /// <summary>Zielwohnung bei Angriff, Rettung und Nachlöschen.</summary>
        public FireCell Cell { get; internal set; }

        public bool IsInside => LeadsInside
            && Phase != CrewTaskPhase.Approaching && Phase != CrewTaskPhase.Equipping && Phase != CrewTaskPhase.Finished;

        /// <summary>Führt der Auftrag ins Gebäude? Gilt auch schon auf dem Weg dorthin.</summary>
        public bool LeadsInside => Kind is CrewTaskKind.AttackInside or CrewTaskKind.RescueInside or CrewTaskKind.MopUp or CrewTaskKind.HelpSquad;

        /// <summary>Aufbau und Handarbeit im Freien gehen unter Anleitung schneller.</summary>
        internal bool GainsFromLead => Kind is CrewTaskKind.ConnectHydrant or CrewTaskKind.PlaceDistributor or CrewTaskKind.LayMainLine
            or CrewTaskKind.LayAttackLines or CrewTaskKind.Ventilate or CrewTaskKind.RescueByLadder or CrewTaskKind.RescueByCushion
            or CrewTaskKind.Secure or CrewTaskKind.FreeTrapped or CrewTaskKind.Work or CrewTaskKind.OpenGate;

        /// <summary>Sucht der Trupp gerade ein Glutnest ab?</summary>
        public bool IsMoppingUp => IsInside && Phase == CrewTaskPhase.Working && Cell.Embers > 0;

        public bool UsesNozzle => Kind is CrewTaskKind.AttackInside or CrewTaskKind.AttackOutside or CrewTaskKind.Shield || (Kind is CrewTaskKind.RescueInside or CrewTaskKind.HelpSquad && TakesLine);

        /// <summary>Im Löschangriff geht der Trupp auch zur Rettung mit Strahlrohr vor.</summary>
        internal bool TakesLine { get; set; }

        /// <summary>Gibt der Trupp gerade Wasser ab?</summary>
        public bool IsSpraying { get; internal set; }

        /// <summary>Wofür das Strahlrohr zuletzt geöffnet war.</summary>
        public NozzleUse NozzleUse { get; internal set; }

        /// <summary>Der Raum ist noch zu heiß. Der Trupp bleibt an der Tür und kühlt oder löscht von dort.</summary>
        public bool IsAtDoor { get; internal set; }

        /// <summary>Wartet der Trupp gerade vor einem zu heißen Raum?</summary>
        public bool IsHeldAtDoor => IsInside && Phase == CrewTaskPhase.Working && IsAtDoor;

        /// <summary>Bisherige Zeit an der Tür zum Brandraum.</summary>
        internal double SecondsAtDoor { get; set; }

        /// <summary>Der Trupp hockt an der Tür und kühlt mit kurzen Sprühstößen den Rauch.</summary>
        public bool IsCoolingSmoke => IsInside && Phase == CrewTaskPhase.Working && IsSpraying && NozzleUse == NozzleUse.SmokeCooling;

        /// <summary>Person, die der Trupp gerade mitführt.</summary>
        public bool CarriesCasualty { get; internal set; }

        /// <summary>Der Trupp ist mit der Trage auf dem Weg zum Rettungswagen.</summary>
        public bool CarriesStretcher { get; internal set; }

        /// <summary>Rettung durch das Fenster ohne Drehleiter.</summary>
        public bool IsWindowRescue => Kind is CrewTaskKind.RescueByLadder or CrewTaskKind.RescueByCushion;

        public WindowRescueStage RescueStage { get; internal set; }

        /// <summary>Auf dem Weg zum Aufstellplatz des Lüfters öffnet der Trupp hier ein Fenster für den Rauch, sonst null.</summary>
        internal FireCell ExhaustCell { get; set; }

        internal double SecondsLeft { get; set; }

        /// <summary>Dauer des laufenden Wegs im Gebäude oder des laufenden Schritts am Fenster.</summary>
        internal double SecondsOnWay { get; set; }

        /// <summary>Erledigter Anteil des laufenden Wegs im Gebäude oder des Schritts am Fenster, 0 bis 1.</summary>
        public double WayShare => SecondsOnWay <= 0 ? 1 : Math.Clamp(1 - SecondsLeft / SecondsOnWay, 0, 1);

        /// <summary>Einheit, aus der der Trupp gerade kommt. null, wenn er von draußen kommt.</summary>
        public FireCell CameFrom { get; internal set; }

        /// <summary>Schnellangriff direkt vom Fahrzeug, ohne Verteiler.</summary>
        public bool IsQuick { get; internal set; }

        /// <summary>Der Trupp zieht sich wegen Lebensgefahr zurück.</summary>
        public bool IsInDanger { get; internal set; }

        /// <summary>Das Rohr draußen bleibt zu, weil im brennenden Raum ein eigener Trupp steht.</summary>
        public bool HoldsWater { get; internal set; }

        /// <summary>Der Trupp hat Mayday gerufen und kommt nur noch langsam voran, bis ihm jemand hilft.</summary>
        public bool IsTrapped { get; internal set; }

        /// <summary>Der Rauch zündet durch, während der Trupp im Raum steht.</summary>
        internal bool IsCaught { get; set; }

        /// <summary>Atemluft des schwächsten Geräts beim Betreten, 0 sobald der Hinweg gemessen ist.</summary>
        internal double AirAtEntry { get; set; }

        /// <summary>Luftverbrauch je Sekunde Weg, gemessen auf dem Hinweg.</summary>
        internal double AirPerSecondOfWay { get; set; }

        /// <summary>Auf dem Weg von draußen bis hierher verbrauchte Luft. Doppelt so viel bleibt für den Rückweg.</summary>
        public double AirUsedOnWayIn { get; internal set; }

        /// <summary>Bisherige Druckabfragen der Atemschutzüberwachung.</summary>
        internal int AirChecks { get; set; }

        internal bool ReportedEmptyTank { get; set; }

        /// <summary>Der Trupp steht am Feuer, aber es kommt kein Wasser. Der Strahl ist abgerissen.</summary>
        public bool IsWithoutWater { get; internal set; }

        /// <summary>So lange steht der Trupp im Gebäude schon ohne Wasser am Feuer.</summary>
        internal double SecondsWithoutWater { get; set; }
    }
}
