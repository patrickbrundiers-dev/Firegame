using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Core;
using FireCommand.Domain.Incidents;

namespace FireCommand.Application.Dispatch
{
    /// <summary>
    /// Notaufnahme der Klinik mit wenigen Plätzen. Ein Rettungswagen ist erst frei, wenn sein Patient übergeben und der
    /// Wagen, falls nötig, desinfiziert ist. Lebensbedrohlich Verletzte kommen sofort in den Schockraum.
    /// </summary>
    public sealed class EmergencyRoom
    {
        public const int Places = 3;

        private const double SecondsOfHandover = 10;
        private const double SecondsPerPatient = 150;
        private const double SecondsOfCleaning = 60;
        private const double ChanceOfCleaning = 0.2;

        private readonly SeededRandom _random;
        private readonly List<double> _occupied = new List<double>();
        private readonly Dictionary<string, double> _handovers = new Dictionary<string, double>();
        private readonly HashSet<string> _waiting = new HashSet<string>();
        private readonly Dictionary<string, double> _cleaning = new Dictionary<string, double>();

        public EmergencyRoom(SeededRandom random) => _random = random;

        /// <summary>Der Rettungswagen muss vor der vollen Notaufnahme warten.</summary>
        public event Action<string> Full;

        /// <summary>Nach der Übergabe wird der Rettungswagen desinfiziert.</summary>
        public event Action<string> CleaningStarted;

        /// <summary>Freie Plätze für alle, die nicht in den Schockraum müssen.</summary>
        public int FreePlaces => Places - _occupied.Count;

        public bool IsWaiting(string vehicleId) => _waiting.Contains(vehicleId);

        public bool IsHandingOver(string vehicleId) => _handovers.ContainsKey(vehicleId);

        public bool IsCleaning(string vehicleId) => _cleaning.ContainsKey(vehicleId);

        /// <summary>Verbleibende Zeit der Desinfektion, 0 ohne eine.</summary>
        public double SecondsToClean(string vehicleId) => _cleaning.TryGetValue(vehicleId, out double seconds) ? seconds : 0;

        public void Tick(double seconds)
        {
            for (int i = _occupied.Count - 1; i >= 0; i--)
            {
                _occupied[i] -= seconds;
                if (_occupied[i] <= 0)
                    _occupied.RemoveAt(i);
            }

            foreach (string id in _handovers.Keys.ToList())
                _handovers[id] -= seconds;
            foreach (string id in _cleaning.Keys.ToList())
            {
                _cleaning[id] -= seconds;
                if (_cleaning[id] <= 0)
                    _cleaning.Remove(id);
            }
        }

        /// <summary>Bringt den Patienten eines wartenden Rettungswagens hinein, sobald dort Platz ist.</summary>
        /// <returns>true, sobald die Übergabe abgeschlossen ist.</returns>
        internal bool HandOver(string vehicleId, Patient patient)
        {
            if (!_handovers.TryGetValue(vehicleId, out double seconds))
            {
                if (!patient.IsSevere && FreePlaces <= 0)
                {
                    if (_waiting.Add(vehicleId))
                        Full?.Invoke(vehicleId);
                    return false;
                }

                _waiting.Remove(vehicleId);
                if (!patient.IsSevere)
                    _occupied.Add(SecondsPerPatient);
                _handovers.Add(vehicleId, SecondsOfHandover);
                return false;
            }

            if (seconds > 0)
                return false;

            _handovers.Remove(vehicleId);
            if (_random.NextDouble() < ChanceOfCleaning)
            {
                _cleaning.Add(vehicleId, SecondsOfCleaning);
                CleaningStarted?.Invoke(vehicleId);
            }

            return true;
        }
    }
}
