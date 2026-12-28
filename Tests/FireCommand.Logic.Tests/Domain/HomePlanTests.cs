using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World.Homes;
using NUnit.Framework;

namespace FireCommand.Domain.Tests
{
    public class HomePlanTests
    {
        private static HomeSide Side(double width, double depth, bool hasCasualty)
        {
            int count = Math.Max(1, (int)Math.Round(width / 4.2));
            double[] windows = Enumerable.Range(0, count).Select(i => (i + 0.5) * width / count).ToArray();
            return new HomeSide(width, depth, 1.1, windows, hasCasualty ? (width / 2, depth / 2) : null);
        }

        private static HomePlan Plan(string id, int floor, int column) => id.StartsWith("house")
            ? HomePlan.Create(id, floor, column, Side(4.3, 3.9, true), Side(12, 3.9, false), isUpstairs: floor > 0)
            : HomePlan.Create(id, floor, column, Side(column == 1 ? 5.63 : 44 / 3.0, 5.9, true), Side(44 / 3.0, 5.9, false));

        private static IEnumerable<(string Name, HomePlan Plan)> Homes()
        {
            for (int building = 0; building < 60; building++)
            {
                for (int floor = 0; floor < 3; floor++)
                {
                    for (int column = 0; column < 3; column++)
                    {
                        string id = $"{(building % 3 == 0 ? "house" : "block")}-{building}";
                        yield return ($"{id}/{floor}/{column}", Plan(id, floor, column));
                    }
                }
            }
        }

        private static IEnumerable<HomeRoom> RoomsOf(HomePlan plan) => plan.FrontRooms.Concat(plan.BackRooms);

        /// <summary>Was ein Betrachter ohne Farben unterscheidet: Zimmerfolge, Möbel und ihre Plätze auf eine Handbreit genau.</summary>
        private static string LayoutOf(HomePlan plan) => string.Join("|", RoomsOf(plan).Select(room =>
            $"{room.Kind}:{room.Floor}:{string.Join(",", room.Pieces.Select(piece => $"{piece.Kind}@{piece.U:0.0}/{piece.V:0.0}/{piece.Back}"))}"));

        [Test]
        public void NoTwoHomes_LookTheSame()
        {
            List<string> layouts = Homes().Select(home => LayoutOf(home.Plan)).ToList();
            Assert.That(layouts.Distinct().Count(), Is.EqualTo(layouts.Count));
        }

        [Test]
        public void SameAddress_AlwaysLooksTheSame()
        {
            HomePlan first = Plan("block-1", 2, 0);
            HomePlan again = Plan("block-1", 2, 0);
            Assert.That(LayoutOf(again), Is.EqualTo(LayoutOf(first)));
            Assert.That(RoomsOf(again).SelectMany(room => room.Pieces), Is.EqualTo(RoomsOf(first).SelectMany(room => room.Pieces)));
            Assert.That(again.Wood, Is.EqualTo(first.Wood));
        }

        [Test]
        public void Furniture_StandsInsideItsRoom_AndNeverOverlaps()
        {
            foreach ((string name, HomePlan plan) in Homes())
            {
                foreach ((HomeRoom room, double depth) in RoomsOf(plan).Select(room => (room, name.StartsWith("house") ? 3.9 : 5.9)))
                {
                    HomePiece[] solid = room.Pieces.Where(piece => !piece.IsFlat).ToArray();
                    foreach (HomePiece piece in solid)
                    {
                        Assert.That(piece.U - piece.HalfU, Is.GreaterThanOrEqualTo(0), $"{name} {room.Kind} {piece}");
                        Assert.That(piece.U + piece.HalfU, Is.LessThanOrEqualTo(room.Width), $"{name} {room.Kind} {piece}");
                        Assert.That(piece.V - piece.HalfV, Is.GreaterThanOrEqualTo(0), $"{name} {room.Kind} {piece}");
                        Assert.That(piece.V + piece.HalfV, Is.LessThanOrEqualTo(depth), $"{name} {room.Kind} {piece}");
                    }

                    for (int i = 0; i < solid.Length; i++)
                    {
                        for (int k = i + 1; k < solid.Length; k++)
                        {
                            bool overlaps = Math.Abs(solid[i].U - solid[k].U) < solid[i].HalfU + solid[k].HalfU && Math.Abs(solid[i].V - solid[k].V) < solid[i].HalfV + solid[k].HalfV;
                            Assert.That(overlaps, Is.False, $"{name} {room.Kind}: {solid[i]} und {solid[k]}");
                        }
                    }
                }
            }
        }

        [Test]
        public void EveryFireSeat_HasFurniture_AndTheDoorStaysFree()
        {
            foreach ((string name, HomePlan plan) in Homes())
            {
                Assert.That(plan.FrontRooms[0].Pieces.Select(piece => piece.Seat).Distinct(), Is.SupersetOf(new[] { 0, 1, 2, 3 }), name);
                Assert.That(plan.BackRooms[0].Pieces.Select(piece => piece.Seat), Does.Contain(4), name);
                Assert.That(plan.FrontRooms[0].Pieces.Any(piece => !piece.IsFlat && Math.Abs(piece.U - 1.1) < piece.HalfU + 0.4 && piece.V - piece.HalfV < 1.2), Is.False, name);
            }
        }

        [Test]
        public void RoomsDiffer_InKindAndNumber()
        {
            List<string> orders = Homes().Where(home => home.Name.StartsWith("block")).Select(home => string.Join(",", RoomsOf(home.Plan).Select(room => room.Kind))).ToList();
            Assert.That(orders.Distinct().Count(), Is.GreaterThan(12));
        }
    }
}
