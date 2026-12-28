using System.Collections.Generic;
using System.Linq;

namespace FireCommand.Application.Selection
{
    /// <summary>Vom Spieler gemerkte Gruppen von Einheiten, abrufbar über die Zifferntasten.</summary>
    public sealed class SelectionGroups
    {
        public const int Count = 9;

        private readonly UnitSelection _selection;
        private readonly Dictionary<int, List<string>> _groups = new Dictionary<int, List<string>>();

        public SelectionGroups(UnitSelection selection) => _selection = selection;

        /// <summary>Merkt sich die jetzige Auswahl. Ohne Auswahl wird die Gruppe gelöscht.</summary>
        /// <param name="number">1 bis <see cref="Count"/>.</param>
        public void Store(int number)
        {
            if (_selection.UnitIds.Count == 0)
                _groups.Remove(number);
            else
                _groups[number] = _selection.UnitIds.ToList();
        }

        /// <summary>Wählt die Gruppe aus.</summary>
        /// <returns>false, wenn unter dieser Nummer nichts gemerkt ist.</returns>
        public bool Recall(int number)
        {
            if (!_groups.TryGetValue(number, out List<string> members))
                return false;
            _selection.Set(members);
            return true;
        }
    }
}
