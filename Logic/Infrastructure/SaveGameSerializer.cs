using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;

namespace FireCommand.Infrastructure
{
    /// <summary>Der Spielstand ist beschädigt oder stammt aus einer unbekannten Version.</summary>
    public sealed class InvalidSaveGameException : Exception
    {
        public InvalidSaveGameException(string message, Exception inner = null) : base(message, inner)
        {
        }
    }

    /// <summary>
    /// Wandelt die Wache in versioniertes JSON um und zurück. Das Dateiformat ist bewusst von den
    /// Spielklassen getrennt. Bei Änderungen am Format <see cref="CurrentVersion"/> erhöhen und ältere
    /// Versionen beim Lesen umwandeln.
    /// </summary>
    public static class SaveGameSerializer
    {
        public const int CurrentVersion = 2;

        /// <summary>Version 1 kannte nur eine Wache und eine Einsatzlage.</summary>
        private const int SingleStationVersion = 1;

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true };

        public static string Serialize(FireDepartment department)
        {
            var data = new SaveData
            {
                Version = CurrentVersion,
                Day = department.Day,
                Budget = department.Budget,
                IncidentCount = department.IncidentCount,
                NextMemberNumber = department.NextMemberNumber,
                RandomState = department.RandomState,
                LastScenarioId = department.LastScenarioId,
                Stations = department.Stations.Select(station => station.Id).ToList(),
                Members = department.Members.Select(m => new MemberData
                {
                    Id = m.Id,
                    Name = m.Name,
                    SquadId = m.SquadId,
                    HasBreathingApparatus = m.HasBreathingApparatus,
                    Level = m.Level,
                    Fatigue = m.Fatigue,
                    Course = m.Course,
                    CourseDaysLeft = m.CourseDaysLeft,
                    IncidentCount = m.IncidentCount
                }).ToList(),
                Vehicles = department.Vehicles.Select(v => new VehicleData
                {
                    Id = v.Vehicle.Id,
                    Condition = v.Condition,
                    WorkshopDaysLeft = v.WorkshopDaysLeft
                }).ToList(),
                Applicants = department.Applicants.Select(a => new ApplicantData
                {
                    Name = a.Name,
                    HasBreathingApparatus = a.HasBreathingApparatus
                }).ToList(),
                Ledger = department.Ledger.Select(e => new LedgerData { Day = e.Day, Text = e.Text, Amount = e.Amount }).ToList()
            };
            return JsonSerializer.Serialize(data, Options);
        }

        /// <exception cref="InvalidSaveGameException">Der Text ist kein gültiger Spielstand.</exception>
        public static FireDepartment Deserialize(string json)
        {
            SaveData data;
            try
            {
                data = JsonSerializer.Deserialize<SaveData>(json, Options);
            }
            catch (JsonException exception)
            {
                throw new InvalidSaveGameException("Der Spielstand ist beschädigt.", exception);
            }

            Require(data != null, "Der Spielstand ist leer.");
            Require(data.Version <= CurrentVersion, "Der Spielstand stammt aus einer neueren Version des Spiels.");
            Require(data.Version >= SingleStationVersion, "Die Version des Spielstands ist unbekannt.");
            if (data.Version == SingleStationVersion)
                MigrateFromSingleStation(data);
            Validate(data);

            return new FireDepartment(
                data.Day, data.Budget, data.IncidentCount, data.NextMemberNumber, data.RandomState,
                data.LastScenarioId, StationsOf(data), data.Members.Select(ToMember), data.Vehicles.Select(ToVehicle),
                data.Applicants.Select(a => new Applicant(a.Name, a.HasBreathingApparatus)),
                data.Ledger.Select(e => new LedgerEntry(e.Day, e.Text, e.Amount)));
        }

        private static void MigrateFromSingleStation(SaveData data)
        {
            data.Stations = new List<string> { StationCatalog.Main.Id };
            data.LastScenarioId = data.IncidentCount > 0 ? IncidentCatalog.First.Id : null;
        }

        private static List<StationProfile> StationsOf(SaveData data) =>
            data.Stations.Select(id => StationCatalog.All.Single(station => station.Id == id)).ToList();

        private static void Validate(SaveData data)
        {
            const string message = "Der Spielstand enthält ungültige Werte.";
            Require(data.Stations != null && data.Members != null && data.Vehicles != null && data.Applicants != null && data.Ledger != null, message);
            Require(data.Members.All(m => m != null) && data.Vehicles.All(v => v != null)
                && data.Applicants.All(a => a != null) && data.Ledger.All(e => e != null), message);
            Require(data.Day >= 1 && data.IncidentCount >= 0 && data.NextMemberNumber >= 1, message);
            Require(data.LastScenarioId == null || IncidentCatalog.Contains(data.LastScenarioId), message);
            Require(data.Stations.Contains(StationCatalog.Main.Id) && data.Stations.Distinct().Count() == data.Stations.Count
                && data.Stations.All(id => StationCatalog.All.Any(station => station.Id == id)), message);

            List<StationProfile> stations = StationsOf(data);
            Require(data.Members.Count <= stations.Sum(station => station.Capacity), message);
            Require(data.Members.Select(m => m.Id).Distinct().Count() == data.Members.Count, message);
            Require(data.Members.All(m => IsValid(m, stations)), message);
            Require(data.Applicants.All(a => !string.IsNullOrWhiteSpace(a.Name)), message);

            string[] known = stations.SelectMany(station => station.Vehicles).Select(v => v.Id).OrderBy(id => id).ToArray();
            Require(data.Vehicles.Select(v => v.Id).OrderBy(id => id).SequenceEqual(known), message);
            Require(data.Vehicles.All(v => v.Condition >= 0 && v.Condition <= 1 && v.WorkshopDaysLeft >= 0), message);
        }

        private static bool IsValid(MemberData member, List<StationProfile> stations)
        {
            bool squadKnown = member.SquadId == null
                || stations.SelectMany(station => station.Squads).Any(squad => squad.Id == member.SquadId);
            bool courseValid = Enum.IsDefined(member.Course) && (member.Course == Course.None) == (member.CourseDaysLeft == 0);
            return !string.IsNullOrWhiteSpace(member.Id) && !string.IsNullOrWhiteSpace(member.Name)
                && squadKnown && courseValid && member.CourseDaysLeft >= 0 && member.IncidentCount >= 0
                && member.Level >= 0 && member.Level <= CrewMember.MaxLevel
                && member.Fatigue >= 0 && member.Fatigue <= 1;
        }

        private static CrewMember ToMember(MemberData data) =>
            new CrewMember(data.Id, data.Name, data.SquadId, data.HasBreathingApparatus)
            {
                Level = data.Level,
                Fatigue = data.Fatigue,
                Course = data.Course,
                CourseDaysLeft = data.CourseDaysLeft,
                IncidentCount = data.IncidentCount
            };

        private static VehicleRecord ToVehicle(VehicleData data) =>
            new VehicleRecord(StationCatalog.OfVehicle(data.Id).Vehicles.Single(v => v.Id == data.Id))
            {
                Condition = data.Condition,
                WorkshopDaysLeft = data.WorkshopDaysLeft
            };

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidSaveGameException(message);
        }

        private sealed class SaveData
        {
            public int Version { get; set; }
            public int Day { get; set; }
            public int Budget { get; set; }
            public int IncidentCount { get; set; }
            public int NextMemberNumber { get; set; }
            public ulong RandomState { get; set; }
            public string LastScenarioId { get; set; }
            public List<string> Stations { get; set; }
            public List<MemberData> Members { get; set; }
            public List<VehicleData> Vehicles { get; set; }
            public List<ApplicantData> Applicants { get; set; }
            public List<LedgerData> Ledger { get; set; }
        }

        private sealed class MemberData
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string SquadId { get; set; }
            public bool HasBreathingApparatus { get; set; }
            public int Level { get; set; }
            public double Fatigue { get; set; }
            public Course Course { get; set; }
            public int CourseDaysLeft { get; set; }
            public int IncidentCount { get; set; }
        }

        private sealed class VehicleData
        {
            public string Id { get; set; }
            public double Condition { get; set; }
            public int WorkshopDaysLeft { get; set; }
        }

        private sealed class ApplicantData
        {
            public string Name { get; set; }
            public bool HasBreathingApparatus { get; set; }
        }

        private sealed class LedgerData
        {
            public int Day { get; set; }
            public string Text { get; set; }
            public int Amount { get; set; }
        }
    }
}
