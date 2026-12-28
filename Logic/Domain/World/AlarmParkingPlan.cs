using System.Collections.Generic;

namespace FireCommand.Domain.World
{
    /// <summary>Stellplätze auf dem Alarmparkplatz, beiderseits einer Fahrgasse von Nord nach Süd.</summary>
    public static class AlarmParkingPlan
    {
        public const double Spacing = 2.9;
        public const double BayDepth = 5.2;

        /// <summary>
        /// Mitten der Stellplätze, die nächsten zur Einfahrt im Norden zuletzt: So blockiert niemand den Nachfolgenden.
        /// Hinter dem letzten Platz bleibt Raum zum Zurücksetzen.
        /// </summary>
        public static IEnumerable<MapPoint> Places(MapArea area)
        {
            double side = area.Width / 2 - BayDepth / 2 - 0.3;
            for (double z = area.South + 6.5; z < area.North - 4; z += Spacing)
            {
                // Zuerst die Seite am Gerätehaus
                yield return new MapPoint(area.Center.X + side, z);
                yield return new MapPoint(area.Center.X - side, z);
            }
        }
    }
}
