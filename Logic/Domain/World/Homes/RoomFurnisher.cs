using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Core;

namespace FireCommand.Domain.World.Homes
{
    /// <summary>Stellt Möbel in ein Zimmer, ohne dass sie sich überschneiden, Türen verstellen oder im Weg eines Trupps stehen.</summary>
    internal sealed class RoomFurnisher
    {
        private const int Window = 0;
        private const int Far = 1;
        private const int Corridor = 2;
        private const int Near = 3;
        private const int Tries = 30;
        private const double Gap = 0.06;

        /// <summary>Vor den Fenstern stehen Heizkörper.</summary>
        private const double DepthOfRadiator = 0.30;

        private static readonly int[] AnyWall = { Window, Far, Corridor, Near };

        private readonly double _width;
        private readonly double _depth;
        private readonly SeededRandom _random;
        private readonly List<HomePiece> _pieces = new();
        private readonly List<(double FromU, double ToU, double FromV, double ToV)> _free = new();
        private readonly HomeColor _cover;
        private double? _door;

        public RoomFurnisher(double width, double depth, SeededRandom random)
        {
            _width = width;
            _depth = depth;
            _random = random;
            _cover = Fabric();
        }

        public IReadOnlyList<HomePiece> Pieces => _pieces;

        /// <summary>Tür zum Flur, durch die ein Trupp kommt.</summary>
        public void SetDoor(double u) => _door = u;

        public void KeepFree(double fromU, double toU, double fromV, double toV) => _free.Add((fromU, toU, fromV, toV));

        /// <param name="seat">Erste Brandstelle des Zimmers: 0 für die Stellen 0 bis 3, 4 für das hintere Zimmer, -1 ohne.</param>
        public void Furnish(HomeRoomKind kind, int seat)
        {
            switch (kind)
            {
                case HomeRoomKind.Living:
                    AddLiving();
                    break;
                case HomeRoomKind.Kitchen:
                    AddKitchen(seat);
                    break;
                case HomeRoomKind.Bedroom:
                    AddBedroom(seat);
                    break;
                case HomeRoomKind.Children:
                    AddChildren(seat);
                    break;
                case HomeRoomKind.Office:
                    AddOffice(seat);
                    break;
                case HomeRoomKind.Bath:
                    AddBath();
                    break;
            }
        }

        private void AddLiving()
        {
            bool isCorner = _width > 4.5 && _depth > 4.5 && _random.NextDouble() < 0.35;
            double width = Math.Min(Between(1.7, 2.5), _width * 0.42);
            HomePiece sofa = PlaceMain(isCorner ? HomePieceKind.CornerSofa : HomePieceKind.Sofa, width, 0.90, new[] { Window, Far, Corridor }, 0, _cover);
            AddTableBefore(sofa);
            AddMain(HomePieceKind.Shelves, Between(1.4, 2.4), 0.34, 2, Wooden());
            AddMain(HomePieceKind.Armchair, 0.86, 0.80, 3, Fabric());
            int facing = (sofa.Back + 2) % 4;
            if (!TryPlace(HomePieceKind.Television, Between(1.2, 1.9), 0.44, new[] { facing }, -1, Wooden()))
                TryPlace(HomePieceKind.Television, 1.2, 0.44, AnyWall, -1, Wooden());
            if (_width > 6.5)
                AddDining();
            AddExtras(_random.NextInt(3, 7), HomePieceKind.Plant, HomePieceKind.Plant, HomePieceKind.FloorLamp, HomePieceKind.Sideboard, HomePieceKind.Piano,
                HomePieceKind.Aquarium, HomePieceKind.PetBasket, HomePieceKind.CatTree, HomePieceKind.Guitar, HomePieceKind.Desk, HomePieceKind.Toys,
                HomePieceKind.Bicycle, HomePieceKind.LaundryRack, HomePieceKind.Boxes, HomePieceKind.Trainer);
        }

        /// <summary>Teppich und Couchtisch vor dem Sofa oder Bett.</summary>
        private void AddTableBefore(HomePiece main)
        {
            (double u, double v) = main.Back switch { Window => (0.0, -1.0), Far => (-1.0, 0.0), Corridor => (0.0, 1.0), _ => (1.0, 0.0) };
            double away = main.Depth / 2 + 0.85;
            double width = main.Width + Between(0.2, 1.0);
            var rug = new HomePiece(HomePieceKind.Rug, main.U + u * away, main.V + v * away, width, Between(1.5, 2.1), main.Back, _random.NextInt(0, 4), 1, Fabric());
            double centerU = Math.Clamp(rug.U, Math.Min(_width / 2, rug.HalfU + 0.1), Math.Max(_width / 2, _width - rug.HalfU - 0.1));
            double centerV = Math.Clamp(rug.V, Math.Min(_depth / 2, rug.HalfV + 0.1), Math.Max(_depth / 2, _depth - rug.HalfV - 0.1));
            _pieces.Add(rug with { U = centerU, V = centerV });
            // Liegt dort der Platz für eine vermisste Person, bleibt es beim Teppich.
            TryAdd(new HomePiece(HomePieceKind.CoffeeTable, main.U + u * away, main.V + v * away, Between(0.7, 1.2), Between(0.5, 0.7), main.Back, _random.NextInt(0, 3), 1, Wooden()));
        }

        private void AddDining()
        {
            bool isRound = _random.NextDouble() < 0.4;
            double width = isRound ? 1.1 : Between(1.2, 1.7);
            // Stühle gehören zum Tisch, deshalb zählt der Platz rundum mit.
            for (int i = 0; i < Tries; i++)
            {
                double u = Between(0.9, _width - 0.9);
                double v = Between(1.0, _depth - 1.2);
                var piece = new HomePiece(isRound ? HomePieceKind.RoundTable : HomePieceKind.DiningTable, u, v, width + 0.9, isRound ? width + 0.9 : 2.0,
                    _random.NextInt(0, 2), _random.NextInt(2, 7), -1, Wooden());
                if (TryAdd(piece))
                    return;
            }
        }

        private void AddKitchen(int seat)
        {
            double run = Math.Min(Between(2.2, 3.7), _width - 0.8);
            HomePiece main = PlaceMain(HomePieceKind.KitchenRun, run, 0.62, _depth > run + 1.6 ? new[] { Window, Window, Far } : new[] { Window }, seat < 0 ? -1 : 4, Front());
            KeepFront(main, 0.8);
            TryPlace(HomePieceKind.Fridge, 0.60, 0.64, new[] { main.Back, Far, Near }, -1, Front());
            bool isRound = _random.NextDouble() < 0.35;
            double size = isRound ? 0.85 : Between(0.9, 1.3);
            for (int i = 0; i < Tries; i++)
            {
                if (TryAdd(new HomePiece(isRound ? HomePieceKind.RoundTable : HomePieceKind.DiningTable, Between(0.8, _width - 0.8), Between(0.9, _depth - 0.9),
                        size + 0.5, isRound ? size + 0.8 : 1.7, _random.NextInt(0, 2), _random.NextInt(1, 5), seat < 0 ? -1 : 4, Wooden())))
                    break;
            }

            AddExtras(_random.NextInt(1, 4), HomePieceKind.Plant, HomePieceKind.Boxes, HomePieceKind.PetBasket, HomePieceKind.WashingMachine, HomePieceKind.Shelves);
        }

        private void AddBedroom(int seat)
        {
            bool isMain = seat == 0;
            HomePiece bed = PlaceMain(HomePieceKind.DoubleBed, Between(1.5, 1.95), 2.08, new[] { Window, Far }, isMain ? 0 : seat, _cover);
            foreach (int side in new[] { -1, 1 })
            {
                double away = bed.Width / 2 + 0.27;
                double back = bed.Depth / 2 - 0.22;
                (double u, double v) = bed.Back == Window ? (side * away, back) : (back, side * away);
                TryAdd(new HomePiece(HomePieceKind.Nightstand, bed.U + u, bed.V + v, 0.42, 0.40, bed.Back, _random.NextInt(0, 3), bed.Seat, Wooden()));
            }

            if (isMain)
                AddTableBefore(bed);
            else
                AddRug(bed.Seat);
            AddMain(HomePieceKind.Wardrobe, Between(1.3, 2.2), 0.60, isMain ? 2 : seat, Wooden());
            if (isMain)
                AddMain(HomePieceKind.Armchair, 0.86, 0.80, 3, Fabric());
            AddExtras(_random.NextInt(1, 4), HomePieceKind.Plant, HomePieceKind.Sideboard, HomePieceKind.LaundryRack, HomePieceKind.FloorLamp,
                HomePieceKind.PetBasket, HomePieceKind.Trainer, HomePieceKind.Boxes, HomePieceKind.Guitar);
        }

        private void AddChildren(int seat)
        {
            bool isMain = seat == 0;
            HomePieceKind kind = _random.NextDouble() < 0.4 ? HomePieceKind.BunkBed : HomePieceKind.SingleBed;
            HomePiece bed = PlaceMain(kind, 2.0, 0.95, new[] { Window, Far, Corridor, Near }, isMain ? 0 : seat, _cover);
            if (isMain)
                AddTableBefore(bed);
            else
                AddRug(bed.Seat);
            AddMain(HomePieceKind.Shelves, Between(0.9, 1.6), 0.34, isMain ? 2 : seat, Wooden());
            if (isMain)
                AddMain(HomePieceKind.Armchair, 0.80, 0.76, 3, Fabric());
            TryPlace(HomePieceKind.Desk, Between(1.0, 1.4), 1.15, new[] { Window, Far, Near }, -1, Wooden());
            TryPlace(HomePieceKind.Wardrobe, 1.0, 0.56, AnyWall, -1, Wooden());
            AddExtras(_random.NextInt(2, 5), HomePieceKind.Toys, HomePieceKind.Toys, HomePieceKind.Toys, HomePieceKind.Guitar, HomePieceKind.Plant, HomePieceKind.Boxes,
                HomePieceKind.Aquarium);
        }

        private void AddOffice(int seat)
        {
            PlaceMain(HomePieceKind.Desk, Between(1.2, 1.7), 1.20, new[] { Window, Far, Near }, seat, Wooden());
            AddMain(HomePieceKind.Shelves, Between(1.0, 2.0), 0.34, seat, Wooden());
            AddRug(seat);
            AddExtras(_random.NextInt(2, 5), HomePieceKind.Boxes, HomePieceKind.Plant, HomePieceKind.Trainer, HomePieceKind.LaundryRack, HomePieceKind.Bicycle,
                HomePieceKind.Sideboard, HomePieceKind.FloorLamp, HomePieceKind.Guitar, HomePieceKind.Piano);
        }

        private void AddBath()
        {
            HomeColor ceramic = new(0.55, 0.02 + _random.NextDouble() * 0.05, 0.86);
            bool hasTub = _random.NextDouble() < 0.6;
            if (!hasTub || !TryPlace(HomePieceKind.Tub, 1.70, 0.76, new[] { Window, Far }, -1, ceramic))
                TryPlace(HomePieceKind.Shower, 0.90, 0.90, new[] { Window, Far, Near }, -1, ceramic);
            TryPlace(HomePieceKind.Toilet, 0.42, 0.66, new[] { Far, Near, Window, Corridor }, -1, ceramic);
            TryPlace(HomePieceKind.Basin, Between(0.55, 1.1), 0.48, AnyWall, -1, ceramic);
            if (_random.NextDouble() < 0.7)
                TryPlace(HomePieceKind.WashingMachine, 0.60, 0.60, AnyWall, -1, ceramic);
            _pieces.Insert(0, new HomePiece(HomePieceKind.Rug, _width / 2, _depth * 0.55, Between(0.7, 1.0), 0.5, 0, _random.NextInt(0, 4), -1, Fabric()));
        }

        private void AddRug(int seat) => _pieces.Insert(0, new HomePiece(HomePieceKind.Rug, _width * Between(0.4, 0.6), _depth * Between(0.4, 0.6),
            Math.Min(_width - 0.6, Between(1.2, 2.4)), Between(0.9, 1.6), 0, _random.NextInt(0, 4), seat, Fabric()));

        private void AddExtras(int count, params HomePieceKind[] choices)
        {
            List<HomePieceKind> left = choices.ToList();
            for (int i = 0; i < count && left.Count > 0; i++)
            {
                HomePieceKind kind = left[_random.NextInt(0, left.Count)];
                left.Remove(kind);
                (double width, double depth) = SizeOf(kind);
                TryPlace(kind, width, depth, kind is HomePieceKind.Piano or HomePieceKind.Aquarium ? new[] { Far, Near, Corridor } : AnyWall, -1,
                    kind is HomePieceKind.Sideboard or HomePieceKind.Desk or HomePieceKind.Shelves or HomePieceKind.Guitar ? Wooden() : Fabric());
            }
        }

        private (double Width, double Depth) SizeOf(HomePieceKind kind) => kind switch
        {
            HomePieceKind.Plant => (0.45, 0.45),
            HomePieceKind.FloorLamp => (0.46, 0.46),
            HomePieceKind.Sideboard => (Between(1.0, 1.7), 0.42),
            HomePieceKind.Piano => (1.45, 1.10),
            HomePieceKind.Aquarium => (1.0, 0.42),
            HomePieceKind.PetBasket => (0.70, 0.55),
            HomePieceKind.CatTree => (0.50, 0.50),
            HomePieceKind.Guitar => (0.42, 0.36),
            HomePieceKind.Desk => (1.2, 1.15),
            HomePieceKind.Toys => (0.9, 0.8),
            HomePieceKind.Bicycle => (1.7, 0.50),
            HomePieceKind.LaundryRack => (1.25, 0.60),
            HomePieceKind.Trainer => (0.55, 1.05),
            HomePieceKind.WashingMachine => (0.60, 0.60),
            HomePieceKind.Shelves => (Between(0.8, 1.4), 0.34),
            _ => (Between(0.6, 1.1), 0.55)
        };

        /// <summary>Wichtiges Möbelstück einer Brandstelle. Passt es so nicht, wird es kleiner, notfalls steht es frei im Raum.</summary>
        private void AddMain(HomePieceKind kind, double width, double depth, int seat, HomeColor color) => PlaceMain(kind, width, depth, AnyWall, seat, color);

        private HomePiece PlaceMain(HomePieceKind kind, double width, double depth, int[] walls, int seat, HomeColor color)
        {
            for (double size = width; size > 0.55; size *= 0.8)
            {
                if (TryPlace(kind, size, depth, walls, seat, color) || TryPlace(kind, size, depth, AnyWall, seat, color))
                    return _pieces[^1];
            }

            // Selbst im kleinsten Zimmer muss jede Brandstelle ein Möbelstück haben. Ein paar Plätze am Boden sind immer frei.
            var small = new HomePiece(kind, _width / 2, _depth / 2, 0.55, Math.Min(depth, 0.5), 0, 0, seat, color);
            for (double u = 0.35; u < _width - 0.3; u += 0.1)
            {
                for (double v = _depth - 0.35; v > 0.3; v -= 0.1)
                {
                    if (TryAdd(small with { U = u, V = v }))
                        return _pieces[^1];
                }
            }

            _pieces.Add(small);
            return small;
        }

        private bool TryPlace(HomePieceKind kind, double width, double depth, int[] walls, int seat, HomeColor color)
        {
            for (int i = 0; i < Tries; i++)
            {
                int wall = walls[_random.NextInt(0, walls.Length)];
                double length = wall % 2 == 0 ? _width : _depth;
                double deep = wall % 2 == 0 ? _depth : _width;
                double half = width / 2 + 0.10;
                if (length < half * 2)
                    continue;

                double along = Between(half, length - half);
                double off = depth / 2 + (wall == Window ? DepthOfRadiator : 0.11);
                if (off > deep)
                    continue;
                (double u, double v) = wall switch
                {
                    Window => (along, _depth - off),
                    Far => (_width - off, along),
                    Corridor => (along, off),
                    _ => (off, along)
                };
                if (TryAdd(new HomePiece(kind, u, v, width, depth, wall, _random.NextInt(0, 6), seat, color)))
                    return true;
            }

            return false;
        }

        private bool TryAdd(HomePiece piece)
        {
            if (piece.U - piece.HalfU < 0.05 || piece.U + piece.HalfU > _width - 0.05 || piece.V - piece.HalfV < 0.05 || piece.V + piece.HalfV > _depth - 0.05)
                return false;
            if (_pieces.Any(other => !other.IsFlat && Math.Abs(other.U - piece.U) < other.HalfU + piece.HalfU + Gap && Math.Abs(other.V - piece.V) < other.HalfV + piece.HalfV + Gap))
                return false;
            if (_free.Any(area => piece.U + piece.HalfU > area.FromU && piece.U - piece.HalfU < area.ToU && piece.V + piece.HalfV > area.FromV && piece.V - piece.HalfV < area.ToV))
                return false;
            if (piece.Seat < 0 && BlocksWay(piece))
                return false;
            _pieces.Add(piece);
            return true;
        }

        /// <summary>Der Trupp geht von der Tür der Reihe nach vor jede Brandstelle. Auf diesem Weg steht nichts, was nicht selbst brennt.</summary>
        private bool BlocksWay(HomePiece piece)
        {
            const double shoulder = 0.30;
            const double reach = 1.6;
            if (_door is not { } door)
                return false;
            (double U, double V) from = (door, 1.0);
            foreach (HomePiece goal in _pieces.Where(other => other.Seat >= 0 && !other.IsFlat && other.Kind != HomePieceKind.CoffeeTable).OrderBy(other => other.Seat))
            {
                double length = Math.Sqrt(Math.Pow(goal.U - from.U, 2) + Math.Pow(goal.V - from.V, 2));
                for (double way = 0; way < length - reach; way += 0.2)
                {
                    double u = from.U + (goal.U - from.U) * way / length;
                    double v = from.V + (goal.V - from.V) * way / length;
                    if (Math.Abs(piece.U - u) < piece.HalfU + shoulder && Math.Abs(piece.V - v) < piece.HalfV + shoulder)
                        return true;
                }

                if (length > reach)
                    from = (goal.U - (goal.U - from.U) * reach / length, goal.V - (goal.V - from.V) * reach / length);
            }

            return false;
        }

        private void KeepFront(HomePiece piece, double depth)
        {
            if (piece.Back == Window)
                KeepFree(piece.U - piece.HalfU, piece.U + piece.HalfU, piece.V - piece.HalfV - depth, piece.V);
            else if (piece.Back == Far)
                KeepFree(piece.U - piece.HalfU - depth, piece.U, piece.V - piece.HalfV, piece.V + piece.HalfV);
        }

        private double Between(double low, double high) => low + _random.NextDouble() * (high - low);

        private HomeColor Fabric() => new(_random.NextDouble(), 0.12 + _random.NextDouble() * 0.45, 0.20 + _random.NextDouble() * 0.45);

        private HomeColor Wooden() => new(0.05 + _random.NextDouble() * 0.045, 0.20 + _random.NextDouble() * 0.45, 0.16 + _random.NextDouble() * 0.58);

        private HomeColor Front() => _random.NextDouble() < 0.5
            ? new HomeColor(0.1, 0.05, 0.70 + _random.NextDouble() * 0.15)
            : new HomeColor(_random.NextDouble(), 0.12 + _random.NextDouble() * 0.30, 0.30 + _random.NextDouble() * 0.45);
    }
}
