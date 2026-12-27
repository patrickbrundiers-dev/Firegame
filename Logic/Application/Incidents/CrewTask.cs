using System.Collections.Generic;
using FireCommand.Domain.Fire;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    public enum CrewTaskKind
    {
        Explore,
        ConnectHydrant,
        AttackOutside,
        AttackInside,
        RescueInside,
        /// <summary>Brandschutz an einer Unfallstelle sicherstellen.</summary>
        Secure,
        /// <summary>Eingeklemmte Person mit Rettungsgerät befreien.</summary>
        FreeTrapped
    }

    public enum CrewTaskPhase
    {
        /// <summary>Auf dem Weg zum Ausgangspunkt im Freien.</summary>
        Approaching,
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
        public CrewTask(CrewTaskKind kind, string squadId, IReadOnlyList<string> unitIds, string supplierId, Hydrant hydrant)
        {
            Kind = kind;
            SquadId = squadId;
            UnitIds = unitIds;
            SupplierId = supplierId;
            Hydrant = hydrant;
        }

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
            && Phase != CrewTaskPhase.Approaching && Phase != CrewTaskPhase.Finished;

        public bool UsesNozzle => Kind == CrewTaskKind.AttackInside || Kind == CrewTaskKind.AttackOutside;

        /// <summary>Gibt der Trupp gerade Wasser ab?</summary>
        public bool IsSpraying { get; internal set; }

        /// <summary>Person, die der Trupp gerade mitführt.</summary>
        internal bool CarriesCasualty { get; set; }

        internal double SecondsLeft { get; set; }

        internal bool ReportedEmptyTank { get; set; }
    }
}
