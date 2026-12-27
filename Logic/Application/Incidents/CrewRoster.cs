using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Units;

namespace FireCommand.Application.Incidents
{
    /// <summary>Alle Kräfte im Dienst mit Atemluft und laufenden Aufträgen, über alle Einsatzorte hinweg.</summary>
    public sealed class CrewRoster
    {
        private const double SecondsOfAirAtRest = 400;
        private const double SecondsOfAirInSmoke = 200;
        private const double AirBonusPerLevel = 0.1;
        private const double SecondsToChangeBottle = 40;

        private readonly Dictionary<string, Firefighter> _units;
        private readonly Dictionary<string, double> _air;
        private readonly List<CrewTask> _tasks = new List<CrewTask>();

        public CrewRoster(IEnumerable<Firefighter> units)
        {
            _units = units.ToDictionary(unit => unit.Id);
            _air = _units.Keys.ToDictionary(id => id, _ => 1.0);
        }

        public IReadOnlyCollection<Firefighter> Units => _units.Values;

        public Firefighter this[string unitId] => _units[unitId];

        /// <summary>Restliche Atemluft, 0 bis 1.</summary>
        public double AirOf(string unitId) => _air[unitId];

        public CrewTask TaskOf(string unitId) => _tasks.Find(task => task.UnitIds.Contains(unitId));

        internal void Add(CrewTask task) => _tasks.Add(task);

        internal void Remove(CrewTask task) => _tasks.Remove(task);

        internal void Breathe(double seconds)
        {
            foreach (string unitId in _units.Keys)
            {
                CrewTask task = TaskOf(unitId);
                double change = task?.IsInside == true
                    ? -1 / ((task.Cell.Smoke > 0.3 ? SecondsOfAirInSmoke : SecondsOfAirAtRest) * (1 + AirBonusPerLevel * _units[unitId].Level))
                    : 1 / SecondsToChangeBottle;
                _air[unitId] = Math.Clamp(_air[unitId] + change * seconds, 0, 1);
            }
        }
    }
}
