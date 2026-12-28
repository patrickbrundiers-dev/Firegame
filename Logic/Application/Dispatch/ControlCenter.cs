using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Units;
using FireCommand.Application.Vehicles;
using FireCommand.Core;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Dispatch
{
    /// <summary>Was ein Fahrzeug gerade auf Anweisung der Leitstelle tut.</summary>
    public enum VehicleMission
    {
        /// <summary>Frei oder vom Spieler von Hand geführt.</summary>
        None,
        /// <summary>Die Besatzung sitzt auf, dann geht es los.</summary>
        Turnout,
        Driving,
        /// <summary>Am Einsatzort. Der Rettungsdienst versorgt Patienten hier selbstständig.</summary>
        OnScene,
        /// <summary>Tanklöschfahrzeug im Pendelverkehr zwischen Hydrant und Einsatzort.</summary>
        Shuttle,
        /// <summary>Abbauen, aufsitzen und zurück zur Wache oder mit Patient in die Klinik.</summary>
        Returning
    }

    /// <summary>
    /// Leitstelle eines Dienstes: nimmt Notrufe an, alarmiert Fahrzeuge und behält alle Einsatzorte im Blick.
    /// An- und Rückfahrt laufen selbstständig, die Arbeit am Einsatzort führt der Spieler.
    /// </summary>
    public sealed partial class ControlCenter
    {
        private const double SecondsBetweenAttempts = 3;
        private const double SiteRadius = 80;
        private const double FarFromPlace = 20;

        /// <summary>So lange dürfen Rettungsdienst und Polizei nach einem Befehl von Hand untätig sein, dann arbeiten sie selbst weiter.</summary>
        private const double SecondsUntilSelfReliant = 20;

        /// <summary>Weiter entfernt fährt ein untätiges Fahrzeug zuerst an die Einsatzstelle heran.</summary>
        private const double MaxDistanceToWork = 160;

        /// <summary>Länger soll niemand warten, wenn alle Fahrzeuge zurück sind und nichts zu tun ist.</summary>
        private const double MaxQuietSeconds = 20;

        private readonly List<IncidentOperations> _operations = new List<IncidentOperations>();
        private readonly HashSet<IncidentOperations> _answered = new HashSet<IncidentOperations>();
        private readonly Dictionary<string, Assignment> _assignments = new Dictionary<string, Assignment>();
        private readonly Dictionary<string, Patient> _aboard = new Dictionary<string, Patient>();

        /// <summary>Einsätze, deren Notruf warten kann, bis die Leitstelle Luft hat.</summary>
        private readonly HashSet<Incident> _canWait = new HashSet<Incident>();
        private readonly HashSet<string> _used = new HashSet<string>();
        private const double AirSupplyRadius = 60;

        /// <summary>Eigene Zufallsfolgen, damit neue Regeln die Einsätze eines Dienstes nicht verändern.</summary>
        private const ulong SeedOfClinic = 0x4B4C494E494BUL;
        private const ulong SeedOfWitnesses = 0x5A455547454EUL;
        private const double ChanceOfWitness = 0.6;

        private readonly RoadGraph _roads;
        private readonly IReadOnlyList<Hydrant> _hydrants;
        private readonly Dictionary<IncidentOperations, ScenePlan> _plans = new Dictionary<IncidentOperations, ScenePlan>();

        /// <summary>Fahrzeug, mit dem eine Einsatzkraft gerade fährt oder fahren soll.</summary>
        private readonly Dictionary<string, string> _homeVehicle;

        /// <summary>Fahrzeug, zu dem sie laut Einteilung der Wache gehört.</summary>
        private readonly Dictionary<string, string> _regularVehicle;
        private readonly OrderService _crewOrders;
        private readonly OrderService _vehicleOrders;
        private readonly RoadTraffic _traffic;
        private readonly CrewService _crew;
        private readonly LadderService _ladders;
        private readonly CommandFeedback _feedback;

        /// <param name="crewOrders">Aufträge an Personen.</param>
        /// <param name="vehicleOrders">Fahraufträge.</param>
        public ControlCenter(
            CityLayout layout, Deployment deployment, OrderService crewOrders, OrderService vehicleOrders, ICrewPlacement placement,
            RoadTraffic traffic, CrewService crew, LadderService ladders, CommandFeedback feedback)
        {
            _crewOrders = crewOrders;
            _vehicleOrders = vehicleOrders;
            _traffic = traffic;
            _roads = layout.Roads;
            _hydrants = layout.Hydrants;
            _traffic.HasPriority = IsOnEmergencyRun;
            _crew = crew;
            _ladders = ladders;
            _feedback = feedback;
            _crew.IsContaminated = id => Roster.IsContaminated(id);
            Conditions = deployment.Conditions;
            Weather = Conditions.CreateWeather();
            Roster = new CrewRoster(deployment.Crew);
            Water = new WaterSupply(traffic);
            Heat = new HeatDamage(traffic);
            Volunteers = new VolunteerTurnout(layout, deployment.Crew, traffic, crewOrders, placement, deployment.Seed)
            {
                IsNeeded = id => _traffic.IsAtStation(_homeVehicle[id])
            };
            _leaders = new HashSet<string>(deployment.Crew.Where(unit => unit.IsLeader).Select(unit => unit.Id));
            _homeVehicle = AssignHomeVehicles(deployment);
            _regularVehicle = new Dictionary<string, string>(_homeVehicle);
            crew.Changed += OnCrewChanged;
            foreach (Vehicle vehicle in deployment.Vehicles)
                _assignments.Add(vehicle.Id, new Assignment());

            bool withRescueService = deployment.Vehicles.Any(vehicle => vehicle.Type.CarriesPatients);
            ulong seed = deployment.Seed;
            EmergencyRoom = new EmergencyRoom(new SeededRandom(seed ^ SeedOfClinic));
            EmergencyRoom.Full += id => Notified?.Invoke(Focused, IncidentNotice.ClinicFull, id);
            EmergencyRoom.CleaningStarted += id => Notified?.Invoke(Focused, IncidentNotice.AmbulanceCleaning, id);
            var witnesses = new SeededRandom(seed ^ SeedOfWitnesses);
            foreach (PlannedCall call in deployment.Calls)
            {
                MapLocation site = layout.IncidentSites.Single(s => s.Id == call.Scenario.SiteId);
                var incident = new Incident(call.Scenario, site, new SeededRandom(seed++), call.StartsAt, withRescueService, call.Report);
                foreach (Building building in layout.Buildings.Where(building => building.Id != site.BuildingId))
                    incident.Surroundings.Add(site.Area, new Exposure(building.Id, ExposureKind.House, building.Area));
                incident.HasWitness = call.ViaControlCenter && call.Scenario.CanHaveWitness && witnesses.NextDouble() < ChanceOfWitness;
                if (call.CanWait)
                    _canWait.Add(incident);
                var operations = new IncidentOperations(
                    incident, Roster, Water, crewOrders, placement, traffic, crew, ladders, feedback)
                {
                    CanTakePatient = id => !_aboard.ContainsKey(id),
                    Hydrants = layout.Hydrants
                };
                operations.IsLeaderAtHand = () => LeadersAt(operations).Any();
                operations.Notified += (notice, id) => Notified?.Invoke(operations, notice, id);
                operations.WorkCompleted += kind => WorkCompleted?.Invoke(operations, kind);
                operations.Closed += () => OnClosed(operations);
                operations.PatientLoaded += OnPatientLoaded;
                if (!call.ViaControlCenter)
                    _answered.Add(operations);
                HasCalls |= call.ViaControlCenter;
                _operations.Add(operations);
            }

            Focused = _operations[0];
            _ladders.IsOnFire = buildingId => _operations.Any(o => o.Incident.Site.BuildingId == buildingId && o.Incident.Phase == IncidentPhase.Active);
            if (HasCalls)
                Life = new StationLife(layout, deployment, crewOrders, traffic, crew, placement, without: new[] { VolunteerService.Station.Id });
        }

        /// <summary>Meldung von einem Einsatzort, dazu der betroffene Trupp oder das Fahrzeug.</summary>
        public event Action<IncidentOperations, IncidentNotice, string> Notified;

        /// <summary>Ein Arbeitsschritt der technischen Hilfe ist erledigt.</summary>
        public event Action<IncidentOperations, WorkKind> WorkCompleted;

        /// <summary>Anzeige und Befehle beziehen sich ab jetzt auf einen anderen Einsatz.</summary>
        public event Action FocusChanged;

        public Workload Workload { get; } = new Workload();
        public CrewRoster Roster { get; }
        public WaterSupply Water { get; }
        public HeatDamage Heat { get; }
        public EmergencyRoom EmergencyRoom { get; }

        /// <summary>Freiwillige, die erst nach dem Alarm zum Gerätehaus kommen.</summary>
        public VolunteerTurnout Volunteers { get; }

        /// <summary>Notrufe laufen über die Leitstelle. Ohne sie rückt der Spieler wie in einem Einzeleinsatz selbst aus.</summary>
        public bool HasCalls { get; }

        /// <summary>Personal in den Wachen, null in einem Einzeleinsatz.</summary>
        public StationLife Life { get; }

        /// <summary>Alle Einsätze des Dienstes, auch noch nicht gemeldete.</summary>
        public IReadOnlyList<IncidentOperations> All => _operations;

        /// <summary>Gemeldete Einsätze, der älteste zuerst.</summary>
        public IEnumerable<IncidentOperations> Reported => _operations.Where(o => o.Incident.Phase != IncidentPhase.Waiting);

        /// <summary>Einsatz, auf den sich Befehle ohne eigenes Ziel beziehen.</summary>
        public IncidentOperations Focused { get; private set; }

        public bool IsOver => _operations.All(o => o.Incident.Phase == IncidentPhase.Closed);

        /// <summary>Fahrzeuge, die in diesem Dienst ausgerückt sind.</summary>
        public IReadOnlyCollection<string> UsedVehicles => _used;

        public IEnumerable<Vehicle> FreeVehicles => _traffic.Vehicles.Where(vehicle => IsFree(vehicle.Id));

        public void Focus(IncidentOperations operations)
        {
            if (operations == Focused)
                return;

            Focused = operations;
            FocusChanged?.Invoke();
        }

        public bool IsAnswered(IncidentOperations operations) => _answered.Contains(operations);

        /// <summary>Wechselt zum nächsten angenommenen Einsatz, der noch läuft.</summary>
        /// <returns>Der jetzt betrachtete Einsatz oder null, wenn keiner läuft.</returns>
        public IncidentOperations FocusNext()
        {
            List<IncidentOperations> running = Active.Where(IsAnswered).ToList();
            if (running.Count == 0)
                return null;

            IncidentOperations next = running[(running.IndexOf(Focused) + 1) % running.Count];
            Focus(next);
            return next;
        }

        public void Answer(IncidentOperations operations)
        {
            if (operations.Incident.Phase == IncidentPhase.Waiting)
                throw new InvalidOperationException("Dieser Notruf ist noch nicht eingegangen.");
            _answered.Add(operations);
            Focus(operations);
        }

        /// <summary>Einsatz, dem das Fahrzeug zugeteilt ist, sonst null.</summary>
        public IncidentOperations AssignmentOf(string vehicleId) => _assignments[vehicleId].Operations;

        public VehicleMission MissionOf(string vehicleId) => _assignments[vehicleId].Mission;

        public Patient PatientIn(string vehicleId) => _aboard.TryGetValue(vehicleId, out Patient patient) ? patient : null;

        /// <summary>Ohne laufenden Einsatz, ohne Patient und fahrbereit, auch auf der Rückfahrt.</summary>
        public bool IsFree(string vehicleId)
        {
            Assignment assignment = _assignments[vehicleId];
            return IsOnDuty(vehicleId) && !_aboard.ContainsKey(vehicleId) && !Heat.IsWrecked(vehicleId) && !EmergencyRoom.IsCleaning(vehicleId) && (IsManned(vehicleId) || SquadFor(vehicleId).Count > 0)
                && (assignment.Operations == null || assignment.Mission == VehicleMission.Returning);
        }

        /// <summary>Reicht das Personal, wenn diese freien Fahrzeuge gemeinsam ausrücken? Mehrere Reservefahrzeuge können auf denselben Trupp warten.</summary>
        public bool CanCrewTogether(IEnumerable<string> vehicleIds)
        {
            List<string> all = vehicleIds.ToList();
            var taken = new HashSet<string>();
            foreach (string id in all.Where(id => !IsManned(id)))
            {
                List<string> squad = SquadFor(id, unitId => taken.Contains(unitId) || all.Contains(_homeVehicle[unitId]));
                if (squad.Count == 0)
                    return false;
                taken.UnionWith(squad);
            }

            return true;
        }

        /// <summary>Fahrzeug, dessen Trupp beim Ausrücken herüberwechselt. null, wenn eine Besatzung da ist oder niemand wechseln kann.</summary>
        public string DonorOf(string vehicleId) =>
            IsManned(vehicleId) ? null : SquadFor(vehicleId).Select(unitId => _homeVehicle[unitId]).FirstOrDefault();

        public double DistanceTo(string vehicleId, IncidentScenario scenario) =>
            _traffic.PoseOf(vehicleId).Position.DistanceTo(_operations.First(o => o.Incident.Scenario == scenario).Incident.Entrance);

        /// <summary>Besatzung eines Fahrzeugs: wer drin sitzt, damit gekommen ist oder von der Wache dafür eingeteilt ist.</summary>
        public IEnumerable<string> MembersOf(string vehicleId) =>
            _homeVehicle.Where(entry => entry.Value == vehicleId).Select(entry => entry.Key);

        /// <summary>Ein Gruppenführer allein ist keine Besatzung, er braucht mindestens einen Trupp.</summary>
        private bool IsManned(string vehicleId) => MembersOf(vehicleId).Any(id => Roster[id].Role != CrewRole.GroupLeader);

        /// <summary>Einsatz, für den eine Einsatzkraft mit ihrem Fahrzeug eingeteilt ist, sonst null.</summary>
        public IncidentOperations AssignmentOfUnit(string unitId) =>
            _homeVehicle.TryGetValue(unitId, out string vehicleId) ? AssignmentOf(vehicleId) : null;

        /// <summary>Fahrzeuge, die für den Einsatz eingeteilt sind.</summary>
        public IEnumerable<Vehicle> VehiclesAt(IncidentOperations operations) =>
            _traffic.Vehicles.Where(vehicle => AssignmentOf(vehicle.Id) == operations);

        /// <summary>Alarmiert Fahrzeuge zu einem Einsatz. Sie rücken aus, sobald die Besatzung aufgesessen ist.</summary>
        public void Dispatch(IEnumerable<string> vehicleIds, IncidentOperations operations)
        {
            // Wer eine eigene Besatzung hat, behält sie. Erst danach wechseln Trupps auf die Reserve.
            foreach (string id in vehicleIds.OrderByDescending(IsManned).ToList())
            {
                if (_aboard.ContainsKey(id))
                    _feedback.Refuse(id, RefusalReason.PatientAboard);
                else if (!IsOnDuty(id))
                    _feedback.Refuse(id, RefusalReason.OffDuty);
                else if (Heat.IsWrecked(id))
                    _feedback.Refuse(id, RefusalReason.VehicleWrecked);
                else if (!IsManned(id) && !Man(id))
                    _feedback.Refuse(id, RefusalReason.NoCrew);
                else if (!IsFree(id))
                    _feedback.Refuse(id, RefusalReason.VehicleBusy);
                else
                {
                    ReturnLead(MembersOf(id));
                    _assignments[id].Begin(VehicleMission.Turnout, operations);
                    if (VolunteerService.Owns(id) && _traffic.IsAtStation(id))
                        Volunteers.Alarm(id, MembersOf(id));
                }
            }
        }

        /// <summary>Lässt Besatzungen abbauen, aufsitzen und zur Wache zurückfahren.</summary>
        public void SendHome(IEnumerable<string> vehicleIds)
        {
            foreach (string id in vehicleIds)
            {
                ReleaseCrew(id);
                _assignments[id].Begin(VehicleMission.Returning, null);
            }
        }

        /// <summary>Der Spieler führt diese Einheiten ab jetzt von Hand.</summary>
        internal void TakeOver(IEnumerable<string> ids)
        {
            foreach (string id in ids)
            {
                if (_leaders.Contains(id))
                    _ledByPlayer.Add(id);
                string vehicleId = _assignments.ContainsKey(id) ? id : _homeVehicle.TryGetValue(id, out string home) ? home : null;
                bool isPassenger = vehicleId != id && _crew.VehicleOf(id) != null;
                if (vehicleId == null || isPassenger || _aboard.ContainsKey(vehicleId))
                    continue;

                Assignment assignment = _assignments[vehicleId];
                if (assignment.Mission != VehicleMission.None)
                    assignment.Begin(VehicleMission.None, assignment.Operations);
            }
        }

        /// <summary>Ordnet ein von Hand geschicktes Fahrzeug dem Einsatz zu.</summary>
        internal void Assign(string vehicleId, IncidentOperations operations)
        {
            _used.Add(vehicleId);
            ReturnLead(MembersOf(vehicleId));
            _assignments[vehicleId].Begin(VehicleMission.None, operations);
        }

        /// <summary>Fährt das Fahrzeug mit Sondersignal?</summary>
        public bool IsOnEmergencyRun(string vehicleId)
        {
            if (!_traffic.IsMoving(vehicleId))
                return false;
            if (_aboard.TryGetValue(vehicleId, out Patient patient))
                return patient.IsSevere;
            if (!_assignments.TryGetValue(vehicleId, out Assignment assignment))
                return false;
            return assignment.Mission != VehicleMission.Returning && (assignment.Operations ?? Focused).Incident.Phase == IncidentPhase.Active;
        }

        public void Tick(double seconds)
        {
            SkipQuietTime();
            TickConditions(seconds);
            Water.Tick(seconds);
            EmergencyRoom.Tick(seconds);
            Volunteers.Tick(seconds);
            Workload.Tick(_operations, _assignments.Count(entry => entry.Value.Mission != VehicleMission.None), seconds);
            foreach (IncidentOperations operations in _operations)
            {
                bool wasWaiting = operations.Incident.Phase == IncidentPhase.Waiting;
                if (wasWaiting && _canWait.Contains(operations.Incident) && operations.Incident.SecondsToAlarm <= seconds && (IsAlarmLevelRaised || !Workload.AllowsCall))
                    continue;

                operations.Tick(seconds);
                if (wasWaiting && operations.Incident.Phase == IncidentPhase.Active)
                    Workload.OnCall();
                if (wasWaiting && operations.Incident.Phase == IncidentPhase.Active && Focused.Incident.Phase != IncidentPhase.Active)
                    Focus(operations);
                foreach (string vehicleId in Heat.Tick(operations.Incident, seconds))
                    Notified?.Invoke(operations, IncidentNotice.VehicleTooClose, vehicleId);
            }

            Roster.Breathe(seconds, HasAirSupply);
            Life?.Tick(seconds);
            foreach ((string id, Assignment assignment) in _assignments)
                Advance(id, assignment, seconds);
            LeadOnScene(seconds);
        }

        /// <summary>Zieht die nächsten Notrufe vor, sobald wieder alle auf der Wache sind.</summary>
        private void SkipQuietTime()
        {
            if (!HasCalls || _operations.Any(o => o.Incident.Phase == IncidentPhase.Active)
                || _operations.All(o => o.Incident.Phase == IncidentPhase.Closed)
                || _assignments.Any(entry => entry.Value.Mission != VehicleMission.None || !_traffic.IsAtStation(entry.Key)))
                return;

            List<Incident> waiting = _operations.Select(o => o.Incident).Where(i => i.Phase == IncidentPhase.Waiting).ToList();
            double quiet = waiting.Min(incident => incident.SecondsToAlarm) - MaxQuietSeconds;
            if (quiet > 0)
            {
                waiting.ForEach(incident => incident.Tick(quiet));
                _shiftSeconds += quiet;
            }
        }

        private void Advance(string id, Assignment assignment, double seconds)
        {
            assignment.SecondsToNextAttempt -= seconds;
            if (assignment.Mission == VehicleMission.None)
                CarryOnAlone(id, assignment, seconds);
            if (assignment.Mission == VehicleMission.None || assignment.SecondsToNextAttempt > 0)
                return;

            assignment.SecondsToNextAttempt = SecondsBetweenAttempts;
            switch (assignment.Mission)
            {
                case VehicleMission.Turnout:
                    if (IsReadyToDrive(id))
                    {
                        _used.Add(id);
                        _vehicleOrders.Move(new[] { id }, StopFor(id, assignment.Operations));
                        assignment.Mission = VehicleMission.Driving;
                        Volunteers.Release(MembersOf(id).Where(unitId => _crew.VehicleOf(unitId) == null).ToList());
                    }

                    break;
                case VehicleMission.Driving:
                    OrderStatus? status = _vehicleOrders.LatestOrderOf(id)?.Status;
                    if (status == OrderStatus.Completed)
                    {
                        assignment.Mission = VehicleMission.OnScene;
                        assignment.Operations.Reach();
                    }
                    else if (status == OrderStatus.Cancelled)
                        // Der Spieler hat angehalten und bestimmt ab jetzt selbst, wo das Fahrzeug steht.
                        assignment.Mission = VehicleMission.OnScene;
                    else if (status == OrderStatus.Failed)
                        assignment.Mission = VehicleMission.Turnout;
                    break;
                case VehicleMission.OnScene:
                    if (_traffic.VehicleOf(id).Type.IsMedical)
                        CareForPatient(id, assignment.Operations);
                    else if (_traffic.VehicleOf(id).Type.IsPolice)
                        CordonOff(id, assignment.Operations);
                    else if (_traffic.VehicleOf(id).Type.IsTanker)
                        SupplyWater(id, assignment);
                    break;
                case VehicleMission.Shuttle:
                    Shuttle(id, assignment);
                    break;
                case VehicleMission.Returning:
                    Return(id, assignment);
                    break;
            }
        }

        /// <summary>Hat der Spieler Rettungsdienst oder Streife von Hand geführt und dann vergessen, arbeiten sie von selbst weiter.</summary>
        private void CarryOnAlone(string id, Assignment assignment, double seconds)
        {
            Vehicle vehicle = _traffic.VehicleOf(id);
            IncidentOperations operations = assignment.Operations;
            bool hasWork = operations?.Incident.Phase == IncidentPhase.Active
                && (vehicle.Type.IsMedical ? operations.IsPatientHere : vehicle.Type.IsPolice && !operations.Incident.IsCordoned);
            bool isIdle = hasWork && !_traffic.IsMoving(id) && !_crew.IsBoarding(id)
                && MembersOf(id).All(unitId => Roster.TaskOf(unitId) == null && _crewOrders.LatestOrderOf(unitId)?.IsFinished != false);
            assignment.IdleSeconds = isIdle ? assignment.IdleSeconds + seconds : 0;
            if (assignment.IdleSeconds < SecondsUntilSelfReliant)
                return;

            bool isNear = _traffic.PoseOf(id).Position.DistanceTo(operations.Incident.Entrance) < MaxDistanceToWork;
            assignment.Begin(isNear ? VehicleMission.OnScene : VehicleMission.Turnout, operations);
        }

        private void CareForPatient(string vehicleId, IncidentOperations operations)
        {
            if (!operations.IsPatientHere)
                return;

            if (_crew.CrewOf(vehicleId).Count > 0)
            {
                _crew.Leave(vehicleId);
                return;
            }

            List<string> idle = MembersOf(vehicleId).Where(id => _crew.VehicleOf(id) == null && Roster.TaskOf(id) == null).ToList();
            if (idle.Count == 0)
                return;

            // Der erste Trupp sichtet alle, bevor die Behandlung beginnt.
            if (operations.NeedsTriage && !operations.Tasks.Any(task => task.Kind == CrewTaskKind.Triage))
                operations.Triage(idle);
            else if (!operations.NeedsTriage && operations.PatientToTreat(idle) != null)
                operations.Treat(idle);
        }

        /// <summary>Die Streife sperrt von sich aus ab, danach wartet sie auf Befehle.</summary>
        private void CordonOff(string vehicleId, IncidentOperations operations)
        {
            if (operations.Incident.Phase != IncidentPhase.Active || operations.Incident.IsCordoned)
                return;

            if (_crew.CrewOf(vehicleId).Count > 0)
            {
                _crew.Leave(vehicleId);
                return;
            }

            List<string> idle = MembersOf(vehicleId).Where(id => _crew.VehicleOf(id) == null && Roster.TaskOf(id) == null).ToList();
            if (idle.Count > 0)
                operations.CordonOff(idle);
        }

        /// <summary>
        /// Trupp, der ein unbesetztes Fahrzeug übernehmen kann: zuerst seine eigene Besatzung, wenn sie gerade einem
        /// anderen Fahrzeug zugeteilt ist. Auf die Reserve wechseln auch andere Trupps der Wache, zuerst der von der
        /// Drehleiter, dann einer von einem Fahrzeug mit mehreren Trupps.
        /// </summary>
        /// <param name="isTaken">Wer schon anders verplant ist, null für niemanden.</param>
        private List<string> SquadFor(string vehicleId, Func<string, bool> isTaken = null)
        {
            Vehicle vehicle = _traffic.VehicleOf(vehicleId);
            StationProfile station = StationCatalog.OfVehicle(vehicleId);
            return _homeVehicle.Where(entry => !Roster[entry.Key].IsLeader).GroupBy(entry => Roster[entry.Key].SquadId)
                .Where(squad => squad.Count() <= vehicle.Type.Seats && squad.All(entry => entry.Value == squad.First().Value))
                .Select(squad => (Donor: squad.First().Value, Units: squad.Select(entry => entry.Key).ToList()))
                .Where(squad => squad.Donor != vehicleId && station.AllVehicles.Any(v => v.Id == squad.Donor) && CanSwitch(squad.Donor, squad.Units))
                .Where(squad => isTaken == null || !squad.Units.Any(isTaken))
                .Where(squad => station.Reserve.Contains(vehicle) || squad.Units.All(id => _regularVehicle[id] == vehicleId))
                .OrderByDescending(squad => squad.Units.All(id => _regularVehicle[id] == vehicleId))
                .ThenByDescending(squad => _traffic.VehicleOf(squad.Donor).Type.HasLadder)
                .ThenByDescending(squad => MembersOf(squad.Donor).Count())
                .Select(squad => squad.Units).FirstOrDefault() ?? new List<string>();
        }

        private bool CanSwitch(string donor, List<string> unitIds) =>
            _assignments[donor].Mission == VehicleMission.None && _traffic.IsAtStation(donor) && !_traffic.IsMoving(donor)
            && unitIds.All(id => _crew.VehicleOf(id) == null && Roster.TaskOf(id) == null);

        private bool Man(string vehicleId)
        {
            List<string> squad = SquadFor(vehicleId);
            foreach (string unitId in squad)
                _homeVehicle[unitId] = vehicleId;
            return squad.Count > 0;
        }

        /// <summary>Wer von Hand in ein anderes Fahrzeug geschickt wird, gehört bis zur Rückkehr zu dessen Besatzung.</summary>
        private void OnCrewChanged(string unitId)
        {
            if (!(_crew.VehicleOf(unitId) is { } vehicleId))
                return;
            _homeVehicle[unitId] = vehicleId;
            Roster.PutAwayOf(unitId);
        }

        /// <summary>Steht am selben Einsatzort ein besetzter Gerätewagen Atemschutz?</summary>
        private bool HasAirSupply(string unitId)
        {
            IncidentOperations operations = AssignmentOfUnit(unitId);
            return operations != null && _traffic.Vehicles.Any(vehicle => vehicle.Type.CarriesAirSupply && AssignmentOf(vehicle.Id) == operations
                && !_traffic.IsMoving(vehicle.Id) && _traffic.PoseOf(vehicle.Id).Position.DistanceTo(operations.Incident.Entrance) < AirSupplyRadius);
        }

        private void Return(string id, Assignment assignment)
        {
            if (assignment.IsHeadingHome && _vehicleOrders.LatestOrderOf(id)?.IsFinished == false)
                return;

            assignment.IsHeadingHome = false;
            if (_traffic.IsAtStation(id))
            {
                if (_aboard.TryGetValue(id, out Patient patient))
                {
                    if (!EmergencyRoom.HandOver(id, patient))
                        return;
                    _aboard.Remove(id);
                    patient.Deliver();
                }

                if (_crew.CrewOf(id).Count > 0)
                    _crew.Leave(id);
                List<string> members = MembersOf(id).ToList();
                Volunteers.Release(members);
                foreach (string unitId in members)
                {
                    StandDown(unitId);
                    _homeVehicle[unitId] = _regularVehicle.TryGetValue(unitId, out string regular) ? regular : id;
                }

                Water.Refill(id);
                assignment.Begin(VehicleMission.None, null);
            }
            else if (IsReadyToDrive(id))
            {
                _vehicleOrders.Move(new[] { id }, _traffic.HomeOf(id));
                assignment.IsHeadingHome = true;
            }
        }

        /// <summary>Wer noch in der Wache ist, muss nicht mehr ausrücken.</summary>
        internal void StandDown(string unitId)
        {
            if (Life?.IsInside(unitId) != true)
                return;
            _crew.CallOff(unitId);
            Life.StandDown(new[] { unitId });
        }

        /// <summary>Steht für Befehle nicht bereit: als Freiwillige noch nicht im Dienst oder verletzt auf dem Weg in die Klinik.</summary>
        public bool IsAway(string unitId) => Volunteers.IsAway(unitId) || Roster.IsHurt(unitId);

        /// <summary>Holt fehlende Kräfte an Bord und macht das Fahrzeug fahrbereit.</summary>
        private bool IsReadyToDrive(string vehicleId)
        {
            if (Heat.IsWrecked(vehicleId))
                return false;

            List<string> missing = MembersOf(vehicleId).Where(id => _crew.VehicleOf(id) == null && !IsAway(id)).ToList();
            if (missing.Count > 0 && _traffic.IsMoving(vehicleId))
                return false;
            // Wer mit Gefahrstoff gearbeitet hat, steigt erst nach der Dekontamination ein.
            if (missing.Any(Roster.IsContaminated))
            {
                ReleaseCrew(missing);
                return false;
            }

            if (missing.Count > 0)
            {
                MakeRoom(vehicleId);
                List<string> idle = ReleaseCrew(missing).Where(id => _crewOrders.LatestOrderOf(id)?.IsFinished != false).ToList();
                if (idle.Count > 0)
                    _crew.Board(idle, vehicleId);
                return false;
            }

            if (_traffic.IsAtStation(vehicleId)
                && Volunteers.MustWait(vehicleId, MembersOf(vehicleId).Where(id => !Roster.IsHurt(id)).ToList(), _crew.CrewOf(vehicleId).Count, SecondsBetweenAttempts))
                return false;

            foreach (IncidentOperations operations in All)
                operations.StopLadderAttack(vehicleId);
            Water.PackUp(vehicleId);
            LadderState ladder = _ladders.StateOf(vehicleId);
            if (ladder == LadderState.Raised || ladder == LadderState.Raising)
                _ladders.Toggle(vehicleId);
            return ladder == LadderState.Stowed && !Water.HasHoses(vehicleId) && _crew.CrewOf(vehicleId).Count > 0;
        }

        /// <summary>Sitzen Gäste auf den Plätzen der eigenen Besatzung, steigen sie aus und gehören wieder zu ihrem Fahrzeug.</summary>
        private void MakeRoom(string vehicleId)
        {
            List<string> members = MembersOf(vehicleId).ToList();
            int surplus = members.Count - _traffic.VehicleOf(vehicleId).Type.Seats;
            if (surplus <= 0)
                return;

            int place = 0;
            foreach (string guest in members.Where(id => _regularVehicle.TryGetValue(id, out string regular) && regular != vehicleId).Take(surplus))
            {
                _crew.LeaveAlone(guest, place++);
                _homeVehicle[guest] = _regularVehicle[guest];
            }
        }

        private void ReleaseCrew(string vehicleId) =>
            ReleaseCrew(MembersOf(vehicleId).Where(id => _crew.VehicleOf(id) == null && !IsAway(id)).ToList());

        /// <summary>Beendet nur wirklich laufende Aufträge, damit der Weg zum Fahrzeug nicht abbricht.</summary>
        private List<string> ReleaseCrew(List<string> unitIds) => Focused.Release(unitIds);

        private void OnClosed(IncidentOperations operations)
        {
            MapPoint entrance = operations.Incident.Entrance;
            List<string> returning = _assignments
                .Where(entry => entry.Value.Operations == operations
                    || (entry.Value.Operations == null && !_traffic.IsAtStation(entry.Key)
                        && _traffic.PoseOf(entry.Key).Position.DistanceTo(entrance) < SiteRadius))
                .Where(entry => entry.Value.Mission != VehicleMission.Returning)
                .Select(entry => entry.Key).ToList();
            foreach (Vehicle vehicle in _traffic.Vehicles)
            {
                if (returning.Contains(vehicle.Id) || _traffic.PoseOf(vehicle.Id).Position.DistanceTo(entrance) < SiteRadius)
                    Water.PackUp(vehicle.Id);
            }

            if (HasCalls)
                SendHome(returning);

            IncidentOperations next = Reported.FirstOrDefault(o => o.Incident.Phase == IncidentPhase.Active);
            if (Focused == operations && next != null)
                Focus(next);
        }

        private void OnPatientLoaded(string vehicleId, Patient patient)
        {
            _aboard.Add(vehicleId, patient);
            _used.Add(vehicleId);
            _assignments[vehicleId].Begin(VehicleMission.Returning, null);
        }

        /// <summary>Vorgesehener Halteplatz dieses Fahrzeugs an der Einsatzstelle.</summary>
        public MapPoint StopFor(string vehicleId, IncidentOperations operations)
        {
            Incident incident = operations.Incident;
            if (!_plans.TryGetValue(operations, out ScenePlan plan))
            {
                VehiclePose pose = _traffic.PoseOf(vehicleId);
                IReadOnlyList<RoadLeg> way = _roads.FindPath(
                    _roads.NearestTo(pose.Position), _roads.NearestTo(_traffic.PositionOfNode(incident.Site.RoadNodeId), skipDriveways: true), pose.HeadingDegrees, 0);
                plan = new ScenePlan(incident, _roads, way.Count > 0 ? way[way.Count - 1].HeadingDegrees : pose.HeadingDegrees);
                _plans.Add(operations, plan);
            }

            // Wer abgezogen wurde oder noch auf der Wache steht, hält keinen Platz mehr frei.
            plan.Release(_assignments.Where(entry => entry.Value.WasSent && entry.Key != vehicleId && (entry.Value.Operations != operations
                || entry.Value.Mission == VehicleMission.None && _traffic.IsAtStation(entry.Key))).Select(entry => entry.Key));
            MapPoint near = plan.PlaceFor(_traffic.VehicleOf(vehicleId));
            MapPoint node = _traffic.PositionOfNode(incident.Site.RoadNodeId);
            if (!_traffic.CanReach(vehicleId, near))
                return node;

            // Ist der vorgesehene Platz zugestellt, zählt nur noch, wo man der Einsatzstelle am nächsten kommt.
            if (!(_traffic.StopNear(vehicleId, near) is MapPoint stop) || stop.DistanceTo(near) < FarFromPlace || stop.DistanceTo(node) < SiteRadius)
                return near;
            return _traffic.StopNear(vehicleId, node) is MapPoint other && other.DistanceTo(node) < stop.DistanceTo(node) ? node : near;
        }

        /// <summary>
        /// Verteilt die Trupps einer Wache auf ihre Fahrzeuge: der letzte auf die Drehleiter, die übrigen auf das
        /// Löschfahrzeug. Fehlt ein Fahrzeug, rücken seine Leute mit dem anderen aus, soweit Platz ist.
        /// </summary>
        private static Dictionary<string, string> AssignHomeVehicles(Deployment deployment)
        {
            var home = new Dictionary<string, string>();
            foreach (var crew in deployment.Crew.GroupBy(unit => StationCatalog.OfSquad(unit.SquadId)))
            {
                List<Vehicle> vehicles = deployment.Vehicles.Where(crew.Key.Vehicles.Contains).ToList();
                foreach (var squad in crew.GroupBy(unit => unit.SquadId))
                {
                    Vehicle preferred = PreferredVehicle(crew.Key, vehicles, squad.Key);
                    foreach (Firefighter unit in squad)
                    {
                        Vehicle place = new[] { preferred }.Concat(vehicles).FirstOrDefault(
                            vehicle => vehicle != null && home.Values.Count(id => id == vehicle.Id) < vehicle.Type.Seats);
                        if (place != null)
                            home[unit.Id] = place.Id;
                    }
                }
            }

            return home;
        }

        private static Vehicle PreferredVehicle(StationProfile station, List<Vehicle> vehicles, string squadId)
        {
            int squad = station.Squads.ToList().FindIndex(s => s.Id == squadId);
            if (station == VolunteerService.Station)
                return vehicles.Find(vehicle => vehicle == VolunteerService.VehicleOf(squadId));
            if (!StationCatalog.All.Contains(station))
                return vehicles.Find(vehicle => vehicle == station.Vehicles[squad]);
            bool isLast = squad == station.Squads.Count - 1;
            return vehicles.Find(vehicle => vehicle.Type.HasLadder == (isLast && station.Vehicles.Any(v => v.Type.HasLadder)));
        }

        private sealed class Assignment
        {
            public VehicleMission Mission { get; set; }
            public IncidentOperations Operations { get; private set; }

            /// <summary>War in diesem Dienst schon einmal eingeteilt.</summary>
            public bool WasSent { get; private set; }
            public double SecondsToNextAttempt { get; set; }

            /// <summary>Abschnitt des Pendelverkehrs.</summary>
            public ShuttleStep Step { get; set; }

            /// <summary>So lange steht ein von Hand geführtes Fahrzeug schon ohne Arbeit da.</summary>
            public double IdleSeconds { get; set; }

            /// <summary>Die Fahrt zur Wache ist schon beauftragt.</summary>
            public bool IsHeadingHome { get; set; }

            public void Begin(VehicleMission mission, IncidentOperations operations)
            {
                Mission = mission;
                Operations = operations;
                WasSent |= operations != null;
                IsHeadingHome = false;
                Step = ShuttleStep.GettingReady;
                SecondsToNextAttempt = 0;
                IdleSeconds = 0;
            }
        }
    }
}
