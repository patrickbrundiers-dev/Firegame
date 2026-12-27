using System;

namespace FireCommand.Core
{
    /// <summary>
    /// Zentrale Simulationsuhr mit festem Zeitschritt. Sie übersetzt die Bildzeit in eine
    /// ganze Zahl von Simulationsschritten, damit das Ergebnis nicht von der Framerate abhängt.
    /// </summary>
    public sealed class SimulationClock
    {
        private readonly double _stepSeconds;
        private readonly int _maxStepsPerAdvance;
        private double _accumulatedSeconds;

        /// <param name="stepSeconds">Länge eines Simulationsschritts in Sekunden.</param>
        /// <param name="maxStepsPerAdvance">
        /// Obergrenze je Aufruf. Zeit darüber hinaus verfällt, damit ein langer Ruckler
        /// keine immer größer werdende Aufholjagd auslöst.
        /// </param>
        public SimulationClock(double stepSeconds, int maxStepsPerAdvance)
        {
            if (!(stepSeconds > 0) || double.IsInfinity(stepSeconds))
                throw new ArgumentOutOfRangeException(nameof(stepSeconds));
            if (maxStepsPerAdvance < 1)
                throw new ArgumentOutOfRangeException(nameof(maxStepsPerAdvance));

            _stepSeconds = stepSeconds;
            _maxStepsPerAdvance = maxStepsPerAdvance;
        }

        /// <summary>Anzahl der seit dem Start ausgeführten Schritte.</summary>
        public long Tick { get; private set; }

        /// <summary>Vergangene Simulationszeit in Sekunden.</summary>
        public double ElapsedSeconds => Tick * _stepSeconds;

        /// <summary>Anteil des angebrochenen nächsten Schritts von 0 bis 1, zum Glätten der Darstellung.</summary>
        public double StepFraction => Math.Min(1, _accumulatedSeconds / _stepSeconds);

        /// <summary>Während der Pause verstreicht keine Simulationszeit.</summary>
        public bool IsPaused { get; set; }

        /// <summary>
        /// Rechnet verstrichene Echtzeit an und ruft <paramref name="onTick"/> je fälligem Schritt auf.
        /// Pausiert ein Schritt die Uhr, werden die restlichen Schritte nicht mehr ausgeführt.
        /// </summary>
        /// <returns>Anzahl der ausgeführten Schritte.</returns>
        public int Advance(double realDeltaSeconds, Action<long> onTick)
        {
            if (!(realDeltaSeconds >= 0) || double.IsInfinity(realDeltaSeconds))
                throw new ArgumentOutOfRangeException(nameof(realDeltaSeconds));
            if (onTick == null)
                throw new ArgumentNullException(nameof(onTick));
            if (IsPaused)
                return 0;

            _accumulatedSeconds += realDeltaSeconds;
            int steps = 0;
            while (!IsPaused && steps < _maxStepsPerAdvance && _accumulatedSeconds >= _stepSeconds)
            {
                _accumulatedSeconds -= _stepSeconds;
                Tick++;
                steps++;
                onTick(Tick);
            }

            if (_accumulatedSeconds >= _stepSeconds)
                _accumulatedSeconds %= _stepSeconds;

            return steps;
        }
    }
}
