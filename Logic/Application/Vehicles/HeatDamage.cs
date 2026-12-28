using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Vehicles
{
    /// <summary>Hitzeschäden an Einsatzfahrzeugen, die zu nah an einem Feuer stehen.</summary>
    public sealed class HeatDamage
    {
        /// <summary>Weiter weg bleibt ein Fahrzeug unbeschädigt.</summary>
        public const double DangerDistance = 13;

        /// <summary>Ab hier fährt das Fahrzeug nicht mehr.</summary>
        public const double Wrecked = 0.9;

        private const double DamagePerSecond = 0.008;
        private const double WarningAt = 0.03;

        private readonly RoadTraffic _traffic;
        private readonly Dictionary<string, double> _damage = new Dictionary<string, double>();
        private readonly HashSet<string> _warned = new HashSet<string>();

        public HeatDamage(RoadTraffic traffic)
        {
            _traffic = traffic;
        }

        /// <summary>0 unbeschädigt, 1 ausgebrannt.</summary>
        public double Of(string vehicleId) => _damage.TryGetValue(vehicleId, out double damage) ? damage : 0;

        public bool IsWrecked(string vehicleId) => Of(vehicleId) >= Wrecked;

        /// <returns>Fahrzeuge, die gerade erstmals spürbar Schaden nehmen.</returns>
        public IReadOnlyList<string> Tick(Incident incident, double seconds)
        {
            var warnings = new List<string>();
            double heat = incident.Fire.Cells.Where(cell => cell.State == FireCellState.Burning && !cell.HasLockedGate).Sum(cell => cell.Intensity);
            if (heat <= 0)
                return warnings;

            foreach (Vehicle vehicle in _traffic.Vehicles)
            {
                double distance = DistanceTo(incident.Area, _traffic.PoseOf(vehicle.Id).Position);
                // Aus einer Garage schlägt die Hitze nur durch das Tor im Süden heraus, daneben und dahinter schirmen die Wände ab.
                bool isBehindWall = incident.Scenario.HasGates && _traffic.PoseOf(vehicle.Id).Position.Z > incident.Area.South;
                if (distance >= DangerDistance || isBehindWall)
                    continue;

                double damage = Math.Min(1, heat) * (1 - distance / DangerDistance) * DamagePerSecond * seconds;
                _damage[vehicle.Id] = Math.Min(1, Of(vehicle.Id) + damage);
                if (_damage[vehicle.Id] >= WarningAt && _warned.Add(vehicle.Id))
                    warnings.Add(vehicle.Id);
            }

            return warnings;
        }

        private static double DistanceTo(MapArea area, MapPoint point)
        {
            return point.DistanceTo(new MapPoint(Math.Clamp(point.X, area.West, area.East), Math.Clamp(point.Z, area.South, area.North)));
        }
    }
}
