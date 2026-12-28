using System;
using System.IO;
using System.Linq;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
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
            _department.CompleteShift(new[] { new IncidentReport(true, 0.1, 1, 400, 900) }, _department.CreateDeployment());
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
            Assert.That(loaded.Department.CreateDeployment().Vehicles.Count(v => v.Type.IsFireService && !v.Type.IsCommand && !VolunteerService.Owns(v.Id) && !StationCatalog.Main.Reserve.Contains(v)), Is.EqualTo(1), "Die DLK bleibt in der Werkstatt");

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

        [Test]
        public void LatestSlot_IncludesAutomaticSave()
        {
            Assert.That(_store.LatestSlot(), Is.Null);
            Assert.That(_store.Peek(1), Is.Null);
            _store.Save(2, _department);
            _department.EndDay();
            _store.Save(SaveGameStore.AutomaticSlot, _department);
            File.SetLastWriteTimeUtc(Path.Combine(_directory, "spielstand-2.json"), DateTime.UtcNow.AddMinutes(-5));
            Assert.That(_store.LatestSlot(), Is.EqualTo(SaveGameStore.AutomaticSlot));
            Assert.That(_store.Peek(SaveGameStore.AutomaticSlot).Day, Is.EqualTo(_department.Day));

            File.SetLastWriteTimeUtc(Path.Combine(_directory, "spielstand-2.json"), DateTime.UtcNow.AddMinutes(5));
            Assert.That(_store.LatestSlot(), Is.EqualTo(2));
        }

        [TestCase("\"Version\": 2", "\"Version\": 3")]
        [TestCase("\"Version\": 2", "\"Version\": 0")]
        [TestCase("\"Day\": 2", "\"Day\": 0")]
        [TestCase("squad.attack", "squad.unknown")]
        [TestCase("squad.attack", "squad.east-attack")]
        [TestCase("location.station-01", "location.station-02")]
        [TestCase("incident.apartments-01", "incident.unknown")]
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
        [TestCase("{\"Version\": 2}")]
        public void ForeignContent_IsRejected(string json)
        {
            Assert.Throws<InvalidSaveGameException>(() => SaveGameSerializer.Deserialize(json));
        }

        [Test]
        public void SecondStation_IsRestored()
        {
            while (_department.Budget < StationCatalog.East.Price)
                _department.CompleteShift(new[] { new IncidentReport(true, 0, 0, 100, 0) }, Deployment.Starter());
            _department.OpenStation(StationCatalog.East);
            _department.Assign(_department.Members[0], "squad.east-attack");
            AssertSame(SaveGameSerializer.Deserialize(SaveGameSerializer.Serialize(_department)), _department);
        }

        /// <summary>Spielstand, den Phase 5 geschrieben hat.</summary>
        [Test]
        public void SaveGameOfVersionOne_IsMigrated()
        {
            string json = File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Infrastructure", "spielstand-version-1.json"));
            FireDepartment department = SaveGameSerializer.Deserialize(json);
            Assert.That(department.Stations, Is.EqualTo(new[] { StationCatalog.Main }));
            Assert.That(department.Members, Has.Count.EqualTo(7));
            Assert.That(department.IncidentCount, Is.EqualTo(1));
            Assert.That(department.LastScenarioId, Is.EqualTo(IncidentCatalog.First.Id));
            Assert.That(SaveGameSerializer.Serialize(department), Does.Contain("\"Version\": 2"));
        }

        private static void AssertSame(FireDepartment actual, FireDepartment expected)
        {
            Assert.That(SaveGameSerializer.Serialize(actual), Is.EqualTo(SaveGameSerializer.Serialize(expected)));
        }
    }
}
