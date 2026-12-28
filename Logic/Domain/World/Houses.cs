using System.Collections.Generic;

namespace FireCommand.Domain.World
{
    /// <summary>Haustypen der Wohngebiete. Aussehen und Geschosse leitet die Darstellung aus den Maßen ab.</summary>
    internal static class Houses
    {
        /// <summary>Einfamilienhaus mit zwei Geschossen und Satteldach.</summary>
        public static Building House(string id, double x, double z, bool isTurned = false) =>
            new Building(id, BuildingKind.House, new MapPoint(x, z), isTurned ? 10 : 12, isTurned ? 12 : 10, 8, isTurned: isTurned);

        /// <summary>Eingeschossig mit flachem Dach.</summary>
        public static Building Bungalow(string id, double x, double z) => new Building(id, BuildingKind.House, new MapPoint(x, z), 15, 11, 5.4);

        /// <summary>Großes Haus mit Walmdach.</summary>
        public static Building Villa(string id, double x, double z) => new Building(id, BuildingKind.House, new MapPoint(x, z), 14, 12, 10.5);

        public static Building Cottage(string id, double x, double z) => new Building(id, BuildingKind.House, new MapPoint(x, z), 10, 9, 7.4);

        /// <summary>Neubau mit Flachdach, zwei Geschosse.</summary>
        public static Building Cube(string id, double x, double z, bool isTurned = false) =>
            new Building(id, BuildingKind.House, new MapPoint(x, z), isTurned ? 10 : 12, isTurned ? 12 : 10, 6.5, isTurned: isTurned);

        /// <summary>Reihenhäuser, von West nach Ost aneinandergebaut.</summary>
        /// <param name="west">Westlicher Rand der Zeile.</param>
        public static IEnumerable<Building> Terrace(string name, double west, double z, int count)
        {
            const double width = 7.5;
            for (int i = 0; i < count; i++)
                yield return new Building($"building.terrace-{name}-{i + 1}", BuildingKind.Townhouse, new MapPoint(west + (i + 0.5) * width, z), width, 10, 9.4);
        }
    }
}
