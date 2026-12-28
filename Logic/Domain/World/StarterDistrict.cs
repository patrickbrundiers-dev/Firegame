using System.Collections.Generic;
using System.Linq;

namespace FireCommand.Domain.World
{
    /// <summary>
    /// Weststadt: Wache, Möbelhaus, Klinik und Polizei zwischen zwei mal zwei Straßen, ringsum Wohnhäuser mit Gärten,
    /// am Fluss entlang die Uferstraße.
    /// </summary>
    public static class StarterDistrict
    {
        private const double WestRoad = -60;
        private const double EastRoad = 50;
        private const double NorthRoad = 22;
        private const double SouthRoad = -56;

        /// <summary>Uferstraße, in West- und Oststadt auf gleicher Höhe.</summary>
        internal const double RiverRoad = 107;

        public const string StationId = "location.station-01";

        /// <summary>Klinik mit Rettungswache an der Oststraße.</summary>
        public const string ClinicId = "location.clinic-01";

        /// <summary>Polizeiwache an der Südstraße.</summary>
        public const string PoliceId = "location.police-01";

        /// <summary>Stellplatz des Einsatzleitwagens neben der Feuerwache.</summary>
        public const string CommandId = "location.command-01";

        /// <summary>Stellplätze in der Fahrzeughalle.</summary>
        public const string Bay1 = "road.station-bay-1";
        public const string Bay2 = "road.station-bay-2";

        /// <summary>Nur dieser Stadtteil, ohne die übrige Stadt.</summary>
        public static CityLayout Create() => new CityLayout(new[] { CreateModule() });

        public static DistrictModule CreateModule()
        {
            var buildings = new List<Building>
            {
                new Building("building.station-01", BuildingKind.FireStation, new MapPoint(-100, -17), 40, 24, 8),
                new Building("building.station-01-hall", BuildingKind.VehicleHall, new MapPoint(-78.2, -39), 11.4, 16, 4.9),
                new Building("building.police-01", BuildingKind.Police, new MapPoint(27, -88), 26, 14, 8),
                new Building("building.apartments-01", BuildingKind.ApartmentBlock, new MapPoint(95, 67), 44, 14, 15),
                new Building("building.commercial-01", BuildingKind.Commercial, new MapPoint(-5, -17), 50, 30, 7),
                Houses.Villa("building.house-nw-01", -145, 44),
                Houses.House("building.house-nw-02", -92, 42),
                Houses.House("building.house-n-01", -25, 67),
                Houses.House("building.house-n-02", 15, 67),
                new Building("building.clinic-01", BuildingKind.Clinic, new MapPoint(98, -17), 44, 34, 12),
                new Building("building.clinic-01-hall", BuildingKind.VehicleHall, new MapPoint(70.2, -17), 11.4, 32, 4.9),
                Houses.House("building.house-e-02", 145, -17),
                Houses.House("building.house-sw-01", -110, -86),
                Houses.House("building.house-s-01", -5, -86),
                Houses.House("building.house-se-01", 110, -86),
                Houses.Bungalow("building.house-nw-03", -166, 43),
                Houses.Cottage("building.house-nw-04", -72, 43),
                Houses.Cottage("building.house-n-03", -46, 39),
                Houses.Cottage("building.house-n-04", 16, 39),
                Houses.Bungalow("building.house-n-05", 34, 40),
                Houses.Villa("building.house-n-06", -46, 86),
                Houses.Bungalow("building.house-n-07", -5, 87),
                Houses.Villa("building.house-n-08", 35, 86),
                new Building("building.apartments-05", BuildingKind.ApartmentBlock, new MapPoint(-147, -6), 44, 14, 15),
                new Building("building.doctors-01", BuildingKind.Commercial, new MapPoint(150, 2), 24, 12, 12.5, "ÄRZTEHAUS"),
                Houses.Bungalow("building.house-sw-02", -162, -84),
                Houses.Cottage("building.house-sw-03", -136, -80),
                Houses.Villa("building.house-sw-04", -83, -84),
                Houses.Cottage("building.house-s-02", -46, -80),
                Houses.Villa("building.house-s-03", -26, -85),
                Houses.Bungalow("building.house-se-02", 72, -83),
                Houses.Cottage("building.house-se-03", 92, -80),
                Houses.Villa("building.house-se-04", 131, -85),
                Houses.Bungalow("building.house-se-05", 155, -82)
            };
            buildings.AddRange(Houses.Terrace("a", 128, 40, 5));
            buildings.AddRange(Houses.Terrace("b", 128, 87, 5));

            var hydrants = new[]
            {
                new Hydrant("hydrant.01", new MapPoint(-68, 30)),
                new Hydrant("hydrant.02", new MapPoint(58, 30)),
                new Hydrant("hydrant.03", new MapPoint(-68, -48)),
                new Hydrant("hydrant.04", new MapPoint(58, -48)),
                new Hydrant("hydrant.12", new MapPoint(-52.3, 99.3)),
                new Hydrant("hydrant.13", new MapPoint(57.7, 99.3)),
                new Hydrant("hydrant.14", new MapPoint(-150, -48.3)),
                new Hydrant("hydrant.15", new MapPoint(140, 29.7))
            };

            Building BuildingOf(string id) => buildings.Single(b => b.Id == id);
            return new DistrictModule
            {
                Id = "district.west",
                Area = new MapArea(new MapPoint(0, 0), 350, 226),
                Buildings = buildings,
                Grounds = new[]
                {
                    new GroundArea("ground.allotments", GroundKind.Allotments, new MapPoint(-121, 86), 96, 48),
                    new GroundArea("ground.market-parking-west", GroundKind.CarPark, new MapPoint(-44.2, -4), 19.5, 36),
                    new GroundArea("ground.market-parking-east", GroundKind.CarPark, new MapPoint(34.4, -14), 19.2, 44),
                    new GroundArea("ground.apartments-parking-01", GroundKind.CarPark, new MapPoint(95, 92.4), 44, 17),
                    new GroundArea("ground.apartments-parking-05", GroundKind.CarPark, new MapPoint(-147, -38), 44, 17),
                    new GroundArea("ground.clinic-parking", GroundKind.CarPark, new MapPoint(144, -41.5), 50, 17)
                },
                Hydrants = hydrants,
                AddRoads = AddRoads,
                Stations = new[]
                {
                    new StationSite(StationId, "building.station-01", "road.station-01", new[] { Bay1, Bay2 }, 90, new MapPoint(-70, -17), hasHall: true,
                        reserve: new StationSite(
                            StationId + "-reserve", "building.station-01", "road.station-01",
                            new[] { "road.station-bay-3", "road.station-bay-4", "road.station-bay-5" }, 90, new MapPoint(-69, -39),
                            hallId: "building.station-01-hall")),
                    new StationSite(
                        ClinicId, "building.clinic-01", "road.commercial-01",
                        new[] { "road.clinic-bay-1", "road.clinic-bay-2", "road.clinic-bay-3" }, 270, new MapPoint(61, -11), hallId: "building.clinic-01-hall"),
                    new StationSite(
                        PoliceId, "building.police-01", "road.police-exit-1", new[] { "road.police-bay-1", "road.police-bay-2" }, 0, new MapPoint(28, -76.5)),
                    new StationSite(CommandId, "building.station-01", "road.command-exit", new[] { "road.command-bay" }, 90, new MapPoint(-73, 2),
                        new MapArea(new MapPoint(-71, -1.5), 11, 9))
                },
                IncidentSites = new[]
                {
                    new MapLocation("location.apartments-01", BuildingOf("building.apartments-01"), "road.apartments-01"),
                    new MapLocation("location.commercial-01", BuildingOf("building.commercial-01"), "road.crossing-se"),
                    new MapLocation("location.house-01", BuildingOf("building.house-n-01"), "road.crossing-nw"),
                    new MapLocation("location.transfer-01", new MapArea(new MapPoint(150, 11), 2, 2), "road.edge-east-n"),
                    new MapLocation("location.bins-01", new MapArea(new MapPoint(124, 62), 4.4, 1.6), "road.apartments-01"),
                    new MapLocation("location.garage-01", new MapArea(new MapPoint(66, 84), 12.8, 6), "road.apartments-01"),
                    new MapLocation("location.oil-02", new MapArea(new MapPoint(-118, 19.4), 9, 3), "road.crossing-nw"),
                    new MapLocation("location.parking-01", new MapArea(new MapPoint(5, -40), 10.5, 4.5), "road.crossing-se"),
                    new MapLocation("location.scaffold-01", new MapArea(new MapPoint(-20, -34.6), 8, 4), "road.crossing-sw"),
                    new MapLocation("location.quay-01", new MapArea(new MapPoint(100, 120.2), 8, 2), "road.river-edge"),
                    new MapLocation("location.medical-01", new MapArea(new MapPoint(-42, -42), 2, 2), "road.crossing-sw"),
                    new MapLocation("location.medical-02", new MapArea(new MapPoint(-5, 36), 2, 2), "road.crossing-nw"),
                    new MapLocation("location.medical-03", new MapArea(new MapPoint(-118, 36), 2, 2), "road.crossing-nw")
                }
            };
        }

        private static void AddRoads(RoadGraph roads)
        {
            roads.AddNode("road.crossing-nw", new MapPoint(WestRoad, NorthRoad));
            roads.AddNode("road.crossing-ne", new MapPoint(EastRoad, NorthRoad));
            roads.AddNode("road.crossing-sw", new MapPoint(WestRoad, SouthRoad));
            roads.AddNode("road.crossing-se", new MapPoint(EastRoad, SouthRoad));

            roads.AddNode("road.edge-west-n", new MapPoint(-169, NorthRoad));
            roads.AddNode("road.edge-west-s", new MapPoint(-169, SouthRoad));
            roads.AddNode("road.edge-east-n", new MapPoint(169, NorthRoad));
            roads.AddNode("road.edge-east-s", new MapPoint(169, SouthRoad));
            roads.AddNode("road.edge-north-w", new MapPoint(WestRoad, RiverRoad));
            roads.AddNode("road.edge-north-e", new MapPoint(EastRoad, RiverRoad));
            roads.AddNode("road.river-edge", new MapPoint(169, RiverRoad));
            roads.AddNode("road.edge-south-w", new MapPoint(WestRoad, -107));
            roads.AddNode("road.edge-south-e", new MapPoint(EastRoad, -107));

            roads.AddNode("road.station-01", new MapPoint(WestRoad, -17));
            roads.AddNode("road.command-exit", new MapPoint(WestRoad, -2));
            roads.AddNode("road.command-bay", new MapPoint(-72.5, -2));
            roads.AddNode("road.station-exit-1", new MapPoint(WestRoad, -11));
            roads.AddNode("road.station-exit-2", new MapPoint(WestRoad, -23));
            roads.AddNode(Bay1, new MapPoint(-87, -11));
            roads.AddNode(Bay2, new MapPoint(-87, -23));
            for (int i = 0; i < 3; i++)
            {
                roads.AddNode($"road.station-exit-{i + 3}", new MapPoint(WestRoad, -34 - i * 5));
                roads.AddNode($"road.station-bay-{i + 3}", new MapPoint(-77.6, -34 - i * 5));
            }

            roads.AddNode("road.police-exit-1", new MapPoint(18, SouthRoad));
            roads.AddNode("road.police-exit-2", new MapPoint(23, SouthRoad));
            roads.AddNode("road.police-bay-1", new MapPoint(18, -72));
            roads.AddNode("road.police-bay-2", new MapPoint(23, -72));
            roads.AddNode("road.apartments-01", new MapPoint(EastRoad, 67));
            roads.AddNode("road.commercial-01", new MapPoint(EastRoad, -17));
            roads.AddNode("road.clinic-exit-1", new MapPoint(EastRoad, -5));
            roads.AddNode("road.clinic-exit-3", new MapPoint(EastRoad, -29));
            roads.AddNode("road.clinic-bay-1", new MapPoint(69, -5));
            roads.AddNode("road.clinic-bay-2", new MapPoint(69, -17));
            roads.AddNode("road.clinic-bay-3", new MapPoint(69, -29));

            roads.Connect("road.edge-north-w", "road.crossing-nw");
            roads.Connect("road.edge-north-w", "road.edge-north-e");
            roads.Connect("road.edge-north-e", "road.river-edge");
            roads.Connect("road.crossing-nw", "road.command-exit");
            roads.Connect("road.command-exit", "road.station-exit-1");
            roads.Connect("road.command-exit", "road.command-bay", isDriveway: true);
            roads.Connect("road.station-exit-1", "road.station-01");
            roads.Connect("road.station-01", "road.station-exit-2");
            roads.Connect("road.station-exit-2", "road.station-exit-3");
            roads.Connect("road.station-exit-3", "road.station-exit-4");
            roads.Connect("road.station-exit-4", "road.station-exit-5");
            roads.Connect("road.station-exit-5", "road.crossing-sw");
            for (int i = 3; i <= 5; i++)
                roads.Connect($"road.station-exit-{i}", $"road.station-bay-{i}", isDriveway: true);
            roads.Connect("road.station-exit-1", Bay1, isDriveway: true);
            roads.Connect("road.station-exit-2", Bay2, isDriveway: true);
            roads.Connect("road.crossing-sw", "road.edge-south-w");

            roads.Connect("road.edge-north-e", "road.apartments-01");
            roads.Connect("road.apartments-01", "road.crossing-ne");
            roads.Connect("road.crossing-ne", "road.clinic-exit-1");
            roads.Connect("road.clinic-exit-1", "road.commercial-01");
            roads.Connect("road.commercial-01", "road.clinic-exit-3");
            roads.Connect("road.clinic-exit-3", "road.crossing-se");
            roads.Connect("road.clinic-exit-1", "road.clinic-bay-1", isDriveway: true);
            roads.Connect("road.commercial-01", "road.clinic-bay-2", isDriveway: true);
            roads.Connect("road.clinic-exit-3", "road.clinic-bay-3", isDriveway: true);
            roads.Connect("road.crossing-se", "road.edge-south-e");

            roads.Connect("road.edge-west-n", "road.crossing-nw");
            roads.Connect("road.crossing-nw", "road.crossing-ne");
            roads.Connect("road.crossing-ne", "road.edge-east-n");
            roads.Connect("road.edge-west-s", "road.crossing-sw");
            roads.Connect("road.crossing-sw", "road.police-exit-1");
            roads.Connect("road.police-exit-1", "road.police-exit-2");
            roads.Connect("road.police-exit-2", "road.crossing-se");
            roads.Connect("road.police-exit-1", "road.police-bay-1", isDriveway: true);
            roads.Connect("road.police-exit-2", "road.police-bay-2", isDriveway: true);
            roads.Connect("road.crossing-se", "road.edge-east-s");

            // Hauptstraßen: die Achse über den Fluss und die Durchgangsstraße von West nach Ost
            roads.SetKind(RoadKind.Main, "road.edge-west-n", "road.crossing-nw", "road.crossing-ne", "road.edge-east-n", "road.accident-01");
            roads.SetKind(RoadKind.Main, "road.quay-old", "road.edge-north-e", "road.apartments-01", "road.crossing-ne", "road.clinic-exit-1",
                "road.commercial-01", "road.clinic-exit-3", "road.crossing-se", "road.edge-south-e");
        }
    }
}
