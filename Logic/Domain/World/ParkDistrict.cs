using System.Collections.Generic;
using System.Linq;

namespace FireCommand.Domain.World
{
    /// <summary>
    /// Parksiedlung zwischen Stadtpark und Kreisstraße: ein geschwungener Ring um den Park, von dem zwei Stichstraßen
    /// mit Wendeplatz abgehen. Neubauten mit Flachdach, Einfamilienhäuser und eine Reihenhauszeile.
    /// </summary>
    public static class ParkDistrict
    {
        public static DistrictModule CreateModule()
        {
            var buildings = new List<Building>
            {
                // Nördliche Stichstraße
                Houses.Cube("building.house-w-01", -240, 304),
                Houses.House("building.house-w-02", -260, 305),
                Houses.Cube("building.house-w-03", -280, 304),
                Houses.Villa("building.house-w-04", -241, 267),
                Houses.Cube("building.house-w-05", -262, 266),

                // Südliche Stichstraße
                Houses.Cube("building.house-w-06", -240, 242),
                Houses.House("building.house-w-07", -260, 243),
                Houses.Bungalow("building.house-w-08", -280, 246),

                // Am Ring zum Park hin
                Houses.Cube("building.house-w-09", -194, 304, isTurned: true),
                Houses.House("building.house-w-10", -197, 280, isTurned: true),
                Houses.Cube("building.house-w-11", -197, 256, isTurned: true),
                new Building("building.apartments-06", BuildingKind.ApartmentBlock, new MapPoint(-205, 351), 44, 14, 15)
            };
            buildings.AddRange(Houses.Terrace("d", -272, 206, 6));

            return new DistrictModule
            {
                Id = "district.park",
                Area = new MapArea(new MapPoint(-235, 256.5), 120, 200),
                Buildings = buildings,
                Hydrants = new[]
                {
                    new Hydrant("hydrant.p-01", new MapPoint(-224.5, 297)),
                    new Hydrant("hydrant.p-02", new MapPoint(-226, 240)),
                    new Hydrant("hydrant.p-03", new MapPoint(-207.3, 322.3))
                },
                AddRoads = AddRoads,
                Links = new[]
                {
                    new RoadLink("road.park-north", "road.station-edge-west"),
                    new RoadLink("road.park-last", "road.quay-west")
                }
            };
        }

        private static void AddRoads(RoadGraph roads)
        {
            roads.AddCurve(RoadKind.Side, "road.park-ring",
                ("road.park-north", -215, 330), (null, -214, 308), ("road.park-lane-1", -218, 285), (null, -223, 256), ("road.park-lane-2", -216, 227),
                (null, -199, 204), (null, -172, 189), (null, -138, 178), ("road.park-last", -96, 172));
            roads.AddCurve(RoadKind.Side, "road.park-first-lane", ("road.park-lane-1", -218, 285), (null, -243, 288), ("road.park-end-1", -270, 284));
            roads.AddCurve(RoadKind.Side, "road.park-second-lane", ("road.park-lane-2", -216, 227), (null, -243, 222), ("road.park-end-2", -270, 225));
        }
    }
}
