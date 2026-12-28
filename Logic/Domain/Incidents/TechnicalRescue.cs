namespace FireCommand.Domain.Incidents
{
    public enum RescueStage
    {
        /// <summary>Fahrzeug gegen Wegrollen und Wippen sichern und unterbauen.</summary>
        Stabilise,
        /// <summary>Erster Zugang: Eine Kraft steigt zur Person, betreut und schützt sie.</summary>
        Access,
        /// <summary>Glas entfernen, Dach abnehmen und die Person herausheben.</summary>
        Free,
        Done
    }

    /// <summary>
    /// Befreiung aus einem Unfallauto in fester Reihenfolge nach vfdb-Richtlinie 06/01. Eine Sofortrettung überspringt
    /// Sicherung und Erstzugang: Sie geht schneller, belastet die verletzte Person aber stark.
    /// </summary>
    public sealed class TechnicalRescue
    {
        private const double SecondsToStabilise = 8;
        private const double SecondsToAccess = 6;
        private const double SecondsToFree = 31;
        private const double SecondsAtOnce = 18;

        private double _seconds;

        public RescueStage Stage { get; private set; }

        /// <summary>Fortschritt des laufenden Schritts, 0 bis 1.</summary>
        public double Share => Stage == RescueStage.Done ? 1 : _seconds / Duration;

        /// <summary>Bei akuter Lebensgefahr geht die Befreiung ohne Sicherung sofort los.</summary>
        public bool IsImmediate { get; private set; }

        private double Duration => Stage switch
        {
            RescueStage.Stabilise => SecondsToStabilise,
            RescueStage.Access => SecondsToAccess,
            _ => IsImmediate ? SecondsAtOnce : SecondsToFree
        };

        public void RescueAtOnce()
        {
            // Wer schon beim Befreien ist, hat das Fahrzeug gesichert.
            if (IsImmediate || Stage >= RescueStage.Free)
                return;

            IsImmediate = true;
            Stage = RescueStage.Free;
            _seconds = 0;
        }

        /// <returns>true, wenn damit ein Schritt fertig ist.</returns>
        public bool Work(double seconds)
        {
            if (Stage == RescueStage.Done)
                return false;

            _seconds += seconds;
            if (_seconds < Duration)
                return false;

            _seconds = 0;
            Stage++;
            return true;
        }
    }
}
