using System;
using FireCommand.Application.Selection;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    public sealed class UnitSelectionTests
    {
        private UnitSelection _selection;
        private int _changes;

        [SetUp]
        public void SetUp()
        {
            _changes = 0;
            _selection = new UnitSelection(new[] { "a", "b", "c" });
            _selection.Changed += () => _changes++;
        }

        [Test]
        public void Set_ReplacesSelection_AndEmptyClears()
        {
            _selection.Set(new[] { "a", "b" });
            _selection.Set(new[] { "c" });
            Assert.That(_selection.UnitIds, Is.EqualTo(new[] { "c" }));

            _selection.Set(Array.Empty<string>());
            Assert.That(_selection.UnitIds, Is.Empty);
        }

        [Test]
        public void Toggle_AddsAndRemoves()
        {
            _selection.Set(new[] { "a" });
            _selection.Toggle("b");
            Assert.That(_selection.UnitIds, Is.EqualTo(new[] { "a", "b" }));
            _selection.Toggle("a");
            Assert.That(_selection.UnitIds, Is.EqualTo(new[] { "b" }));
        }

        [Test]
        public void Add_IgnoresDuplicates()
        {
            _selection.Set(new[] { "a" });
            _selection.Add(new[] { "a", "c" });
            Assert.That(_selection.UnitIds, Is.EqualTo(new[] { "a", "c" }));
        }

        [Test]
        public void Changed_IsRaisedOnlyForRealChanges()
        {
            _selection.Set(new[] { "a" });
            _selection.Set(new[] { "a" });
            Assert.That(_changes, Is.EqualTo(1));
        }

        [Test]
        public void UnknownUnit_IsRejected_AndSelectionStays()
        {
            _selection.Set(new[] { "a" });
            Assert.Throws<ArgumentException>(() => _selection.Set(new[] { "x" }));
            Assert.That(_selection.UnitIds, Is.EqualTo(new[] { "a" }));
        }
    }
}
