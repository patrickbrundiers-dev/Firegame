using System;

namespace FireCommand.Domain.Units
{
    /// <summary>
    /// Flaschendruck der Atemschutzgeräte nach FwDV 7: Für den Rückweg bleibt doppelt so viel Luft, wie der Hinweg
    /// gekostet hat, mindestens aber die Reserve. Quellen in Docs/EINSATZTAKTIKEN.md.
    /// </summary>
    public static class BreathingAir
    {
        public const double FullBar = 300;

        /// <summary>Etwas über den 55 bar, bei denen das Warnsignal am Gerät pfeift.</summary>
        public const double ReserveBar = 60;

        /// <param name="air">Restliche Atemluft, 0 bis 1.</param>
        public static double BarOf(double air) => Math.Round(air * FullBar / 5) * 5;

        /// <summary>Anteil der Flasche, bei dem der Trupp umkehrt.</summary>
        /// <param name="usedOnWayIn">Auf dem Hinweg verbrauchter Anteil.</param>
        public static double NeededToReturn(double usedOnWayIn) => Math.Max(ReserveBar / FullBar, 2 * usedOnWayIn);
    }
}
