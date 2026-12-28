using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Application.Vehicles;
using FireCommand.Core;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Leitstelle, Rettungsdienst und ganze Dienste mit mehreren Einsätzen.</summary>
    public sealed class DispatchTests
    {
        private const double Step = 0.1;
        private const double SecondsPerWalk = 8;
        private const double MaxSeconds = 2400;

        private static readonly IncidentScenario Collapse = IncidentCatalog.Medical.Single(s => s.Id == "incident.medical-02");
        private static readonly IncidentScenario Fracture = IncidentCatalog.Medical.Single(s => s.Id == "incident.medical-01");

        private static readonly IncidentScenario Accident = IncidentCatalog.All.Single(s => s.Id == "incident.accident-01");

        private CityLayout _layout;
        private TestWorld _world;
        private RoadTraffic _traffic;
        private TrafficWatch _watch;
        private TacticalCommands _commands;
        private List<RefusalReason> _refusals;
        private double _seconds;
        private Dictionary<IncidentOperations, double> _closed;

        private ControlCenter Center => _commands.Center;

        [Test]
        public void Call_MustBeAnswered_ThenAdviceMatchesTheReport()
        {
            Begin(new PlannedCall(5, Collapse), new PlannedCall(10, IncidentCatalog.First));
            Assert.That(Center.Reported, Is.Empty);
            Run(6);
            IncidentOperations call = Center.Reported.Single();
            Assert.That(Center.IsAnswered(call), Is.False);
            Assert.That(IncidentGuide.NextStep(_commands), Is.EqualTo(GuideStep.AnswerCall));

            Center.Answer(call);
            Assert.That(IncidentGuide.NextStep(_commands), Is.EqualTo(GuideStep.DispatchVehicles));
            Assert.That(DispatchAdvice.For(Collapse, Center),
                Is.EquivalentTo(new[] { RescueService.Ambulance1.Id, RescueService.Doctor.Id, PoliceService.Patrol1.Id }));

            Run(5);
            IEnumerable<string> fire = DispatchAdvice.For(IncidentCatalog.First, Center);
            Assert.That(fire, Is.SupersetOf(new[] { StarterFleet.Engine.Id, StarterFleet.Ladder.Id }));
            Assert.That(fire.Count(), Is.EqualTo(4), "Dazu kommen eine Streife und ein Rettungswagen für die vermisste Person");
        }

        [Test]
        public void NextCall_WaitsUntilTheWorkloadAllowsIt()
        {
            Begin(new PlannedCall(1, IncidentCatalog.First), new PlannedCall(60, Fracture, canWait: true));
            Run(200);
            Assert.That(Center.Workload.Points, Is.GreaterThan(Workload.NormalLimit));
            Assert.That(Center.Reported.Count(), Is.EqualTo(1), "Während des Wohnungsbrands kommt nichts dazu");

            Center.Workload.Limit = 1000;
            Run(1);
            Assert.That(Center.Reported.Count(), Is.EqualTo(2), "Wer mehr aushält, bekommt den Notruf sofort");
        }

        [Test]
        public void HurtFirefighter_IsCarriedAway_AndDrivenToTheClinic()
        {
            Begin(new PlannedCall(1, IncidentCatalog.Technical.Single(s => s.HasGates)));
            Run(5);
            IncidentOperations fire = Center.Reported.Single();
            Center.Answer(fire);
            string engine = StarterFleet.Engine.Id;
            Center.Dispatch(new[] { engine }, fire);
            RunUntil(() => Center.MissionOf(engine) == VehicleMission.OnScene, 300);
            string[] squad = Center.MembersOf(engine).Where(id => Center.Roster[id].SquadId == "squad.attack").ToArray();
            _commands.Selection.Set(new[] { engine });
            _commands.Leave();
            Run(5);
            _commands.Selection.Set(squad);
            _commands.Explore();
            RunUntil(() => fire.Incident.IsExplored, 100);
            _commands.OpenGate();
            RunUntil(() => fire.Incident.Fire.Cells.Any(cell => !cell.HasLockedGate), 100);
            Patient hurt = fire.Incident.Patients.Single();
            Assert.That(squad, Does.Contain(hurt.UnitId).And.Contain(hurt.CarriedBy));
            Assert.That(Center.IsAway(hurt.UnitId), Is.True);
            _commands.Selection.Set(new[] { hurt.UnitId });
            _commands.AttackOutside();
            Assert.That(fire.TaskOf(hurt.UnitId), Is.Null, "Wer verletzt ist, bekommt keinen Auftrag mehr");
            Run(30);
            Assert.That(hurt.CarriedBy, Is.Null);

            FollowUntil(() => Center.IsOver, 6, MaxSeconds);
            Assert.That(hurt.State, Is.EqualTo(PatientState.Aboard).Or.EqualTo(PatientState.Delivered));
            RunUntil(() => _traffic.IsAtStation(engine) && hurt.State == PatientState.Delivered, 400);
            Assert.That(_traffic.IsAtStation(engine), Is.True, "Das Löschfahrzeug wartet nicht auf die verletzte Kraft");
        }

        private static IEnumerable<string> TechnicalIds => IncidentCatalog.Technical.Select(scenario => scenario.Id);

        [TestCaseSource(nameof(TechnicalIds))]
        public void TechnicalIncidents_RunFromTheCall_ToTheReport(string scenarioId)
        {
            Begin(new PlannedCall(1, IncidentCatalog.Technical.Single(s => s.Id == scenarioId)));
            FollowUntil(() => Center.IsOver, secondsToThink: 4, MaxSeconds);
            Incident incident = Center.All.Single().Incident;
            TestContext.Out.WriteLine($"BALANCE {scenarioId,-24} {incident.Report.Points,3} Punkte, {incident.Report.Seconds:0} s, {incident.Patients.Count} Patienten, "
                + $"{incident.Patients.Count(p => p.State == PatientState.Dead)} verstorben, Schaden {incident.Report.Damage:P0}");
            Assert.That(incident.Works.All(work => work.IsDone), Is.True);
            Assert.That(incident.Report.Points, Is.GreaterThanOrEqualTo(60));
            Assert.That(incident.Patients.Count(patient => patient.State == PatientState.Dead), Is.LessThanOrEqualTo(1));
        }

        private static ShiftConditions At(double hour) => new ShiftConditions(hour, WeatherKind.Clear, 0, CityEvent.None, 1);

        [Test]
        public void SecondAmbulance_ComesOnlyOnDuty()
        {
            string ambulance = RescueService.Ambulance2.Id;
            BeginAt(At(1), new PlannedCall(1, Fracture));
            Run(2);
            IncidentOperations call = Center.Reported.Single();
            Center.Answer(call);
            Center.Dispatch(new[] { ambulance }, call);
            Assert.That(_refusals, Is.EqualTo(new[] { RefusalReason.OffDuty }));
            Assert.That(DispatchAdvice.For(Fracture, Center), Has.No.Member(ambulance));

            BeginAt(At(12), new PlannedCall(1, Fracture));
            Assert.That(Center.IsFree(ambulance), Is.True);
        }

        [Test]
        public void AlarmLevel_CallsEveryone_UntilTheIncidentIsOver()
        {
            string ambulance = RescueService.Ambulance2.Id;
            var bus = IncidentCatalog.Technical.Single(s => s.Id == "incident.bus-01");
            BeginAt(At(20), new PlannedCall(1, bus), new PlannedCall(4, Fracture, canWait: true));
            Center.Workload.Limit = 10000;
            Run(2);
            Assert.That(Center.CanRaiseAlarmLevel, Is.False, "Vor Ort führt noch niemand");
            Center.RaiseAlarmLevel();
            Assert.That(Center.IsAlarmLevelRaised, Is.False);

            var notices = new List<IncidentNotice>();
            Center.Notified += (_, notice, _) => notices.Add(notice);
            IncidentOperations operations = Center.Reported.Single();
            FollowUntil(() => Center.CanRaiseAlarmLevel, secondsToThink: 4, 600);
            Center.RaiseAlarmLevel();
            Assert.That(Center.IsAlarmLevelRaised, Is.True);
            Assert.That(Center.Volunteers.IsFullAlarm, Is.True);
            Assert.That(Center.IsOnDuty(ambulance), Is.True);

            FollowUntil(() => operations.Incident.Phase == IncidentPhase.Closed && !Center.IsAlarmLevelRaised, secondsToThink: 4, MaxSeconds);
            Assert.That(Center.IsOnDuty(ambulance), Is.False, $"Uhrzeit {Center.Hour:0.0}, {_seconds:0} s");
            Assert.That(notices, Is.SupersetOf(new[] { IncidentNotice.AlarmLevelRaised, IncidentNotice.AlarmLevelLowered }));
        }

        [Test]
        public void HazmatCrew_IsCleanedBeforeItBoards()
        {
            Begin(new PlannedCall(1, IncidentCatalog.Technical.Single(s => s.Id == "incident.hazmat-01")));
            FollowUntil(() => Center.All.Single().Incident.Works[0].Progress > 0.2, secondsToThink: 4, 600);
            string unit = Center.Roster.Units.First(u => Center.Roster.IsContaminated(u.Id)).Id;
            string vehicle = Center.VehiclesAt(Center.Focused).First(v => Center.MembersOf(v.Id).Contains(unit)).Id;
            _commands.Selection.Set(new[] { unit });
            _commands.Cancel();
            _commands.Board(vehicle);
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.Contaminated));

            Run(16);
            Assert.That(Center.Roster.IsContaminated(unit), Is.False);
            _commands.Board(vehicle);
            RunUntil(() => _commands.Crew.VehicleOf(unit) == vehicle, 60);
        }

        [Test]
        public void UnclearCall_IsCorrectedByTheFirstVehicle()
        {
            IncidentScenario fire = IncidentCatalog.All.Single(s => s.Id == "incident.parking-01");
            var random = new SeededRandom(1);
            EmergencyCall call;
            do
                call = EmergencyCall.Of(fire, random);
            while (call.IsKeywordClear);
            Begin(new PlannedCall(1, fire, report: call));
            Run(2);
            IncidentOperations operations = Center.Reported.Single();
            var notices = new List<IncidentNotice>();
            operations.Notified += (notice, _) => notices.Add(notice);
            Center.Answer(operations);
            Center.Dispatch(new[] { StarterFleet.Engine.Id }, operations);
            Assert.That(operations.Incident.IsKindKnown, Is.False);
            RunUntil(() => operations.Incident.IsReached, 300);
            Assert.That(operations.Incident.IsKindKnown, Is.True);
            Assert.That(notices, Has.Member(IncidentNotice.CallCorrected));
        }

        [Test]
        public void Ambulance_TreatsAndTransports_ThenIsFreeAgain()
        {
            Begin(new PlannedCall(1, Fracture));
            Run(2);
            IncidentOperations call = Center.Reported.Single();
            Center.Answer(call);
            string ambulance = RescueService.Ambulance1.Id;
            Center.Dispatch(new[] { ambulance }, call);
            Assert.That(Center.IsFree(ambulance), Is.False);
            RunUntil(() => call.Incident.Patient.IsReadyForTransport, 200);

            _commands.Selection.Set(Center.MembersOf(ambulance));
            _commands.LoadPatient();
            RunUntil(() => call.Incident.Phase == IncidentPhase.Closed, 60);
            Assert.That(Center.PatientIn(ambulance), Is.Not.Null);
            Assert.That(call.Incident.Report.PersonRescued, Is.True);
            Assert.That(call.Incident.Report.Points, Is.GreaterThan(85));
            Assert.That(Center.IsFree(ambulance), Is.False, "Mit Patient an Bord kann er keinen neuen Einsatz fahren");

            RunUntil(() => Center.IsFree(ambulance), 200);
            Assert.That(call.Incident.Patient.State, Is.EqualTo(PatientState.Delivered));
            Assert.That(_traffic.IsAtStation(ambulance), Is.True);
        }

        [Test]
        public void NextIncident_GoesRound_ThroughAnsweredCalls()
        {
            Begin(new PlannedCall(1, Fracture), new PlannedCall(2, IncidentCatalog.First), new PlannedCall(3, Accident));
            Run(5);
            Assert.That(Center.FocusNext(), Is.Null, "Noch ist kein Notruf angenommen");
            IncidentOperations[] calls = Center.Reported.ToArray();
            Center.Answer(calls[0]);
            Center.Answer(calls[2]);
            Assert.That(Center.FocusNext(), Is.SameAs(calls[0]));
            Assert.That(Center.FocusNext(), Is.SameAs(calls[2]), "Der offene Notruf wird übersprungen");
            Assert.That(Center.Focused, Is.SameAs(calls[2]));
        }

        [Test]
        public void Witness_WaitsOnlyAtHomes_AndShortensTheExploration()
        {
            double SecondsToExplore(bool hasWitness)
            {
                Begin(new PlannedCall(1, IncidentCatalog.First));
                Run(2);
                IncidentOperations fire = Center.Reported.Single();
                fire.Incident.HasWitness = hasWitness;
                Center.Answer(fire);
                Center.Dispatch(new[] { StarterFleet.Engine.Id }, fire);
                RunUntil(() => Center.MissionOf(StarterFleet.Engine.Id) == VehicleMission.OnScene, 200);
                _commands.Selection.Set(new[] { StarterFleet.Engine.Id });
                _commands.Leave();
                Run(1);
                _commands.Selection.Set(Center.MembersOf(StarterFleet.Engine.Id).Where(id => Center.Roster[id].SquadId == "squad.attack"));
                _commands.Explore();
                RunUntil(() => fire.Tasks.Any(task => task.Kind == CrewTaskKind.Explore && task.Phase == CrewTaskPhase.Working), 400);
                Assert.That(fire.Incident.IsWitnessWaiting, Is.EqualTo(hasWitness));
                double started = _seconds;
                RunUntil(() => fire.Incident.IsExplored, 30);
                Assert.That(fire.Incident.IsWitnessWaiting, Is.False);
                return _seconds - started;
            }

            Assert.That(SecondsToExplore(true), Is.LessThan(SecondsToExplore(false) - 2));
            Assert.That(Fracture.CanHaveWitness, Is.False);
            Assert.That(Accident.CanHaveWitness, Is.False);
        }

        [Test]
        public void SeverePatient_NeedsDoctor_ForFullCare()
        {
            double Outcome(params string[] vehicles)
            {
                Begin(new PlannedCall(1, Collapse));
                Run(2);
                IncidentOperations call = Center.Reported.Single();
                Center.Dispatch(vehicles, call);
                RunUntil(() => IncidentGuide.NextStep(_commands) == GuideStep.AnswerCall, 5);
                Center.Answer(call);
                RunUntil(() => IncidentGuide.NextStep(_commands) == GuideStep.LoadPatient, 300);
                _commands.Selection.Set(Center.MembersOf(vehicles[0]));
                _commands.LoadPatient();
                RunUntil(() => call.Incident.Phase == IncidentPhase.Closed, 60);
                return call.Incident.Patient.Outcome;
            }

            double alone = Outcome(RescueService.Ambulance1.Id);
            double withDoctor = Outcome(RescueService.Ambulance1.Id, RescueService.Doctor.Id);
            Assert.That(withDoctor, Is.GreaterThan(alone + 0.1));
        }

        [Test]
        public void Police_CordonsOff_AndRescueWorksFaster()
        {
            double TimeToTreat(params string[] police)
            {
                Begin(new PlannedCall(1, Collapse));
                Run(2);
                IncidentOperations call = Center.Reported.Single();
                Center.Answer(call);
                Center.Dispatch(police, call);
                Run(100);
                Assert.That(call.Incident.IsCordoned, Is.EqualTo(police.Length > 0));
                Assert.That(call.Incident.HasOnlookers, Is.EqualTo(police.Length == 0));
                Center.Dispatch(new[] { RescueService.Ambulance1.Id, RescueService.Doctor.Id }, call);
                RunUntil(() => call.Incident.Patient.IsReadyForTransport, 400);
                return _seconds;
            }

            double alone = TimeToTreat();
            double withPolice = TimeToTreat(PoliceService.Patrol1.Id);
            Assert.That(withPolice, Is.LessThan(alone - 2));
        }

        [Test]
        public void PoliceAndOthers_KeepToTheirOwnTasks()
        {
            Begin(new PlannedCall(1, Collapse));
            Run(2);
            _commands.Selection.Set(new[] { "police.01", "police.02" });
            _commands.Treat();
            _commands.Explore();
            _commands.Selection.Set(StarterCrew.Members.Take(1).Select(unit => unit.Id));
            _commands.CordonOff();
            Assert.That(_refusals, Is.EqualTo(new[] { RefusalReason.NotMedicalCrew, RefusalReason.NotFireCrew, RefusalReason.NotPoliceCrew }));
        }

        [Test]
        public void EveryAdvisedVehicle_CanTurnOut()
        {
            foreach (IncidentScenario scenario in IncidentCatalog.All.Concat(IncidentCatalog.Technical).Concat(IncidentCatalog.Medical))
            {
                Begin(new PlannedCall(1, scenario));
                Run(2);
                IncidentOperations call = Center.Reported.Single();
                Center.Answer(call);
                IReadOnlyList<string> advice = DispatchAdvice.For(scenario, Center);
                Center.Dispatch(advice, call);
                Assert.That(advice.Where(id => Center.AssignmentOf(id) != call), Is.Empty, scenario.Id);
            }
        }

        [Test]
        public void ReserveVehicle_TakesTheLadderCrew_AndGivesItBack()
        {
            Begin(new PlannedCall(1, Accident), new PlannedCall(900, IncidentCatalog.First));
            Run(2);
            IncidentOperations call = Center.Reported.Single();
            Center.Answer(call);
            string truck = StarterFleet.RescueTruck.Id;
            string ladder = StarterFleet.Ladder.Id;
            string[] ladderCrew = Center.MembersOf(ladder).ToArray();
            Assert.That(Center.DonorOf(truck), Is.EqualTo(ladder));
            Assert.That(DispatchAdvice.For(Accident, Center), Is.SupersetOf(new[] { StarterFleet.Engine.Id, truck }));

            Center.Dispatch(new[] { truck }, call);
            Assert.That(Center.MembersOf(truck), Is.EquivalentTo(ladderCrew));
            Assert.That(Center.IsFree(ladder), Is.False, "Ohne Besatzung bleibt die Drehleiter stehen");
            Assert.That(Center.IsFree(StarterFleet.Tanker.Id), Is.True, "Vom HLF kann noch ein Trupp wechseln");
            RunUntil(() => Center.MissionOf(truck) == VehicleMission.OnScene, 200);

            Center.SendHome(new[] { truck });
            RunUntil(() => Center.MissionOf(truck) == VehicleMission.None, 300);
            Assert.That(Center.MembersOf(ladder), Is.EquivalentTo(ladderCrew));
            Assert.That(Center.IsFree(ladder), Is.True);
        }

        [Test]
        public void Dispatch_KeepsRegularCrews_BeforeMovingAnyoneToTheReserve()
        {
            Begin(new PlannedCall(1, Accident));
            Run(2);
            string[] all = { StarterFleet.RescueTruck.Id, StarterFleet.Ladder.Id, StarterFleet.Engine.Id };
            Center.Dispatch(all, Center.Reported.Single());
            Assert.That(all.Select(Center.MissionOf), Is.EqualTo(new[] { VehicleMission.None, VehicleMission.Turnout, VehicleMission.Turnout }));
            Assert.That(_refusals, Is.EqualTo(new[] { RefusalReason.NoCrew }));
        }

        [Test]
        public void RescueTruck_FreesTrappedPersonFaster()
        {
            double Free(params string[] vehicles)
            {
                Begin(new PlannedCall(1, Accident));
                Run(2);
                IncidentOperations call = Center.Reported.Single();
                Center.Answer(call);
                Center.Dispatch(vehicles, call);
                RunUntil(() => vehicles.All(id => Center.MissionOf(id) == VehicleMission.OnScene), 200);
                _commands.Selection.Set(vehicles.Take(1));
                _commands.Leave();
                string[] squad = StarterCrew.Members.Where(unit => unit.SquadId == StarterCrew.Members[0].SquadId).Select(unit => unit.Id).ToArray();
                _commands.Selection.Set(squad);
                _commands.Explore();
                RunUntil(() => call.Incident.IsExplored, 60);
                call.Incident.Secure();
                _commands.FreeTrapped();
                double start = 0;
                RunUntil(() =>
                {
                    if (start == 0 && Center.Roster.TaskOf(squad[0])?.Phase == CrewTaskPhase.Working)
                        start = _seconds;
                    return call.Incident.Casualty.State == CasualtyState.Rescued;
                }, 120);
                return _seconds - start;
            }

            double engine = Free(StarterFleet.Engine.Id);
            Assert.That(Free(StarterFleet.Engine.Id, StarterFleet.RescueTruck.Id), Is.LessThan(engine * 0.7));
        }

        [Test]
        public void SeveralInjured_AreAssessed_ThenTreatedAndTransportedByUrgency()
        {
            var scenario = new IncidentScenario
            {
                Id = "incident.test-many", Kind = IncidentKind.MedicalEmergency, SiteId = Collapse.SiteId, Place = "Test", InitialIntensity = 0,
                Injured = new[] { new Injury(false, 0.95), new Injury(true, 0.6), new Injury(false, 0.72) }
            };
            Begin(new PlannedCall(1, scenario));
            Run(2);
            IncidentOperations call = Center.Reported.Single();
            Center.Answer(call);
            string[] ambulances = { RescueService.Ambulance1.Id, RescueService.Ambulance2.Id };
            Assert.That(DispatchAdvice.For(scenario, Center), Is.SupersetOf(ambulances.Append(RescueService.Doctor.Id)));
            Assert.That(call.Incident.Patients.All(patient => patient.Category == null), Is.True);

            Center.Dispatch(ambulances.Append(RescueService.Doctor.Id), call);
            RunUntil(() => !call.NeedsTriage, 200);
            Patient minor = call.Incident.Patients[0], severe = call.Incident.Patients[1], serious = call.Incident.Patients[2];
            Assert.That(call.Incident.Patients.Select(patient => patient.Category),
                Is.EqualTo(new TriageCategory?[] { TriageCategory.Minor, TriageCategory.Immediate, TriageCategory.Delayed }));
            Assert.That(call.Incident.Patient, Is.SameAs(severe));

            RunUntil(() => serious.Care > 0, 60);
            Assert.That(call.Tasks.Any(task => task.Kind == CrewTaskKind.Treat && task.Patient == severe), Is.True, "Bei Rot ist schon jemand");
            RunUntil(() => call.Incident.Patients.All(patient => patient.Care >= 1), 300);

            _commands.Selection.Set(ambulances.SelectMany(Center.MembersOf));
            _commands.LoadPatient();
            RunUntil(() => ambulances.All(id => Center.PatientIn(id) != null), 100);
            Assert.That(call.Incident.Waiting, Is.EqualTo(new[] { minor }), "Rot und Gelb fahren zuerst");
            Assert.That(call.Incident.Phase, Is.EqualTo(IncidentPhase.Active));

            FollowUntil(() => call.Incident.Phase == IncidentPhase.Closed, 4, 900);
            Assert.That(call.Incident.Report.PeopleSaved, Is.EqualTo(3));
            Assert.That(call.Incident.Report.PersonRescued, Is.True);
        }

        [Test]
        public void WithoutHelp_SeverePatientDies()
        {
            Begin(new PlannedCall(1, Collapse));
            Run(700);
            IncidentReport report = Center.All[0].Incident.Report;
            Assert.That(report.PersonRescued, Is.False);
            Assert.That(report.Points, Is.LessThan(30));
            Assert.That(Center.IsOver, Is.True);
        }

        [Test]
        public void FireCrew_CannotTreat_AndMedicsCannotFightFire()
        {
            Begin(new PlannedCall(1, IncidentCatalog.First), new PlannedCall(2, Fracture));
            Run(3);
            Center.Focus(Center.All[0]);
            Center.Focused.AttackOutside(new[] { "medic.01", "medic.02" });
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.NotFireCrew));
            Center.Focus(Center.All[1]);
            Center.Focused.Treat(new[] { "unit.01", "unit.02" });
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.NotMedicalCrew));
        }

        [Test]
        public void AfterIncident_VehiclesReturn_WithEveryoneAboard_AndFullTank()
        {
            Begin(new PlannedCall(1, IncidentCatalog.All.Single(s => s.Id == "incident.parking-01")), new PlannedCall(1000, Fracture));
            Run(2);
            IncidentOperations call = Center.Reported.Single();
            Center.Answer(call);
            Center.Dispatch(new[] { StarterFleet.Engine.Id }, call);
            FollowUntil(() => call.Incident.Phase == IncidentPhase.Closed, 5, 400);
            Assert.That(Center.Water.LitersIn(StarterFleet.Engine.Id), Is.LessThan(2000));
            Assert.That(call.Incident.Report.Liters, Is.GreaterThan(0));

            RunUntil(() => _traffic.IsAtStation(StarterFleet.Engine.Id) && Center.MissionOf(StarterFleet.Engine.Id) == VehicleMission.None, 200);
            Assert.That(Center.Water.LitersIn(StarterFleet.Engine.Id), Is.EqualTo(2000));
            Assert.That(Center.IsFree(StarterFleet.Engine.Id), Is.True);
            Assert.That(_commands.Crew.CrewOf(StarterFleet.Engine.Id), Is.Empty);
        }

        [Test]
        public void ReturningEngine_CanBeRedirected()
        {
            Begin(new PlannedCall(1, Fracture), new PlannedCall(2, IncidentCatalog.All.Single(s => s.Id == "incident.parking-01")));
            Run(3);
            IncidentOperations fire = Center.All[1];
            string engine = StarterFleet.Engine.Id;
            Center.Dispatch(new[] { engine }, fire);
            RunUntil(() => _traffic.IsMoving(engine), 60);
            Center.SendHome(new[] { engine });
            Assert.That(Center.AssignmentOf(engine), Is.Null);
            Center.Dispatch(new[] { engine }, fire);
            RunUntil(() => Center.MissionOf(engine) == VehicleMission.OnScene, 120);
            Assert.That(_traffic.PoseOf(engine).Position.DistanceTo(fire.Incident.Entrance), Is.LessThan(WaterSupply.MaxHoseLength));
        }

        [Test]
        public void UnattendedFire_MakesRoofCollapse_AndBuildingOffLimits()
        {
            Begin(new PlannedCall(1, IncidentCatalog.First));
            Run(2);
            IncidentOperations fire = Center.All[0];
            RunUntil(() => fire.Incident.IsCollapseImminent, 1500);
            Assert.That(fire.Incident.Fire.HasCollapsed, Is.False);
            fire.Incident.Explore();
            fire.AttackInside(new[] { "unit.01", "unit.02" });
            Assert.That(_refusals.Last(), Is.EqualTo(RefusalReason.CollapseDanger));
            Run(50);
            Assert.That(fire.Incident.Fire.HasCollapsed, Is.True);
        }

        [Test]
        public void RoofHolds_WhenTheFireBelowIsOutInTime()
        {
            Begin(new PlannedCall(1, IncidentCatalog.First));
            Run(2);
            Incident incident = Center.All[0].Incident;
            RunUntil(() => incident.IsCollapseImminent, 1500);
            for (int second = 0; second < 90; second++)
            {
                foreach (FireCell cell in incident.Fire.Cells)
                {
                    incident.Fire.ApplyWater(cell, 200);
                    incident.Fire.Cool(cell, 1);
                }

                Run(1);
            }

            Assert.That(incident.Fire.HasCollapsed, Is.False);
            Assert.That(incident.IsUnsafe, Is.False, "Nach dem Löschen darf wieder jemand hinein");
        }

        [Test]
        public void Vehicle_TooCloseToFire_TakesDamage_UntilWrecked()
        {
            var traffic = new RoadTraffic(City.Create().Roads);
            traffic.Add(StarterFleet.Engine, "road.parking-02", 0);
            var heat = new HeatDamage(traffic);
            MapLocation site = City.Create().IncidentSites.Single(s => s.Id == "location.parking-02");
            IncidentScenario scenario = IncidentCatalog.All.Single(s => s.SiteId == site.Id);
            var incident = new Incident(scenario, new MapLocation(site.Id, new MapArea(new MapPoint(295, -52), 10, 2), site.RoadNodeId), new Core.SeededRandom(1));
            incident.RaiseAlarm();
            Assert.That(heat.Tick(incident, 1), Is.Empty);
            int warnings = 0;
            for (int i = 0; i < 600; i++)
                warnings += heat.Tick(incident, 1).Count;
            Assert.That(warnings, Is.EqualTo(1));
            Assert.That(heat.IsWrecked(StarterFleet.Engine.Id), Is.True);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(3)]
        [TestCase(5)]
        public void WholeShift_CanBeWon_ByFollowingTheHints(int shifts)
        {
            for (ulong seed = 1; seed <= 4; seed++)
            {
                Begin(ShiftPlan.Create(shifts, 1, shifts == 0 ? null : IncidentCatalog.First.Id, seed).ToArray());
                FollowUntil(() => Center.IsOver, 6, MaxSeconds);
                List<IncidentReport> reports = Center.All.Select(o => o.Incident.Report).ToList();
                TestContext.Out.WriteLine($"BALANCE Dienst {shifts}/{seed}: {_seconds:0} s, " + string.Join(", ", Center.All.Select(
                    o => $"{o.Incident.Scenario.Id.Substring(9)} {o.Incident.Report.Points} ({Center.All.ToList().IndexOf(o)}: {_closed[o]:0} s)")));
                Assert.That(reports.Average(r => r.Points), Is.GreaterThan(60));
                Assert.That(reports.Count(r => r.HadCasualty && !r.PersonRescued), Is.LessThanOrEqualTo(1));
                Assert.That(_watch.SecondsTouching, Is.LessThan(0.5), "Fahrzeuge fahren nicht ineinander: " + string.Join("; ", _watch.Findings));
                Assert.That(_watch.SecondsSliding, Is.LessThan(1), "Fahrzeuge fahren nicht quer: " + string.Join("; ", _watch.Findings));
            }
        }

        /// <summary>Wer wild durcheinander befiehlt, darf nichts kaputt machen: Danach führen die Hinweise trotzdem zum Ende.</summary>
        [TestCase(2UL)]
        [TestCase(3UL)]
        [TestCase(4UL)]
        [TestCase(5UL)]
        [TestCase(6UL)]
        [TestCase(7UL)]
        [TestCase(8UL)]
        [TestCase(9UL)]
        [TestCase(21UL)]
        [TestCase(44UL)]
        [TestCase(121UL)]
        public void RandomOrders_NeverLeaveADeadEnd(ulong seed)
        {
            Begin(ShiftPlan.Create(5, 1, null, seed).ToArray());
            OrderAtRandom(seed, 420);
            FollowUntil(() => Center.IsOver, 6, MaxSeconds);
            TestContext.Out.WriteLine($"BALANCE Durcheinander {seed}: {_seconds:0} s");
            Assert.That(_watch.SecondsTouching, Is.LessThan(0.5), string.Join("; ", _watch.Findings));
        }

        [TestCaseSource(nameof(TechnicalIds))]
        public void RandomOrders_AtTechnicalIncidents_NeverLeaveADeadEnd(string scenarioId)
        {
            Begin(new PlannedCall(1, IncidentCatalog.Technical.Single(s => s.Id == scenarioId)));
            OrderAtRandom(7, 240);
            FollowUntil(() => Center.IsOver, 6, MaxSeconds);
            Assert.That(_watch.SecondsTouching, Is.LessThan(0.5), string.Join("; ", _watch.Findings));
        }

        /// <summary>Patricks Kaufhaus: Das Dach ist eingestürzt, niemand darf hinein, überall sitzt noch Glut.</summary>
        [Test]
        public void CollapsedStore_CanStillBeFinished_FromOutside([Values(240, 420, 600)] double secondsLost)
        {
            var store = new IncidentScenario
            {
                Id = "incident.alarm-01", Kind = IncidentKind.AutomaticAlarm, SiteId = "location.store-01", Place = "Kaufhaus, Innenstadt",
                Floors = 3, Columns = 5, FireStart = (0, 2), InitialIntensity = 0.15, Works = new[] { WorkKind.ResetAlarm }
            };
            Begin(new PlannedCall(1, store));
            Run(secondsLost);
            Incident incident = Center.All.Single().Incident;
            var targets = new Dictionary<string, FireCell>();
            int jumps = 0;
            FollowUntil(() =>
            {
                foreach (CrewTask task in Center.All[0].Tasks.Where(task => task.Kind == CrewTaskKind.AttackOutside && task.IsSpraying))
                {
                    if (targets.TryGetValue(task.SquadId, out FireCell before) && before != task.Cell && before.Embers > 0 && before.State == task.Cell.State)
                        jumps++;
                    targets[task.SquadId] = task.Cell;
                }

                return incident.Phase == IncidentPhase.Closed;
            }, 4, MaxSeconds);
            Assert.That(incident.Fire.HasCollapsed, Is.True);
            Assert.That(incident.Report.Seconds, Is.LessThan(1400));
            Assert.That(jumps, Is.LessThan(5), "Ein Rohr bleibt an seinem Raum, statt zwischen allen hin und her zu springen");
        }

        /// <summary>Zwei Rettungswagen standen hier dicht an dicht nebeneinander und kamen nicht mehr aus der vollen Straße.</summary>
        [Test]
        public void CrowdedStreet_LetsTheAmbulancesOut()
        {
            Begin(new PlannedCall(1, IncidentCatalog.Technical.Single(s => s.Id == "incident.bus-01")));
            OrderAtRandom(44, 240);
            FollowUntil(() => Center.IsOver, 6, MaxSeconds);
            Assert.That(_watch.SecondsTouching, Is.LessThan(0.5), string.Join("; ", _watch.Findings));
        }

        private void OrderAtRandom(ulong seed, double seconds)
        {
            var random = new SeededRandom(seed);
            T Pick<T>(IReadOnlyList<T> items) => items[random.NextInt(0, items.Count)];
            var orders = new List<System.Action>
            {
                _commands.DriveToIncident, _commands.DriveCloser, _commands.ReturnToStation, _commands.Treat, _commands.Triage, _commands.LoadPatient,
                _commands.CordonOff, _commands.RecallAll, _commands.StartFireAttack, _commands.Explore, _commands.AttackOutside, _commands.AttackInside,
                _commands.RescueInside, _commands.Shield, _commands.RescueByLadder, _commands.RescueByCushion, _commands.OrderRetreat, _commands.AllowEntry,
                _commands.Ventilate, _commands.OpenGate, _commands.StandBy, _commands.QuickAttack, _commands.HelpSquad, _commands.MopUp, _commands.Secure, _commands.FreeTrapped,
                _commands.FreeAtOnce, _commands.RescueWithLadder, _commands.Leave, _commands.ToggleMonitor, _commands.FetchWater, _commands.ToggleLadder, _commands.ToggleLadderAttack,
                _commands.Cancel, _commands.Lead, _commands.Leave, _commands.Leave, Center.RaiseAlarmLevel, _commands.Work, _commands.Work,
                () => _commands.ToggleHydrant(Pick(_layout.Hydrants)),
                () => _commands.Board(Pick(_traffic.Vehicles.ToList()).Id),
                () => _commands.Move(Pick(_layout.IncidentSites).Area.Center)
            };
            var units = Center.Roster.Units.Select(u => u.Id).ToList();
            var vehicles = _traffic.Vehicles.Select(v => v.Id).ToList();
            for (double t = 0; t < seconds; t += Step)
            {
                Advance();
                if (t % 2 >= Step)
                    continue;

                foreach (IncidentOperations call in Center.Reported.Where(o => o.Incident.Phase == IncidentPhase.Active).ToList())
                {
                    Center.Answer(call);
                    if (random.NextInt(0, 5) == 0)
                        Center.Dispatch(Enumerable.Range(0, 3).Select(_ => Pick(vehicles)).Distinct().ToList(), call);
                    if (random.NextInt(0, 2) == 0)
                        Center.Focus(call);
                }

                switch (random.NextInt(0, 3))
                {
                    case 0:
                        _commands.Selection.Set(Enumerable.Range(0, 2).Select(_ => Pick(vehicles)).Distinct());
                        break;
                    case 1:
                        string squad = Pick(Center.Roster.Units.ToList()).SquadId;
                        _commands.Selection.Set(Center.Roster.Units.Where(u => u.SquadId == squad).Select(u => u.Id));
                        break;
                    default:
                        _commands.Selection.Set(Enumerable.Range(0, 3).Select(_ => Pick(units)).Distinct());
                        break;
                }

                Pick(orders)();
            }
        }

        private void Begin(params PlannedCall[] calls) => BeginAt(null, calls);

        private void BeginAt(ShiftConditions conditions, params PlannedCall[] calls)
        {
            _seconds = 0;
            _layout = City.Create();
            _world = new TestWorld();
            _traffic = new RoadTraffic(_layout.Roads);
            _watch = new TrafficWatch(_traffic);
            var vehicles = new[] { StarterFleet.Engine, StarterFleet.Ladder }.Concat(StationCatalog.Main.Reserve)
                .Concat(RescueService.Station.Vehicles).Concat(PoliceService.Station.Vehicles).ToList();
            List<Firefighter> units = StarterCrew.Members.Concat(RescueService.Crew).Concat(PoliceService.Crew).ToList();
            // Nur in ganzen Diensten mit Uhrzeit fährt der Gruppenführer mit.
            if (conditions != null)
                units.Add(StationCatalog.Main.Leader);
            foreach (Vehicle vehicle in vehicles)
            {
                (StationSite site, string bay) = StationCatalog.OfVehicle(vehicle.Id).PlaceOf(vehicle, _layout);
                _traffic.Add(vehicle, bay, site.BayHeading);
            }

            var feedback = new CommandFeedback();
            _refusals = new List<RefusalReason>();
            feedback.Refused += (_, reason) => _refusals.Add(reason);
            var crewOrders = new OrderService(_world);
            var vehicleOrders = new OrderService(_traffic);
            var crew = new CrewService(crewOrders, _traffic, _world, feedback);
            var ladders = new LadderService(_layout, _traffic, crew, feedback);
            var center = new ControlCenter(
                _layout, new Deployment(units, vehicles, 1, calls, conditions), crewOrders, vehicleOrders, _world, _traffic, crew, ladders, feedback);
            _closed = new Dictionary<IncidentOperations, double>();
            foreach (IncidentOperations operations in center.All)
                operations.Closed += () => _closed[operations] = _seconds;
            _commands = new TacticalCommands(
                new UnitSelection(units.Select(u => u.Id).Concat(vehicles.Select(v => v.Id))), crewOrders, vehicleOrders,
                _traffic, crew, ladders, center, feedback);
        }

        private void Advance()
        {
            if (_seconds % SecondsPerWalk < Step)
                _world.ArriveAll();
            _commands.Tick(Step);
            _watch.Tick(Step);
            _seconds += Step;
        }

        private void Run(double seconds)
        {
            for (double t = 0; t < seconds; t += Step)
                Advance();
        }

        private void RunUntil(System.Func<bool> condition, double maxSeconds)
        {
            for (double t = 0; t < maxSeconds && !condition(); t += Step)
                Advance();
            Assert.That(condition(), Is.True, $"Nach {maxSeconds} Sekunden nicht erfüllt.");
        }

        /// <summary>Spielt alle offenen Einsätze reihum nach den Hinweisen.</summary>
        private void FollowUntil(System.Func<bool> condition, double secondsToThink, double maxSeconds)
        {
            int next = 0;
            var steps = new List<string>();
            for (double t = 0; t < maxSeconds && !condition(); t += Step)
            {
                Advance();
                if (t % secondsToThink >= Step)
                    continue;

                List<IncidentOperations> open = Center.Reported.Where(o => o.Incident.Phase == IncidentPhase.Active).ToList();
                for (int i = 0; i < open.Count; i++)
                {
                    IncidentOperations operations = open[(next + i) % open.Count];
                    Center.Focus(operations);
                    if (!Follow(IncidentGuide.NextStep(_commands), operations))
                        continue;
                    steps.Add($"{t:0} {operations.Incident.Scenario.Id} {IncidentGuide.NextStep(_commands)}");
                    next += i + 1;
                    break;
                }
            }

            Assert.That(condition(), Is.True, () => string.Join("\n", steps.TakeLast(5)) + "\n" + string.Join(", ", _refusals.TakeLast(4)) + "\n"
                + $"offen: {Center.Focused.Incident.Scenario.Id}, Hinweis {IncidentGuide.NextStep(_commands)}\n" + string.Join("\n", _traffic.Vehicles.Select(StateOf)));
        }

        private string StateOf(Vehicle vehicle)
        {
            MapPoint at = _traffic.PoseOf(vehicle.Id).Position;
            return $"{vehicle.Id} {Center.MissionOf(vehicle.Id)} {Center.AssignmentOf(vehicle.Id)?.Incident.Scenario.Id} {at.X:0}/{at.Z:0}"
                + $"{(_traffic.IsMoving(vehicle.Id) ? " faehrt" : "")}{(Center.PatientIn(vehicle.Id) != null ? " Patient" : "")}, an Bord {_commands.Crew.CrewOf(vehicle.Id).Count}: "
                + string.Join(", ", Center.MembersOf(vehicle.Id).Select(
                    id => $"{id.Substring(id.IndexOf('.') + 1)}={_commands.Crew.VehicleOf(id)?.Substring(8) ?? (Center.Roster.TaskOf(id) is { } task ? $"{task.Kind}-{task.Phase}" : "frei")}"));
        }

        private bool Follow(GuideStep step, IncidentOperations operations)
        {
            string[] SquadOf(System.Func<string, bool> suits) => IncidentGuide.FreeSquads(_commands).Where(suits).Take(1)
                .SelectMany(id => Center.Roster.Units.Where(u => u.SquadId == id).Select(u => u.Id)).ToArray();
            bool HasApparatus(string squad) => Center.Roster.Units.Where(u => u.SquadId == squad).All(u => u.HasBreathingApparatus);
            string[] any = SquadOf(_ => true);
            string[] apparatus = SquadOf(HasApparatus);
            switch (step)
            {
                case GuideStep.AnswerCall:
                    Center.Answer(operations);
                    return true;
                case GuideStep.DispatchVehicles:
                case GuideStep.DispatchAmbulance:
                case GuideStep.CallBackup:
                    IReadOnlyList<string> advice = step == GuideStep.DispatchAmbulance
                        ? Center.FreeVehicles.Where(v => v.Type.CarriesPatients).Select(v => v.Id).Take(1).ToList()
                        : DispatchAdvice.For(operations.Incident.Scenario, Center);
                    Center.Dispatch(advice, operations);
                    return advice.Count > 0;
                case GuideStep.LoadPatient:
                    string ambulance = Center.VehiclesAt(operations).Where(v => v.Type.CarriesPatients)
                        .OrderBy(v => Center.MissionOf(v.Id) is VehicleMission.Turnout or VehicleMission.Driving).First().Id;
                    _commands.Selection.Set(Center.MembersOf(ambulance));
                    _commands.LoadPatient();
                    return true;
                case GuideStep.LeaveVehicle:
                    _commands.Selection.Set(Center.VehiclesAt(operations)
                        .Where(v => IncidentGuide.HasWaitingFireCrew(_commands, v) && IncidentGuide.IsAtIncident(_commands, v)).Select(v => v.Id));
                    _commands.Leave();
                    return true;
                case GuideStep.DriveToIncident:
                    _commands.Selection.Set(Center.VehiclesAt(operations).Where(v => IncidentGuide.HasWaitingFireCrew(_commands, v)).Select(v => v.Id));
                    _commands.DriveToIncident();
                    return true;
                case GuideStep.BoardCrew:
                    _commands.Selection.Set(any);
                    _commands.Board(Center.VehiclesAt(operations).Concat(_traffic.Vehicles).First(v => v.Type.TankLiters > 0).Id);
                    return true;
            }

            if (step == GuideStep.StartFireAttack)
            {
                _commands.Selection.Set(Center.VehiclesAt(operations).Where(v => v.Type.TankLiters > 0).Select(v => v.Id));
                _commands.StartFireAttack();
                return true;
            }

            string[] squad = step is GuideStep.RescuePerson ? apparatus : any;
            if (squad.Length == 0)
                return false;

            _commands.Selection.Set(squad);
            switch (step)
            {
                case GuideStep.Explore:
                    _commands.Explore();
                    return true;
                case GuideStep.SecureFuel:
                    _commands.Secure();
                    return true;
                case GuideStep.Work:
                    _commands.Work();
                    return true;
                case GuideStep.FreeTrapped:
                    _commands.FreeTrapped();
                    return true;
                case GuideStep.RescuePerson:
                    _commands.RescueInside();
                    return true;
                case GuideStep.RescueByWindow:
                    _commands.RescueByLadder();
                    return true;
                case GuideStep.ConnectHydrant:
                    _commands.ToggleHydrant(_layout.Hydrants.OrderBy(h => h.Position.DistanceTo(operations.Incident.Entrance)).First());
                    return true;
                case GuideStep.ExtinguishFire:
                case GuideStep.ReinforceAttack:
                    _commands.AttackOutside();
                    return true;
                case GuideStep.Ventilate:
                    _commands.Ventilate();
                    return true;
                case GuideStep.MopUp:
                    _commands.MopUp();
                    return true;
                default:
                    return false;
            }
        }
    }
}
