using System;
using System.Linq;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Vehicles;
using NUnit.Framework;

namespace FireCommand.Domain.Tests
{
    public sealed class FireDepartmentTests
    {
        private static readonly IncidentReport GoodReport = new IncidentReport(true, 0, 0, 200, 500);

        private FireDepartment _department;

        [SetUp]
        public void SetUp() => _department = FireDepartment.CreateNew(1);

        [Test]
        public void NewDepartment_CanRespondWithEveryone()
        {
            Deployment deployment = _department.CreateDeployment();
            Assert.That(deployment.Crew.Count, Is.EqualTo(6));
            Assert.That(deployment.Vehicles, Is.EqualTo(new[] { StarterFleet.Engine, StarterFleet.Ladder }));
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
            _department.CompleteIncident(GoodReport, deployment);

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
                _department.CompleteIncident(GoodReport, _department.CreateDeployment());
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
            _department.CompleteIncident(GoodReport, _department.CreateDeployment());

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
            _department.CompleteIncident(GoodReport, _department.CreateDeployment());
            _department.Repair(_department.Vehicles[1]);
            Assert.That(_department.CreateDeployment().Vehicles, Is.EqualTo(new[] { StarterFleet.Engine }));
        }

        [Test]
        public void Hiring_StopsAtCapacity_AndWithoutMoney()
        {
            for (int i = _department.Members.Count; i < FireDepartment.MaxMembers; i++)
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
            _department.CompleteIncident(GoodReport, deployment);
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

        private CrewMember Member(string id) => _department.Members.Single(m => m.Id == id);
    }
}
