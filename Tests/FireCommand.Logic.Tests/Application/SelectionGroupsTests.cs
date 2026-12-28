using System;
using FireCommand.Application.Selection;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    public sealed class SelectionGroupsTests
    {
        [Test]
        public void Group_IsStored_Recalled_AndCleared()
        {
            var selection = new UnitSelection(new[] { "a", "b", "c" });
            var groups = new SelectionGroups(selection);
            Assert.That(groups.Recall(1), Is.False);

            selection.Set(new[] { "a", "b" });
            groups.Store(1);
            selection.Set(new[] { "c" });
            groups.Store(2);
            Assert.That(groups.Recall(1), Is.True);
            Assert.That(selection.UnitIds, Is.EqualTo(new[] { "a", "b" }));

            selection.Set(Array.Empty<string>());
            groups.Store(1);
            selection.Set(new[] { "b" });
            Assert.That(groups.Recall(1), Is.False);
            Assert.That(selection.UnitIds, Is.EqualTo(new[] { "b" }), "Eine leere Nummer ändert die Auswahl nicht");
        }
    }
}
