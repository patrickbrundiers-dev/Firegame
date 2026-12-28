using System;
using FireCommand.Domain.Fire;

namespace FireCommand.Domain.Incidents
{
    public enum CasualtyState
    {
        Missing,
        Located,
        /// <summary>Wird gerade ins Freie gebracht.</summary>
        BeingRescued,
        Rescued,
        Lost
    }

    /// <summary>Person in Gefahr. Rauch, Feuer und eine schwere Verletzung schwächen sie.</summary>
    public sealed class Casualty
    {
        private const double SecondsInDenseSmoke = 200;
        private const double SecondsInFire = 30;
        private const double SecondsWithInjury = 480;
        private const double DeclineUnderCare = 0.4;
        private const double HealthToClimb = 0.35;
        private const double LeastHealthAfterFall = 0.05;

        /// <param name="isTrapped">Eingeklemmt und verletzt, die Zeit drängt auch ohne Feuer.</param>
        public Casualty(FireCell cell, bool isTrapped = false)
        {
            Cell = cell;
            IsTrapped = isTrapped;
        }

        public bool IsTrapped { get; }

        /// <summary>Jemand ist bei der eingeklemmten Person, stillt Blutungen und hält den Kopf.</summary>
        public bool IsCaredFor { get; internal set; }

        public FireCell Cell { get; }
        public CasualtyState State { get; private set; }

        /// <summary>1 unverletzt, 0 verstorben.</summary>
        public double Health { get; private set; } = 1;

        /// <summary>Kann die Person selbst auf eine Leiter steigen oder springen?</summary>
        public bool CanHelpItself => Health > HealthToClimb;

        public bool IsWaiting => State == CasualtyState.Missing || State == CasualtyState.Located;
        public bool IsResolved => State == CasualtyState.Rescued || State == CasualtyState.Lost;

        public void Locate()
        {
            if (State == CasualtyState.Missing)
                State = CasualtyState.Located;
        }

        public void PickUp()
        {
            if (State != CasualtyState.Located)
                throw new InvalidOperationException($"Person kann im Zustand {State} nicht aufgenommen werden.");
            State = CasualtyState.BeingRescued;
        }

        public void BringToSafety()
        {
            if (State != CasualtyState.BeingRescued)
                throw new InvalidOperationException($"Person kann im Zustand {State} nicht übergeben werden.");
            State = CasualtyState.Rescued;
        }

        /// <summary>Verletzung während der Rettung, etwa beim Sprung. Sie ist nie tödlich.</summary>
        public void Hurt(double amount) => Health = Math.Max(Math.Min(Health, LeastHealthAfterFall), Health - amount);

        /// <summary>Mit einer Fluchthaube ist die Person auf dem Rettungsweg geschützt.</summary>
        public void Tick(double seconds)
        {
            if (!IsWaiting)
                return;

            Health -= (Cell.Smoke / SecondsInDenseSmoke + Cell.Intensity / SecondsInFire + (IsTrapped ? (IsCaredFor ? DeclineUnderCare : 1) / SecondsWithInjury : 0)) * seconds;
            if (Health > 0)
                return;

            Health = 0;
            State = CasualtyState.Lost;
        }
    }
}
