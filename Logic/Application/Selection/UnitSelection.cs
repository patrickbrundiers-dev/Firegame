using System;
using System.Collections.Generic;
using System.Linq;

namespace FireCommand.Application.Selection
{
    /// <summary>Aktuell ausgewählte Einheiten in der Reihenfolge ihrer Auswahl.</summary>
    public sealed class UnitSelection
    {
        private readonly HashSet<string> _selectable;
        private List<string> _selected = new List<string>();

        public UnitSelection(IEnumerable<string> selectableUnitIds)
        {
            _selectable = new HashSet<string>(selectableUnitIds);
        }

        public event Action Changed;

        public IReadOnlyList<string> UnitIds => _selected;

        public bool Contains(string unitId) => _selected.Contains(unitId);

        /// <summary>Ersetzt die Auswahl. Eine leere Liste hebt sie auf.</summary>
        public void Set(IEnumerable<string> unitIds) => Apply(unitIds);

        /// <summary>Ergänzt die Auswahl.</summary>
        public void Add(IEnumerable<string> unitIds) => Apply(_selected.Concat(unitIds));

        /// <summary>Nimmt eine Einheit hinzu oder entfernt sie, wenn sie schon ausgewählt ist.</summary>
        public void Toggle(string unitId)
        {
            Apply(Contains(unitId) ? _selected.Where(id => id != unitId) : _selected.Append(unitId));
        }

        private void Apply(IEnumerable<string> unitIds)
        {
            List<string> next = unitIds.Distinct().ToList();
            string unknown = next.FirstOrDefault(id => !_selectable.Contains(id));
            if (unknown != null)
                throw new ArgumentException($"Einheit '{unknown}' ist nicht auswählbar.", nameof(unitIds));
            if (next.SequenceEqual(_selected))
                return;

            _selected = next;
            Changed?.Invoke();
        }
    }
}
