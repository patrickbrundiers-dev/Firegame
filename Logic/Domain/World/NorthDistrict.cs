using System.Collections.Generic;
using System.Linq;

namespace FireCommand.Domain.World
{
    /// <summary>
    /// Nordstadt jenseits des Flusses: Stadtpark im Westen, Innenstadt mit Marktplatz und Bahnhof in der Mitte,
    /// Schule und Sportplatz daneben, Hafen im Osten. Vier Brücken verbinden sie mit West- und Oststadt.
    /// </summary>
    public static class NorthDistrict
    {
        // Straßen von Süd nach Nord und von West nach Ost
        private const double Quay = 172;
        private const double Market = 250;
        private const double Station = 330;
        private const double West = -60;
        private const double Old = 50;
        private const double Middle = 155;
        private const double East = 250;
        private const double Harbour = 400;

        private const double TownhouseDepth = 12;

        public const string MarketSquare = "ground.market-square";
        public const string Schoolyard = "ground.schoolyard";

        /// <summary>Ab hier fasst nach Osten eine Kaimauer den Fluss ein.</summary>
        public const double QuayWest = West - 40;

        public static DistrictModule CreateModule()
        {
            var buildings = new List<Building>
            {
                new Building("building.town-hall-01", BuildingKind.TownHall, new MapPoint(102, 230), 40, 16, 18, "RATHAUS"),
                new Building("building.church-01", BuildingKind.Church, new MapPoint(134, 200), 14, 36, 19),
                new Building("building.store-01", BuildingKind.Commercial, new MapPoint(102, 288), 60, 40, 17, "KAUFHAUS"),
                new Building("building.hotel-01", BuildingKind.Commercial, new MapPoint(202, 308), 40, 20, 21, "HOTEL"),
                new Building("building.railway-station-01", BuildingKind.RailwayStation, new MapPoint(102, 347), 56, 12, 11, "BAHNHOF"),
                new Building("building.commercial-03", BuildingKind.Commercial, new MapPoint(202, 352), 40, 16, 6, "GETRÄNKE"),
                new Building("building.school-01", BuildingKind.School, new MapPoint(300, 222), 60, 16, 11, "SCHULE"),
                new Building("building.stand-01", BuildingKind.Stand, new MapPoint(318, 317), 40, 7, 6),
                new Building("building.apartments-03", BuildingKind.ApartmentBlock, new MapPoint(292, 352), 44, 14, 15),
                new Building("building.apartments-04", BuildingKind.ApartmentBlock, new MapPoint(348, 352), 44, 14, 15),
                new Building("building.industrial-03", BuildingKind.Industrial, new MapPoint(455, 291), 62, 34, 10, "HAFENLAGER"),
                new Building("building.industrial-04", BuildingKind.Industrial, new MapPoint(455, 353), 56, 16, 7, "GÜTERHALLE"),
                new Building("building.house-park-01", BuildingKind.House, new MapPoint(-95, 353), 12, 10, 8),
                new Building("building.house-park-02", BuildingKind.House, new MapPoint(-140, 353), 12, 10, 8)
            };
            buildings.AddRange(Row("a", -51.5, 187.5, 15, 16, 14.5, 16.5, 15, 16));
            buildings.AddRange(Row("b", -51.5, 234.5, 16.5, 15, 16, 15, 14.5, 16));
            // Vor dieser Zeile bleibt Platz für einen Löschangriff.
            buildings.AddRange(Row("c", -51.5, 278, 15, 16, 15.5, 16, 14.5, 16));
            buildings.AddRange(Row("d", -51.5, 315.5, 16, 14.5, 16.5, 15, 16, 15));
            buildings.AddRange(Row("e", 163.5, 187.5, 15.5, 16, 15, 16.5, 15));
            buildings.AddRange(Row("f", 163.5, 234.5, 15, 16.5, 15.5, 15, 16));
            buildings.AddRange(Row("g", 163.5, 265.5, 16, 15, 15.5, 16.5, 15));
            // Seitliche Zeilen schließen die Blöcke. Lücken führen in den Innenhof.
            buildings.AddRange(Column("k", -45.5, (193.5, 16), (213.5, 15)));
            buildings.AddRange(Column("l", 35.5, (193.5, 15), (212.5, 16)));
            buildings.AddRange(Column("m", -45.5, (284, 16.5)));
            buildings.AddRange(Column("n", 35.5, (284, 17)));
            buildings.AddRange(Column("o", 169.5, (193.5, 15.5), (213, 15.5)));
            buildings.AddRange(Column("p", 235.5, (193.5, 16), (213.5, 15)));
            buildings.AddRange(Column("q", 169.5, (271.5, 16), (287.5, 15)));
            buildings.AddRange(Column("r", 235.5, (271.5, 15), (286.5, 16.5)));
            buildings.AddRange(Row("h", 59, 234.5, 20));
            buildings.AddRange(Row("i", 126, 234.5, 20));

            Building BuildingOf(string id) => buildings.Single(b => b.Id == id);
            return new DistrictModule
            {
                Id = "district.north",
                Area = new MapArea(new MapPoint(165, 256.5), 680, 287),
                Buildings = buildings,
                Grounds = new[]
                {
                    new GroundArea("ground.river", GroundKind.River, new MapPoint(-67.5, 137), 1145, 30),
                    new GroundArea("ground.railway", GroundKind.Railway, new MapPoint(-67.5, 375.5), 1145, 23),
                    new GroundArea("ground.tramway", GroundKind.Tramway, new MapPoint(204.5, 157.4), 601, 7.6),
                    new GroundArea("ground.city-park", GroundKind.Park, new MapPoint(-124.5, 264), 111, 114),
                    new GroundArea("ground.pond", GroundKind.Pond, new MapPoint(-124, 262), 54, 34),
                    new GroundArea(MarketSquare, GroundKind.Plaza, new MapPoint(102.5, 209.5), 88, 59),
                    new GroundArea("ground.station-square", GroundKind.Plaza, new MapPoint(102.5, 350), 88, 25),
                    new GroundArea(Schoolyard, GroundKind.Plaza, new MapPoint(300, 200), 56, 26),
                    new GroundArea("ground.park-and-ride", GroundKind.CarPark, new MapPoint(-5, 349), 84, 27),
                    new GroundArea("ground.courtyard-a", GroundKind.CarPark, new MapPoint(-5, 211), 60, 17),
                    new GroundArea("ground.courtyard-c", GroundKind.CarPark, new MapPoint(-5, 296.7), 60, 17),
                    new GroundArea("ground.courtyard-e", GroundKind.CarPark, new MapPoint(202.5, 211), 46, 17),
                    new GroundArea("ground.stadium-parking", GroundKind.CarPark, new MapPoint(383.5, 288), 22, 50),
                    new GroundArea("ground.sports-field", GroundKind.SportsField, new MapPoint(318, 287), 92, 46),
                    new GroundArea("ground.container-yard", GroundKind.ContainerYard, new MapPoint(455, 210), 90, 50)
                },
                Hydrants = new[] { West, Old, Middle, East, Harbour }
                    .SelectMany((x, column) => new[] { Quay, Market, Station }
                        .Select((z, row) => new Hydrant($"hydrant.n-{column * 3 + row + 1:00}", new MapPoint(x + 7.7, z - 7.7))))
                    .Append(new Hydrant("hydrant.n-16", new MapPoint(470, 257.7))).ToList(),
                AddRoads = AddRoads,
                Links = new[]
                {
                    new RoadLink("road.edge-north-w", "road.quay-west"),
                    new RoadLink("road.edge-north-e", "road.quay-old"),
                    new RoadLink("road.east-edge-north", "road.quay-east"),
                    new RoadLink("road.east-river-east", "road.quay-harbour")
                },
                IncidentSites = new[]
                {
                    new MapLocation("location.townhouse-01", BuildingOf("building.townhouse-c-3"), "road.townhouse-01"),
                    new MapLocation("location.industrial-03", BuildingOf("building.industrial-03"), "road.industrial-03"),
                    new MapLocation("location.parking-03", new MapArea(new MapPoint(-5, 353), 10.5, 4.5), "road.parking-03"),
                    new MapLocation("location.store-01", BuildingOf("building.store-01"), "road.store-01"),
                    new MapLocation("location.school-01", BuildingOf("building.school-01"), "road.school"),
                    new MapLocation("location.bins-02", new MapArea(new MapPoint(66, 344.5), 4.4, 1.6), "road.railway-station"),
                    new MapLocation("location.container-01", new MapArea(new MapPoint(440, 186.5), 20, 2.6), "road.quay-harbour"),
                    new MapLocation("location.hazmat-01", new MapArea(new MapPoint(432, 264), 3, 3), "road.industrial-03"),
                    new MapLocation("location.oil-01", new MapArea(new MapPoint(215, 169.4), 9, 3), "road.quay-middle"),
                    new MapLocation("location.tree-01", new MapArea(new MapPoint(-136, 334.5), 3, 9), "road.city-park"),
                    new MapLocation("location.animal-01", new MapArea(new MapPoint(-112, 316), 3, 3), "road.city-park"),
                    new MapLocation("location.water-01", new MapArea(new MapPoint(-124, 243.5), 3, 2), "road.park-last"),
                    new MapLocation("location.collision-01", new MapArea(new MapPoint(322, 187.5), 9, 4.5), "road.school"),
                    new MapLocation("location.sidewalk-01", new MapArea(new MapPoint(70, 181), 4.5, 4.5), "road.quay-old"),
                    new MapLocation("location.sidewalk-02", new MapArea(new MapPoint(-12, 179.2), 4.5, 4.5), "road.quay-old"),
                    new MapLocation("location.child-01", new MapArea(new MapPoint(309, 206), 4.6, 3.4), "road.school"),
                    new MapLocation("location.branch-01", new MapArea(new MapPoint(-86, 317.5), 3, 3), "road.city-park"),
                    new MapLocation("location.search-01", new MapArea(new MapPoint(-155, 309), 24, 12), "road.city-park"),
                    // Die Straßenbahn fährt weiter westlich, hier ist sie stehen geblieben.
                    new MapLocation("location.tram-01", new MapArea(new MapPoint(270, 159.1), 4.5, 4.2), "road.school"),
                    // Bis an den Rand der Bahnanlage, das Gleisbett selbst betritt niemand.
                    new MapLocation("location.train-01", new MapArea(new MapPoint(398, 372.5), 26, 16.6), "road.goods-yard"),
                    new MapLocation("location.medical-07", new MapArea(new MapPoint(88, 192), 2, 2), "road.market-square"),
                    new MapLocation("location.medical-08", new MapArea(new MapPoint(66, 351), 2, 2), "road.railway-station"),
                    new MapLocation("location.medical-09", new MapArea(new MapPoint(-108, 312), 2, 2), "road.city-park"),
                    new MapLocation("location.medical-10", new MapArea(new MapPoint(300, 194), 2, 2), "road.school")
                }
            };
        }

        /// <summary>Geschlossene Häuserzeile von West nach Ost.</summary>
        private static IEnumerable<Building> Row(string name, double west, double z, params double[] widths)
        {
            for (int i = 0; i < widths.Length; i++)
            {
                double height = 16.4 + (i * 7 + name[0] * 3) % 5 * 0.5;
                yield return new Building(
                    $"building.townhouse-{name}-{i + 1}", BuildingKind.Townhouse, new MapPoint(west + widths[i] / 2, z), widths[i], TownhouseDepth, height);
                west += widths[i];
            }
        }

        /// <summary>Häuser an einer Straße von Süd nach Nord, jeweils mit südlichem Rand und Länge der Straßenfront.</summary>
        private static IEnumerable<Building> Column(string name, double x, params (double South, double Length)[] houses)
        {
            for (int i = 0; i < houses.Length; i++)
            {
                (double south, double length) = houses[i];
                double height = 16.4 + (i * 7 + name[0] * 3) % 5 * 0.5;
                yield return new Building(
                    $"building.townhouse-{name}-{i + 1}", BuildingKind.Townhouse, new MapPoint(x, south + length / 2), TownhouseDepth, length, height, isTurned: true);
            }
        }

        private static void AddRoads(RoadGraph roads)
        {
            Street(roads, Quay, ("road.quay-west", West), ("road.quay-old", Old), ("road.market-square", 88), ("road.quay-middle", Middle),
                ("road.quay-east", East), ("road.school", 300), ("road.quay-harbour", Harbour), ("road.quay-edge", 499));
            Street(roads, Market, ("road.market-west", West), ("road.townhouse-01", 2.75), ("road.market-old", Old), ("road.store-01", 102), ("road.market-middle", Middle),
                ("road.market-east", East), ("road.market-harbour", Harbour), ("road.industrial-03", 455), ("road.market-edge", 499));
            Street(roads, Station, ("road.station-edge-west", -169), ("road.city-park", -108), ("road.station-west", West), ("road.parking-03", -5),
                ("road.station-old", Old), ("road.railway-station", 102), ("road.station-middle", Middle), ("road.station-east", East),
                ("road.station-harbour", Harbour), ("road.goods-yard", 420), ("road.station-edge-east", 499));
            foreach (string street in new[] { "west", "old", "middle", "east", "harbour" })
            {
                roads.Connect("road.quay-" + street, "road.market-" + street);
                roads.Connect("road.market-" + street, "road.station-" + street);
            }

            roads.SetKind(RoadKind.Main, "road.quay-west", "road.quay-old", "road.market-square", "road.quay-middle", "road.quay-east", "road.school",
                "road.quay-harbour", "road.quay-edge");
            roads.SetKind(RoadKind.Main, "road.quay-old", "road.market-old", "road.station-old", "road.railway-station", "road.station-middle", "road.station-east");
            roads.SetKind(RoadKind.Main, "road.quay-east", "road.market-east", "road.station-east", "road.station-harbour", "road.goods-yard", "road.station-edge-east");
            roads.SetKind(RoadKind.OldTown, "road.market-west", "road.townhouse-01", "road.market-old");
            roads.SetKind(RoadKind.Pedestrian, "road.market-old", "road.market-middle");
            roads.SetKind(RoadKind.OldTown, "road.market-middle", "road.market-east");
            roads.SetKind(RoadKind.OldTown, "road.quay-middle", "road.market-middle", "road.station-middle");
        }

        private static void Street(RoadGraph roads, double z, params (string Id, double X)[] nodes)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                roads.AddNode(nodes[i].Id, new MapPoint(nodes[i].X, z));
                if (i > 0)
                    roads.Connect(nodes[i - 1].Id, nodes[i].Id);
            }
        }
    }
}
