using System;
using System.Collections.Generic;
using System.Linq;

namespace FireCommand.Domain.World
{
    /// <summary>Womit sich jemand auf der Wache die Zeit vertreibt.</summary>
    public enum StationPastime
    {
        Stand,
        /// <summary>Sitzt auf Sofa, Stuhl oder am Schreibtisch.</summary>
        Sit,
        Cook,
        /// <summary>Läuft auf dem Laufband.</summary>
        Run,
        /// <summary>Liegt im Ruheraum, die Blickrichtung zeigt zum Kopfende.</summary>
        Lie
    }

    /// <summary>Platz im Aufenthaltsbereich mit dem Weg dorthin.</summary>
    public sealed class StationSpot
    {
        public StationSpot(StationPastime pastime, double heading, IReadOnlyList<MapPoint> way)
        {
            Pastime = pastime;
            Heading = heading;
            Way = way;
        }

        public StationPastime Pastime { get; }

        /// <summary>Blickrichtung in Grad, 0 ist Norden.</summary>
        public double Heading { get; }

        /// <summary>Wegpunkte vom Gang vor den Spinden bis zum Platz, der letzte ist der Platz selbst.</summary>
        public IReadOnlyList<MapPoint> Way { get; }

        public MapPoint Place => Way[Way.Count - 1];
    }

    /// <summary>
    /// Innenleben einer Wache: Aufenthaltsplätze, Spinde und der Ausgang ins Freie. Alle Wege hängen am Gang vor den
    /// Spinden, der quer durch Halle oder Vorraum läuft.
    /// </summary>
    public sealed class StationQuarters
    {
        /// <summary>Tiefe der Fahrzeughalle in einer Feuerwache, von den Toren bis zur Rückwand.</summary>
        public const double HallDepth = 15;

        /// <summary>Halbe Breite des Flurs hinter der Fahrzeughalle.</summary>
        public const double CorridorHalf = 1.1;

        private readonly Building _building;
        private readonly bool _laneRunsNorth;

        private StationQuarters(Building building, bool laneRunsNorth, double lane, double facing, IEnumerable<double> lockers)
        {
            _building = building;
            _laneRunsNorth = laneRunsNorth;
            LockerHeading = facing;
            Lockers = lockers.Select(at => laneRunsNorth ? At(lane, at) : At(at, lane)).ToList();
        }

        public string BuildingId => _building.Id;

        public IReadOnlyList<StationSpot> Spots { get; private set; }

        /// <summary>Standplätze vor den Spinden.</summary>
        public IReadOnlyList<MapPoint> Lockers { get; }

        /// <summary>Blickrichtung vor dem Spind.</summary>
        public double LockerHeading { get; }

        /// <summary>Vom Gang durch die Tür ins Freie. Der letzte Punkt liegt draußen.</summary>
        public IReadOnlyList<MapPoint> Exit { get; private set; }

        /// <summary>Stelle auf dem Gang, die einem Punkt gegenüberliegt.</summary>
        public MapPoint LaneBeside(MapPoint point) =>
            _laneRunsNorth ? new MapPoint(Lockers[0].X, point.Z) : new MapPoint(point.X, Lockers[0].Z);

        /// <returns>null, wenn für dieses Gebäude keine Innenräume geplant sind.</returns>
        public static StationQuarters Of(StationSite site, CityLayout layout)
        {
            Building home = layout.Buildings.Single(building => building.Id == (site.HallId ?? site.BuildingId));
            if (home.Kind == BuildingKind.FireStation && site.BayHeading == 90)
                return FireStation(home);
            if (home.Kind == BuildingKind.VehicleHall && site.BayHeading == 270)
                return RescueStation(home);
            return home.Kind == BuildingKind.Police ? PoliceStation(home) : null;
        }

        private MapPoint At(double x, double z) => new MapPoint(_building.Center.X + x, _building.Center.Z + z);

        /// <param name="points">Koordinaten ab der Gebäudemitte, abwechselnd nach Osten und nach Norden.</param>
        private StationSpot Spot(StationPastime pastime, double heading, params double[] points) =>
            new StationSpot(pastime, heading, WayOf(points));

        private List<MapPoint> WayOf(params double[] points) =>
            Enumerable.Range(0, points.Length / 2).Select(i => At(points[2 * i], points[2 * i + 1])).ToList();

        /// <summary>Hinter der Fahrzeughalle ein Flur mit Aufenthaltsraum, Küche, Sportraum, Büro und Ruheraum.</summary>
        private static StationQuarters FireStation(Building building)
        {
            double back = building.Width / 2 - HallDepth;
            double lane = back + 1.4;
            var home = new StationQuarters(building, true, lane, 270, new[] { -1.8, 1.8, -3, 3, -4.2, 4.2, -5.4, 5.4, -6.6, 6.6, -7.8, 7.8 });
            StationSpot Room(StationPastime pastime, double heading, double door, int side, params double[] rest) =>
                home.Spot(pastime, heading, new[] { lane, 0, back - 0.8, 0, door, 0, door, side * 1.8 }.Concat(rest).ToArray());

            var spots = new List<StationSpot>();
            foreach (double z in new[] { 5.4, 6.5, 7.6 })
                spots.Add(Room(StationPastime.Sit, 270, 0, 1, 0.2, z, 1.15, z));
            spots.Add(Room(StationPastime.Stand, 90, 0, 1, 0.2, 9.4, 3.7, 9.9));
            spots.Add(Room(StationPastime.Stand, 135, 0, 1, -2.8, 9.6));
            spots.Add(Room(StationPastime.Stand, 315, 0, 1, -2.0, 8.6));
            foreach (double x in new[] { -10.6, -9.5, -8.4 })
            {
                spots.Add(Room(StationPastime.Sit, 0, -9.5, 1, x, 4.4, x, 5.55));
                spots.Add(Room(StationPastime.Sit, 180, -9.5, 1, -12.2, 4.4, -12.2, 8.6, x, 8.6, x, 7.45));
            }

            spots.Add(Room(StationPastime.Cook, 0, -9.5, 1, -12.2, 4.4, -12.2, 8.6, -10.8, 10.3));
            spots.Add(Room(StationPastime.Run, 180, 0, -1, 3.0, -5.6, 3.0, -8.6));
            spots.Add(Room(StationPastime.Run, 180, 0, -1, 1.2, -5.6, 1.2, -8.6));
            spots.Add(Room(StationPastime.Stand, 180, 0, -1, -2.8, -7.6));
            spots.Add(Room(StationPastime.Sit, 180, -8.7, -1, -7.4, -8.0, -7.4, -9.2));
            spots.Add(Room(StationPastime.Sit, 180, -8.7, -1, -10.4, -8.0, -10.4, -9.2));
            foreach (double x in new[] { -18.4, -16.2, -14.0 })
                spots.Add(Room(StationPastime.Lie, 180, -16, -1, x + 0.95, -7.4, x + 0.95, -9.8, x, -9.9));
            home.Spots = spots;
            double front = building.Width / 2;
            home.Exit = home.WayOf(lane, 10.2, front - 0.6, 10.2, front + 1.8, 10.2);
            return home;
        }

        /// <summary>Rettungswache: Sofas und Tisch stehen in der Halle zwischen den Fahrzeugen.</summary>
        private static StationQuarters RescueStation(Building building)
        {
            const double lane = 3.4;
            var home = new StationQuarters(building, true, lane, 90, new[] { -3.0, -4.2, -5.4, -6.6, 3.6, 4.8, 6.0, 7.2 });
            var spots = new List<StationSpot>();
            foreach (double z in new[] { 5.2, 6.3, 7.4 })
                spots.Add(home.Spot(StationPastime.Sit, 270, lane, 4.1, 0.75, 4.1, 0.75, z, 1.7, z));
            spots.Add(home.Spot(StationPastime.Stand, 90, lane, 9.2, -2.6, 9.0, -2.9, 6.6));
            spots.Add(home.Spot(StationPastime.Stand, 330, lane, 4.1, -2.0, 4.1, -2.2, 5.4));
            foreach (double z in new[] { -4.6, -5.8 })
            {
                spots.Add(home.Spot(StationPastime.Sit, 270, lane, z, 1.45, z));
                spots.Add(home.Spot(StationPastime.Sit, 90, lane, -3.2, -1.4, -3.2, -1.4, z, -0.45, z));
            }

            spots.Add(home.Spot(StationPastime.Cook, 270, lane, -7.6, -2.4, -7.4, -3.9, -6.4));
            home.Spots = spots;
            home.Exit = home.WayOf(lane, 9.3, -4.6, 9.3, -4.8, 7.6, -building.Width / 2 - 1.6, 7.6);
            return home;
        }

        /// <summary>Polizeiwache: Vorraum mit Spinden, im Westen der Aufenthaltsraum, im Osten das Büro.</summary>
        private static StationQuarters PoliceStation(Building building)
        {
            const double lane = -5.2;
            var home = new StationQuarters(building, false, lane, 180, new[] { -1.8, 1.8, -3, 3 });
            StationSpot Room(StationPastime pastime, double heading, int side, params double[] rest) =>
                home.Spot(pastime, heading, new[] { 0, lane, 0, 0, side * 5.2, 0 }.Concat(rest).ToArray());

            home.Spots = new List<StationSpot>
            {
                Room(StationPastime.Sit, 270, -1, -5.9, -2.2, -5.9, -3.1, -4.95, -3.1),
                Room(StationPastime.Sit, 270, -1, -5.9, -2.2, -5.9, -4.3, -4.95, -4.3),
                Room(StationPastime.Sit, 0, -1, -9.4, 1.2, -9.4, 2.35),
                Room(StationPastime.Sit, 0, -1, -8.2, 1.2, -8.2, 2.35),
                Room(StationPastime.Cook, 270, -1, -11.2, -0.6),
                Room(StationPastime.Sit, 180, 1, 6.6, -2.4, 6.6, -3.6),
                Room(StationPastime.Sit, 180, 1, 10.0, -2.4, 10.0, -3.6),
                Room(StationPastime.Sit, 0, 1, 6.6, 2.4, 6.6, 3.6),
                Room(StationPastime.Stand, 90, 1, 11.4, 0.6)
            };
            home.Exit = home.WayOf(0, lane, 0, building.Depth / 2 - 0.7, 0, building.Depth / 2 + 1.7);
            return home;
        }
    }
}
