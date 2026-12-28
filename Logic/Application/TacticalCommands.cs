using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application
{
    /// <summary>
    /// Befehle des Spielers für die aktuelle Auswahl aus Einsatzkräften und Fahrzeugen.
    /// Nicht ausführbare Befehle werden über <see cref="CommandFeedback"/> begründet.
    /// </summary>
    public sealed class TacticalCommands
    {
        /// <summary>Weit genug vom Feuer, dass das Fahrzeug keinen Schaden nimmt.</summary>
        private const double DistanceOfLadder = 15.5;
        private const double DistanceOfEngine = 17;
        private const double EngineBesideEntrance = 6;

        private readonly HashSet<string> _vehicleIds;
        private readonly CommandFeedback _feedback;

        public TacticalCommands(
            UnitSelection selection, OrderService crewOrders, OrderService vehicleOrders,
            RoadTraffic traffic, CrewService crew, LadderService ladders,
            ControlCenter center, CommandFeedback feedback)
        {
            Selection = selection;
            CrewOrders = crewOrders;
            VehicleOrders = vehicleOrders;
            Traffic = traffic;
            Crew = crew;
            Ladders = ladders;
            Center = center;
            _feedback = feedback;
            _vehicleIds = new HashSet<string>(traffic.Vehicles.Select(v => v.Id));
            Crew.Changed += DeselectWhenAboard;
            Selection.Changed += FocusOnSelection;
        }

        public UnitSelection Selection { get; }
        public OrderService CrewOrders { get; }
        public OrderService VehicleOrders { get; }
        public RoadTraffic Traffic { get; }
        public CrewService Crew { get; }
        public LadderService Ladders { get; }
        public ControlCenter Center { get; }

        /// <summary>Einsatz, auf den sich Anzeige und Befehle gerade beziehen.</summary>
        public IncidentOperations Operations => Center.Focused;

        private List<string> SelectedVehicles => Selection.UnitIds.Where(_vehicleIds.Contains).ToList();

        private List<string> SelectedUnits => Selection.UnitIds.Where(id => !_vehicleIds.Contains(id) && !Center.IsAway(id)).ToList();

        public void Move(MapPoint target)
        {
            Center.TakeOver(Selection.UnitIds);
            foreach (string id in SelectedVehicles.Where(id => Ladders.StateOf(id) == LadderState.Stowed))
                StopLadderAttack(id);
            List<string> walking = SelectedUnits.Where(id => !RefuseIf(Crew.VehicleOf(id) != null, id, RefusalReason.UnitAboard)).ToList();
            walking = Operations.Release(walking);
            Order(walking, _ => true, units => CrewOrders.Move(units.ToList(), target));
            Drive(target);
        }

        /// <summary>Schickt die ausgewählten Fahrzeuge auf die Straße am Einsatzort, egal wie weit das Objekt davon entfernt liegt.</summary>
        public void DriveToIncident()
        {
            foreach (string id in SelectedVehicles.Where(id => Center.PatientIn(id) == null))
                Center.Assign(id, Operations);
            foreach (string id in SelectedVehicles.OrderByDescending(id => Traffic.VehicleOf(id).Type.HasLadder).ToList())
                Drive(Center.StopFor(id, Operations), new[] { id });
        }

        /// <summary>
        /// Schickt die ausgewählten Fahrzeuge über Höfe und Wiesen bis vor das Gebäude: Löschfahrzeuge in die Nähe des
        /// Eingangs, Drehleitern vor den gefährdeten Gebäudeteil.
        /// </summary>
        public void DriveCloser() => DriveCloser(Operations, SelectedVehicles);

        private void DriveCloser(IncidentOperations operations, IEnumerable<string> vehicles)
        {
            Incident incident = operations.Incident;
            foreach (string id in vehicles.OrderByDescending(id => Traffic.VehicleOf(id).Type.HasLadder).ToList())
            {
                Center.Assign(id, operations);
                bool hasLadder = Traffic.VehicleOf(id).Type.HasLadder;
                FireCell cell = incident.Casualty?.State == CasualtyState.Located
                    ? incident.Casualty.Cell
                    : incident.Fire.Cells.OrderByDescending(other => other.Intensity).First();
                MapPoint target = hasLadder && incident.Scenario.HasInterior
                    ? new MapPoint(incident.SouthSideOf(cell).X, incident.Area.South - DistanceOfLadder)
                    : new MapPoint(incident.Entrance.X + EngineBesideEntrance, incident.Entrance.Z - DistanceOfEngine);
                Drive(target, new[] { id });
            }
        }

        /// <summary>Schickt die ausgewählten Fahrzeuge samt Besatzung zurück zur Wache.</summary>
        public void ReturnToStation() => Center.SendHome(SelectedVehicles);

        public void Treat() => Order(TakeOverMedics(), unit => unit.IsMedical, Operations.Treat);

        public void Triage() => Order(TakeOverMedics(), unit => unit.IsMedical, Operations.Triage);

        public void LoadPatient() => Order(TakeOverMedics(), unit => unit.IsMedical, Operations.LoadPatient);

        public void CordonOff() => Order(TakeOverCrewsOf(type => type.IsPolice), unit => unit.IsPolice, Operations.CordonOff);

        private void Drive(MapPoint target) => Drive(target, SelectedVehicles);

        private void Drive(MapPoint target, IEnumerable<string> vehicles)
        {
            // Drehleitern zuerst, damit sie den Platz direkt am Objekt bekommen.
            foreach (string id in vehicles.OrderByDescending(id => Traffic.VehicleOf(id).Type.HasLadder).ToList())
            {
                bool refused = RefuseIf(Crew.CrewOf(id).Count == 0, id, RefusalReason.NoCrew)
                    || RefuseIf(Center.PatientIn(id) != null, id, RefusalReason.PatientAboard)
                    || RefuseIf(Center.Heat.IsWrecked(id), id, RefusalReason.VehicleWrecked)
                    || RefuseIf(Operations.Water.HasHoses(id), id, RefusalReason.HosesConnected)
                    || RefuseIf(Ladders.StateOf(id) != LadderState.Stowed, id, RefusalReason.LadderRaised)
                    || RefuseIf(!Traffic.CanReach(id, target), id, RefusalReason.NoRoadNearby);
                if (!refused)
                    VehicleOrders.Move(new[] { id }, target);
            }
        }

        public void Board(string vehicleId)
        {
            // Feuerwehr, Rettungsdienst und Polizei fahren nur mit eigenen Fahrzeugen. Sonst fehlt später jemand im Rettungswagen.
            VehicleType type = Traffic.VehicleOf(vehicleId).Type;
            var own = new List<string>();
            foreach (string id in SelectedUnits)
            {
                Firefighter unit = Center.Roster.Units.FirstOrDefault(other => other.Id == id);
                if (unit == null || (unit.IsMedical == type.IsMedical && unit.IsPolice == type.IsPolice))
                    own.Add(id);
                else
                    _feedback.Refuse(id, RefusalReason.OtherService);
            }

            if (own.Count > 0)
                Crew.Board(Operations.Release(TakeOver(own)), vehicleId);
        }

        /// <summary>
        /// Beendet alle Aufträge, baut die Leitungen ab und schickt jeden zu dem Fahrzeug, mit dem er gekommen ist.
        /// Trupps im Gebäude kommen zuerst heraus und brauchen danach einen neuen Befehl.
        /// </summary>
        public void RecallAll()
        {
            List<string> outside = Operations.Units.Select(unit => unit.Id)
                .Where(id => Crew.VehicleOf(id) == null && Crew.LastVehicleOf(id) != null && !Center.IsAway(id))
                .Where(id => !Center.HasCalls || Center.AssignmentOfUnit(id) == Operations).ToList();
            Center.TakeOver(outside);
            foreach (var crew in Operations.Release(outside).GroupBy(Crew.LastVehicleOf).ToList())
                Crew.Board(crew, crew.Key);
            foreach (string id in _vehicleIds.Where(id => !Center.HasCalls || Center.AssignmentOf(id) == Operations))
            {
                StopLadderAttack(id);
                Operations.Water.PackUp(id);
            }
        }

        /// <summary>
        /// Ein Befehl für den ganzen Löschangriff, die Trupps teilen sich die Aufgaben selbst auf.
        /// Bei ausgewählten Fahrzeugen sitzt deren Besatzung dafür ab.
        /// </summary>
        public void StartFireAttack()
        {
            List<string> vehicles = SelectedVehicles.Where(id => Traffic.VehicleOf(id).Type.IsFireService).ToList();
            List<string> ladders = vehicles.Where(CanAttackFromLadder).ToList();
            if (ladders.Count > 0)
            {
                Selection.Set(Selection.UnitIds.Except(ladders).ToList());
                bool isAlone = Selection.UnitIds.Count == 0;
                if (!isAlone)
                    StartFireAttack();
                Selection.Set(isAlone ? ladders : Selection.UnitIds.Concat(ladders).ToList());
                ladders.ForEach(AttackFromLadder);
                return;
            }

            if (vehicles.Count > 0)
            {
                if (RefuseIf(!Operations.CanReachFire, vehicles[0], RefusalReason.NoPumpNearby))
                    return;

                List<string> units = SelectedUnits;
                units.AddRange(vehicles.SelectMany(Crew.CrewOf));
                units.AddRange(Operations.Units.Select(unit => unit.Id).Where(id => Crew.VehicleOf(id) == null && vehicles.Contains(Crew.LastVehicleOf(id)) && !Center.IsAway(id)));
                // Liegt der Brand gleich neben der Wache, ist die Mannschaft vielleicht noch gar nicht eingestiegen.
                if (units.Count == 0)
                    units.AddRange(Operations.Units.Where(unit => unit.IsFireService && !Center.IsAway(unit.Id) && Crew.VehicleOf(unit.Id) == null && Crew.LastVehicleOf(unit.Id) == null)
                        .Select(unit => unit.Id));
                if (RefuseIf(units.Count == 0, vehicles[0], RefusalReason.NoCrew))
                    return;

                Selection.Set(vehicles);
                Leave();
                Selection.Set(units.Distinct().Where(id => Crew.VehicleOf(id) == null).ToList());
            }

            if (Selection.UnitIds.Count > 0)
                Order(TakeOverUnits(), unit => unit.IsFireService, Operations.StartFireAttack);
        }

        /// <summary>Beginnt oder beendet den Löschangriff über die ausgewählten Drehleitern.</summary>
        public void ToggleLadderAttack()
        {
            foreach (string id in SelectedVehicles)
            {
                if (LadderAttackOf(id) != null)
                    ToggleLadder(id);
                else
                    AttackFromLadder(id);
            }
        }

        /// <summary>Eine Drehleiter mit Besatzung löscht aus dem Korb, statt dass ihre Leute zu Fuß mitmachen.</summary>
        private bool CanAttackFromLadder(string id) => Traffic.VehicleOf(id).Type.HasLadder && Operations.NeedsDistributor
            && Operations.Incident.Phase == IncidentPhase.Active && Operations.NeedsWater
            && (Crew.CrewOf(id).Count > 0 || Center.MembersOf(id).Any(unitId => Crew.VehicleOf(unitId) == null && !Center.IsAway(unitId)));

        private void AttackFromLadder(string id)
        {
            if (LadderAttackOf(id) != null)
                return;

            Operations.StartLadderAttack(id);
            if (LadderAttackOf(id) == null)
                return;

            Center.TakeOver(new[] { id });
            Center.Assign(id, Operations);
            if (Crew.CrewOf(id).Count == 0)
                Crew.Board(Operations.Release(Center.MembersOf(id).Where(unitId => Crew.VehicleOf(unitId) == null && !Center.IsAway(unitId)).ToList()), id);
        }

        /// <summary>
        /// Wer den Löschangriff über die Leiter begonnen hat und von seinem Platz aus nicht jeden Brandraum erreicht, fährt
        /// einmal näher heran, bevor die Leiter ausfährt.
        /// </summary>
        private void PositionLadders()
        {
            foreach (IncidentOperations operations in Center.All)
            {
                foreach (LadderAttack attack in operations.LadderAttacks.Where(attack => !attack.IsPositioned).ToList())
                {
                    string id = attack.VehicleId;
                    if (Crew.CrewOf(id).Count == 0 || Crew.IsBoarding(id) || Traffic.IsMoving(id))
                        continue;

                    attack.IsPositioned = true;
                    if (Ladders.StateOf(id) == LadderState.Stowed && !operations.LadderReachesFire(id))
                        DriveCloser(operations, new[] { id });
                }
            }
        }

        private LadderAttack LadderAttackOf(string vehicleId) => Center.All.Select(operations => operations.LadderAttackOf(vehicleId)).FirstOrDefault(attack => attack != null);

        private void StopLadderAttack(string vehicleId)
        {
            foreach (IncidentOperations operations in Center.All)
                operations.StopLadderAttack(vehicleId);
        }

        public void Explore() => Order(TakeOverUnits(), unit => unit.IsFireService || unit.IsLeader, Operations.Explore);

        public void AttackOutside() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.AttackOutside);

        /// <summary>Lässt das Tor einer brennenden Garage aufschneiden.</summary>
        public void OpenGate() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.OpenGate);

        public void AttackInside() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.AttackInside);

        public void RescueInside() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.RescueInside);

        /// <summary>Riegelstellung: kühlt von außen, was neben dem Brand noch nicht brennt.</summary>
        public void Shield() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.Shield);

        public void RescueByLadder() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.RescueByLadder);

        public void RescueByCushion() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.RescueByCushion);

        /// <summary>Holt alle Trupps aus dem Gebäude. Gilt ohne Auswahl für den ganzen Einsatzort.</summary>
        public void OrderRetreat() => Operations.OrderRetreat();

        public void AllowEntry() => Operations.AllowEntry();

        public void Ventilate() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.Ventilate);

        /// <summary>Stellt die Auswahl als Sicherheitstrupp vor den Eingang.</summary>
        public void StandBy() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.StandBy);

        public void QuickAttack() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.QuickAttack);

        /// <summary>Schickt die Auswahl zu einem Trupp, der Mayday gerufen hat.</summary>
        public void HelpSquad() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.HelpSquad);

        public void MopUp() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.MopUp);

        public void Secure() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.Secure);

        /// <summary>Nächster Arbeitsschritt der technischen Hilfe.</summary>
        public void Work() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.Work);

        public void FreeTrapped() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.FreeTrapped);

        /// <summary>Sofortrettung: schneller, aber ohne Sicherung und mit Folgen für die Person.</summary>
        public void FreeAtOnce() => Order(TakeOverUnits(), unit => unit.IsFireService, Operations.FreeAtOnce);

        public void ToggleHydrant(Hydrant hydrant) => Order(TakeOverUnits(), unit => unit.IsFireService, ToggleAt(Operations, hydrant));

        public void RescueWithLadder()
        {
            string ladder = SelectedVehicles.OrderByDescending(id => Traffic.VehicleOf(id).Type.HasLadder).FirstOrDefault();
            if (ladder != null)
                Operations.RescueWithLadder(ladder);
        }

        /// <summary>Lässt die Besatzung der ausgewählten Fahrzeuge aussteigen und wählt sie aus.</summary>
        public void Leave()
        {
            Center.TakeOver(SelectedVehicles.Where(id => Center.MissionOf(id) != VehicleMission.OnScene));
            List<string> crew = SelectedVehicles.SelectMany(Crew.CrewOf).ToList();
            foreach (string id in SelectedVehicles)
            {
                if (!RefuseIf(Operations.RescueLadder == id, id, RefusalReason.LadderBusy))
                {
                    StopLadderAttack(id);
                    Crew.Leave(id);
                }
            }

            List<string> outside = crew.Where(id => Crew.VehicleOf(id) == null).ToList();
            if (outside.Count > 0)
                Selection.Set(outside);
        }

        /// <summary>Schaltet die Wasserwerfer der ausgewählten Tanklöschfahrzeuge ein oder aus.</summary>
        public void ToggleMonitor()
        {
            foreach (string id in SelectedVehicles.Where(id => Traffic.VehicleOf(id).Type.IsTanker))
                Operations.ToggleMonitor(id);
        }

        /// <summary>Holt mit den ausgewählten Tanklöschfahrzeugen Wasser vom nächsten freien Hydranten.</summary>
        public void FetchWater() => Center.FetchWater(SelectedVehicles.Where(id => Traffic.VehicleOf(id).Type.IsTanker));

        public void ToggleLadder()
        {
            foreach (string id in SelectedVehicles)
                ToggleLadder(id);
        }

        private void ToggleLadder(string id)
        {
            if (RefuseIf(Center.All.Any(operations => operations.RescueLadder == id), id, RefusalReason.LadderBusy))
                return;

            bool wasWaiting = LadderAttackOf(id) != null && Ladders.StateOf(id) is LadderState.Stowed or LadderState.Lowering;
            StopLadderAttack(id);
            if (!wasWaiting)
                Ladders.Toggle(id);
        }

        public void Cancel()
        {
            Center.TakeOver(Selection.UnitIds);
            foreach (string id in SelectedUnits)
                Center.StandDown(id);
            CrewOrders.Cancel(Operations.Release(SelectedUnits));
            VehicleOrders.Cancel(SelectedVehicles);
            SelectedVehicles.ForEach(StopLadderAttack);
        }

        public void Tick(double seconds)
        {
            Traffic.Advance(seconds);
            CrewOrders.Tick(seconds);
            VehicleOrders.Tick(seconds);
            Ladders.Tick(seconds);
            PositionLadders();
            Center.Tick(seconds);
        }

        private static Action<IEnumerable<string>> ToggleAt(IncidentOperations operations, Hydrant hydrant) =>
            units => operations.ToggleHydrant(units, hydrant);

        /// <summary>Wer noch in der Wache ist, zieht sich erst um und kommt heraus. Alle anderen fangen sofort an.</summary>
        /// <param name="suits">Für wen der Auftrag gedacht ist. Die Übrigen lehnen ihn gleich ab.</param>
        private void Order(List<string> units, Func<Firefighter, bool> suits, Action<IEnumerable<string>> order)
        {
            List<string> inside = units.Where(id => Center.Life?.IsInside(id) == true && suits(Center.Roster[id])).ToList();
            List<string> outside = units.Except(inside).ToList();
            if (outside.Count > 0)
                order(outside);
            if (inside.Count == 0)
                return;

            inside.ForEach(Crew.CallOff);
            Center.Life.CallOut(inside, order);
        }

        private List<string> TakeOverUnits()
        {
            // Führungskräfte in einer gemischten Auswahl führen weiter, der Befehl gilt den Trupps.
            List<string> units = SelectedUnits;
            List<string> squads = units.Where(id => !Center.Roster[id].IsLeader).ToList();
            return TakeOver(squads.Count > 0 ? squads : units);
        }

        private List<string> TakeOver(List<string> units)
        {
            Center.TakeOver(units);
            return units;
        }

        /// <summary>Überlässt den ausgewählten Führungskräften wieder selbst, wie sie den Einsatz führen.</summary>
        public void Lead()
        {
            List<string> leaders = SelectedVehicles.SelectMany(Center.MembersOf).Union(SelectedUnits).Where(id => Center.Roster[id].IsLeader).ToList();
            Operations.Release(leaders.Where(id => Crew.VehicleOf(id) == null).ToList());
            Center.ReturnLead(leaders);
        }

        private List<string> TakeOverMedics() => TakeOverCrewsOf(type => type.IsMedical);

        /// <summary>Bei Rettungsdienst und Polizei genügt es, das Fahrzeug auszuwählen, dann ist seine Besatzung gemeint.</summary>
        private List<string> TakeOverCrewsOf(Func<VehicleType, bool> isMeant)
        {
            IEnumerable<string> crews = SelectedVehicles.Where(id => isMeant(Traffic.VehicleOf(id).Type))
                .SelectMany(Center.MembersOf).Where(id => Crew.VehicleOf(id) == null);
            List<string> units = SelectedUnits.Union(crews).ToList();
            Center.TakeOver(units);
            return units;
        }

        /// <summary>Wer Einheiten auswählt, will deren Einsatz sehen.</summary>
        private void FocusOnSelection()
        {
            string first = Selection.UnitIds.FirstOrDefault();
            if (first == null)
                return;

            string vehicleId = _vehicleIds.Contains(first) ? first : Crew.VehicleOf(first) ?? Crew.LastVehicleOf(first);
            if (vehicleId != null && Center.AssignmentOf(vehicleId) is { } operations)
                Center.Focus(operations);
        }

        private void DeselectWhenAboard(string unitId)
        {
            if (Crew.VehicleOf(unitId) != null && Selection.Contains(unitId))
                Selection.Toggle(unitId);
        }

        private bool RefuseIf(bool condition, string id, RefusalReason reason)
        {
            if (condition)
                _feedback.Refuse(id, reason);
            return condition;
        }
    }
}
