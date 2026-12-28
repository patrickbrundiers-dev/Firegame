using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;

namespace FireCommand.Application.Vehicles
{
    /// <summary>Haltlinie auf der Fahrbahn. Sie gilt nur für Autos in dieser Fahrtrichtung.</summary>
    public readonly struct StopLine
    {
        public StopLine(MapPoint position, double headingDegrees, double metersToClear)
        {
            Position = position;
            HeadingDegrees = headingDegrees;
            MetersToClear = metersToClear;
        }

        /// <summary>Punkt auf der Mitte der Fahrspur.</summary>
        public MapPoint Position { get; }

        public double HeadingDegrees { get; }

        /// <summary>So viel Fahrbahn hinter der Linie bleibt frei. Wer dort schon ist, fährt weiter, statt am Rand zu halten.</summary>
        public double MetersToClear { get; }
    }

    public enum StationSignalPhase
    {
        /// <summary>Kein Licht, der Verkehr fährt.</summary>
        Dark,
        Yellow,
        Red
    }

    /// <summary>
    /// Ampel vor den Toren einer Feuerwache. Sie ist dunkel, bis ein Fahrzeug zum Einsatz ausrückt, und hält dann den Verkehr in
    /// beiden Richtungen an. Das geschieht von selbst, einen Befehl dafür gibt es nicht.
    /// </summary>
    public sealed class StationSignal
    {
        private const double YellowSeconds = 2;
        private const double SecondsAfterLast = 2;

        /// <summary>So weit neben der äußersten Ausfahrt liegt die Haltlinie, damit das Löschfahrzeug ausschwenken kann.</summary>
        private const double RoomToSwing = 14;

        /// <summary>So viel Straße bleibt mindestens zwischen Haltlinie und nächster Kreuzung.</summary>
        private const double RoomToQueue = 8;

        private readonly List<MapPoint> _bays;
        private readonly double _zone;
        private double _seconds;
        private double _secondsSinceLast;

        private StationSignal(string stationId, List<MapPoint> bays, IReadOnlyList<StopLine> stopLines, double zone)
        {
            StationId = stationId;
            StopLines = stopLines;
            _bays = bays;
            _zone = zone;
        }

        public string StationId { get; }

        /// <summary>Je eine Linie für beide Richtungen, außer wo gleich die nächste Kreuzung kommt.</summary>
        public IReadOnlyList<StopLine> StopLines { get; }

        public StationSignalPhase Phase { get; private set; }

        /// <summary>Ampeln aller Feuerwachen, deren Fahrzeuge aus einer Halle auf eine Straße ausrücken.</summary>
        public static IReadOnlyList<StationSignal> CreateAll(CityLayout layout) =>
            layout.Stations.Where(site => site.HasHall && IsFireStation(layout, site)).Select(site => Create(layout, site)).Where(signal => signal != null).ToList();

        public void Advance(RoadTraffic traffic, double seconds)
        {
            bool isLeaving = traffic.Vehicles.Any(vehicle => IsLeaving(traffic, vehicle.Id));
            _secondsSinceLast = isLeaving ? 0 : _secondsSinceLast + seconds;
            _seconds += seconds;
            switch (Phase)
            {
                case StationSignalPhase.Dark when isLeaving:
                    Switch(StationSignalPhase.Yellow);
                    break;
                case StationSignalPhase.Yellow when _seconds >= YellowSeconds:
                    Switch(StationSignalPhase.Red);
                    break;
                case StationSignalPhase.Red when _secondsSinceLast >= SecondsAfterLast:
                    Switch(StationSignalPhase.Dark);
                    break;
            }
        }

        private void Switch(StationSignalPhase phase)
        {
            Phase = phase;
            _seconds = 0;
        }

        private bool IsLeaving(RoadTraffic traffic, string vehicleId)
        {
            MapPoint home = traffic.HomeOf(vehicleId);
            return _bays.Any(bay => bay.DistanceTo(home) < 1) && traffic.IsMoving(vehicleId) && traffic.HasPriority(vehicleId)
                && traffic.PoseOf(vehicleId).Position.DistanceTo(home) < _zone;
        }

        private static bool IsFireStation(CityLayout layout, StationSite site) =>
            layout.Buildings.Any(building => building.Id == site.BuildingId && building.Kind is BuildingKind.FireStation or BuildingKind.VolunteerStation);

        private static StationSignal Create(CityLayout layout, StationSite site)
        {
            RoadGraph roads = layout.Roads;
            List<MapPoint> bays = site.Bays.Select(roads.PositionOf).ToList();
            List<MapPoint> exits = site.Bays.SelectMany(bay => roads.Segments.Where(road => road.IsDriveway && (road.FromId == bay || road.ToId == bay))
                .Select(road => roads.PositionOf(road.FromId == bay ? road.ToId : road.FromId))).ToList();
            if (exits.Count < 2)
                return null;

            // Die beiden äußersten Ausfahrten geben die Richtung der Straße vor.
            MapPoint first = exits.OrderBy(exit => exit.X + exit.Z).First();
            MapPoint last = exits.OrderByDescending(exit => first.DistanceTo(exit)).First();
            var lines = new List<StopLine>();
            foreach ((MapPoint outermost, MapPoint inside) in new[] { (first, last), (last, first) })
            {
                double inward = RoadTraffic.Course(outermost, inside);
                var arriving = new VehiclePose(outermost, inward);
                var line = new StopLine(arriving.Local(-RoomToSwing, DrivingPath.LaneOffset), inward, outermost.DistanceTo(inside) + RoomToSwing);
                bool isCrossingClose = roads.Segments.Where(road => !road.IsDriveway).SelectMany(road => new[] { road.FromId, road.ToId })
                    .GroupBy(node => node).Where(node => node.Count() > 2)
                    .Any(node => roads.PositionOf(node.Key).DistanceTo(arriving.Local(-RoomToSwing, 0)) < RoomToQueue);
                if (!isCrossingClose)
                    lines.Add(line);
            }

            double zone = bays.Zip(exits, (bay, exit) => bay.DistanceTo(exit)).Max() + RoomToSwing;
            return new StationSignal(site.Id, bays, lines, zone);
        }
    }
}
