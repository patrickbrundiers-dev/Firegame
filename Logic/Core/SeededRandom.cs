using System;

namespace FireCommand.Core
{
    /// <summary>
    /// Reproduzierbarer Zufallsgenerator (SplitMix64). Gleicher Startwert liefert auf jeder
    /// Laufzeit dieselbe Folge; <see cref="State"/> lässt sich im Spielstand sichern.
    /// Nicht für Kryptografie geeignet.
    /// </summary>
    public sealed class SeededRandom
    {
        public SeededRandom(ulong seed)
        {
            State = seed;
        }

        /// <summary>Aktueller Zustand. Als Startwert verwendet, setzt er die Folge fort.</summary>
        public ulong State { get; private set; }

        /// <summary>Nächster 64-Bit-Wert der Folge.</summary>
        public ulong NextUInt64()
        {
            unchecked
            {
                State += 0x9E3779B97F4A7C15UL;
                ulong z = State;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Wert im Bereich 0 (einschließlich) bis 1 (ausschließlich).</summary>
        public double NextDouble()
        {
            return (NextUInt64() >> 11) * (1.0 / (1UL << 53));
        }

        /// <summary>Ganzzahl von <paramref name="minInclusive"/> bis vor <paramref name="maxExclusive"/>.</summary>
        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive));

            long range = (long)maxExclusive - minInclusive;
            return (int)(minInclusive + (long)(NextDouble() * range));
        }
    }
}
