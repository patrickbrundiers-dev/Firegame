using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;

namespace FireCommand.Application.Incidents
{
    /// <summary>Taktische Grundhaltung nach der Feuerwehr-Dienstvorschrift 100.</summary>
    public enum TacticalStance
    {
        Rescue,
        Attack,
        Defend,
        Withdraw
    }

    public enum Danger
    {
        /// <summary>Eine Person ist im Gebäude und kann sich noch selbst helfen.</summary>
        PersonWaiting,
        /// <summary>Die Person ist zu schwach, um Leiter oder Sprungpolster zu nutzen.</summary>
        PersonHelpless,
        /// <summary>Das Feuer springt bald auf einen unversehrten Teil über.</summary>
        FireSpreads,
        /// <summary>Das Dach verliert bald seinen Halt.</summary>
        CollapseNear,
        /// <summary>Unverbrannte Rauchgase können durchzünden, sobald Luft dazukommt.</summary>
        SmokeCanIgnite
    }

    /// <summary>Vorschlag aus der Lagebeurteilung. Entscheiden muss der Spieler.</summary>
    public enum TacticalAdvice
    {
        None,
        StartAttack,
        RescueByLadder,
        RescueByCushion,
        RescueInside,
        Shield,
        Retreat
    }

    /// <summary>Eine Gefahr mit Ort und verbleibender Zeit. Beides fehlt, wenn es nicht passt.</summary>
    /// <param name="Exposure">Bedrohtes Haus, Baum oder Auto daneben, sonst null.</param>
    public readonly record struct DangerAhead(Danger Danger, FireCell Cell, double Seconds, Exposure Exposure = null);

    /// <summary>
    /// Lagebeurteilung eines Brandes nach der Erkundung: Was ist die größte Gefahr, wie viel Zeit bleibt, welche Taktik passt?
    /// Sie ändert nichts am Einsatz.
    /// </summary>
    public sealed class SituationReport
    {
        private const double SpreadSoon = 60;
        private const double CollapseSoon = 60;

        /// <summary>Um so viel weiter blickt der Einsatzleiter an der Führungsstelle voraus.</summary>
        private const double ForesightAtPost = 1.5;
        private const double TimeToGetOut = 25;
        private const double GasToWarn = 0.3;
        private const double HealthForLadder = 0.55;

        /// <summary>Brennt so viel vom Gebäude, lohnt der Schutz der Nachbarn mehr als der Angriff.</summary>
        private const double ShareToGiveUp = 0.6;

        private SituationReport(TacticalStance stance, IReadOnlyList<DangerAhead> dangers, TacticalAdvice advice, CommandLevel level)
        {
            IsExact = level != CommandLevel.None;
            Stance = stance;
            Dangers = dangers;
            Advice = advice;
        }

        /// <summary>Eine Führungskraft schätzt Zeiten in Sekunden. Ohne sie melden die Trupps nur, dass es bald so weit ist.</summary>
        public bool IsExact { get; }

        public TacticalStance Stance { get; }

        /// <summary>Gefahren, die dringendste zuerst.</summary>
        public IReadOnlyList<DangerAhead> Dangers { get; }

        public TacticalAdvice Advice { get; }

        /// <returns>null, solange nicht erkundet ist oder nichts brennt.</returns>
        public static SituationReport Of(IncidentOperations operations)
        {
            Incident incident = operations.Incident;
            if (incident.Phase != IncidentPhase.Active || !incident.IsExplored || !incident.Fire.IsBurning)
                return null;

            List<DangerAhead> dangers = DangersOf(operations).ToList();
            TacticalStance stance = StanceOf(operations, dangers);
            return new SituationReport(stance, dangers, AdviceFor(operations, stance, dangers), operations.CommandLevel);
        }

        private static IEnumerable<DangerAhead> DangersOf(IncidentOperations operations)
        {
            Incident incident = operations.Incident;
            BuildingFire fire = incident.Fire;
            double foresight = operations.HasCommandPost ? ForesightAtPost : 1;
            if (incident.Casualty is { State: CasualtyState.Located, IsTrapped: false } person)
                yield return new DangerAhead(person.CanHelpItself ? Danger.PersonWaiting : Danger.PersonHelpless, person.Cell, double.PositiveInfinity);
            if (incident.Scenario.HasInterior && !incident.IsUnsafe && fire.SecondsToUnstable < CollapseSoon * foresight)
                yield return new DangerAhead(Danger.CollapseNear, null, fire.SecondsToUnstable);
            if (operations.ShieldTarget() is { } next && fire.SecondsToSpread(next) < SpreadSoon * foresight)
                yield return new DangerAhead(Danger.FireSpreads, next, fire.SecondsToSpread(next));
            if (operations.ThreatenedExposure() is { IsBurning: false } near && near.SecondsToIgnite < SpreadSoon * foresight)
                yield return new DangerAhead(Danger.FireSpreads, null, near.SecondsToIgnite, near);
            FireCell gas = fire.Cells.Where(cell => !cell.HasOpenDoor && !cell.HasBrokenWindows && cell.UnburntGas > GasToWarn)
                .OrderByDescending(cell => cell.UnburntGas).FirstOrDefault();
            if (gas != null)
                yield return new DangerAhead(Danger.SmokeCanIgnite, gas, double.PositiveInfinity);
        }

        private static TacticalStance StanceOf(IncidentOperations operations, IReadOnlyList<DangerAhead> dangers)
        {
            Incident incident = operations.Incident;
            if (!operations.IsDefensive && dangers.Any(ahead => ahead.Danger == Danger.CollapseNear && ahead.Seconds < TimeToGetOut))
                return TacticalStance.Withdraw;
            if (incident.Casualty is { State: CasualtyState.Located or CasualtyState.BeingRescued })
                return TacticalStance.Rescue;

            int burning = incident.Fire.Cells.Count(cell => cell.State == FireCellState.Burning);
            bool isLost = burning >= ShareToGiveUp * incident.Fire.Cells.Count && operations.CanShield;
            return operations.IsDefensive || incident.IsUnsafe || isLost ? TacticalStance.Defend : TacticalStance.Attack;
        }

        private static TacticalAdvice AdviceFor(IncidentOperations operations, TacticalStance stance, IReadOnlyList<DangerAhead> dangers)
        {
            Incident incident = operations.Incident;
            if (stance == TacticalStance.Withdraw && operations.Tasks.Any(task => task.LeadsInside))
                return TacticalAdvice.Retreat;

            bool isRescuing = operations.IsWindowRescueRunning || operations.RescueLadder != null
                || operations.Tasks.Any(task => task.Kind == CrewTaskKind.RescueInside);
            if (stance == TacticalStance.Rescue && !isRescuing && incident.Casualty.State == CasualtyState.Located)
            {
                if (operations.CanRescueByWindow)
                    return incident.Casualty.Health < HealthForLadder || incident.Casualty.Cell.Floor > IncidentOperations.HighestFloorForLadder
                        ? TacticalAdvice.RescueByCushion
                        : TacticalAdvice.RescueByLadder;
                if (!incident.IsUnsafe && !operations.IsDefensive && !incident.Casualty.IsTrapped)
                    return TacticalAdvice.RescueInside;
            }

            if (operations.CompleteAttack == null && !operations.Tasks.Any(task => task.UsesNozzle))
                return TacticalAdvice.StartAttack;
            return dangers.Any(ahead => ahead.Danger == Danger.FireSpreads) && operations.Tasks.All(task => task.Kind != CrewTaskKind.Shield)
                ? TacticalAdvice.Shield
                : TacticalAdvice.None;
        }
    }
}
