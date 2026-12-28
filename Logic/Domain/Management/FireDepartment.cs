using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Core;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;

namespace FireCommand.Domain.Management
{
    /// <summary>Warum eine Entscheidung auf der Wache nicht möglich ist.</summary>
    public enum ManagementProblem
    {
        None,
        NotEnoughMoney,
        StationFull,
        InCourse,
        AlreadyQualified,
        NothingToRepair,
        InWorkshop,
        EngineMissing,
        TooFewCrew,
        StationAlreadyOpen
    }

    /// <summary>Buchung im Kassenbuch. Ausgaben sind negativ.</summary>
    public sealed class LedgerEntry
    {
        public LedgerEntry(int day, string text, int amount)
        {
            Day = day;
            Text = text;
            Amount = amount;
        }

        public int Day { get; }
        public string Text { get; }
        public int Amount { get; }
    }

    /// <summary>Person, die sich auf der Wache beworben hat.</summary>
    public sealed class Applicant
    {
        public Applicant(string name, bool hasBreathingApparatus)
        {
            Name = name;
            HasBreathingApparatus = hasBreathingApparatus;
        }

        public string Name { get; }
        public bool HasBreathingApparatus { get; }
    }

    /// <summary>
    /// Die Feuerwehr zwischen den Einsätzen: Wachen, Personal, Fahrzeuge und Kasse. Jeder Einsatz und jeder
    /// Bereitschaftstag kostet einen Tag. Beträge sind Spielwerte in Euro.
    /// </summary>
    public sealed class FireDepartment
    {
        public const int StartBudget = 12000;
        public const int HiringCost = 800;
        public const int BreathingCourseCost = 1500;
        public const int AdvancedCourseCost = 1000;
        public const int RepairCostPerPercent = 40;

        public const int DailyWage = 120;
        public const int DailyVehicleCost = 80;
        public const int IncidentBasePay = 600;
        public const int IncidentPayPerPoint = 30;

        public const int PayPerExtraIncident = 150;

        /// <summary>So viele Einsätze gelten als ein geleisteter Dienst, danach wird es mehr.</summary>
        private const int IncidentsPerLevel = 2;

        private const int BreathingCourseDays = 2;
        private const int AdvancedCourseDays = 1;
        private const int ApplicantCount = 3;
        private const int MaxLedgerEntries = 50;
        private const double ConditionForQuickRepair = 0.5;
        private const double FatiguePerIncident = 0.45;
        private const double RestPerDay = 0.2;
        private const double WearPerIncident = 0.14;

        private static readonly string[] FirstNames =
            { "Aylin", "Ben", "Carla", "David", "Elif", "Finn", "Greta", "Hannes", "Ida", "Jannik", "Klara", "Levin", "Marta", "Nico", "Olga", "Paul" };

        private static readonly string[] LastNames =
            { "Albers", "Böhm", "Celik", "Dietrich", "Ernst", "Fuchs", "Graf", "Huber", "Jansen", "Kowalski", "Lorenz", "Maurer", "Nowak", "Otto", "Peters", "Richter" };

        private readonly List<StationProfile> _stations;
        private readonly List<CrewMember> _members;
        private readonly List<VehicleRecord> _vehicles;
        private readonly List<Applicant> _applicants;
        private readonly List<LedgerEntry> _ledger;
        private readonly SeededRandom _random;

        internal FireDepartment(
            int day, int budget, int incidentCount, int nextMemberNumber, ulong randomState,
            string lastScenarioId, IEnumerable<StationProfile> stations, IEnumerable<CrewMember> members, IEnumerable<VehicleRecord> vehicles,
            IEnumerable<Applicant> applicants, IEnumerable<LedgerEntry> ledger)
        {
            Day = day;
            Budget = budget;
            IncidentCount = incidentCount;
            NextMemberNumber = nextMemberNumber;
            _random = new SeededRandom(randomState);
            LastScenarioId = lastScenarioId;
            _stations = stations.ToList();
            _members = members.ToList();
            _vehicles = vehicles.ToList();
            _applicants = applicants.ToList();
            _ledger = ledger.ToList();
        }

        public int Day { get; private set; }
        public int Budget { get; private set; }
        public int IncidentCount { get; private set; }

        /// <summary>Geöffnete Wachen.</summary>
        public IReadOnlyList<StationProfile> Stations => _stations;

        /// <summary>Trupps aller geöffneten Wachen.</summary>
        public IReadOnlyList<Squad> Squads => _stations.SelectMany(station => station.Squads).ToList();

        /// <summary>Plätze für Einsatzkräfte in allen geöffneten Wachen.</summary>
        public int Capacity => _stations.Sum(station => station.Capacity);

        public IReadOnlyList<CrewMember> Members => _members;
        public IReadOnlyList<VehicleRecord> Vehicles => _vehicles;
        public IReadOnlyList<Applicant> Applicants => _applicants;

        /// <summary>Buchungen, die neueste zuletzt.</summary>
        public IReadOnlyList<LedgerEntry> Ledger => _ledger;

        /// <summary>null vor dem ersten Einsatz.</summary>
        public string LastScenarioId { get; private set; }

        internal int NextMemberNumber { get; private set; }
        internal ulong RandomState => _random.State;

        /// <summary>Saldo eines Tages ohne Einsatz.</summary>
        public int DailyBalance =>
            _stations.Sum(station => station.DailyGrant) - _members.Count * DailyWage - _vehicles.Count * DailyVehicleCost;

        public static FireDepartment CreateNew(ulong seed)
        {
            var department = new FireDepartment(
                1, StartBudget, 0, StarterCrew.Members.Count + 1, seed, null, new[] { StationCatalog.Main },
                StarterCrew.Members.Select(m => new CrewMember(m.Id, m.Name, m.SquadId, m.HasBreathingApparatus)),
                StationCatalog.Main.Vehicles.Select(vehicle => new VehicleRecord(vehicle)),
                new Applicant[0], new LedgerEntry[0]);
            department.FillApplicants();
            return department;
        }

        /// <summary>Eröffnet eine weitere Wache mit ihren Fahrzeugen, Trupps und Plätzen.</summary>
        public ManagementProblem OpenStation(StationProfile station)
        {
            if (_stations.Contains(station))
                return ManagementProblem.StationAlreadyOpen;
            if (Budget < station.Price)
                return ManagementProblem.NotEnoughMoney;

            _stations.Add(station);
            _vehicles.AddRange(station.Vehicles.Select(vehicle => new VehicleRecord(vehicle)));
            Book($"Eröffnung {station.Name}", -station.Price);
            return ManagementProblem.None;
        }

        public ManagementProblem Hire(Applicant applicant)
        {
            if (_members.Count >= Capacity)
                return ManagementProblem.StationFull;
            if (Budget < HiringCost)
                return ManagementProblem.NotEnoughMoney;
            if (!_applicants.Remove(applicant))
                throw new ArgumentException("Diese Bewerbung liegt nicht vor.", nameof(applicant));

            _members.Add(new CrewMember($"unit.{NextMemberNumber++:00}", applicant.Name, null, applicant.HasBreathingApparatus));
            Book($"Einstellung {applicant.Name}", -HiringCost);
            return ManagementProblem.None;
        }

        /// <param name="squadId">null für Reserve.</param>
        public void Assign(CrewMember member, string squadId)
        {
            if (squadId != null && Squads.All(squad => squad.Id != squadId))
                throw new ArgumentException($"Unbekannter Trupp: {squadId}", nameof(squadId));
            member.SquadId = squadId;
        }

        /// <summary>Nächster sinnvoller Lehrgang: zuerst Atemschutz, danach Fortbildungen.</summary>
        public Course NextCourseOf(CrewMember member)
        {
            if (!member.HasBreathingApparatus)
                return Course.BreathingApparatus;
            return member.Level < CrewMember.MaxLevel ? Course.Advanced : Course.None;
        }

        public static int CostOf(Course course) => course switch
        {
            Course.BreathingApparatus => BreathingCourseCost,
            Course.Advanced => AdvancedCourseCost,
            _ => 0
        };

        public ManagementProblem StartCourse(CrewMember member)
        {
            Course course = NextCourseOf(member);
            if (member.Course != Course.None)
                return ManagementProblem.InCourse;
            if (course == Course.None)
                return ManagementProblem.AlreadyQualified;
            if (Budget < CostOf(course))
                return ManagementProblem.NotEnoughMoney;

            member.Course = course;
            member.CourseDaysLeft = course == Course.BreathingApparatus ? BreathingCourseDays : AdvancedCourseDays;
            Book($"Lehrgang {member.Name}", -CostOf(course));
            return ManagementProblem.None;
        }

        public static int RepairCostOf(VehicleRecord vehicle) =>
            (int)Math.Round((1 - vehicle.Condition) * 100) * RepairCostPerPercent;

        /// <summary>Darf das Konto überziehen, sonst käme eine Wache ohne Geld und Löschfahrzeug nie wieder in den Dienst.</summary>
        public ManagementProblem Repair(VehicleRecord vehicle)
        {
            int cost = RepairCostOf(vehicle);
            if (vehicle.IsInWorkshop)
                return ManagementProblem.InWorkshop;
            if (cost == 0)
                return ManagementProblem.NothingToRepair;

            vehicle.WorkshopDaysLeft = vehicle.Condition >= ConditionForQuickRepair ? 1 : 2;
            Book($"Werkstatt {vehicle.Vehicle.Type.Name}", -cost);
            return ManagementProblem.None;
        }

        /// <summary>Prüft, ob die Wache ausrücken kann. Ohne Löschfahrzeug gibt es kein Wasser.</summary>
        public ManagementProblem CheckReadiness()
        {
            if (!_vehicles.Any(v => v.IsDeployable && v.Vehicle.Type.TankLiters > 0))
                return ManagementProblem.EngineMissing;
            return _members.Count(m => m.IsDeployable) < Deployment.MinCrew
                ? ManagementProblem.TooFewCrew
                : ManagementProblem.None;
        }

        /// <summary>Stellt alle einsatzbereiten Kräfte und Fahrzeuge zusammen.</summary>
        public Deployment CreateDeployment()
        {
            ManagementProblem problem = CheckReadiness();
            if (problem != ManagementProblem.None)
                throw new InvalidOperationException($"Die Wache kann nicht ausrücken: {problem}");

            ulong seed = _random.NextUInt64();
            int shifts = IncidentCount / IncidentsPerLevel;
            ShiftConditions conditions = ShiftConditions.Create(shifts, seed);
            return new Deployment(
                _members.Where(m => m.IsDeployable).Select(m => m.ToFirefighter()).Concat(RescueService.Crew).Concat(PoliceService.Crew)
                    .Concat(VolunteerService.Crew).Concat(LeadersOnDuty()).Concat(CommandService.Crew).ToList(),
                _vehicles.Where(v => v.IsDeployable).Select(v => v.Vehicle).Concat(_stations.SelectMany(station => station.Reserve))
                    .Concat(RescueService.Station.Vehicles).Concat(PoliceService.Station.Vehicles)
                    .Concat(VolunteerService.Station.AllVehicles).Concat(CommandService.Station.Vehicles).ToList(),
                seed, ShiftPlan.Create(shifts, _stations.Count, LastScenarioId, seed, conditions), conditions);
        }

        /// <summary>Ein Gruppenführer fährt nur mit, wenn das Löschfahrzeug seiner Wache einsatzbereit ist.</summary>
        private IEnumerable<Firefighter> LeadersOnDuty() => _stations
            .Where(station => station.Leader != null && _vehicles.Any(v => v.IsDeployable && v.Vehicle.Type.TankLiters > 0 && station.Vehicles.Contains(v.Vehicle)))
            .Select(station => station.Leader);

        /// <summary>Verbucht einen beendeten Dienst und beendet den Tag. Bezahlt wird nach dem Durchschnitt aller Einsätze.</summary>
        /// <param name="vehicleDamage">Hitzeschäden je Fahrzeug, 0 bis 1.</param>
        /// <param name="usedVehicles">Ausgerückte Fahrzeuge, null für alle.</param>
        /// <returns>Meldungen für den Spieler.</returns>
        public IReadOnlyList<string> CompleteShift(
            IReadOnlyList<IncidentReport> reports, Deployment deployment,
            Func<string, double> vehicleDamage = null, IReadOnlyCollection<string> usedVehicles = null)
        {
            IncidentCount += reports.Count;
            LastScenarioId = deployment.Calls.Select(call => call.Scenario).LastOrDefault(scenario => !scenario.IsMedical)?.Id ?? LastScenarioId;
            int points = (int)Math.Round(reports.Average(report => report.Points));
            Book(reports.Count == 1 ? $"Einsatz mit {points} Punkten" : $"{reports.Count} Einsätze, im Schnitt {points} Punkte",
                IncidentBasePay + points * IncidentPayPerPoint + (reports.Count - 1) * PayPerExtraIncident);
            foreach (CrewMember member in _members.Where(m => deployment.Crew.Any(unit => unit.Id == m.Id)))
            {
                member.IncidentCount++;
                member.Strain(FatiguePerIncident);
            }

            foreach (VehicleRecord vehicle in _vehicles.Where(v => deployment.Vehicles.Contains(v.Vehicle)))
            {
                if (usedVehicles == null || usedVehicles.Contains(vehicle.Vehicle.Id))
                    vehicle.Wear(WearPerIncident);
                vehicle.Wear(vehicleDamage?.Invoke(vehicle.Vehicle.Id) ?? 0);
            }

            return EndDay();
        }

        /// <summary>Beendet den Tag: Lehrgänge, Werkstatt, Erholung und laufende Kosten.</summary>
        /// <returns>Meldungen für den Spieler.</returns>
        public IReadOnlyList<string> EndDay()
        {
            var news = new List<string>();
            foreach (CrewMember member in _members)
            {
                member.Rest(RestPerDay);
                if (member.Course != Course.None && --member.CourseDaysLeft == 0)
                    news.Add(FinishCourse(member));
            }

            foreach (VehicleRecord vehicle in _vehicles.Where(v => v.IsInWorkshop))
            {
                if (--vehicle.WorkshopDaysLeft > 0)
                    continue;
                vehicle.Condition = 1;
                news.Add($"{vehicle.Vehicle.Type.Name} ist repariert");
            }

            Book("Zuschuss, Gehälter und Fahrzeuge", DailyBalance);
            Day++;
            FillApplicants();
            return news;
        }

        private static string FinishCourse(CrewMember member)
        {
            Course course = member.Course;
            member.Course = Course.None;
            if (course == Course.BreathingApparatus)
            {
                member.HasBreathingApparatus = true;
                return $"{member.Name} darf jetzt unter Atemschutz arbeiten";
            }

            member.Level++;
            return $"{member.Name} hat Fortbildungsstufe {member.Level} erreicht";
        }

        private void FillApplicants()
        {
            while (_applicants.Count < ApplicantCount)
            {
                string name = $"{FirstNames[_random.NextInt(0, FirstNames.Length)]} {LastNames[_random.NextInt(0, LastNames.Length)]}";
                bool isKnown = _members.Any(m => m.Name == name) || _applicants.Any(a => a.Name == name);
                if (!isKnown)
                    _applicants.Add(new Applicant(name, _random.NextDouble() < 0.3));
            }
        }

        private void Book(string text, int amount)
        {
            Budget += amount;
            _ledger.Add(new LedgerEntry(Day, text, amount));
            if (_ledger.Count > MaxLedgerEntries)
                _ledger.RemoveAt(0);
        }
    }
}
