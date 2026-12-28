using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    /// <summary>Verteiler vor einem Gebäude. Er teilt die Leitung vom Fahrzeug auf mehrere Strahlrohre auf.</summary>
    public sealed class HoseDistributor
    {
        /// <summary>Anschlüsse für Strahlrohre.</summary>
        public const int Outlets = 3;

        internal HoseDistributor(string vehicleId, MapPoint position)
        {
            VehicleId = vehicleId;
            Position = position;
        }

        public string VehicleId { get; }
        public MapPoint Position { get; }

        /// <summary>Liegt die Leitung vom Fahrzeug?</summary>
        public bool IsConnected { get; internal set; }

        /// <summary>Ab hier verlegte Leitungen, ob mit oder ohne Trupp am Strahlrohr.</summary>
        public int Lines { get; internal set; }
    }

    /// <summary>Löschwasser: Tanks der Fahrzeuge, Hydrantenanschlüsse und angeschlossene Strahlrohre.</summary>
    public sealed class WaterSupply
    {
        public const double MaxHoseLength = 80;
        public const double HydrantLitersPerSecond = 13;

        private readonly RoadTraffic _traffic;
        private readonly Dictionary<string, double> _tanks = new Dictionary<string, double>();
        private readonly Dictionary<string, Hydrant> _hydrants = new Dictionary<string, Hydrant>();
        private readonly Dictionary<string, HoseDistributor> _distributors = new Dictionary<string, HoseDistributor>();
        private readonly Dictionary<string, int> _nozzles = new Dictionary<string, int>();

        public WaterSupply(RoadTraffic traffic)
        {
            _traffic = traffic;
            foreach (Vehicle vehicle in traffic.Vehicles.Where(v => v.Type.TankLiters > 0))
            {
                _tanks.Add(vehicle.Id, vehicle.Type.TankLiters);
                _nozzles.Add(vehicle.Id, 0);
            }
        }

        /// <summary>Verlegte Leitungen vom Hydranten zum Fahrzeug.</summary>
        public IReadOnlyDictionary<string, Hydrant> Hydrants => _hydrants;

        public double LitersIn(string vehicleId) => _tanks.TryGetValue(vehicleId, out double liters) ? liters : 0;

        /// <summary>Mit angeschlossenen Schläuchen darf ein Fahrzeug nicht fahren.</summary>
        public bool HasHoses(string vehicleId)
        {
            return _hydrants.ContainsKey(vehicleId) || _distributors.ContainsKey(vehicleId) || (_nozzles.TryGetValue(vehicleId, out int count) && count > 0);
        }

        /// <summary>Nächstes stehendes Löschfahrzeug in Schlauchreichweite oder null.</summary>
        public string NearestPump(MapPoint point) => Nearest(_tanks.Keys, point);

        /// <summary>Stehendes Fahrzeug mit Rettungsgerät in Reichweite oder null. Der Rüstwagen geht vor.</summary>
        public string NearestRescueTools(MapPoint point)
        {
            return Nearest(_traffic.Vehicles.Where(v => v.Type.HasHeavyRescueTools).Select(v => v.Id), point)
                ?? Nearest(_traffic.Vehicles.Where(v => v.Type.HasRescueTools).Select(v => v.Id), point);
        }

        /// <summary>Stehendes Lösch- oder Rüstfahrzeug mit Werkzeug in Reichweite oder null. Das am besten geeignete geht vor.</summary>
        internal string NearestEquipment(MapPoint point, Func<VehicleType, bool> isBest)
        {
            IEnumerable<string> Suited(Func<VehicleType, bool> suits) => _traffic.Vehicles.Where(v => suits(v.Type)).Select(v => v.Id);
            return Nearest(Suited(isBest), point) ?? Nearest(Suited(type => type.TankLiters > 0 || type.HasRescueTools), point);
        }

        private string Nearest(IEnumerable<string> vehicleIds, MapPoint point)
        {
            return vehicleIds
                .Where(id => Reaches(id, point))
                .OrderBy(id => DistanceTo(id, point))
                .FirstOrDefault();
        }

        public void ConnectHydrant(string vehicleId, Hydrant hydrant) => _hydrants[vehicleId] = hydrant;

        /// <returns>false, wenn an diesem Hydranten keine Leitung liegt.</returns>
        public bool DisconnectHydrant(string hydrantId)
        {
            string vehicleId = _hydrants.FirstOrDefault(entry => entry.Value.Id == hydrantId).Key;
            return vehicleId != null && _hydrants.Remove(vehicleId);
        }

        /// <summary>Baut Verteiler und Hydrantenleitung des Fahrzeugs ab.</summary>
        public void PackUp(string vehicleId)
        {
            _hydrants.Remove(vehicleId);
            _distributors.Remove(vehicleId);
        }

        internal HoseDistributor PlaceDistributor(string vehicleId, MapPoint position) =>
            _distributors[vehicleId] = new HoseDistributor(vehicleId, position);

        internal bool IsInPlace(HoseDistributor distributor) => _distributors.ContainsValue(distributor);

        /// <summary>Steht das Fahrzeug noch so, dass die Schläuche bis zu diesem Punkt reichen?</summary>
        internal bool Reaches(string vehicleId, MapPoint point) =>
            !_traffic.IsMoving(vehicleId) && DistanceTo(vehicleId, point) <= MaxHoseLength;

        /// <summary>Füllt den Tank an der Wache wieder auf.</summary>
        public void Refill(string vehicleId)
        {
            if (_tanks.ContainsKey(vehicleId))
                _tanks[vehicleId] = _traffic.VehicleOf(vehicleId).Type.TankLiters;
        }

        public void ConnectNozzle(string vehicleId) => _nozzles[vehicleId]++;

        public void DisconnectNozzle(string vehicleId) => _nozzles[vehicleId]--;

        /// <returns>Tatsächlich entnommene Menge, 0 bei leerem Tank.</returns>
        public double Draw(string vehicleId, double liters)
        {
            double drawn = Math.Min(liters, _tanks[vehicleId]);
            _tanks[vehicleId] -= drawn;
            return drawn;
        }

        public void Tick(double seconds)
        {
            foreach (string vehicleId in _hydrants.Keys)
            {
                double capacity = _traffic.VehicleOf(vehicleId).Type.TankLiters;
                _tanks[vehicleId] = Math.Min(capacity, _tanks[vehicleId] + HydrantLitersPerSecond * seconds);
            }
        }

        private double DistanceTo(string vehicleId, MapPoint point) => _traffic.PoseOf(vehicleId).Position.DistanceTo(point);
    }
}
