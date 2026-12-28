using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Core;

namespace FireCommand.Domain.World.Homes
{
    public enum HomeRoomKind
    {
        Living,
        Kitchen,
        Bedroom,
        Children,
        Office,
        Bath
    }

    public enum HomePieceKind
    {
        Rug,
        Sofa,
        /// <summary>Sofa mit langem Teil auf einer Seite.</summary>
        CornerSofa,
        CoffeeTable,
        Shelves,
        Armchair,
        Television,
        DiningTable,
        RoundTable,
        FloorLamp,
        Plant,
        Sideboard,
        Piano,
        Aquarium,
        Desk,
        DoubleBed,
        SingleBed,
        BunkBed,
        Nightstand,
        Wardrobe,
        KitchenRun,
        Fridge,
        Tub,
        Shower,
        Toilet,
        Basin,
        WashingMachine,
        LaundryRack,
        Boxes,
        Toys,
        Guitar,
        Bicycle,
        PetBasket,
        CatTree,
        Trainer
    }

    public enum HomeFloor
    {
        Parquet,
        Tiles,
        Carpet,
        Plain
    }

    /// <summary>Farbe in Farbton, Sättigung und Helligkeit, jeweils 0 bis 1.</summary>
    public readonly record struct HomeColor(double Hue, double Saturation, double Value);

    /// <summary>
    /// Möbelstück. Die Lage gilt in Metern ab der Ecke des Zimmers: U entlang der Flurwand vom Treppenhaus weg, V von der
    /// Flurwand zum Fenster.
    /// </summary>
    /// <param name="U">Mitte des Stücks.</param>
    /// <param name="V">Mitte des Stücks.</param>
    /// <param name="Width">Breite, wenn man davorsteht.</param>
    /// <param name="Depth">Tiefe vom Rücken zur Vorderseite.</param>
    /// <param name="Back">Wohin der Rücken zeigt: 0 Fenster, 1 weg vom Treppenhaus, 2 Flur, 3 Treppenhaus.</param>
    /// <param name="Variant">Bauform, frei verwendbar für die Darstellung.</param>
    /// <param name="Seat">Brandstelle, zu der das Stück gehört, -1 für keine.</param>
    public sealed record HomePiece(HomePieceKind Kind, double U, double V, double Width, double Depth, int Back, int Variant, int Seat, HomeColor Color)
    {
        /// <summary>Halbe Ausdehnung entlang der Flurwand.</summary>
        public double HalfU => (Back % 2 == 0 ? Width : Depth) / 2;

        public double HalfV => (Back % 2 == 0 ? Depth : Width) / 2;

        /// <summary>Teppiche liegen unter anderen Möbeln.</summary>
        public bool IsFlat => Kind == HomePieceKind.Rug;
    }

    /// <param name="From">Abstand der Trennwand von der Ecke neben der Wohnungstür.</param>
    public sealed record HomeRoom(HomeRoomKind Kind, double From, double Width, HomeFloor Floor, HomeColor FloorColor, HomeColor WallColor, bool HasStripes,
        IReadOnlyList<HomePiece> Pieces);

    /// <summary>Maße einer Seite des Flurs.</summary>
    /// <param name="Door">Mitte der Tür ab der Ecke neben ihr.</param>
    /// <param name="Windows">Mitte der Fenster ab derselben Ecke.</param>
    /// <param name="Casualty">Hier kann ein vermisster Mensch liegen, dort steht nichts.</param>
    public sealed record HomeSide(double Width, double Depth, double Door, IReadOnlyList<double> Windows, (double U, double V)? Casualty = null);

    /// <summary>
    /// Einrichtung einer Wohnung. Sie folgt allein aus der Adresse: Dieselbe Wohnung sieht immer gleich aus, auch nach dem
    /// Laden, und zwei verschiedene unterscheiden sich in Zimmern, Möbeln, Farben und Kleinteilen.
    /// </summary>
    public sealed class HomePlan
    {
        /// <summary>Durchgang in einer Trennwand, gemessen von der Flurwand.</summary>
        public const double PassageFrom = 0.35;
        public const double PassageTo = 1.30;

        private const double WidthForSmallRoom = 2.7;
        private const double HalfWindow = 0.95;

        private HomePlan(IReadOnlyList<HomeRoom> front, IReadOnlyList<HomeRoom> back, SeededRandom random)
        {
            FrontRooms = front;
            BackRooms = back;
            Wood = new HomeColor(0.055 + random.NextDouble() * 0.035, 0.30 + random.NextDouble() * 0.35, 0.20 + random.NextDouble() * 0.52);
            Curtain = new HomeColor(random.NextDouble(), random.NextDouble() * 0.45, 0.35 + random.NextDouble() * 0.45);
            Door = random.NextDouble() < 0.5 ? new HomeColor(0.09, 0.08, 0.80) : new HomeColor(0.07, 0.35, 0.35 + random.NextDouble() * 0.3);
            CurtainStyle = random.NextInt(0, 3);
            Pictures = random.NextInt(1, 5);
            Shoes = random.NextInt(1, 6);
        }

        /// <summary>Zimmer nach Süden. Im ersten liegen die Brandstellen 0 bis 3.</summary>
        public IReadOnlyList<HomeRoom> FrontRooms { get; }

        /// <summary>Zimmer nach Norden. Im ersten liegt die Brandstelle 4.</summary>
        public IReadOnlyList<HomeRoom> BackRooms { get; }

        public HomeColor Wood { get; }
        public HomeColor Curtain { get; }
        public HomeColor Door { get; }

        /// <summary>0 lange Vorhänge, 1 kurze Gardine, 2 Rollo.</summary>
        public int CurtainStyle { get; }

        /// <summary>Bilder an den Außenwänden.</summary>
        public int Pictures { get; }

        public int Shoes { get; }

        /// <param name="buildingId">Zusammen mit Geschoss und Spalte die Adresse der Wohnung.</param>
        /// <param name="isUpstairs">Obergeschoss eines Einfamilienhauses: Dort liegen Schlaf- und Kinderzimmer statt Wohnzimmer und Küche.</param>
        public static HomePlan Create(string buildingId, int floor, int column, HomeSide front, HomeSide back, bool isUpstairs = false)
        {
            var random = new SeededRandom(SeedOf($"{buildingId}/{floor}/{column}"));
            return new HomePlan(FrontOf(front, isUpstairs, random), BackOf(back, isUpstairs, random), random);
        }

        private static List<HomeRoom> FrontOf(HomeSide side, bool isUpstairs, SeededRandom random)
        {
            HomeRoomKind first = !isUpstairs ? HomeRoomKind.Living : random.NextDouble() < 0.5 ? HomeRoomKind.Bedroom : HomeRoomKind.Children;
            var kinds = new List<HomeRoomKind> { first };
            List<(double From, double To)> walls = WallsOf(side);
            // Das letzte Zimmer wird abgetrennt, wenn das erste groß genug bleibt.
            if (walls.Count >= 2 && side.Width - walls[^1].From >= WidthForSmallRoom && random.NextDouble() < 0.6)
                kinds.Add(Pick(random, HomeRoomKind.Children, HomeRoomKind.Office, HomeRoomKind.Bedroom));
            return Furnish(side, kinds, kinds.Count == 1 ? new List<double>() : PlaceWalls(kinds, walls.TakeLast(1), random), 0, random);
        }

        private static List<HomeRoom> BackOf(HomeSide side, bool isUpstairs, SeededRandom random)
        {
            List<(double From, double To)> walls = WallsOf(side);
            HomeRoomKind first = isUpstairs
                ? Pick(random, HomeRoomKind.Bedroom, HomeRoomKind.Office, HomeRoomKind.Children)
                : walls.Count == 0 || random.NextDouble() < 0.6 ? HomeRoomKind.Kitchen : HomeRoomKind.Bedroom;
            HomeRoomKind other = first == HomeRoomKind.Kitchen ? HomeRoomKind.Bedroom : isUpstairs ? HomeRoomKind.Children : HomeRoomKind.Kitchen;
            var kinds = new List<HomeRoomKind> { first };
            var used = new List<(double From, double To)>();
            if (walls.Count == 1)
            {
                kinds.Add(HomeRoomKind.Bath);
                used.Add(walls[0]);
            }
            else if (walls.Count >= 2)
            {
                kinds.AddRange(random.NextDouble() < 0.5 ? new[] { HomeRoomKind.Bath, other } : new[] { other, HomeRoomKind.Bath });
                // Bleibt ein Fensterfeld übrig, bekommt es das erste, zweite oder dritte Zimmer.
                int spare = random.NextInt(0, walls.Count);
                used = walls.Where((_, index) => index != spare || walls.Count == 2).Take(2).ToList();
                if (kinds[2] == HomeRoomKind.Bath)
                    used = walls.TakeLast(2).ToList();
            }

            return Furnish(side, kinds, PlaceWalls(kinds, used, random), 4, random);
        }

        /// <summary>Trennwände stehen nur zwischen zwei Fenstern, dort aber an beliebiger Stelle.</summary>
        private static List<(double From, double To)> WallsOf(HomeSide side)
        {
            List<double> windows = side.Windows.OrderBy(u => u).ToList();
            return windows.Zip(windows.Skip(1), (a, b) => (a + HalfWindow, Math.Max(a + HalfWindow, b - HalfWindow))).ToList();
        }

        /// <summary>Ein Bad bleibt klein, alle anderen Wände stehen zufällig.</summary>
        private static List<double> PlaceWalls(List<HomeRoomKind> kinds, IEnumerable<(double From, double To)> walls, SeededRandom random) =>
            walls.Select((wall, index) =>
            {
                double share = random.NextDouble();
                share = kinds[index + 1] == HomeRoomKind.Bath ? 0.7 + share * 0.3 : kinds[index] == HomeRoomKind.Bath ? share * 0.3 : share;
                return wall.From + share * (wall.To - wall.From);
            }).ToList();

        private static List<HomeRoom> Furnish(HomeSide side, List<HomeRoomKind> kinds, List<double> walls, int seat, SeededRandom random)
        {
            var rooms = new List<HomeRoom>();
            for (int i = 0; i < kinds.Count; i++)
            {
                double from = i == 0 ? 0 : walls[i - 1];
                double to = i < walls.Count ? walls[i] : side.Width;
                var room = new RoomFurnisher(to - from, side.Depth, random);
                if (i == 0)
                    room.SetDoor(side.Door);
                if (i == 0)
                    room.KeepFree(side.Door - 0.65, side.Door + 0.65, 0, 1.6);
                if (i == 0 && side.Casualty is { } person)
                    room.KeepFree(person.U - 1.0, person.U + 1.0, person.V - 0.5, person.V + 0.5);
                if (i > 0)
                    room.KeepFree(0, 0.8, PassageFrom - 0.1, PassageTo + 0.1);
                if (i + 1 < kinds.Count)
                    room.KeepFree(i == 0 ? side.Door : 0, to - from, PassageFrom - 0.1, PassageTo);
                room.Furnish(kinds[i], i == 0 ? seat : -1);
                rooms.Add(new HomeRoom(kinds[i], from, to - from, FloorOf(kinds[i], random), FloorColorOf(kinds[i], random), WallColorOf(kinds[i], random),
                    random.NextDouble() < 0.45, room.Pieces));
            }

            return rooms;
        }

        private static HomeFloor FloorOf(HomeRoomKind kind, SeededRandom random) => kind switch
        {
            HomeRoomKind.Bath => HomeFloor.Tiles,
            HomeRoomKind.Kitchen => Pick(random, HomeFloor.Tiles, HomeFloor.Tiles, HomeFloor.Plain, HomeFloor.Parquet),
            HomeRoomKind.Living => Pick(random, HomeFloor.Parquet, HomeFloor.Parquet, HomeFloor.Plain, HomeFloor.Tiles),
            _ => Pick(random, HomeFloor.Parquet, HomeFloor.Carpet, HomeFloor.Plain)
        };

        private static HomeColor FloorColorOf(HomeRoomKind kind, SeededRandom random) => kind is HomeRoomKind.Bath or HomeRoomKind.Kitchen
            ? new HomeColor(random.NextDouble(), random.NextDouble() * 0.10, 0.40 + random.NextDouble() * 0.42)
            : new HomeColor(0.065 + random.NextDouble() * 0.04, 0.22 + random.NextDouble() * 0.30, 0.26 + random.NextDouble() * 0.40);

        private static HomeColor WallColorOf(HomeRoomKind kind, SeededRandom random)
        {
            bool isBright = random.NextDouble() < 0.35 && kind != HomeRoomKind.Bath;
            double saturation = (isBright ? 0.16 : 0.05) + random.NextDouble() * (kind == HomeRoomKind.Children ? 0.18 : 0.10);
            // Übliche Wandfarben: Creme und Sand, Salbei, Blaugrau, selten Rosé.
            (double hue, double width) = Pick(random, (0.07, 0.08), (0.07, 0.08), (0.07, 0.08), (0.22, 0.18), (0.50, 0.14), (0.95, 0.06));
            return new HomeColor(hue + random.NextDouble() * width, saturation, 0.64 + random.NextDouble() * 0.20);
        }

        private static T Pick<T>(SeededRandom random, params T[] choices) => choices[random.NextInt(0, choices.Length)];

        /// <summary>FNV-1a. Anders als die Prüfsumme der Laufzeit ist sie bei jedem Start gleich.</summary>
        private static ulong SeedOf(string text)
        {
            ulong hash = 14695981039346656037UL;
            unchecked
            {
                foreach (char c in text)
                    hash = (hash ^ c) * 1099511628211UL;
            }

            return hash;
        }
    }
}
