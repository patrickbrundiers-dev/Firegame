using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Dispatch
{
    /// <summary>
    /// Leitkegel hinter dem letzten Fahrzeug an einer Einsatzstelle auf der Straße. Sie laufen schräg vom Fahrbahnrand zur
    /// Mitte und leiten den Verkehr am Fahrzeug vorbei.
    /// </summary>
    public static class WarningCones
    {
        public const int Count = 5;

        private const double FirstBehindVehicle = 4;
        private const double Spacing = 3.2;
        private const double BesideVehicle = 0.5;

        /// <summary>So weit neben der Straßenmitte endet die Reihe höchstens am Rand.</summary>
        private const double FromCurb = 0.6;

        /// <summary>Weiter weg gehört ein Fahrzeug nicht mehr zur Absicherung.</summary>
        private const double MaxDistance = 60;

        /// <param name="standing">Fahrzeuge, die an der Einsatzstelle stehen.</param>
        /// <returns>Plätze der Kegel, der erste am weitesten vom Fahrzeug entfernt. Leer, wenn keines auf einer Straße steht.</returns>
        public static IReadOnlyList<MapPoint> For(IEnumerable<(VehiclePose Pose, VehicleType Type)> standing, MapPoint site, CityLayout layout)
        {
            var last = standing
                .Where(vehicle => vehicle.Pose.Position.DistanceTo(site) < MaxDistance && IsOnRoad(vehicle.Pose.Position, layout)
                    && RoadTraffic.ForwardDistance(vehicle.Pose, site) > -vehicle.Type.Length / 2) // Wer schon vorbei ist, hat die Einsatzstelle im Rücken.
                .OrderByDescending(vehicle => vehicle.Pose.Local(-vehicle.Type.Length / 2, 0).DistanceTo(site))
                .Select(vehicle => ((VehiclePose Pose, VehicleType Type)?)vehicle).FirstOrDefault();
            if (last is not { } found)
                return Array.Empty<MapPoint>();

            // Rechts vom Fahrzeug liegt der Fahrbahnrand, links fährt der Verkehr vorbei.
            double right = Enumerable.Range(0, 40).Select(i => i * 0.25)
                .TakeWhile(side => DistanceToRoad(found.Pose.Local(-found.Type.Length / 2, side), layout) < layout.RoadWidth / 2 - FromCurb).DefaultIfEmpty(0).Last();
            double left = -found.Type.Width / 2 - BesideVehicle;
            return Enumerable.Range(0, Count).Reverse()
                .Select(i => found.Pose.Local(-found.Type.Length / 2 - FirstBehindVehicle - i * Spacing, left + (right - left) * i / (Count - 1)))
                .Where(place => IsOnRoad(place, layout)).ToList();
        }

        private static bool IsOnRoad(MapPoint place, CityLayout layout) => DistanceToRoad(place, layout) < layout.RoadWidth / 2;

        private static double DistanceToRoad(MapPoint place, CityLayout layout) =>
            layout.Roads.PointAt(layout.Roads.NearestTo(place, skipDriveways: true)).DistanceTo(place);
    }
}
