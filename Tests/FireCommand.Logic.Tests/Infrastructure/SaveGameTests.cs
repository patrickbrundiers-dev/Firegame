using System;
using System.IO;
using System.Linq;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using NUnit.Framework;

namespace FireCommand.Infrastructure.Tests
{
    public sealed class SaveGameTests
    {
        private string _directory;
        private SaveGameStore _store;
        private FireDepartment _department;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "firecommand-" + Guid.NewGuid());
            _store = new SaveGameStore(_directory);
            _department = FireDepartment.CreateNew(7);
            _department.Hire(_department.Applicants[0]);
            _department.CompleteIncident(new IncidentReport(true, 0.1, 1, 400, 900), _department.CreateDeployment());
            _department.StartCourse(_department.Members.Single(m => m.Id == "unit.05"));
            _department.Repair(_department.Vehicles[1]);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, true);
        }

        [Test]
        public void SavedGame_IsRestoredCompletely_AndContinuesIdentically()
        {
            _store.Save(1, _department);
            LoadedGame loaded = _store.Load(1);
            Assert.That(loaded.FromBackup, Is.False);
            AssertSame(loaded.Department, _department);
            Assert.That(loaded.Department.CreateDeployment().Vehicles, Has.Count.EqualTo(1), "Die DLK bleibt in der Werkstatt");

            _department.CreateDeployment();
            _department.EndDay();
            loaded.Department.EndDay();
            AssertSame(loaded.Department, _department);
        }

        [Test]
        public void DamagedGame_FallsBackToBackup()
        {
            _store.Save(1, _department);
            int savedDay = _department.Day;
            _department.EndDay();
            _store.Save(1, _department);
            File.WriteAllText(Path.Combine(_directory, "spielstand-1.json"), "{ \"Version\": 1, \"Day\":");

            LoadedGame loaded = _store.Load(1);
            Assert.That(loaded.FromBackup, Is.True);
            Assert.That(loaded.Department.Day, Is.EqualTo(savedDay));

            _store.Save(1, _department);
            File.WriteAllText(Path.Combine(_directory, "spielstand-1.json"), "kaputt");
            Assert.That(_store.Load(1).Department.Day, Is.EqualTo(savedDay), "Der beschädigte Stand verdrängt die Sicherung nicht");
        }

        [Test]
        public void EmptySlot_IsReported()
        {
            Assert.That(_store.Exists(2), Is.False);
            Assert.Throws<InvalidSaveGameException>(() => _store.Load(2));
            Assert.Throws<ArgumentOutOfRangeException>(() => _store.Load(4));
        }

        [TestCase("\"Version\": 1", "\"Version\": 2")]
        [TestCase("\"Version\": 1", "\"Version\": 0")]
        [TestCase("\"Day\": 2", "\"Day\": 0")]
        [TestCase("squad.attack", "squad.unknown")]
        [TestCase("unit.02", "unit.01")]
        [TestCase("vehicle.dlk-01", "vehicle.ufo")]
        [TestCase("\"Condition\": 0.", "\"Condition\": 7.")]
        public void InvalidContent_IsRejected(string original, string changed)
        {
            string json = SaveGameSerializer.Serialize(_department);
            Assert.That(json, Does.Contain(original));
            Assert.Throws<InvalidSaveGameException>(() => SaveGameSerializer.Deserialize(json.Replace(original, changed)));
        }

        [TestCase("")]
        [TestCase("null")]
        [TestCase("[]")]
        [TestCase("{\"Version\": 1}")]
        public void ForeignContent_IsRejected(string json)
        {
            Assert.Throws<InvalidSaveGameException>(() => SaveGameSerializer.Deserialize(json));
        }

        private static void AssertSame(FireDepartment actual, FireDepartment expected)
        {
            Assert.That(SaveGameSerializer.Serialize(actual), Is.EqualTo(SaveGameSerializer.Serialize(expected)));
        }
    }
}
