using System;
using System.Collections.Generic;
using FireCommand.Domain.World;

namespace FireCommand.Application.Orders
{
    /// <summary>Verteilt mehrere Einheiten mit Abstand um ein gemeinsames Ziel.</summary>
    public static class Formation
    {
        private const double Spacing = 1.5;

        public static IReadOnlyList<MapPoint> Around(MapPoint target, int count)
        {
            var points = new List<MapPoint>(count);
            int columns = (int)Math.Ceiling(Math.Sqrt(count));
            for (int i = 0; i < count; i++)
            {
                int row = i / columns;
                int unitsInRow = Math.Min(columns, count - row * columns);
                int rows = (count + columns - 1) / columns;
                points.Add(new MapPoint(
                    target.X + (i % columns - (unitsInRow - 1) / 2.0) * Spacing,
                    target.Z - (row - (rows - 1) / 2.0) * Spacing));
            }

            return points;
        }
    }
}
