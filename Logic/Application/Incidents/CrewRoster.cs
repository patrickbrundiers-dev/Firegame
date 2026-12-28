using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;

namespace FireCommand.Application.Incidents
{
    /// <summary>Alle Kräfte im Dienst mit Atemluft und laufenden Aufträgen, über alle Einsatzorte hinweg.</summary>
    public sealed class CrewRoster
    {
        private const double SecondsOfAirAtRest = 400;
        private const double SecondsOfAirInSmoke = 200;
        private const double AirBonusPerLevel = 0.1;
        private const double SecondsToChangeBottle = 40;
        private const double SecondsWithAirSupply = 12;
        private const double SecondsToDecontaminate = 15;
        private const double PaceOfDecontaminationVehicle = 3;

        private readonly Dictionary<string, Firefighter> _units;
        private readonly Dictionary<string, double> _air;
        private readonly Dictionary<string, double> _contaminated = new Dictionary<string, double>();
        private readonly HashSet<string> _hurt = new HashSet<string>();
        private readonly List<CrewTask> _tasks = new List<CrewTask>();
        private readonly Dictionary<string, FireAttack> _attacks = new Dictionary<string, FireAttack>();
        private readonly Dictionary<string, Tool> _tools = new Dictionary<string, Tool>();

        public CrewRoster(IEnumerable<Firefighter> units)
        {
            _units = units.ToDictionary(unit => unit.Id);
            _air = _units.Keys.ToDictionary(id => id, _ => 1.0);
        }

        public IReadOnlyCollection<Firefighter> Units => _units.Values;

        public Firefighter this[string unitId] => _units[unitId];

        /// <summary>Restliche Atemluft, 0 bis 1.</summary>
        public double AirOf(string unitId) => _air[unitId];

        /// <summary>Hat mit Gefahrstoff gearbeitet und muss vor dem Einsteigen gereinigt werden.</summary>
        public bool IsContaminated(string unitId) => _contaminated.ContainsKey(unitId);

        /// <summary>Im Einsatz verletzt. Die Einsatzkraft fällt für den Rest des Dienstes aus.</summary>
        public bool IsHurt(string unitId) => _hurt.Contains(unitId);

        internal void MarkHurt(string unitId) => _hurt.Add(unitId);

        /// <summary>Verbleibende Arbeit bis zur Reinigung in Sekunden ohne Gerätewagen, 0 für alle anderen.</summary>
        public double SecondsToClean(string unitId) => _contaminated.TryGetValue(unitId, out double seconds) ? seconds : 0;

        internal void Contaminate(IEnumerable<string> unitIds)
        {
            foreach (string id in unitIds)
                _contaminated[id] = SecondsToDecontaminate;
        }

        /// <summary>Reinigt alle, die gerade keinen Auftrag haben. Mit dem Gerätewagen am Einsatzort geht es dreimal so schnell.</summary>
        internal void Decontaminate(double seconds, Func<string, bool> hasEquipment)
        {
            foreach (string id in _contaminated.Keys.Where(id => TaskOf(id) == null).ToList())
            {
                _contaminated[id] -= seconds * (hasEquipment(id) ? PaceOfDecontaminationVehicle : 1);
                if (_contaminated[id] <= 0)
                    _contaminated.Remove(id);
            }
        }

        public CrewTask TaskOf(string unitId) => _tasks.Find(task => task.UnitIds.Contains(unitId));

        /// <summary>Löschangriff, an dem der Trupp gerade beteiligt ist, sonst null.</summary>
        public FireAttack AttackOf(string squadId) => _attacks.TryGetValue(squadId, out FireAttack attack) ? attack : null;

        /// <summary>Gerät, das der Trupp dieser Einsatzkraft bei sich hat. Er behält es, bis er ein anderes holt oder aufsitzt.</summary>
        public Tool? ToolOf(string unitId) => _tools.TryGetValue(_units[unitId].SquadId, out Tool tool) ? tool : null;

        internal void Take(string squadId, Tool tool) => _tools[squadId] = tool;

        /// <summary>Verlädt das Gerät wieder im Fahrzeug.</summary>
        internal void PutAwayOf(string unitId)
        {
            if (_units.TryGetValue(unitId, out Firefighter unit))
                _tools.Remove(unit.SquadId);
        }

        /// <summary>Laufende Löschangriffe an allen Einsatzorten.</summary>
        internal IEnumerable<FireAttack> Attacks => _attacks.Values.Distinct();

        internal void Join(FireAttack attack)
        {
            foreach (string squadId in attack.SquadIds.ToList())
            {
                Dismiss(squadId);
                _attacks[squadId] = attack;
            }
        }

        internal void DismissSquadOf(string unitId)
        {
            if (_units.TryGetValue(unitId, out Firefighter unit))
                Dismiss(unit.SquadId);
        }

        internal void Dismiss(string squadId)
        {
            if (!_attacks.Remove(squadId, out FireAttack attack))
                return;
            attack.Remove(squadId);
        }

        /// <summary>Schließt die Reserveflasche aus der Rettungstasche an.</summary>
        internal void GiveSpareAir(string unitId, double air) => _air[unitId] = Math.Max(_air[unitId], air);

        internal void Add(CrewTask task) => _tasks.Add(task);

        internal void Remove(CrewTask task) => _tasks.Remove(task);

        /// <param name="hasAirSupply">Steht für diese Einsatzkraft ein Gerätewagen Atemschutz bereit?</param>
        internal void Breathe(double seconds, Func<string, bool> hasAirSupply)
        {
            foreach (string unitId in _units.Keys)
            {
                CrewTask task = TaskOf(unitId);
                // Ohne Gerät geht ein Trupp nur in rauchfreie Räume und verbraucht keine Flasche.
                double change = task?.IsInside == true && _units[unitId].HasBreathingApparatus
                    ? -1 / ((task.Cell.Smoke > 0.3 ? SecondsOfAirInSmoke : SecondsOfAirAtRest) * (1 + AirBonusPerLevel * _units[unitId].Level))
                    : _air[unitId] >= 1 ? 0 : 1 / (hasAirSupply(unitId) ? SecondsWithAirSupply : SecondsToChangeBottle);
                _air[unitId] = Math.Clamp(_air[unitId] + change * seconds, 0, 1);
            }
        }
    }
}
