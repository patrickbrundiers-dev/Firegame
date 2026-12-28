using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Fire;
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
        Outside,
        /// <summary>Ein Trupp mit dem Schnellangriff des Fahrzeugs, ohne Verteiler.</summary>
        Quick,
        /// <summary>Nur die Riegelstellung mit allem, was dafür noch fehlt.</summary>
        Shield
    }

    /// <summary>
    /// Löschangriff mehrerer Trupps auf einen einzigen Befehl. Die Aufteilung folgt der Feuerwehr-Dienstvorschrift 3:
    /// Der Angriffstrupp erkundet, rettet und nimmt das erste Rohr vor. Der Wassertrupp stellt die Wasserversorgung her
    /// und wird danach Sicherheitstrupp. Der Schlauchtrupp verlegt die Schläuche ab dem Verteiler, bringt den Lüfter und
    /// nimmt das zweite Rohr vor. Ist ein Trupp verhindert, springt ein anderer ein.
    /// </summary>
    public sealed class FireAttack
    {
        private const int LinesForCompleteAttack = 2;

        /// <summary>Ab dem vierten Trupp kann der Einsatzleiter einen zweiten Abschnitt bilden.</summary>
        private const int SquadsForOneSection = 3;

        /// <summary>Ein Trupp im Haus und einer als Sicherheitstrupp davor.</summary>
        private const int SquadsForOneInside = 2;

        private const double MaxSecondsStuck = 20;

        /// <summary>Nach dieser Zeit ohne Aufgabe geht ein Trupp zum Löschfahrzeug zurück.</summary>
        private const double SecondsUntilWaiting = 3;

        private readonly List<AttackSquad> _squads;
        private double _secondsStuck;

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

        internal IEnumerable<(string SquadId, IReadOnlyList<string> UnitIds)> Squads => _squads.Select(squad => (squad.Id, squad.UnitIds));

        internal bool IsOver => _squads.Count == 0
            || (Goal == AttackGoal.Inside && !Owner.Incident.Fire.IsBurning && !Owner.Incident.Fire.HasEmbers)
            || (Goal != AttackGoal.Inside && !Owner.NeedsWater && (Goal != AttackGoal.Complete || !(IsPersonMissing || Owner.Incident.Fire.HasEmbers)))
            || (Goal == AttackGoal.Inside && (Owner.Incident.IsUnsafe || Owner.IsDefensive))
            || (Goal == AttackGoal.Shield && !Owner.CanShield)
            // Glut hinter verschlossenen Toren erreicht kein Rohr, dafür braucht es einen Trupp am Tor.
            || (Goal == AttackGoal.Outside && Owner.Incident.Scenario.HasGates && !HasSpread && Owner.CellFromOutside() == null);

        /// <summary>Niemand darf hinein, die Trupps halten das Feuer von außen auf.</summary>
        private bool StaysOutside => Owner.IsDefensive || Owner.Incident.IsUnsafe;

        /// <summary>Neben dem Brandobjekt brennt es ebenfalls.</summary>
        private bool HasSpread => Owner.Incident.Surroundings.IsBurning;

        private bool IsWaterReady => Goal == AttackGoal.Quick ? Owner.IsQuickWaterReady : Owner.IsWaterReady;

        private bool IsPersonMissing => Owner.Incident.Casualty?.State is CasualtyState.Missing or CasualtyState.Located;

        internal void Remove(string squadId) => _squads.RemoveAll(squad => squad.Id == squadId);

        /// <summary>Gibt jedem Trupp ohne laufenden Auftrag die nächste offene Aufgabe.</summary>
        internal void Tick(double seconds)
        {
            // Das Feuer ist aus, aber keiner der Trupps kann den Rest erledigen, etwa weil ihm Leute fehlen: dann sind sie wieder frei.
            bool isStuck = !Owner.NeedsWater && _squads.All(squad => squad.UnitIds.All(id => Owner.TaskOf(id) == null && Owner.HasEnoughAir(id)));
            _secondsStuck = isStuck ? _secondsStuck + seconds : 0;
            if (_secondsStuck > MaxSecondsStuck)
            {
                SquadIds.ToList().ForEach(Owner.Dismiss);
                return;
            }

            FreeSquadForGate();
            foreach (AttackSquad squad in _squads.ToList())
            {
                // Solange andere noch aufbauen, geht es gleich weiter: Dann bleibt der Trupp vorn, statt hin und her zu laufen.
                squad.SecondsIdle = squad.UnitIds.Any(id => Owner.TaskOf(id) != null) || Setup.Any(IsRunning) ? 0 : squad.SecondsIdle + seconds;
                if (squad.UnitIds.Any(id => Owner.TaskOf(id) != null && Owner.TaskOf(id).Kind != CrewTaskKind.StandBy))
                    continue;
                // Kommt ein Trupp nicht zum Ziel, wartet er auf einen neuen Befehl, statt es endlos zu versuchen. Nach einem Notfall
                // schickt ihn der einfache Innenangriff auch nicht von selbst wieder hinein.
                if (squad.Current?.HasFailed == true || (Goal == AttackGoal.Inside && squad.Current?.IsInDanger == true))
                {
                    Owner.Dismiss(squad.Id);
                    continue;
                }

                foreach (CrewTaskKind duty in squad.Duties)
                {
                    // Der Sicherheitstrupp bleibt stehen, solange nichts Dringenderes zu tun ist.
                    if (duty == CrewTaskKind.StandBy && Owner.TaskOf(squad.UnitIds[0]) != null)
                        break;
                    if (!IsOpen(duty, squad))
                        continue;

                    squad.Current = Owner.Begin(duty, squad.UnitIds, Goal == AttackGoal.Quick);
                    // Der Innenangriff endet erst, wenn jede Einheit abgelöscht ist. Mit frischer Luft geht der Trupp wieder hinein.
                    if (Goal is not (AttackGoal.Complete or AttackGoal.Inside) && squad.Current?.UsesNozzle == true)
                        Owner.Dismiss(squad.Id);
                    if (duty == CrewTaskKind.AttackInside && Goal == AttackGoal.Complete && Owner.Tasks.Count(task => task.Kind == duty) > 1)
                        Owner.ReportSecondSquad(squad.Id);
                    break;
                }

                bool isIdle = squad.UnitIds.All(id => Owner.TaskOf(id) == null);
                if (isIdle && !squad.IsWaiting && squad.SecondsIdle >= SecondsUntilWaiting)
                    Owner.WaitAtVehicle(squad.UnitIds, _squads.TakeWhile(other => other != squad).Sum(other => other.UnitIds.Count));
                squad.IsWaiting = isIdle && squad.SecondsIdle >= SecondsUntilWaiting;
            }

            if (Goal == AttackGoal.Complete && Owner.Tasks.Count(task => task.Kind == CrewTaskKind.AttackInside && task.IsInside) == 1 && WantsAnotherSquadInside
                && _squads.Count(squad => Owner.CouldEnter(squad.UnitIds)) <= SquadsForOneInside)
                Owner.ReportMissingSecondSquad();
        }

        /// <summary>
        /// Greift das Feuer auf die nächste verschlossene Garage über, legt der erste Trupp das Rohr weg und öffnet sie. Allein
        /// löscht er zuerst, was schon offen ist.
        /// </summary>
        private void FreeSquadForGate()
        {
            if (Goal != AttackGoal.Complete || _squads.Count == 0 || Owner.GateToOpen == null || IsRunning(CrewTaskKind.OpenGate))
                return;

            AttackSquad first = _squads[0];
            bool isAtNozzle = Owner.TaskOf(first.UnitIds[0])?.Kind == CrewTaskKind.AttackOutside;
            bool isCovered = Owner.Tasks.Any(task => task.SquadId != first.Id && task.Kind == CrewTaskKind.AttackOutside && task.IsSpraying);
            bool isOpenFireOut = Owner.Incident.Fire.Cells.All(cell => cell.State != FireCellState.Burning || cell.HasLockedGate);
            if (isAtNozzle && (isCovered || isOpenFireOut))
                Owner.PutDownNozzle(first.UnitIds);
        }

        private CrewTaskKind[] DutiesOf(int index, int count)
        {
            if (Goal == AttackGoal.Quick)
                return new[] { CrewTaskKind.Explore }.Concat(Attack).ToArray();
            if (Goal != AttackGoal.Complete)
                return Goal == AttackGoal.Inside ? Setup.Append(CrewTaskKind.AttackInside).Append(CrewTaskKind.MopUp).ToArray() : Setup.Append(Goal switch
                {
                    AttackGoal.Shield => CrewTaskKind.Shield,
                    _ => CrewTaskKind.AttackOutside
                }).ToArray();
            if (count == 1)
                return Reconnaissance.Concat(Setup).Concat(Attack).Concat(Aftercare).ToArray();
            if (index == 0)
                return Reconnaissance.Append(CrewTaskKind.PlaceDistributor).Concat(Attack).Concat(Aftercare).ToArray();
            if (count == 2)
                return Setup.Append(CrewTaskKind.ConnectHydrant).Append(CrewTaskKind.Ventilate).Append(CrewTaskKind.AttackInside)
                    .Append(CrewTaskKind.StandBy).Append(CrewTaskKind.MopUp).Append(CrewTaskKind.Shield).Append(CrewTaskKind.AttackOutside).ToArray();
            return index switch
            {
                // Der Wassertrupp steht danach als Sicherheitstrupp bereit und löst den Angriffstrupp ab.
                1 => new[]
                {
                    CrewTaskKind.PlaceDistributor, CrewTaskKind.LayMainLine, CrewTaskKind.ConnectHydrant,
                    CrewTaskKind.AttackInside, CrewTaskKind.StandBy, CrewTaskKind.MopUp, CrewTaskKind.Shield
                },
                2 => new[] { CrewTaskKind.LayAttackLines, CrewTaskKind.Shield, CrewTaskKind.Ventilate, CrewTaskKind.AttackInside, CrewTaskKind.StandBy, CrewTaskKind.AttackOutside, CrewTaskKind.MopUp },
                _ => new[] { CrewTaskKind.Shield, CrewTaskKind.AttackInside, CrewTaskKind.StandBy, CrewTaskKind.AttackOutside }.Concat(Aftercare).ToArray()
            };
        }

        private static readonly CrewTaskKind[] Reconnaissance = { CrewTaskKind.Explore, CrewTaskKind.RescueInside, CrewTaskKind.OpenGate, CrewTaskKind.Work };
        private static readonly CrewTaskKind[] Setup = { CrewTaskKind.PlaceDistributor, CrewTaskKind.LayMainLine, CrewTaskKind.LayAttackLines };
        private static readonly CrewTaskKind[] Attack = { CrewTaskKind.AttackInside, CrewTaskKind.AttackOutside };

        private static readonly CrewTaskKind[] Aftercare = { CrewTaskKind.Shield, CrewTaskKind.Ventilate, CrewTaskKind.MopUp };

        private bool IsOpen(CrewTaskKind duty, AttackSquad squad)
        {
            Incident incident = Owner.Incident;
            HoseDistributor distributor = Owner.Distributor;
            bool burning = Owner.NeedsWater;
            switch (duty)
            {
                case CrewTaskKind.Explore:
                    return !incident.IsExplored && !IsRunning(duty) && !Owner.LeaderExplores;
                case CrewTaskKind.RescueInside:
                    return incident.Casualty?.State == CasualtyState.Located && !incident.Casualty.IsTrapped && !Owner.IsWindowRescueRunning && !Owner.IsLadderRescuing
                        && !IsRunning(duty) && Owner.CanEnter(squad.UnitIds)
                        && (Owner.MustRescueAtOnce(squad.UnitIds) || ((Owner.IsWaterReady || !burning) && LeavesSafetySquad(squad)));
                case CrewTaskKind.OpenGate:
                    // Erst wenn ein anderer Trupp mit Wasser bereitsteht. Ist keiner da, muss es ohne gehen.
                    return incident.IsExplored && Owner.GateToOpen != null && !IsRunning(duty) && (_squads.Count == 1 || Owner.IsWaterOnFire || !incident.Fire.IsBurning);
                case CrewTaskKind.Work:
                    return incident.IsLineLive && Owner.ReadyWork != null && !IsRunning(duty);
                case CrewTaskKind.PlaceDistributor:
                    return burning && Owner.NeedsDistributor && distributor == null && !IsRunning(duty) && Owner.PumpForAttack != null;
                case CrewTaskKind.LayMainLine:
                    return burning && distributor?.IsConnected == false && !IsRunning(duty);
                case CrewTaskKind.LayAttackLines:
                    return burning && distributor != null && distributor.Lines < WantedLines && !IsRunning(duty);
                case CrewTaskKind.ConnectHydrant:
                    return burning && !IsRunning(duty) && (distributor != null || !Owner.NeedsDistributor) && Owner.HydrantForAttack != null;
                case CrewTaskKind.AttackInside:
                    return burning && incident.Fire.IsBurning && IsWaterReady && Owner.CanEnter(squad.UnitIds)
                        && (Goal != AttackGoal.Complete || (WantsAnotherSquadInside && LeavesSafetySquad(squad) && (IsFirstInside || HasOtherSafetySquad(squad))));
                case CrewTaskKind.StandBy:
                    return Owner.IsSafetySquadNeeded && Owner.CouldEnter(squad.UnitIds) && !IsRunning(duty);
                case CrewTaskKind.Ventilate:
                    // Erst Wasser am letzten Brandherd, dann Luft, sonst facht der Lüfter die anderen an.
                    return incident.IsExplored && Owner.NeedsFan && !IsRunning(duty) && Owner.PumpForAttack != null
                        && (!incident.Fire.IsBurning || (incident.Fire.Cells.Count(cell => cell.State == FireCellState.Burning) == 1
                            && Owner.Tasks.Any(task => task.Kind == CrewTaskKind.AttackInside && task.IsSpraying)));
                case CrewTaskKind.MopUp:
                    return !incident.Fire.IsBurning && incident.Fire.HasEmbers && Owner.CanMopUp(squad.UnitIds);
                case CrewTaskKind.Shield:
                    // Im Löschangriff gehört die Riegelstellung zum Rückzug, sonst zählt jedes Rohr am Feuer.
                    return burning && IsWaterReady && !incident.IsLineLive && Owner.CanShield && (Goal == AttackGoal.Shield || ((StaysOutside || IsSecondSection(squad) || HasSpread) && !IsRunning(duty)));
                case CrewTaskKind.AttackOutside:
                    // Wer hineingehen kann, wartet als Erster lieber auf Atemluft, statt nach draußen auszuweichen.
                    bool waitsForAir = Goal is AttackGoal.Complete or AttackGoal.Quick && squad == _squads[0] && Owner.CouldEnter(squad.UnitIds);
                    bool waitsForGate = Goal == AttackGoal.Complete && _squads.Count > 1 && squad == _squads[0] && Owner.GateToOpen != null;
                    return burning && IsWaterReady && !incident.IsLineLive && !waitsForAir && !waitsForGate && !IsLineReservedInside && Owner.CellFromOutside() != null;
                default:
                    throw new ArgumentOutOfRangeException(nameof(duty));
            }
        }

        private int WantedLines => Goal == AttackGoal.Complete
            ? LinesForCompleteAttack + (HasSecondSection ? 1 : 0)
            : Math.Min(HoseDistributor.Outlets, Owner.Tasks.Count(task => task.UsesNozzle) + 1);

        /// <summary>Mit Führungsstelle schützt ein eigener Abschnitt die Nachbarn, während die anderen angreifen.</summary>
        private bool HasSecondSection => Owner.HasCommandPost && _squads.Count > SquadsForOneSection && Owner.CanShield;

        private bool IsSecondSection(AttackSquad squad) => HasSecondSection && _squads.IndexOf(squad) >= SquadsForOneSection;

        /// <summary>
        /// Reichen die Trupps für zwei im Haus und einen davor, bleibt die letzte freie Leitung für innen, auch wenn der
        /// Sicherheitstrupp noch auf dem Weg ist. Sonst nähme sie ein Rohr draußen für den ganzen Einsatz weg.
        /// </summary>
        private bool IsLineReservedInside => Goal == AttackGoal.Complete && Owner.Incident.IsExplored && WantsAnotherSquadInside
            && Owner.FreeLines <= LinesForCompleteAttack - Owner.Tasks.Count(task => task.Kind == CrewTaskKind.AttackInside)
            && _squads.Count(squad => Owner.CouldEnter(squad.UnitIds)) > SquadsForOneInside
            && _squads.Count(squad => Owner.CanEnter(squad.UnitIds) && Owner.Tasks.All(task => task.SquadId != squad.Id || !task.LeadsInside)) >= SquadsForOneInside;

        private bool IsFirstInside => !IsRunning(CrewTaskKind.AttackInside);

        /// <summary>
        /// FwDV 7: Für jeden Angriffsweg steht mindestens ein Sicherheitstrupp bereit. Beide Trupps gehen durch dasselbe
        /// Treppenhaus, deshalb genügt einer, der muss aber schon vor der Tür stehen.
        /// </summary>
        private bool HasOtherSafetySquad(AttackSquad squad) => Owner.Tasks.Any(task => task.Kind == CrewTaskKind.StandBy
            && task.Phase == CrewTaskPhase.Working && task.SquadId != squad.Id);

        /// <summary>Ein Trupp geht zuerst vor. Brennt es an mehreren Stellen, folgt ein zweiter.</summary>
        private bool WantsAnotherSquadInside => Owner.Tasks.Count(task => task.Kind == CrewTaskKind.AttackInside)
            < Math.Min(LinesForCompleteAttack, Owner.Incident.Fire.Cells.Count(cell => cell.State == FireCellState.Burning));

        private bool LeavesSafetySquad(AttackSquad squad) => Owner.LeavesSafetySquad(squad.UnitIds, _squads.Select(other => other.UnitIds));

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
            public double SecondsIdle { get; set; }

            /// <summary>Der Trupp ist schon auf dem Weg zum Fahrzeug oder wartet dort.</summary>
            public bool IsWaiting { get; set; }
        }
    }
}
