using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application
{
    /// <summary>
    /// Befehle des Spielers für die aktuelle Auswahl aus Einsatzkräften und Fahrzeugen.
    /// Nicht ausführbare Befehle werden über <see cref="CommandFeedback"/> begründet.
    /// </summary>
    public sealed class TacticalCommands
    {
        private readonly HashSet<string> _vehicleIds;
        private readonly CommandFeedback _feedback;

        public TacticalCommands(
            UnitSelection selection, OrderService crewOrders, OrderService vehicleOrders,
            RoadTraffic traffic, CrewService crew, LadderService ladders,
            IncidentOperations operations, CommandFeedback feedback)
        {
            Selection = selection;
            CrewOrders = crewOrders;
            VehicleOrders = vehicleOrders;
            Traffic = traffic;
            Crew = crew;
            Ladders = ladders;
            Operations = operations;
            _feedback = feedback;
            _vehicleIds = new HashSet<string>(traffic.Vehicles.Select(v => v.Id));
            Crew.Changed += DeselectWhenAboard;
        }

        public UnitSelection Selection { get; }
        public OrderService CrewOrders { get; }
        public OrderService VehicleOrders { get; }
        public RoadTraffic Traffic { get; }
        public CrewService Crew { get; }
        public LadderService Ladders { get; }
        public IncidentOperations Operations { get; }

        private List<string> SelectedVehicles => Selection.UnitIds.Where(_vehicleIds.Contains).ToList();

        private List<string> SelectedUnits => Selection.UnitIds.Where(id => !_vehicleIds.Contains(id)).ToList();

        public void Move(MapPoint target)
        {
            List<string> walking = SelectedUnits.Where(id => !RefuseIf(Crew.VehicleOf(id) != null, id, RefusalReason.UnitAboard)).ToList();
            walking = Operations.Release(walking);
            if (walking.Count > 0)
                CrewOrders.Move(walking, target);
            Drive(target);
        }

        /// <summary>Schickt die ausgewählten Fahrzeuge auf die Straße am Einsatzort, egal wie weit das Objekt davon entfernt liegt.</summary>
        public void DriveToIncident() => Drive(Traffic.PositionOfNode(Operations.Incident.Site.RoadNodeId));

        private void Drive(MapPoint target)
        {
            // Drehleitern zuerst, damit sie den Platz direkt am Objekt bekommen.
            foreach (string id in SelectedVehicles.OrderByDescending(id => Traffic.VehicleOf(id).Type.HasLadder))
            {
                bool refused = RefuseIf(Crew.CrewOf(id).Count == 0, id, RefusalReason.NoCrew)
                    || RefuseIf(Operations.Water.HasHoses(id), id, RefusalReason.HosesConnected)
                    || RefuseIf(Ladders.StateOf(id) != LadderState.Stowed, id, RefusalReason.LadderRaised)
                    || RefuseIf(!Traffic.CanReach(id, target), id, RefusalReason.NoRoadNearby);
                if (!refused)
                    VehicleOrders.Move(new[] { id }, target);
            }
        }

        public void Board(string vehicleId) => Crew.Board(Operations.Release(SelectedUnits), vehicleId);

        /// <summary>
        /// Beendet alle Aufträge, baut die Leitungen ab und schickt jeden zu dem Fahrzeug, mit dem er gekommen ist.
        /// Trupps im Gebäude kommen zuerst heraus und brauchen danach einen neuen Befehl.
        /// </summary>
        public void RecallAll()
        {
            List<string> outside = Operations.Units.Select(unit => unit.Id)
                .Where(id => Crew.VehicleOf(id) == null && Crew.LastVehicleOf(id) != null).ToList();
            foreach (var crew in Operations.Release(outside).GroupBy(Crew.LastVehicleOf).ToList())
                Crew.Board(crew, crew.Key);
            Operations.Water.DisconnectAllHydrants();
        }

        public void Explore() => Operations.Explore(SelectedUnits);

        public void AttackOutside() => Operations.AttackOutside(SelectedUnits);

        public void AttackInside() => Operations.AttackInside(SelectedUnits);

        public void RescueInside() => Operations.RescueInside(SelectedUnits);

        public void Secure() => Operations.Secure(SelectedUnits);

        public void FreeTrapped() => Operations.FreeTrapped(SelectedUnits);

        public void ToggleHydrant(Hydrant hydrant) => Operations.ToggleHydrant(SelectedUnits, hydrant);

        public void RescueWithLadder()
        {
            string ladder = SelectedVehicles.OrderByDescending(id => Traffic.VehicleOf(id).Type.HasLadder).FirstOrDefault();
            if (ladder != null)
                Operations.RescueWithLadder(ladder);
        }

        /// <summary>Lässt die Besatzung der ausgewählten Fahrzeuge aussteigen und wählt sie aus.</summary>
        public void Leave()
        {
            List<string> crew = SelectedVehicles.SelectMany(Crew.CrewOf).ToList();
            foreach (string id in SelectedVehicles)
            {
                if (!RefuseIf(Operations.RescueLadder == id, id, RefusalReason.LadderBusy))
                    Crew.Leave(id);
            }

            List<string> outside = crew.Where(id => Crew.VehicleOf(id) == null).ToList();
            if (outside.Count > 0)
                Selection.Set(outside);
        }

        public void ToggleLadder()
        {
            foreach (string id in SelectedVehicles)
            {
                if (!RefuseIf(Operations.RescueLadder == id, id, RefusalReason.LadderBusy))
                    Ladders.Toggle(id);
            }
        }

        public void Cancel()
        {
            CrewOrders.Cancel(Operations.Release(SelectedUnits));
            VehicleOrders.Cancel(SelectedVehicles);
        }

        public void Tick(double seconds)
        {
            Traffic.Advance(seconds);
            CrewOrders.Tick(seconds);
            VehicleOrders.Tick(seconds);
            Ladders.Tick(seconds);
            Operations.Tick(seconds);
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
