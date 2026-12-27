using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Incidents;

namespace FireCommand.Application.Incidents
{
    public enum AttackGoal
    {
        /// <summary>Vollständiger Löschangriff von der Erkundung bis zur Wasserversorgung vom Hydranten.</summary>
        Complete,
        /// <summary>Nur der Innenangriff mit allem, was dafür noch fehlt.</summary>
        Inside,
        /// <summary>Nur der Außenangriff mit allem, was dafür noch fehlt.</summary>
        Outside
    }

    /// <summary>
    /// Löschangriff mehrerer Trupps auf einen einzigen Befehl. Die Aufteilung folgt der Feuerwehr-Dienstvorschrift 3:
    /// Der Angriffstrupp setzt den Verteiler und geht vor, der Wassertrupp stellt die Wasserversorgung her,
    /// der Schlauchtrupp verlegt die Schläuche ab dem Verteiler. Ist ein Trupp verhindert, springt ein anderer ein.
    /// </summary>
    public sealed class FireAttack
    {
        private const int LinesForCompleteAttack = 2;

        private readonly List<AttackSquad> _squads;

        internal FireAttack(IncidentOperations owner, AttackGoal goal, IReadOnlyList<(string SquadId, IReadOnlyList<string> UnitIds)> squads)
        {
            Owner = owner;
            Goal = goal;
            _squads = squads
                .OrderByDescending(squad => owner.HaveApparatus(squad.UnitIds))
                .Select((squad, index) => new AttackSquad(squad.SquadId, squad.UnitIds, DutiesOf(index, squads.Count)))
                .ToList();
        }

        public IncidentOperations Owner { get; }
        public AttackGoal Goal { get; }

        public IEnumerable<string> SquadIds => _squads.Select(squad => squad.Id);

        internal bool IsOver => _squads.Count == 0
            || (!Owner.Incident.Fire.IsBurning && (Goal != AttackGoal.Complete || !IsPersonMissing))
            || (Goal == AttackGoal.Inside && Owner.Incident.IsUnsafe);

        private bool IsPersonMissing => Owner.Incident.Casualty?.State is CasualtyState.Missing or CasualtyState.Located;

        internal void Remove(string squadId) => _squads.RemoveAll(squad => squad.Id == squadId);

        /// <summary>Gibt jedem Trupp ohne laufenden Auftrag die nächste offene Aufgabe.</summary>
        internal void Tick()
        {
            foreach (AttackSquad squad in _squads.ToList())
            {
                if (squad.UnitIds.Any(id => Owner.TaskOf(id) != null))
                    continue;
                // Kommt ein Trupp nicht zum Ziel, wartet er auf einen neuen Befehl, statt es endlos zu versuchen.
                if (squad.Current?.HasFailed == true)
                {
                    Owner.Dismiss(squad.Id);
                    continue;
                }

                foreach (CrewTaskKind duty in squad.Duties)
                {
                    if (!IsOpen(duty, squad))
                        continue;

                    squad.Current = Owner.Begin(duty, squad.UnitIds);
                    if (Goal != AttackGoal.Complete && squad.Current?.UsesNozzle == true)
                        Owner.Dismiss(squad.Id);
                    break;
                }
            }
        }

        private CrewTaskKind[] DutiesOf(int index, int count)
        {
            if (Goal != AttackGoal.Complete)
                return Setup.Append(Goal == AttackGoal.Inside ? CrewTaskKind.AttackInside : CrewTaskKind.AttackOutside).ToArray();
            if (count == 1)
                return Reconnaissance.Concat(Setup).Concat(Attack).ToArray();
            if (index == 0)
                return Reconnaissance.Append(CrewTaskKind.PlaceDistributor).Concat(Attack).ToArray();
            if (count == 2)
                return Setup.Append(CrewTaskKind.ConnectHydrant).Concat(Attack).ToArray();
            return index switch
            {
                // Der Wassertrupp steht nach der Wasserversorgung bereit und löst den Angriffstrupp ab.
                1 => new[] { CrewTaskKind.PlaceDistributor, CrewTaskKind.LayMainLine, CrewTaskKind.ConnectHydrant, CrewTaskKind.AttackInside },
                2 => new[] { CrewTaskKind.LayAttackLines, CrewTaskKind.AttackOutside },
                _ => Attack
            };
        }

        private static readonly CrewTaskKind[] Reconnaissance = { CrewTaskKind.Explore, CrewTaskKind.RescueInside };
        private static readonly CrewTaskKind[] Setup = { CrewTaskKind.PlaceDistributor, CrewTaskKind.LayMainLine, CrewTaskKind.LayAttackLines };
        private static readonly CrewTaskKind[] Attack = { CrewTaskKind.AttackInside, CrewTaskKind.AttackOutside };

        private bool IsOpen(CrewTaskKind duty, AttackSquad squad)
        {
            Incident incident = Owner.Incident;
            HoseDistributor distributor = Owner.Distributor;
            bool burning = incident.Fire.IsBurning;
            switch (duty)
            {
                case CrewTaskKind.Explore:
                    return !incident.IsExplored && !IsRunning(duty);
                case CrewTaskKind.RescueInside:
                    return incident.Casualty?.State == CasualtyState.Located && !incident.Casualty.IsTrapped
                        && !IsRunning(duty) && Owner.CanEnter(squad.UnitIds);
                case CrewTaskKind.PlaceDistributor:
                    return burning && Owner.NeedsDistributor && distributor == null && !IsRunning(duty) && Owner.PumpForAttack != null;
                case CrewTaskKind.LayMainLine:
                    return burning && distributor?.IsConnected == false && !IsRunning(duty);
                case CrewTaskKind.LayAttackLines:
                    return burning && distributor != null && distributor.Lines < WantedLines && !IsRunning(duty);
                case CrewTaskKind.ConnectHydrant:
                    return burning && !IsRunning(duty) && (distributor != null || !Owner.NeedsDistributor) && Owner.HydrantForAttack != null;
                case CrewTaskKind.AttackInside:
                    return burning && Owner.IsWaterReady && Owner.CanEnter(squad.UnitIds)
                        && (Goal == AttackGoal.Inside || !IsRunning(duty));
                case CrewTaskKind.AttackOutside:
                    // Wer hineingehen kann, wartet als Erster lieber auf Atemluft, statt nach draußen auszuweichen.
                    bool waitsForAir = Goal == AttackGoal.Complete && squad == _squads[0] && Owner.CouldEnter(squad.UnitIds);
                    return burning && Owner.IsWaterReady && !waitsForAir;
                default:
                    throw new ArgumentOutOfRangeException(nameof(duty));
            }
        }

        private int WantedLines => Goal == AttackGoal.Complete
            ? LinesForCompleteAttack
            : Math.Min(HoseDistributor.Outlets, Owner.Tasks.Count(task => task.UsesNozzle) + 1);

        private bool IsRunning(CrewTaskKind kind) => Owner.Tasks.Any(task => task.Kind == kind);

        private sealed class AttackSquad
        {
            public AttackSquad(string id, IReadOnlyList<string> unitIds, CrewTaskKind[] duties)
            {
                Id = id;
                UnitIds = unitIds;
                Duties = duties;
            }

            public string Id { get; }
            public IReadOnlyList<string> UnitIds { get; }
            public CrewTaskKind[] Duties { get; }
            public CrewTask Current { get; set; }
        }
    }
}
