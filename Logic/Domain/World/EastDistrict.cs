using System.Linq;

namespace FireCommand.Domain.World
{
    /// <summary>
    /// Oststadt: Mehrfamilienhaus und Bürohaus im Westen, Einkaufsmarkt und zweite Wache in der Mitte,
    /// Gewerbegebiet im Osten, Einfamilienhäuser im Süden.
    /// </summary>
    public static class EastDistrict
    {
        private const double WestRoad = 250;
        private const double EastRoad = 400;
        private const double NorthRoad = 22;
        private const double SouthRoad = -56;

        public const string StationId = "location.station-02";

        public static DistrictModule CreateModule()
        {
            var buildings = new[]
            {
                new Building("building.station-02", BuildingKind.FireStation, new MapPoint(360, -17), 40, 24, 8),
                new Building("building.apartments-02", BuildingKind.ApartmentBlock, new MapPoint(295, 67), 44, 14, 15),
                new Building("building.office-01", BuildingKind.Commercial, new MapPoint(210, -17), 34, 24, 18),
                new Building("building.commercial-02", BuildingKind.Commercial, new MapPoint(295, -17), 40, 24, 6),
                new Building("building.industrial-01", BuildingKind.Industrial, new MapPoint(455, 67), 60, 36, 9),
                new Building("building.industrial-02", BuildingKind.Industrial, new MapPoint(455, -17), 56, 30, 8),
                new Building("building.house-e-03", BuildingKind.House, new MapPoint(195, 80), 12, 10, 8),
                new Building("building.house-e-04", BuildingKind.House, new MapPoint(226, 80), 12, 10, 8),
                new Building("building.house-e-05", BuildingKind.House, new MapPoint(365, 67), 12, 10, 8),
                new Building("building.house-e-06", BuildingKind.House, new MapPoint(200, -86), 12, 10, 8),
                new Building("building.house-e-07", BuildingKind.House, new MapPoint(285, -86), 12, 10, 8),
                new Building("building.house-e-08", BuildingKind.House, new MapPoint(325, -86), 12, 10, 8),
                new Building("building.house-e-09", BuildingKind.House, new MapPoint(365, -86), 12, 10, 8),
                new Building("building.house-e-10", BuildingKind.House, new MapPoint(435, -86), 12, 10, 8),
                new Building("building.house-e-11", BuildingKind.House, new MapPoint(475, -86), 12, 10, 8)
            };

            var hydrants = new[]
            {
                new Hydrant("hydrant.05", new MapPoint(258, 30)),
                new Hydrant("hydrant.06", new MapPoint(408, 30)),
                new Hydrant("hydrant.07", new MapPoint(258, -48)),
                new Hydrant("hydrant.08", new MapPoint(408, -48)),
                new Hydrant("hydrant.09", new MapPoint(480, 30)),
                new Hydrant("hydrant.10", new MapPoint(185, 30)),
                new Hydrant("hydrant.11", new MapPoint(345, -64))
            };

            Building BuildingOf(string id) => buildings.Single(b => b.Id == id);
            return new DistrictModule
            {
                Id = "district.east",
                Area = new MapArea(new MapPoint(340, 0), 330, 226),
                Buildings = buildings,
                Hydrants = hydrants,
                AddRoads = AddRoads,
                Links = new[]
                {
                    new RoadLink("road.edge-east-n", "road.accident-01"),
                    new RoadLink("road.edge-east-s", "road.east-crossing-sw")
                },
                Stations = new[]
                {
                    new StationSite(
                        StationId, "building.station-02", "road.station-02",
                        new[] { "road.station-02-bay-1", "road.station-02-bay-2" }, 90, new MapPoint(390, -17), hasHall: true)
                },
                IncidentSites = new[]
                {
                    new MapLocation("location.apartments-02", BuildingOf("building.apartments-02"), "road.apartments-02"),
                    new MapLocation("location.industrial-01", BuildingOf("building.industrial-01"), "road.industrial-01"),
                    new MapLocation("location.house-02", BuildingOf("building.house-e-08"), "road.house-02"),
                    new MapLocation("location.parking-02", new MapArea(new MapPoint(290, -38), 10.5, 4.5), "road.parking-02"),
                    new MapLocation("location.accident-01", new MapArea(new MapPoint(210, 38), 8, 4.5), "road.accident-01"),
                    new MapLocation("location.medical-04", new MapArea(new MapPoint(325, -42), 2, 2), "road.house-02"),
                    new MapLocation("location.medical-05", new MapArea(new MapPoint(491, -42), 2, 2), "road.east-crossing-se"),
                    new MapLocation("location.medical-06", new MapArea(new MapPoint(305, -70), 2, 2), "road.house-02")
                }
            };
        }

        private static void AddRoads(RoadGraph roads)
        {
            roads.AddNode("road.east-crossing-nw", new MapPoint(WestRoad, NorthRoad));
            roads.AddNode("road.east-crossing-ne", new MapPoint(EastRoad, NorthRoad));
            roads.AddNode("road.east-crossing-sw", new MapPoint(WestRoad, SouthRoad));
            roads.AddNode("road.east-crossing-se", new MapPoint(EastRoad, SouthRoad));

            roads.AddNode("road.east-edge-north", new MapPoint(WestRoad, 107));
            roads.AddNode("road.east-edge-south-w", new MapPoint(WestRoad, -107));
            roads.AddNode("road.east-edge-south-e", new MapPoint(EastRoad, -107));
            roads.AddNode("road.east-edge-east-n", new MapPoint(499, NorthRoad));
            roads.AddNode("road.east-edge-east-s", new MapPoint(499, SouthRoad));

            roads.AddNode("road.accident-01", new MapPoint(210, NorthRoad));
            roads.AddNode("road.apartments-02", new MapPoint(WestRoad, 67));
            roads.AddNode("road.industrial-01", new MapPoint(455, NorthRoad));
            roads.AddNode("road.parking-02", new MapPoint(295, SouthRoad));
            roads.AddNode("road.house-02", new MapPoint(325, SouthRoad));
            roads.AddNode("road.station-02", new MapPoint(EastRoad, -17));
            roads.AddNode("road.station-02-exit-1", new MapPoint(EastRoad, -11));
            roads.AddNode("road.station-02-exit-2", new MapPoint(EastRoad, -23));
            roads.AddNode("road.station-02-bay-1", new MapPoint(373, -11));
            roads.AddNode("road.station-02-bay-2", new MapPoint(373, -23));

            Join(roads, "road.accident-01", "road.east-crossing-nw", "road.east-crossing-ne", "road.industrial-01", "road.east-edge-east-n");
            Join(roads, "road.east-crossing-sw", "road.parking-02", "road.house-02", "road.east-crossing-se", "road.east-edge-east-s");
            Join(roads, "road.east-edge-north", "road.apartments-02", "road.east-crossing-nw", "road.east-crossing-sw", "road.east-edge-south-w");
            Join(roads, "road.east-crossing-ne", "road.station-02-exit-1", "road.station-02", "road.station-02-exit-2",
                "road.east-crossing-se", "road.east-edge-south-e");
            roads.Connect("road.station-02-exit-1", "road.station-02-bay-1", isDriveway: true);
            roads.Connect("road.station-02-exit-2", "road.station-02-bay-2", isDriveway: true);
        }

        private static void Join(RoadGraph roads, params string[] nodes)
        {
            for (int i = 1; i < nodes.Length; i++)
                roads.Connect(nodes[i - 1], nodes[i]);
        }
    }
}
