using System;
using System.Collections.Generic;
using System.Linq;

namespace FireCommand.Domain.World
{
    /// <summary>
    /// Dorf Wiesenbrück westlich der Stadt: Gerätehaus der Freiwilligen Feuerwehr an der Landstraße, Dorfplatz mit Kirche,
    /// Gasthaus und Laden, Höfe und Wohnhäuser. Zwei Landstraßen und eine Brücke verbinden es mit der Stadt.
    /// </summary>
    public static class VillageDistrict
    {
        private const double MainRoad = 22;
        private const double SouthRoad = -56;
        private const double NorthCountryRoad = 330;
        private const double BypassRoad = -300;
        private const double GreenEast = -410;
        private const double GreenWest = -510;
        private const double SouthLane = -62;
        private const double NorthEast = -470;
        private const double NorthWest = -560;
        private const double NorthLane = 92;
        private const double WestEdge = -640;

        /// <summary>Gerätehaus der Freiwilligen Feuerwehr.</summary>
        public const string StationId = "location.station-03";

        /// <summary>Parkplatz, auf dem die Freiwilligen bei Alarm ihre Autos abstellen.</summary>
        public const string AlarmParking = "ground.alarm-parking";

        public const string VillageSquare = "ground.village-square";

        private const double BayCenter = -342;
        private const double BaySpacing = 5.5;
        private const double BayDepth = -12;

        public static DistrictModule CreateModule()
        {
            var buildings = new List<Building>
            {
                new Building("building.station-03", BuildingKind.VolunteerStation, new MapPoint(-364.5, -14), 15, 20, 7.6),
                new Building("building.station-03-hall", BuildingKind.VehicleHall, new MapPoint(BayCenter, BayDepth), 30, 16, 5.8, "WIESENBRÜCK"),
                new Building("building.church-02", BuildingKind.Church, new MapPoint(-456, -33), 10, 27, 14),
                new Building("building.inn-01", BuildingKind.Farmhouse, new MapPoint(-490, 4), 20, 12, 10, "GASTHAUS"),
                new Building("building.village-shop-01", BuildingKind.Farmhouse, new MapPoint(-428, 4), 16, 11, 9, "DORFLADEN"),

                // Am Dorfplatz und an der Südgasse
                Houses.Cottage("building.house-v-01", -485, -46),
                Houses.House("building.house-v-02", -426, -46),
                Houses.Villa("building.house-v-03", -426, -85),
                Houses.Cottage("building.house-v-04", -450, -82),
                Houses.House("building.house-v-05", -472, -84),
                Houses.Bungalow("building.house-v-06", -496, -84),

                // An der Landstraße
                Houses.Cottage("building.house-v-07", -385, 43),
                Houses.House("building.house-v-08", -406, 45),
                Farmhouse("building.farmhouse-03", -430, 46),
                Houses.Bungalow("building.house-v-09", -454, 44),
                Houses.Cottage("building.house-v-10", -489, 43),
                Houses.House("building.house-v-11", -516, 52),
                Houses.House("building.house-v-12", -543, 45),

                // Nordgasse
                Houses.House("building.house-v-13", -486, 73),
                Houses.Cottage("building.house-v-14", -540, 74),
                Houses.Bungalow("building.house-v-15", -482, 108),
                Houses.Cottage("building.house-v-16", -505, 107),
                Houses.House("building.house-v-17", -533, 108),
                Houses.Bungalow("building.house-v-18", -558, 108),

                // Höfe am Westrand
                Farmhouse("building.farmhouse-01", -538, -2),
                new Building("building.barn-02", BuildingKind.Barn, new MapPoint(-553, -34), 26, 14, 10),
                Farmhouse("building.farmhouse-02", -582, -4),
                new Building("building.barn-01", BuildingKind.Barn, new MapPoint(-598, 55), 34, 16, 11.5)
            };

            Building BuildingOf(string id) => buildings.Single(b => b.Id == id);
            return new DistrictModule
            {
                Id = "district.village",
                Area = new MapArea(new MapPoint(-407.5, 143.5), 465, 513),
                Buildings = buildings,
                Grounds = Grounds(),
                // Am Westrand bei den Höfen steht keiner: Dort braucht es eine lange Leitung.
                Hydrants = new[]
                {
                    new Hydrant("hydrant.v-01", new MapPoint(-395, 29.7)),
                    new Hydrant("hydrant.v-02", new MapPoint(-440.5, 29.7)),
                    new Hydrant("hydrant.v-03", new MapPoint(-502.3, 29.7)),
                    new Hydrant("hydrant.v-05", new MapPoint(-441, -54.3)),
                    new Hydrant("hydrant.v-06", new MapPoint(-518, 99.7)),
                    new Hydrant("hydrant.v-07", new MapPoint(-225, 29.7)),
                    // Löschwasserbrunnen am Wald
                    new Hydrant("hydrant.v-08", new MapPoint(-308.5, 276))
                },
                Stations = new[]
                {
                    new StationSite(StationId, "building.station-03", ExitOf(2), Enumerable.Range(0, 5).Select(BayOf).ToList(), 0,
                        new MapPoint(-364, 3), hallId: "building.station-03-hall")
                },
                AddRoads = AddRoads,
                Links = new[]
                {
                    new RoadLink("road.country-east", "road.edge-west-n"),
                    new RoadLink("road.country-field", "road.edge-west-s"),
                    new RoadLink("road.country-north", "road.park-north")
                },
                IncidentSites = new[]
                {
                    new MapLocation("location.house-03", BuildingOf("building.house-v-11"), "road.village-house"),
                    new MapLocation("location.barn-01", BuildingOf("building.barn-01"), "road.village-barn"),
                    new MapLocation("location.field-01", new MapArea(new MapPoint(-253, 44), 28, 7), "road.country-east"),
                    new MapLocation("location.tree-02", new MapArea(new MapPoint(-345, 26.5), 3, 9), "road.country-crossing"),
                    new MapLocation("location.deer-01", new MapArea(new MapPoint(-322, 30.6), 5, 4.5), "road.country-crossing"),
                    new MapLocation("location.bus-01", new MapArea(new MapPoint(-222, 37), 12, 3), "road.country-east"),
                    new MapLocation("location.accident-02", new MapArea(new MapPoint(-200, 38), 8, 4.5), "road.country-east"),
                    new MapLocation("location.truck-01", new MapArea(new MapPoint(-277.5, 37), 16.5, 3), "road.country-east"),
                    new MapLocation("location.plane-01", new MapArea(new MapPoint(-215, -75), 8, 7), "road.country-field"),
                    new MapLocation("location.shore-01", new MapArea(new MapPoint(-283, 119.5), 6, 2.6), "road.country-river"),
                    new MapLocation("location.forest-01", new MapArea(new MapPoint(-337, 264.5), 26, 6.5), "road.country-forest"),
                    new MapLocation("location.search-02", new MapArea(new MapPoint(-331, 302), 24, 14), "road.country-forest"),
                    new MapLocation("location.medical-11", new MapArea(new MapPoint(-457, 2), 2, 2), "road.village-square"),
                    new MapLocation("location.medical-12", new MapArea(new MapPoint(-612, 1), 2, 2), "road.village-farm")
                }
            };
        }

        /// <summary>
        /// Plätze für die Autos der Freiwilligen in den Einfahrten der Wohnhäuser, mit der Front zur Straße.
        /// Der nächste zum Gerätehaus steht vorn.
        /// </summary>
        public static IEnumerable<(MapPoint Position, double HeadingDegrees)> CarPlaces(CityLayout layout)
        {
            const double toRoad = 11;
            const double besideHouse = 2.4;
            const double nearCorner = 9;
            MapPoint station = layout.Buildings.Single(building => building.Id == "building.station-03").Center;
            return layout.Buildings
                .Where(building => building.Id.StartsWith("building.house-v-", StringComparison.Ordinal))
                .Where(building => layout.IncidentSites.All(site => site.BuildingId != building.Id))
                .OrderBy(building => building.Center.DistanceTo(station))
                .Select(building =>
                {
                    double road = new[] { MainRoad, SouthLane, NorthLane }.OrderBy(z => Math.Abs(z - building.Center.Z)).First();
                    bool isNorthOfRoad = building.Center.Z > road;
                    // Gleich neben einer Querstraße kämen die Autos beim Ausparken nicht mehr um die Ecke.
                    double beside = building.Area.East + besideHouse;
                    if (new[] { GreenWest, GreenEast, NorthWest, NorthEast }.Any(x => Math.Abs(x - beside) < nearCorner))
                        beside = building.Area.West - besideHouse;
                    return (new MapPoint(beside, road + (isNorthOfRoad ? toRoad : -toRoad)), isNorthOfRoad ? 180.0 : 0.0);
                });
        }

        private static GroundArea[] Grounds() => new[]
        {
            new GroundArea(VillageSquare, GroundKind.Plaza, new MapPoint(-458, 1), 38, 26),
            new GroundArea(AlarmParking, GroundKind.AlarmParking, new MapPoint(-387, -5), 22, 38),
            new GroundArea("ground.farmyard-01", GroundKind.Farmyard, new MapPoint(-553, -18), 30, 14),
            new GroundArea("ground.farmyard-02", GroundKind.Farmyard, new MapPoint(-625, 52), 16, 26),

            // Felder zwischen Dorf und Stadt
            new GroundArea("ground.field-01", GroundKind.Field, new MapPoint(-253, 75), 70, 82),
            new GroundArea("ground.field-02", GroundKind.Field, new MapPoint(-234, -17), 110, 56),
            new GroundArea("ground.field-03", GroundKind.Field, new MapPoint(-234, -88), 110, 44),
            new GroundArea("ground.field-04", GroundKind.Field, new MapPoint(-338, 74), 58, 84),
            new GroundArea("ground.field-05", GroundKind.Field, new MapPoint(-416, 95), 84, 42),
            new GroundArea("ground.field-06", GroundKind.Field, new MapPoint(-355, -72), 82, 74),

            // Westlich und nördlich des Dorfs
            new GroundArea("ground.field-07", GroundKind.Field, new MapPoint(-604, 96), 64, 40),
            new GroundArea("ground.field-08", GroundKind.Field, new MapPoint(-582, -78), 112, 58),
            new GroundArea("ground.field-09", GroundKind.Field, new MapPoint(-376, 208), 124, 96),
            new GroundArea("ground.forest-01", GroundKind.Forest, new MapPoint(-543, 257), 190, 196),
            new GroundArea("ground.forest-02", GroundKind.Forest, new MapPoint(-376, 312), 124, 88)
        };

        private static Building Farmhouse(string id, double x, double z) =>
            new Building(id, BuildingKind.Farmhouse, new MapPoint(x, z), 17, 11, 9.5);

        private static string ExitOf(int bay) => $"road.village-exit-{bay + 1}";

        private static string BayOf(int bay) => $"road.village-bay-{bay + 1}";

        private static void AddRoads(RoadGraph roads)
        {
            // Landstraße von der Stadt durch das ganze Dorf
            var main = new List<(string Id, double X)>
            {
                ("road.village-edge", WestEdge + 1), ("road.village-farm", -612), ("road.village-barn", -598), ("road.village-north-west", NorthWest),
                ("road.village-house", -516), ("road.village-green-west", GreenWest), ("road.village-north-east", NorthEast),
                ("road.village-square", -457), ("road.village-green-east", GreenEast)
            };
            main.AddRange(Enumerable.Range(0, 5).Select(bay => (ExitOf(bay), BayCenter + (bay - 2) * BaySpacing)));
            main.Add(("road.country-crossing", BypassRoad));
            main.Add(("road.country-east", -200));
            for (int i = 0; i < main.Count; i++)
            {
                roads.AddNode(main[i].Id, new MapPoint(main[i].X, MainRoad));
                if (i > 0)
                    roads.Connect(main[i - 1].Id, main[i].Id);
            }

            for (int bay = 0; bay < 5; bay++)
            {
                roads.AddNode(BayOf(bay), new MapPoint(BayCenter + (bay - 2) * BaySpacing, BayDepth));
                roads.Connect(ExitOf(bay), BayOf(bay), isDriveway: true);
            }

            // Kreisstraße um das Dorf herum über den Fluss in die Nordstadt
            roads.AddNode("road.country-south", new MapPoint(BypassRoad + 24, SouthRoad));
            roads.AddNode("road.country-north", new MapPoint(BypassRoad + 40, NorthCountryRoad));
            roads.AddNode("road.country-field", new MapPoint(-215, SouthRoad));
            roads.Connect("road.country-south", "road.country-field");
            roads.AddNode("road.country-river", new MapPoint(BypassRoad, 105));
            roads.AddNode("road.country-forest", new MapPoint(BypassRoad, 282));
            roads.Connect("road.country-crossing", "road.country-river");
            roads.Connect("road.country-river", "road.country-forest");
            AddBend(roads, "road.country-crossing", "road.country-south", new MapPoint(BypassRoad + 18, SouthRoad + 18), 18, 270, 180);
            AddBend(roads, "road.country-forest", "road.country-north", new MapPoint(BypassRoad + 32, NorthCountryRoad - 32), 32, 90, 180);

            // Südgasse um den Dorfplatz und Nordgasse
            roads.AddNode("road.village-lane-south-east", new MapPoint(GreenEast, SouthLane));
            roads.AddNode("road.village-lane-south-west", new MapPoint(GreenWest, SouthLane));
            roads.Connect("road.village-green-east", "road.village-lane-south-east");
            roads.Connect("road.village-lane-south-east", "road.village-lane-south-west");
            roads.Connect("road.village-lane-south-west", "road.village-green-west");
            roads.AddNode("road.village-lane-north-east", new MapPoint(NorthEast, NorthLane));
            roads.AddNode("road.village-lane-north-west", new MapPoint(NorthWest, NorthLane));
            roads.Connect("road.village-north-east", "road.village-lane-north-east");
            roads.Connect("road.village-lane-north-east", "road.village-lane-north-west");
            roads.Connect("road.village-lane-north-west", "road.village-north-west");

            roads.SetKind(RoadKind.Country, "road.edge-west-s", "road.country-field", "road.country-south");
            roads.SetKind(RoadKind.Country, "road.country-crossing", "road.country-river", "road.country-forest");
            roads.SetKind(RoadKind.Country, "road.country-north", "road.park-north", "road.station-edge-west");
            roads.SetKind(RoadKind.Country, "road.country-crossing", "road.country-east", "road.edge-west-n");
        }

        /// <summary>Landstraße von der Kreuzung zu einer weiten Kurve und weiter zum Zielknoten.</summary>
        /// <param name="fromAngle">Winkel des Bogenendes beim Ziel, gemessen gegen den Uhrzeigersinn ab Osten.</param>
        private static void AddBend(RoadGraph roads, string crossing, string target, MapPoint center, double radius, double fromAngle, double toAngle)
        {
            const int parts = 5;
            string last = crossing;
            for (int i = parts; i >= 0; i--)
            {
                double angle = (toAngle + (fromAngle - toAngle) * (parts - i) / parts) * Math.PI / 180;
                string id = $"{target}-bend-{i}";
                roads.AddNode(id, new MapPoint(center.X + Math.Cos(angle) * radius, center.Z + Math.Sin(angle) * radius));
                roads.Connect(last, id);
                roads.SetKind(RoadKind.Country, last, id);
                last = id;
            }

            roads.Connect(last, target);
            roads.SetKind(RoadKind.Country, last, target);
        }
    }
}
