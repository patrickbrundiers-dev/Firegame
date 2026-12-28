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

    public enum PumpStage
    {
        Off,
        /// <summary>Der Maschinist steigt aus, geht zum Pumpenstand und kuppelt die Pumpe ein.</summary>
        Starting,
        Running
    }

    /// <summary>Löschwasser: Tanks der Fahrzeuge, Hydrantenanschlüsse und angeschlossene Strahlrohre.</summary>
    public sealed class WaterSupply
    {
        public const double MaxHoseLength = 80;
        private const double MaxCarryDistance = 130;
        public const double HydrantLitersPerSecond = 13;

        /// <summary>So viele B-Schläuche führen zwei Löschfahrzeuge zusammen mit.</summary>
        public const double MaxHydrantLine = 300;

        /// <summary>Überdruck des Hydranten abzüglich des Mindestdrucks am Eingang der Pumpe, in bar.</summary>
        private const double PressureToSpare = 2.5;

        /// <summary>Reibungsverlust im B-Schlauch: 1 bar je 100 m bei 800 l/min, er wächst mit dem Quadrat der Menge.</summary>
        private const double LitersPerSecondAtOneBar = 800.0 / 60;

        /// <summary>Fördermenge vom Tanklöschfahrzeug zum Löschfahrzeug am Verteiler.</summary>
        private const double TransferLitersPerSecond = 13;
        private const double MaxTransferLine = 80;

        /// <summary>Der Tankwagen speist ein, sobald im Löschfahrzeug so viel Platz ist.</summary>
        private const double RoomToTransfer = 0.3;

        private const double SecondsToStartPump = 7;

        /// <summary>So lange läuft die Pumpe weiter, wenn gerade kein Schlauch angeschlossen ist.</summary>
        private const double SecondsToStopPump = 6;

        private readonly RoadTraffic _traffic;
        private readonly Dictionary<string, double> _pumpSeconds = new Dictionary<string, double>();
        private readonly Dictionary<string, double> _idleSeconds = new Dictionary<string, double>();
        private readonly Dictionary<string, double> _tanks = new Dictionary<string, double>();
        private readonly Dictionary<string, Hydrant> _hydrants = new Dictionary<string, Hydrant>();
        private readonly Dictionary<string, HoseDistributor> _distributors = new Dictionary<string, HoseDistributor>();
        private readonly Dictionary<string, int> _nozzles = new Dictionary<string, int>();
        private readonly Dictionary<string, string> _feeds = new Dictionary<string, string>();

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

        /// <summary>Tanklöschfahrzeuge, die gerade ein Löschfahrzeug speisen.</summary>
        public IReadOnlyDictionary<string, string> Feeds => _feeds;

        /// <summary>Wasser je Sekunde, das vom Hydranten am Fahrzeug ankommt. Auf langer Strecke kostet die Reibung Menge.</summary>
        public double FlowFromHydrant(string vehicleId)
        {
            if (!_hydrants.TryGetValue(vehicleId, out Hydrant hydrant))
                return 0;

            double hundreds = Math.Max(1, DistanceTo(vehicleId, hydrant.Position)) / 100;
            return Math.Min(HydrantLitersPerSecond, LitersPerSecondAtOneBar * Math.Sqrt(PressureToSpare / hundreds));
        }

        /// <summary>Reicht eine Leitung vom Hydranten bis zu diesem stehenden Fahrzeug?</summary>
        internal bool ReachesHydrant(string vehicleId, Hydrant hydrant) =>
            !_traffic.IsMoving(vehicleId) && DistanceTo(vehicleId, hydrant.Position) <= MaxHydrantLine;

        public double LitersIn(string vehicleId) => _tanks.TryGetValue(vehicleId, out double liters) ? liters : 0;

        /// <summary>
        /// Jedes Löschfahrzeug hat einen Maschinisten, der es fährt und die Pumpe bedient. Er gehört zu keinem Trupp und
        /// braucht keinen Befehl.
        /// </summary>
        public PumpStage PumpOf(string vehicleId) => !_pumpSeconds.TryGetValue(vehicleId, out double seconds) ? PumpStage.Off
            : seconds < SecondsToStartPump ? PumpStage.Starting : PumpStage.Running;

        /// <summary>Anteil des Wegs vom Aussteigen bis zur laufenden Pumpe, 0 bis 1.</summary>
        public double PumpProgressOf(string vehicleId) =>
            _pumpSeconds.TryGetValue(vehicleId, out double seconds) ? Math.Min(1, seconds / SecondsToStartPump) : 0;

        /// <summary>Kommt aus den Schläuchen dieses Fahrzeugs gerade Wasser?</summary>
        public bool HasPressure(string vehicleId) => PumpOf(vehicleId) == PumpStage.Running
            && (LitersIn(vehicleId) > 0 || _hydrants.ContainsKey(vehicleId) || IsFed(vehicleId));

        /// <summary>Lässt den Maschinisten die Pumpe besetzen.</summary>
        internal void ManPump(string vehicleId)
        {
            _idleSeconds[vehicleId] = 0;
            _pumpSeconds.TryAdd(vehicleId, 0);
        }

        /// <summary>Wird dieses Löschfahrzeug gerade von einem Tanklöschfahrzeug gespeist?</summary>
        public bool IsFed(string vehicleId) => _feeds.ContainsValue(vehicleId);

        /// <summary>
        /// Mit angeschlossenen Schläuchen darf ein Fahrzeug nicht fahren. Die kurze Leitung vom Tankwagen zählt nicht, seine
        /// Besatzung kuppelt sie vor der Abfahrt ab.
        /// </summary>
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
            // Werkzeug wird getragen, das geht weiter als eine Schlauchleitung.
            IEnumerable<string> Suited(Func<VehicleType, bool> suits) => _traffic.Vehicles.Where(v => suits(v.Type)).Select(v => v.Id);
            return Nearest(Suited(isBest), point, MaxCarryDistance)
                ?? Nearest(Suited(type => type.TankLiters > 0 || type.HasRescueTools), point, MaxCarryDistance);
        }

        private string Nearest(IEnumerable<string> vehicleIds, MapPoint point, double maxDistance = MaxHoseLength)
        {
            return vehicleIds
                .Where(id => Reaches(id, point, maxDistance))
                .OrderBy(id => DistanceTo(id, point))
                .FirstOrDefault();
        }

        public void ConnectHydrant(string vehicleId, Hydrant hydrant)
        {
            _hydrants[vehicleId] = hydrant;
            ManPump(vehicleId);
        }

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
            foreach (string tanker in _feeds.Where(feed => feed.Key == vehicleId || feed.Value == vehicleId).Select(feed => feed.Key).ToList())
                _feeds.Remove(tanker);
            _distributors.Remove(vehicleId);
        }

        internal HoseDistributor PlaceDistributor(string vehicleId, MapPoint position)
        {
            ManPump(vehicleId);
            return _distributors[vehicleId] = new HoseDistributor(vehicleId, position);
        }

        internal bool IsInPlace(HoseDistributor distributor) => _distributors.ContainsValue(distributor);

        /// <summary>Steht das Fahrzeug noch so, dass die Schläuche bis zu diesem Punkt reichen?</summary>
        internal bool Reaches(string vehicleId, MapPoint point, double maxDistance = MaxHoseLength) =>
            !_traffic.IsMoving(vehicleId) && !_traffic.IsInHall(vehicleId) && DistanceTo(vehicleId, point) <= maxDistance;

        /// <summary>Füllt den Tank an der Wache wieder auf.</summary>
        public void Refill(string vehicleId)
        {
            if (_tanks.ContainsKey(vehicleId))
                _tanks[vehicleId] = _traffic.VehicleOf(vehicleId).Type.TankLiters;
        }

        public void ConnectNozzle(string vehicleId)
        {
            _nozzles[vehicleId]++;
            ManPump(vehicleId);
        }

        public void DisconnectNozzle(string vehicleId) => _nozzles[vehicleId]--;

        /// <returns>Tatsächlich entnommene Menge, 0 bei leerem Tank.</returns>
        public double Draw(string vehicleId, double liters)
        {
            double drawn = Math.Min(liters, _tanks[vehicleId]);
            _tanks[vehicleId] -= drawn;
            return drawn;
        }

        /// <summary>Entnimmt Wasser über die Pumpe des Fahrzeugs. Steht sie still, kommt nichts.</summary>
        internal double Deliver(string vehicleId, double liters) => PumpOf(vehicleId) == PumpStage.Running ? Draw(vehicleId, liters) : 0;

        /// <summary>Fehlt Wasser, weil der Tank leer ist? Solange die Pumpe erst anläuft, ist das keine Meldung wert.</summary>
        internal bool IsDry(string vehicleId) => PumpOf(vehicleId) == PumpStage.Running && LitersIn(vehicleId) <= 0;

        public void Tick(double seconds)
        {
            foreach (string vehicleId in _pumpSeconds.Keys.ToList())
            {
                _pumpSeconds[vehicleId] += seconds;
                _idleSeconds[vehicleId] = HasHoses(vehicleId) || _feeds.ContainsKey(vehicleId) ? 0 : _idleSeconds[vehicleId] + seconds;
                if (_traffic.IsMoving(vehicleId) || _idleSeconds[vehicleId] > SecondsToStopPump)
                    _pumpSeconds.Remove(vehicleId);
            }

            foreach (string vehicleId in _hydrants.Keys)
            {
                double capacity = _traffic.VehicleOf(vehicleId).Type.TankLiters;
                _tanks[vehicleId] = Math.Min(capacity, _tanks[vehicleId] + FlowFromHydrant(vehicleId) * seconds);
            }

            foreach ((string tanker, string pump) in _feeds.ToList())
            {
                if (_traffic.IsMoving(tanker) || _traffic.IsMoving(pump) || _hydrants.ContainsKey(pump) || !IsInUse(pump))
                {
                    _feeds.Remove(tanker);
                    continue;
                }

                double room = _traffic.VehicleOf(pump).Type.TankLiters - _tanks[pump];
                _tanks[pump] += Deliver(tanker, Math.Min(room, TransferLitersPerSecond * seconds));
                if (_tanks[tanker] <= 0)
                    _feeds.Remove(tanker);
            }
        }

        /// <summary>Füllt ein Fahrzeug, das direkt am Hydranten steht.</summary>
        /// <returns>true, wenn der Tank voll ist.</returns>
        internal bool FillUp(string vehicleId, double liters)
        {
            double capacity = _traffic.VehicleOf(vehicleId).Type.TankLiters;
            _tanks[vehicleId] = Math.Min(capacity, _tanks[vehicleId] + liters);
            return _tanks[vehicleId] >= capacity;
        }

        /// <summary>
        /// Kuppelt ein stehendes Tanklöschfahrzeug an das Löschfahrzeug, das gerade Rohre versorgt und nicht am Hydranten hängt.
        /// </summary>
        /// <returns>true, wenn es jetzt speist.</returns>
        internal bool TryFeed(string tanker)
        {
            if (_feeds.ContainsKey(tanker))
                return true;
            if (_traffic.IsMoving(tanker) || _tanks[tanker] <= 0 || _nozzles[tanker] > 0 || _distributors.ContainsKey(tanker))
                return false;

            string pump = _tanks.Keys.Where(id => id != tanker && IsInUse(id))
                .Where(id => !_hydrants.ContainsKey(id) && !_feeds.ContainsValue(id))
                .Where(id => _tanks[id] < _traffic.VehicleOf(id).Type.TankLiters * (1 - RoomToTransfer))
                .Where(id => !_traffic.IsMoving(id) && DistanceTo(id, _traffic.PoseOf(tanker).Position) <= MaxTransferLine)
                .OrderBy(id => _tanks[id]).FirstOrDefault();
            if (pump == null)
                return false;

            _feeds.Add(tanker, pump);
            ManPump(tanker);
            return true;
        }

        /// <summary>Liegt am Fahrzeug ein Verteiler oder ein Strahlrohr?</summary>
        private bool IsInUse(string vehicleId) => _nozzles[vehicleId] > 0 || _distributors.ContainsKey(vehicleId);

        private double DistanceTo(string vehicleId, MapPoint point) => _traffic.PoseOf(vehicleId).Position.DistanceTo(point);
    }
}
