using System.Collections.Generic;
using System.Linq;

namespace FireCommand.Domain.World
{
    /// <summary>
    /// Oststadt: Mehrfamilienhaus, Bürohaus und Tankstelle im Westen, Einkaufsmarkt und zweite Wache in der Mitte,
    /// Gewerbegebiet im Osten, Einfamilienhäuser im Süden, Reihenhäuser an der Uferstraße.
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
            var buildings = new List<Building>
            {
                new Building("building.station-02", BuildingKind.FireStation, new MapPoint(360, -17), 40, 24, 8),
                new Building("building.apartments-02", BuildingKind.ApartmentBlock, new MapPoint(295, 67), 44, 14, 15),
                new Building("building.office-01", BuildingKind.Commercial, new MapPoint(210, -17), 34, 24, 18),
                new Building("building.commercial-02", BuildingKind.Commercial, new MapPoint(295, -17), 40, 24, 6),
                new Building("building.industrial-01", BuildingKind.Industrial, new MapPoint(455, 67), 60, 36, 9),
                new Building("building.industrial-02", BuildingKind.Industrial, new MapPoint(455, -17), 56, 30, 8),
                Houses.House("building.house-e-03", 195, 86),
                Houses.House("building.house-e-04", 226, 86),
                Houses.House("building.house-e-05", 355, 41),
                Houses.House("building.house-e-06", 200, -86),
                Houses.House("building.house-e-07", 285, -86),
                Houses.House("building.house-e-08", 325, -86),
                Houses.House("building.house-e-09", 365, -86),
                Houses.House("building.house-e-10", 435, -86),
                Houses.House("building.house-e-11", 475, -86),
                new Building("building.fuel-01", BuildingKind.Commercial, new MapPoint(231, 54), 14, 8, 4.5, "TANKSTELLE"),
                Houses.Bungalow("building.house-e-12", 334, 42),
                Houses.Villa("building.house-e-13", 378, 43),
                Houses.Cottage("building.house-e-14", 183, 47),
                Houses.Villa("building.house-e-15", 182, -84),
                Houses.Bungalow("building.house-e-16", 224, -82),
                Houses.Cottage("building.house-e-17", 266, -80),
                Houses.Villa("building.house-e-18", 305, -90),
                Houses.Bungalow("building.house-e-19", 345.5, -84),
                Houses.Cottage("building.house-e-20", 384, -81),
                Houses.Villa("building.house-e-21", 416, -84),
                Houses.Cottage("building.house-e-22", 455, -81),
                Houses.Bungalow("building.house-e-23", 494, -84)
            };
            buildings.AddRange(Houses.Terrace("c", 328, 87, 8));

            var hydrants = new[]
            {
                new Hydrant("hydrant.05", new MapPoint(258, 30)),
                new Hydrant("hydrant.06", new MapPoint(408, 30)),
                new Hydrant("hydrant.07", new MapPoint(258, -48)),
                new Hydrant("hydrant.08", new MapPoint(408, -48)),
                new Hydrant("hydrant.09", new MapPoint(480, 30)),
                new Hydrant("hydrant.10", new MapPoint(185, 30)),
                new Hydrant("hydrant.11", new MapPoint(345, -64)),
                new Hydrant("hydrant.16", new MapPoint(257.7, 99.3)),
                new Hydrant("hydrant.17", new MapPoint(407.7, 99.3))
            };

            Building BuildingOf(string id) => buildings.Single(b => b.Id == id);
            return new DistrictModule
            {
                Id = "district.east",
                Area = new MapArea(new MapPoint(340, 0), 330, 226),
                Buildings = buildings,
                Grounds = new[]
                {
                    new GroundArea("ground.fuel-station", GroundKind.FuelStation, new MapPoint(233, 38), 22, 20),
                    new GroundArea("ground.office-parking", GroundKind.CarPark, new MapPoint(210, -41.5), 66, 17),
                    new GroundArea("ground.market-parking", GroundKind.CarPark, new MapPoint(263, -14), 14, 44),
                    new GroundArea("ground.apartments-parking-02", GroundKind.CarPark, new MapPoint(295, 92.4), 44, 17)
                },
                Hydrants = hydrants,
                AddRoads = AddRoads,
                Links = new[]
                {
                    new RoadLink("road.edge-east-n", "road.accident-01"),
                    new RoadLink("road.river-edge", "road.east-edge-north"),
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
                    new MapLocation("location.commercial-02", BuildingOf("building.commercial-02"), "road.parking-02"),
                    new MapLocation("location.load-01", new MapArea(new MapPoint(430, 38), 3, 3), "road.industrial-01"),
                    new MapLocation("location.parking-02", new MapArea(new MapPoint(290, -38), 10.5, 4.5), "road.parking-02"),
                    new MapLocation("location.accident-01", new MapArea(new MapPoint(210, 38), 8, 4.5), "road.accident-01"),
                    new MapLocation("location.electric-01", new MapArea(new MapPoint(205, -37), 10.5, 4.5), "road.east-crossing-sw"),
                    new MapLocation("location.flood-01", new MapArea(new MapPoint(350, -58.4), 13, 5), "road.house-02"),
                    new MapLocation("location.pipe-01", new MapArea(new MapPoint(281, 46), 6, 3.4), "road.apartments-02"),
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

            roads.AddNode("road.east-edge-north", new MapPoint(WestRoad, StarterDistrict.RiverRoad));
            roads.AddNode("road.east-river-east", new MapPoint(EastRoad, StarterDistrict.RiverRoad));
            roads.AddNode("road.east-river-edge", new MapPoint(499, StarterDistrict.RiverRoad));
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
            Join(roads, "road.east-edge-north", "road.east-river-east", "road.east-river-edge");
            Join(roads, "road.east-edge-north", "road.apartments-02", "road.east-crossing-nw", "road.east-crossing-sw", "road.east-edge-south-w");
            Join(roads, "road.east-crossing-ne", "road.station-02-exit-1", "road.station-02", "road.station-02-exit-2",
                "road.east-crossing-se", "road.east-edge-south-e");
            roads.Connect("road.station-02-exit-1", "road.station-02-bay-1", isDriveway: true);
            roads.Connect("road.station-02-exit-2", "road.station-02-bay-2", isDriveway: true);
            roads.SetKind(RoadKind.Main, "road.accident-01", "road.east-crossing-nw", "road.east-crossing-ne", "road.industrial-01", "road.east-edge-east-n");
            roads.SetKind(RoadKind.Main, "road.quay-east", "road.east-edge-north", "road.apartments-02", "road.east-crossing-nw", "road.east-crossing-sw",
                "road.east-edge-south-w");
        }

        private static void Join(RoadGraph roads, params string[] nodes)
        {
            for (int i = 1; i < nodes.Length; i++)
                roads.Connect(nodes[i - 1], nodes[i]);
        }
    }
}
