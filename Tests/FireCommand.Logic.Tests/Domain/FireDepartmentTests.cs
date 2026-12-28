using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using NUnit.Framework;

namespace FireCommand.Domain.Tests
{
    public sealed class FireDepartmentTests
    {
        /// <summary>Wer oft schlecht abschneidet und alles warten lässt, kommt nur langsam voran, geht aber nicht pleite.</summary>
        [TestCase(20, false)]
        [TestCase(60, true)]
        [TestCase(90, true)]
        public void Economy_CarriesEveryPlayer(int points, bool canExpand)
        {
            FireDepartment department = FireDepartment.CreateNew(3);
            var report = new IncidentReport(points >= 50, points == 90 ? 0.1 : points == 60 ? 0.4 : 0.45, points == 90 ? 0 : 3, points == 20 ? 700 : 600, 0);
            int lowest = int.MaxValue;
            int? expansionDay = null;
            while (department.Day <= 40)
            {
                foreach (VehicleRecord vehicle in department.Vehicles.Where(v => v.Condition < 0.5))
                    department.Repair(vehicle);
                if (department.CheckReadiness() == ManagementProblem.None)
                    department.CompleteShift(new[] { report }, department.CreateDeployment());
                else
                    department.EndDay();
                lowest = System.Math.Min(lowest, department.Budget);
                if (department.Budget >= StationCatalog.East.Price)
                    expansionDay ??= department.Day;
            }

            TestContext.Out.WriteLine($"WIRTSCHAFT {report.Points} Punkte: niedrigster Stand {lowest}, nach 40 Tagen {department.Budget}, "
                + $"{department.IncidentCount} Einsätze, zweite Wache ab Tag {expansionDay}");
            Assert.That(lowest, Is.GreaterThan(0));
            Assert.That(expansionDay != null, Is.EqualTo(canExpand));
        }

        private static readonly IncidentReport GoodReport = new IncidentReport(true, 0, 0, 200, 500);

        private FireDepartment _department;

        [SetUp]
        public void SetUp() => _department = FireDepartment.CreateNew(1);

        [Test]
        public void NewDepartment_CanRespondWithEveryone()
        {
            Deployment deployment = _department.CreateDeployment();
            Assert.That(deployment.Crew.Count(unit => unit.IsFireService && !VolunteerService.Includes(unit.Id)), Is.EqualTo(6));
            Assert.That(deployment.Vehicles.Where(v => v.Type.IsFireService && !v.Type.IsCommand && !VolunteerService.Owns(v.Id) && !StationCatalog.Main.Reserve.Contains(v)), Is.EqualTo(new[] { StarterFleet.Engine, StarterFleet.Ladder }));
            Assert.That(deployment.Vehicles.Count(v => v.Type.CarriesPatients), Is.EqualTo(2), "Der Rettungsdienst ist immer dabei");
        }

        [Test]
        public void Course_CostsMoneyAndTime_ThenQualifies()
        {
            CrewMember member = Member("unit.05");
            Assert.That(_department.StartCourse(member), Is.EqualTo(ManagementProblem.None));
            Assert.That(_department.Budget, Is.EqualTo(FireDepartment.StartBudget - FireDepartment.BreathingCourseCost));
            Assert.That(_department.StartCourse(member), Is.EqualTo(ManagementProblem.InCourse));
            Assert.That(_department.CreateDeployment().Crew.Select(u => u.Id), Does.Not.Contain("unit.05"));

            Assert.That(_department.EndDay(), Is.Empty);
            Assert.That(_department.EndDay(), Has.Count.EqualTo(1));
            Assert.That(member.HasBreathingApparatus, Is.True);
            Assert.That(member.IsDeployable, Is.True);
        }

        [Test]
        public void AdvancedCourses_EndAtHighestLevel()
        {
            CrewMember member = Member("unit.01");
            for (int i = 0; i < CrewMember.MaxLevel; i++)
            {
                Assert.That(_department.StartCourse(member), Is.EqualTo(ManagementProblem.None));
                _department.EndDay();
            }

            Assert.That(member.ToFirefighter().Level, Is.EqualTo(CrewMember.MaxLevel));
            Assert.That(_department.StartCourse(member), Is.EqualTo(ManagementProblem.AlreadyQualified));
        }

        [Test]
        public void Incident_Pays_TiresCrew_AndWearsVehicles()
        {
            Deployment deployment = _department.CreateDeployment();
            _department.CompleteShift(new[] { GoodReport }, deployment);

            int pay = FireDepartment.IncidentBasePay + 100 * FireDepartment.IncidentPayPerPoint;
            Assert.That(_department.Budget, Is.EqualTo(FireDepartment.StartBudget + pay + _department.DailyBalance));
            Assert.That(_department.Day, Is.EqualTo(2));
            Assert.That(Member("unit.01").Fatigue, Is.GreaterThan(0));
            Assert.That(_department.Vehicles.All(v => v.Condition < 1), Is.True);
        }

        [Test]
        public void ConstantDuty_ExhaustsCrew_AndRestHelps()
        {
            int incidents = 0;
            while (_department.CheckReadiness() == ManagementProblem.None && incidents < 20)
            {
                _department.CompleteShift(new[] { GoodReport }, _department.CreateDeployment());
                incidents++;
            }

            Assert.That(incidents, Is.InRange(2, 5));
            Assert.That(_department.CheckReadiness(), Is.EqualTo(ManagementProblem.TooFewCrew));
            _department.EndDay();
            Assert.That(_department.CheckReadiness(), Is.EqualTo(ManagementProblem.None));
        }

        [Test]
        public void Reserve_StaysHome()
        {
            _department.Assign(Member("unit.06"), null);
            Assert.That(_department.CreateDeployment().Crew.Select(u => u.Id), Does.Not.Contain("unit.06"));
            Assert.Throws<ArgumentException>(() => _department.Assign(Member("unit.06"), "squad.unknown"));
        }

        [Test]
        public void Repair_KeepsVehicleInWorkshop_AndRestoresIt()
        {
            VehicleRecord engine = _department.Vehicles[0];
            Assert.That(_department.Repair(engine), Is.EqualTo(ManagementProblem.NothingToRepair));
            _department.CompleteShift(new[] { GoodReport }, _department.CreateDeployment());

            Assert.That(_department.Repair(engine), Is.EqualTo(ManagementProblem.None));
            Assert.That(_department.CheckReadiness(), Is.EqualTo(ManagementProblem.EngineMissing));
            Assert.Throws<InvalidOperationException>(() => _department.CreateDeployment());

            _department.EndDay();
            Assert.That(engine.Condition, Is.EqualTo(1));
            Assert.That(_department.CheckReadiness(), Is.EqualTo(ManagementProblem.None));
        }

        [Test]
        public void MissingLadder_DoesNotStopResponse()
        {
            _department.CompleteShift(new[] { GoodReport }, _department.CreateDeployment());
            _department.Repair(_department.Vehicles[1]);
            Assert.That(_department.CreateDeployment().Vehicles.Where(v => v.Type.IsFireService && !v.Type.IsCommand && !VolunteerService.Owns(v.Id) && !StationCatalog.Main.Reserve.Contains(v)), Is.EqualTo(new[] { StarterFleet.Engine }));
        }

        [Test]
        public void Hiring_StopsAtCapacity_AndWithoutMoney()
        {
            for (int i = _department.Members.Count; i < _department.Capacity; i++)
            {
                Assert.That(_department.Hire(_department.Applicants[0]), Is.EqualTo(ManagementProblem.None));
                _department.EndDay();
            }

            Assert.That(_department.Hire(_department.Applicants[0]), Is.EqualTo(ManagementProblem.StationFull));
            Assert.That(_department.Members.Select(m => m.Id), Is.Unique);
            Assert.That(_department.Members.Last().SquadId, Is.Null);
        }

        [Test]
        public void EmptyBudget_RefusesSpending_ButAllowsRepair()
        {
            Deployment deployment = _department.CreateDeployment();
            _department.CompleteShift(new[] { GoodReport }, deployment);
            while (_department.Budget >= FireDepartment.HiringCost)
            {
                CrewMember next = _department.Members.FirstOrDefault(m => _department.StartCourse(m) == ManagementProblem.None);
                if (next == null)
                    _department.EndDay();
                Assert.That(_department.Day, Is.LessThan(100));
                if (_department.Members.All(m => _department.NextCourseOf(m) == Course.None))
                    Assert.Fail("Alle Lehrgänge abgeschlossen, bevor das Geld ausging.");
            }

            Assert.That(_department.Hire(_department.Applicants[0]), Is.EqualTo(ManagementProblem.NotEnoughMoney));
            Assert.That(_department.Repair(_department.Vehicles[0]), Is.EqualTo(ManagementProblem.None));
        }

        [Test]
        public void SecondStation_CostsMoney_AndBringsVehicleSquadsAndPlaces()
        {
            Assert.That(_department.OpenStation(StationCatalog.East), Is.EqualTo(ManagementProblem.NotEnoughMoney));
            Assert.Throws<ArgumentException>(() => _department.Assign(Member("unit.01"), "squad.east-attack"));
            while (_department.Budget < StationCatalog.East.Price)
                RespondOrRest();

            int budget = _department.Budget;
            int capacity = _department.Capacity;
            Assert.That(_department.OpenStation(StationCatalog.East), Is.EqualTo(ManagementProblem.None));
            Assert.That(_department.Budget, Is.EqualTo(budget - StationCatalog.East.Price));
            Assert.That(_department.OpenStation(StationCatalog.East), Is.EqualTo(ManagementProblem.StationAlreadyOpen));
            Assert.That(_department.Capacity, Is.GreaterThan(capacity));

            _department.Assign(Member("unit.01"), "squad.east-attack");
            Deployment deployment = _department.CreateDeployment();
            Assert.That(deployment.Vehicles, Does.Contain(StarterFleet.EastEngine));
        }

        [Test]
        public void Incidents_StartWithApartmentFire_ThenNeverRepeatDirectly_AndCoverAllKinds()
        {
            IncidentScenario last = FirstFireOf(_department.CreateDeployment());
            Assert.That(last, Is.SameAs(IncidentCatalog.First));
            var kinds = new HashSet<IncidentKind>();
            for (int i = 0; i < 200; i++)
            {
                _department.CompleteShift(new[] { GoodReport }, new Deployment(new Firefighter[0], new Vehicle[0], 1, last));
                Deployment deployment = _department.CreateDeployment();
                Assert.That(FirstFireOf(deployment).Id, Is.Not.EqualTo(last.Id));
                last = FirstFireOf(deployment);
                kinds.UnionWith(deployment.Calls.Select(call => call.Scenario.Kind));
            }

            Assert.That(kinds, Is.EquivalentTo(Enum.GetValues<IncidentKind>()));
        }

        [Test]
        public void Report_WithoutCasualty_CountsDamageMore()
        {
            var clean = new IncidentReport(false, 0, 0, 200, 500, hadCasualty: false);
            Assert.That(clean.Points, Is.EqualTo(100));
            Assert.That(new IncidentReport(false, 0.5, 0, 200, 500, hadCasualty: false).Points, Is.EqualTo(25));
        }

        private static IncidentScenario FirstFireOf(Deployment deployment) => deployment.Calls.First(call => !call.Scenario.IsMedical).Scenario;

        private void RespondOrRest()
        {
            if (_department.CheckReadiness() == ManagementProblem.None)
                _department.CompleteShift(new[] { GoodReport }, _department.CreateDeployment());
            else
                _department.EndDay();
            foreach (VehicleRecord vehicle in _department.Vehicles.Where(v => v.Condition < 0.5))
                _department.Repair(vehicle);
        }

        private CrewMember Member(string id) => _department.Members.Single(m => m.Id == id);
    }
}
