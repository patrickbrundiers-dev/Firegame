using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Orders;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Units;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    public enum IncidentNotice
    {
        Alarm,
        PersonLocated,
        NobodyInDanger,
        SiteSecured,
        FuelIgnited,
        HydrantConnected,
        TankEmpty,
        RetreatLowAir,
        RetreatHeat,
        PersonRescued,
        PersonLost,
        FireOut,
        /// <summary>Tragende Teile sind ausgebrannt, alle müssen heraus.</summary>
        CollapseImminent,
        RoofCollapsed,
        PatientTreated,
        /// <summary>Mehr geht ohne Notarzt nicht.</summary>
        DoctorNeeded,
        PatientLoaded,
        PatientDied,
        VehicleTooClose
    }

    /// <summary>
    /// Führt die Aufträge der Trupps am Einsatzort schrittweise aus. Trupps wechseln ihren Auftrag nie
    /// von sich aus, sie ziehen sich nur bei Lebensgefahr zurück und melden das.
    /// </summary>
    public sealed class IncidentOperations
    {
        private const int MinSquadSize = 2;
        private const double NozzleLitersPerSecond = 8;

        /// <summary>Durch das Fenster erreicht nur ein Teil des Wassers den Brand.</summary>
        private const double OutsideEffect = 0.5;

        /// <summary>Ein Auto lässt sich von außen fast vollständig treffen.</summary>
        private const double OutsideEffectOnVehicles = 0.8;
        private const double DistanceToBuilding = 10;
        private const double DistanceToVehicles = 6;

        /// <summary>Seitlich versetzt, damit vor dem Auto Platz für das Rettungsgerät bleibt.</summary>
        private const double DistanceToSecure = 3;
        private const double SecondsToExplore = 8;
        private const double SecondsAtHydrant = 8;
        private const double SecondsToPickUp = 6;
        private const double SecondsToSecure = 12;
        private const double SecondsToFree = 45;
        private const double SecondsToLoad = 4;
        private const double SecondsToLift = 5;
        private const double DistanceBehindAmbulance = 1.8;
        private const double MaxDistanceToAmbulance = 60;
        private const double SecondsPerFloor = 5;
        private const double SecondsPerColumn = 3;
        private const double MinAirToEnter = 0.5;
        private const double RetreatAir = 0.25;
        private const double HeatLimit = 0.85;
        private const double SecondsForLadderRescue = 15;

        private readonly CrewRoster _roster;
        private readonly OrderService _orders;
        private readonly ICrewPlacement _placement;
        private readonly CrewService _crew;
        private readonly LadderService _ladders;
        private readonly RoadTraffic _traffic;
        private readonly CommandFeedback _feedback;
        private readonly List<CrewTask> _tasks = new List<CrewTask>();
        private string _rescueLadder;
        private double _ladderSecondsLeft;

        public IncidentOperations(
            Incident incident, CrewRoster roster, WaterSupply water, OrderService orders, ICrewPlacement placement,
            RoadTraffic traffic, CrewService crew, LadderService ladders, CommandFeedback feedback)
        {
            Incident = incident;
            _roster = roster;
            _orders = orders;
            _placement = placement;
            _traffic = traffic;
            _crew = crew;
            _ladders = ladders;
            _feedback = feedback;
            Water = water;
        }

        /// <summary>Meldung und betroffener Trupp oder betroffenes Fahrzeug, null für den ganzen Einsatz.</summary>
        public event Action<IncidentNotice, string> Notified;

        /// <summary>Der Einsatz ist beendet und bewertet.</summary>
        public event Action Closed;

        public Incident Incident { get; }
        public WaterSupply Water { get; }
        public IReadOnlyCollection<Firefighter> Units => _roster.Units;

        /// <summary>Laufende Aufträge an diesem Einsatzort.</summary>
        public IReadOnlyList<CrewTask> Tasks => _tasks;

        /// <summary>Hier verbrauchtes Löschwasser.</summary>
        public double LitersUsed { get; private set; }

        /// <summary>Prüft, ob ein Rettungswagen noch frei ist.</summary>
        internal Func<string, bool> CanTakePatient { get; set; } = _ => true;

        /// <summary>Rettungswagen, der gerade eine Person aufgenommen hat.</summary>
        internal event Action<string> PatientLoaded;

        /// <summary>Drehleiter, die gerade eine Person rettet, sonst null.</summary>
        public string RescueLadder => _rescueLadder;

        /// <summary>Restliche Atemluft, 0 bis 1.</summary>
        public double AirOf(string unitId) => _roster.AirOf(unitId);

        public CrewTask TaskOf(string unitId) => _roster.TaskOf(unitId);

        public bool IsInside(string unitId) => TaskOf(unitId)?.IsInside == true;

        public void Explore(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds))
                StartPerSquad(CrewTaskKind.Explore, unitIds, Incident.Entrance);
        }

        public void AttackOutside(IEnumerable<string> unitIds)
        {
            if (!IsActive(unitIds) || RefuseAll(unitIds, !Incident.Fire.IsBurning, RefusalReason.NothingBurning))
                return;

            MapPoint side = Incident.SouthSideOf(HottestCell());
            double distance = Incident.Scenario.HasInterior ? DistanceToBuilding : DistanceToVehicles;
            StartPerSquad(CrewTaskKind.AttackOutside, unitIds, new MapPoint(side.X, side.Z - distance));
        }

        public void AttackInside(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds)
                && !RefuseAll(unitIds, !Incident.IsExplored, RefusalReason.NotExplored)
                && !RefuseAll(unitIds, Incident.IsUnsafe, RefusalReason.CollapseDanger)
                && !RefuseAll(unitIds, !Incident.Fire.IsBurning, RefusalReason.NothingBurning))
                StartPerSquad(CrewTaskKind.AttackInside, unitIds, Incident.Entrance);
        }

        public void RescueInside(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds)
                && !RefuseAll(unitIds, !Incident.IsExplored, RefusalReason.NotExplored)
                && !RefuseAll(unitIds, Incident.Casualty?.State != CasualtyState.Located, RefusalReason.NobodyMissing)
                && !RefuseAll(unitIds, Incident.IsUnsafe, RefusalReason.CollapseDanger))
                StartPerSquad(CrewTaskKind.RescueInside, unitIds, Incident.Entrance);
        }

        /// <summary>Stellt an einer Unfallstelle den Brandschutz sicher, bevor sich Kraftstoff entzündet.</summary>
        public void Secure(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds) && !RefuseAll(unitIds, !Incident.HasFuelLeak, RefusalReason.NothingLeaking))
                StartPerSquad(CrewTaskKind.Secure, unitIds, new MapPoint(Incident.Area.East, Incident.Area.South - DistanceToSecure));
        }

        /// <summary>Befreit eine eingeklemmte Person mit dem Rettungsgerät eines Fahrzeugs.</summary>
        public void FreeTrapped(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds)
                && !RefuseAll(unitIds, !Incident.IsExplored, RefusalReason.NotExplored)
                && !RefuseAll(unitIds, !IsSomeoneTrapped, RefusalReason.NobodyTrapped)
                && !RefuseAll(unitIds, IsBurningAtCasualty, RefusalReason.BurningAtPerson))
                StartPerSquad(CrewTaskKind.FreeTrapped, unitIds, Incident.Entrance);
        }

        /// <summary>Lässt Rettungskräfte die Person versorgen.</summary>
        public void Treat(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds) && !RefuseAll(unitIds, !IsPatientHere, RefusalReason.NoPatient))
                StartPerSquad(CrewTaskKind.Treat, unitIds, Incident.PatientPlace);
        }

        /// <summary>Bringt die Person in den nächsten freien Rettungswagen.</summary>
        public void LoadPatient(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds)
                && !RefuseAll(unitIds, !IsPatientHere, RefusalReason.NoPatient)
                && !RefuseAll(unitIds, !Incident.Patient.IsReadyForTransport, RefusalReason.PatientNotReady))
                StartPerSquad(CrewTaskKind.LoadPatient, unitIds, Incident.PatientPlace);
        }

        /// <summary>Liegt hier jemand, um den sich der Rettungsdienst kümmern kann?</summary>
        public bool IsPatientHere => Incident.Phase == IncidentPhase.Active && Incident.Patient?.State == PatientState.OnScene;

        /// <summary>Verlegt eine Leitung vom Hydranten zum nächsten Löschfahrzeug oder baut sie wieder ab.</summary>
        public void ToggleHydrant(IEnumerable<string> unitIds, Hydrant hydrant)
        {
            List<string> free = Available(unitIds);
            if (free.Count > 0 && !Water.DisconnectHydrant(hydrant.Id))
                StartPerSquad(CrewTaskKind.ConnectHydrant, free, hydrant.Position, hydrant);
        }

        /// <summary>Holt die Person über die aufgebaute Drehleiter aus dem Fenster.</summary>
        public void RescueWithLadder(string vehicleId)
        {
            if (Incident.Phase != IncidentPhase.Active)
                _feedback.Refuse(vehicleId, RefusalReason.NoIncident);
            else if (!_traffic.VehicleOf(vehicleId).Type.HasLadder)
                _feedback.Refuse(vehicleId, RefusalReason.NoLadder);
            else if (!Incident.IsExplored)
                _feedback.Refuse(vehicleId, RefusalReason.NotExplored);
            else if (Incident.Casualty?.State != CasualtyState.Located)
                _feedback.Refuse(vehicleId, RefusalReason.NobodyMissing);
            else if (_ladders.StateOf(vehicleId) != LadderState.Raised)
                _feedback.Refuse(vehicleId, RefusalReason.LadderNotReady);
            else if (_crew.CrewOf(vehicleId).Count == 0)
                _feedback.Refuse(vehicleId, RefusalReason.NoCrew);
            else if (!LadderReachesCasualty(vehicleId))
                _feedback.Refuse(vehicleId, RefusalReason.PersonOutOfReach);
            else
            {
                Incident.Casualty.PickUp();
                _rescueLadder = vehicleId;
                _ladderSecondsLeft = SecondsForLadderRescue;
            }
        }

        /// <summary>
        /// Beendet die Aufträge der Einheiten für einen neuen Befehl. Trupps im Gebäude kommen erst heraus.
        /// </summary>
        /// <returns>Einheiten, die sofort frei sind.</returns>
        public List<string> Release(IEnumerable<string> unitIds)
        {
            var free = new List<string>();
            foreach (string unitId in unitIds)
            {
                CrewTask task = TaskOf(unitId);
                if (task?.IsInside == true)
                {
                    task.Owner.StartLeaving(task);
                    _feedback.Refuse(unitId, RefusalReason.UnitInside);
                    continue;
                }

                if (task != null)
                {
                    _orders.Cancel(task.UnitIds);
                    task.Owner.Finish(task);
                }

                free.Add(unitId);
            }

            return free;
        }

        public void Tick(double seconds)
        {
            bool wasActive = Incident.Phase != IncidentPhase.Waiting;
            bool wasBurning = Incident.Fire.IsBurning;
            bool wasLeaking = Incident.HasFuelLeak;
            bool wasUnsafe = Incident.IsCollapseImminent;
            bool hadCollapsed = Incident.Fire.HasCollapsed;
            bool wasDead = Incident.Patient?.State == PatientState.Dead;
            bool wasLost = Incident.Casualty?.State == CasualtyState.Lost;
            Incident.Tick(seconds);
            if (!wasActive && Incident.Phase == IncidentPhase.Active)
                Notify(IncidentNotice.Alarm);
            if (wasLeaking && !Incident.HasFuelLeak)
                Notify(IncidentNotice.FuelIgnited);
            if (!wasLost && Incident.Casualty?.State == CasualtyState.Lost)
                Notify(IncidentNotice.PersonLost);
            if (!wasDead && Incident.Patient?.State == PatientState.Dead)
                Notify(IncidentNotice.PatientDied);
            if (!wasUnsafe && Incident.IsCollapseImminent)
                Notify(IncidentNotice.CollapseImminent);
            if (!hadCollapsed && Incident.Fire.HasCollapsed)
                Notify(IncidentNotice.RoofCollapsed);

            foreach (CrewTask task in _tasks.ToList())
                Advance(task, seconds);
            AdvanceLadderRescue(seconds);

            if (wasBurning && !Incident.Fire.IsBurning)
                Notify(IncidentNotice.FireOut);
            if (!_tasks.Any(task => task.IsInside) && Incident.TryClose(LitersUsed))
                Closed?.Invoke();
        }

        /// <summary>Teilt die Auswahl nach Trupps auf und prüft jeden Trupp für sich.</summary>
        private void StartPerSquad(CrewTaskKind kind, IEnumerable<string> unitIds, MapPoint start, Hydrant hydrant = null)
        {
            bool inside = kind == CrewTaskKind.AttackInside || kind == CrewTaskKind.RescueInside;
            bool freeing = kind == CrewTaskKind.FreeTrapped;
            bool medical = kind == CrewTaskKind.Treat || kind == CrewTaskKind.LoadPatient;
            bool loading = kind == CrewTaskKind.LoadPatient;
            bool needsPump = kind != CrewTaskKind.Explore && kind != CrewTaskKind.RescueInside && !freeing && !medical;
            string supplier = needsPump ? Water.NearestPump(start)
                : freeing ? Water.NearestRescueTools(start)
                : loading ? NearestAmbulance(start) : null;
            var starting = new List<CrewTask>();

            foreach (var squad in Available(unitIds).GroupBy(id => _roster[id].SquadId).ToList())
            {
                List<string> members = squad.ToList();
                if (RefuseIf(!medical && _roster[members[0]].IsMedical, members[0], RefusalReason.NotFireCrew))
                    continue;
                if (RefuseIf(medical && !_roster[members[0]].IsMedical, members[0], RefusalReason.NotMedicalCrew))
                    continue;
                if (loading && RefuseIf(supplier == null, members[0], RefusalReason.NoAmbulanceNearby))
                    continue;
                if (inside && RefuseIf(members.Any(id => !_roster[id].HasBreathingApparatus), members[0], RefusalReason.NoBreathingApparatus))
                    continue;
                if ((inside || freeing) && RefuseIf(members.Count < MinSquadSize, members[0], RefusalReason.SquadIncomplete))
                    continue;
                if (inside && RefuseIf(members.Any(id => _roster.AirOf(id) < MinAirToEnter), members[0], RefusalReason.AirLow))
                    continue;
                if (needsPump && RefuseIf(supplier == null, members[0], RefusalReason.NoPumpNearby))
                    continue;
                if (freeing && RefuseIf(supplier == null, members[0], RefusalReason.NoRescueToolsNearby))
                    continue;

                starting.Add(new CrewTask(this, kind, squad.Key, members, supplier, hydrant));
            }

            if (starting.Count == 0)
                return;

            _orders.Move(starting.SelectMany(task => task.UnitIds).ToList(), start);
            foreach (CrewTask task in starting)
            {
                _tasks.Add(task);
                _roster.Add(task);
                if (task.UsesNozzle)
                    Water.ConnectNozzle(task.SupplierId);
            }
        }

        private void Advance(CrewTask task, double seconds)
        {
            bool wasWorking = task.Phase == CrewTaskPhase.Working;
            task.IsSpraying = false;
            switch (task.Phase)
            {
                case CrewTaskPhase.Approaching:
                    Approach(task);
                    break;
                case CrewTaskPhase.Entering:
                    if (Countdown(task, seconds))
                        StartWorking(task);
                    break;
                case CrewTaskPhase.Working:
                    Work(task, seconds);
                    break;
                case CrewTaskPhase.Leaving:
                    if (Countdown(task, seconds))
                        StepOutside(task);
                    break;
            }

            if (task.IsInside && task.Phase != CrewTaskPhase.Leaving)
                RetreatFromDanger(task, wasWorking);
        }

        private void Approach(CrewTask task)
        {
            List<MoveOrder> orders = task.UnitIds.Select(_orders.LatestOrderOf).ToList();
            bool failed = orders.Any(order => order.Status == OrderStatus.Failed || order.Status == OrderStatus.Cancelled);
            if (failed && !task.CarriesStretcher)
            {
                _orders.Cancel(task.UnitIds);
                Finish(task);
            }
            else if (failed || orders.All(order => order.Status == OrderStatus.Completed))
            {
                if (task.Kind == CrewTaskKind.AttackInside || task.Kind == CrewTaskKind.RescueInside)
                    StepInside(task);
                else
                    StartWorking(task);
            }
        }

        private void StepInside(CrewTask task)
        {
            FireCell cell = NextCellInside(task);
            if (cell == null)
            {
                Finish(task);
                return;
            }

            foreach (string unitId in task.UnitIds)
                _placement.Hide(unitId);
            task.Phase = CrewTaskPhase.Entering;
            task.SecondsLeft = SecondsToReach(cell);
            task.Cell = cell;
        }

        private void StartWorking(CrewTask task)
        {
            task.Phase = CrewTaskPhase.Working;
            switch (task.Kind)
            {
                case CrewTaskKind.Explore:
                    task.SecondsLeft = SecondsToExplore;
                    break;
                case CrewTaskKind.ConnectHydrant:
                    task.SecondsLeft = SecondsAtHydrant;
                    break;
                case CrewTaskKind.RescueInside:
                    task.SecondsLeft = SecondsToPickUp;
                    break;
                case CrewTaskKind.Secure:
                    task.SecondsLeft = SecondsToSecure;
                    break;
                case CrewTaskKind.LoadPatient:
                    task.SecondsLeft = task.CarriesStretcher ? SecondsToLoad : SecondsToLift;
                    break;
                case CrewTaskKind.FreeTrapped:
                    task.SecondsLeft = SecondsToFree;
                    break;
            }
        }

        private void Work(CrewTask task, double seconds)
        {
            switch (task.Kind)
            {
                case CrewTaskKind.Explore:
                    if (Countdown(task, seconds))
                        CompleteExploration(task);
                    break;
                case CrewTaskKind.ConnectHydrant:
                    if (Countdown(task, seconds))
                        CompleteHydrant(task);
                    break;
                case CrewTaskKind.AttackOutside:
                    task.Cell = HottestCell();
                    if (task.Cell == null)
                        Finish(task);
                    else
                        Spray(task, seconds, Incident.Scenario.HasInterior ? OutsideEffect : OutsideEffectOnVehicles);
                    break;
                case CrewTaskKind.AttackInside:
                    AttackFromInside(task, seconds);
                    break;
                case CrewTaskKind.RescueInside:
                    PickUpCasualty(task, seconds);
                    break;
                case CrewTaskKind.Secure:
                    if (!Incident.HasFuelLeak)
                        Finish(task);
                    else if (Countdown(task, seconds))
                        CompleteSecuring(task);
                    break;
                case CrewTaskKind.Treat:
                    TreatPatient(task, seconds);
                    break;
                case CrewTaskKind.LoadPatient:
                    LoadPatient(task, seconds);
                    break;
                case CrewTaskKind.FreeTrapped:
                    FreeCasualty(task, seconds);
                    break;
            }
        }

        private void TreatPatient(CrewTask task, double seconds)
        {
            Patient patient = Incident.Patient;
            if (patient.State != PatientState.OnScene)
            {
                Finish(task);
                return;
            }

            patient.Treat(seconds, task.UnitIds.Any(id => _roster[id].Role == CrewRole.Doctor));
            if (!patient.IsReadyForTransport)
                return;

            // Alle Helfer hören zugleich auf, gemeldet wird nur einmal.
            foreach (CrewTask other in _tasks.Where(t => t.Kind == CrewTaskKind.Treat && t.Phase == CrewTaskPhase.Working).ToList())
                Finish(other);
            Notify(patient.NeedsDoctor ? IncidentNotice.DoctorNeeded : IncidentNotice.PatientTreated, task.SquadId);
        }

        private void LoadPatient(CrewTask task, double seconds)
        {
            if (!IsPatientHere)
            {
                Finish(task);
            }
            else if (_traffic.IsMoving(task.SupplierId))
            {
                Finish(task);
                _feedback.Refuse(task.UnitIds[0], RefusalReason.NoAmbulanceNearby);
            }
            else if (!Countdown(task, seconds))
            {
                return;
            }
            else if (!task.CarriesStretcher)
            {
                task.CarriesStretcher = true;
                task.Phase = CrewTaskPhase.Approaching;
                double toRear = _traffic.VehicleOf(task.SupplierId).Type.Length / 2 + DistanceBehindAmbulance;
                _orders.Move(task.UnitIds, _traffic.PoseOf(task.SupplierId).Local(-toRear, 0));
            }
            else
            {
                Incident.Patient.Load();
                Finish(task);
                PatientLoaded?.Invoke(task.SupplierId);
                Notify(IncidentNotice.PatientLoaded, task.SupplierId);
            }
        }

        private string NearestAmbulance(MapPoint point)
        {
            return _traffic.Vehicles.Where(v => v.Type.CarriesPatients && !_traffic.IsMoving(v.Id) && CanTakePatient(v.Id))
                .Select(v => v.Id)
                .Where(id => DistanceTo(id, point) <= MaxDistanceToAmbulance)
                .OrderBy(id => DistanceTo(id, point))
                .FirstOrDefault();
        }

        private double DistanceTo(string vehicleId, MapPoint point) => _traffic.PoseOf(vehicleId).Position.DistanceTo(point);

        private void CompleteExploration(CrewTask task)
        {
            bool isNew = !Incident.IsExplored;
            Incident.Explore();
            Finish(task);
            if (isNew && Incident.Casualty == null)
                Notify(IncidentNotice.NobodyInDanger);
            else if (isNew && Incident.Casualty.State == CasualtyState.Located)
                Notify(IncidentNotice.PersonLocated);
        }

        private void CompleteSecuring(CrewTask task)
        {
            Incident.Secure();
            Finish(task);
            Notify(IncidentNotice.SiteSecured, task.SquadId);
        }

        private void FreeCasualty(CrewTask task, double seconds)
        {
            if (!IsSomeoneTrapped)
            {
                Finish(task);
            }
            else if (IsBurningAtCasualty)
            {
                Incident.EmergencyRetreats++;
                Finish(task);
                Notify(IncidentNotice.RetreatHeat, task.SquadId);
            }
            else if (Countdown(task, seconds))
            {
                Incident.Casualty.PickUp();
                Finish(task);
                CompleteRescue(task.SquadId);
            }
        }

        private void CompleteHydrant(CrewTask task)
        {
            Finish(task);
            // Das Fahrzeug kann inzwischen weggefahren sein.
            string pump = Water.NearestPump(task.Hydrant.Position);
            if (pump == null)
            {
                _feedback.Refuse(task.UnitIds[0], RefusalReason.NoPumpNearby);
                return;
            }

            Water.ConnectHydrant(pump, task.Hydrant);
            Notify(IncidentNotice.HydrantConnected, pump);
        }

        private void AttackFromInside(CrewTask task, double seconds)
        {
            if (task.Cell.State == FireCellState.Burning)
            {
                Spray(task, seconds, 1);
                return;
            }

            FireCell next = NextCellInside(task);
            if (next == null)
            {
                StartLeaving(task);
                return;
            }

            task.SecondsLeft = Math.Abs(next.Floor - task.Cell.Floor) * SecondsPerFloor
                + Math.Abs(next.Column - task.Cell.Column) * SecondsPerColumn;
            task.Cell = next;
            task.Phase = CrewTaskPhase.Entering;
        }

        private void PickUpCasualty(CrewTask task, double seconds)
        {
            if (Incident.Casualty?.State != CasualtyState.Located)
            {
                StartLeaving(task);
                return;
            }

            if (!Countdown(task, seconds))
                return;

            Incident.Casualty.PickUp();
            task.CarriesCasualty = true;
            StartLeaving(task);
        }

        private void Spray(CrewTask task, double seconds, double effect)
        {
            double liters = Water.Draw(task.SupplierId, NozzleLitersPerSecond * seconds);
            LitersUsed += liters;
            task.IsSpraying = liters > 0;
            Incident.Fire.ApplyWater(task.Cell, liters * effect);
            if (task.IsSpraying)
            {
                task.ReportedEmptyTank &= Water.LitersIn(task.SupplierId) < NozzleLitersPerSecond;
            }
            else if (!task.ReportedEmptyTank)
            {
                task.ReportedEmptyTank = true;
                Notify(IncidentNotice.TankEmpty, task.SupplierId);
            }
        }

        private void RetreatFromDanger(CrewTask task, bool wasWorking)
        {
            bool lowAir = task.UnitIds.Any(id => _roster.AirOf(id) < RetreatAir);
            // Mit Wasser am Rohr hält ein Trupp große Hitze aus, sonst nicht.
            bool heat = wasWorking && task.Phase == CrewTaskPhase.Working && !task.IsSpraying && task.Cell.Intensity > HeatLimit;
            bool collapse = Incident.IsUnsafe;
            if (!lowAir && !heat && !collapse)
                return;

            Incident.EmergencyRetreats++;
            StartLeaving(task);
            // Der Einsturzalarm wird für das ganze Gebäude gemeldet.
            if (collapse)
                return;
            Notify(lowAir ? IncidentNotice.RetreatLowAir : IncidentNotice.RetreatHeat, task.SquadId);
        }

        private void StartLeaving(CrewTask task)
        {
            if (task.Phase == CrewTaskPhase.Leaving)
                return;

            task.Phase = CrewTaskPhase.Leaving;
            task.SecondsLeft = SecondsToReach(task.Cell);
        }

        private void StepOutside(CrewTask task)
        {
            IReadOnlyList<MapPoint> places = Formation.Around(Incident.Entrance, task.UnitIds.Count);
            for (int i = 0; i < task.UnitIds.Count; i++)
                _placement.Show(task.UnitIds[i], places[i]);
            Finish(task);
            if (task.CarriesCasualty)
                CompleteRescue(task.SquadId);
        }

        private void Finish(CrewTask task)
        {
            if (task.UsesNozzle)
                Water.DisconnectNozzle(task.SupplierId);
            task.IsSpraying = false;
            task.Phase = CrewTaskPhase.Finished;
            _tasks.Remove(task);
            _roster.Remove(task);
        }

        private void AdvanceLadderRescue(double seconds)
        {
            if (_rescueLadder == null)
                return;

            _ladderSecondsLeft -= seconds;
            if (_ladderSecondsLeft > 0)
                return;

            string vehicleId = _rescueLadder;
            _rescueLadder = null;
            CompleteRescue(vehicleId);
        }

        private void CompleteRescue(string rescuerId)
        {
            Incident.Casualty.BringToSafety();
            Notify(IncidentNotice.PersonRescued, rescuerId);
        }

        private FireCell NextCellInside(CrewTask task)
        {
            if (task.Kind == CrewTaskKind.RescueInside)
                return Incident.Casualty?.State == CasualtyState.Located ? Incident.Casualty.Cell : null;

            // Von unten nach oben, damit dem Trupp der Rückweg nicht abgeschnitten wird.
            return BurningCells().OrderBy(cell => cell.Floor).ThenByDescending(cell => cell.Intensity).FirstOrDefault();
        }

        private bool IsSomeoneTrapped => Incident.Casualty?.IsTrapped == true && Incident.Casualty.State == CasualtyState.Located;

        private bool IsBurningAtCasualty => Incident.Casualty?.Cell.State == FireCellState.Burning;

        private FireCell HottestCell() => BurningCells().OrderByDescending(cell => cell.Intensity).FirstOrDefault();

        private IEnumerable<FireCell> BurningCells() => Incident.Fire.Cells.Where(cell => cell.State == FireCellState.Burning);

        private double SecondsToReach(FireCell cell)
        {
            double columnsFromStairs = Math.Abs(cell.Column - (Incident.Fire.Columns - 1) / 2.0);
            return SecondsPerFloor * (cell.Floor + 1) + SecondsPerColumn * columnsFromStairs;
        }

        /// <summary>Die Leiter reicht nur an den Giebel, vor dem sie steht.</summary>
        private bool LadderReachesCasualty(string vehicleId)
        {
            MapPoint target = _ladders.TargetOf(vehicleId);
            MapArea area = Incident.Area;
            double columnWidth = area.Width / Incident.Fire.Columns;
            double west = area.West + Incident.Casualty.Cell.Column * columnWidth;
            return Incident.Scenario.HasInterior && target.Z >= area.South && target.Z <= area.North
                && target.X >= west && target.X <= west + columnWidth;
        }

        private static bool Countdown(CrewTask task, double seconds)
        {
            task.SecondsLeft -= seconds;
            return task.SecondsLeft <= 0;
        }

        private List<string> Available(IEnumerable<string> unitIds)
        {
            return Release(unitIds.Where(id => !RefuseIf(_crew.VehicleOf(id) != null, id, RefusalReason.UnitAboard)).ToList());
        }

        private bool IsActive(IEnumerable<string> unitIds)
        {
            return !RefuseAll(unitIds, Incident.Phase != IncidentPhase.Active, RefusalReason.NoIncident);
        }

        private bool RefuseAll(IEnumerable<string> unitIds, bool condition, RefusalReason reason)
        {
            return RefuseIf(condition, unitIds.FirstOrDefault(), reason);
        }

        private bool RefuseIf(bool condition, string id, RefusalReason reason)
        {
            if (condition && id != null)
                _feedback.Refuse(id, reason);
            return condition;
        }

        private void Notify(IncidentNotice notice, string id = null) => Notified?.Invoke(notice, id);
    }
}
