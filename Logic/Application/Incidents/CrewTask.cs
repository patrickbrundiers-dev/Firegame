using System.Collections.Generic;
using FireCommand.Domain.Fire;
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
        AttackOutside,
        AttackInside,
        RescueInside,
        /// <summary>Brandschutz an einer Unfallstelle sicherstellen.</summary>
        Secure,
        /// <summary>Eingeklemmte Person mit Rettungsgerät befreien.</summary>
        FreeTrapped,
        /// <summary>Patienten versorgen.</summary>
        Treat,
        /// <summary>Patienten in den Rettungswagen bringen.</summary>
        LoadPatient,
        /// <summary>Die Polizei hält Schaulustige zurück und sperrt ab.</summary>
        CordonOff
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

        /// <summary>Der Trupp hat am Zwischenhalt aufgenommen, was er braucht, und zieht eine Leitung hinter sich her.</summary>
        public bool HasEquipment { get; internal set; }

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

        public CrewTaskPhase Phase { get; internal set; }

        /// <summary>Zielwohnung bei Angriff und Rettung.</summary>
        public FireCell Cell { get; internal set; }

        public bool IsInside => (Kind == CrewTaskKind.AttackInside || Kind == CrewTaskKind.RescueInside)
            && Phase != CrewTaskPhase.Approaching && Phase != CrewTaskPhase.Equipping && Phase != CrewTaskPhase.Finished;

        public bool UsesNozzle => Kind == CrewTaskKind.AttackInside || Kind == CrewTaskKind.AttackOutside;

        /// <summary>Gibt der Trupp gerade Wasser ab?</summary>
        public bool IsSpraying { get; internal set; }

        /// <summary>Person, die der Trupp gerade mitführt.</summary>
        internal bool CarriesCasualty { get; set; }

        /// <summary>Der Trupp ist mit der Trage auf dem Weg zum Rettungswagen.</summary>
        public bool CarriesStretcher { get; internal set; }

        internal double SecondsLeft { get; set; }

        internal bool ReportedEmptyTank { get; set; }
    }
}
