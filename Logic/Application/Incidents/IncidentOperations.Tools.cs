using System.Linq;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    /// <summary>
    /// Werkzeuge, Taschen und Trage holt jeder Trupp an einem Fahrzeug, das sie geladen hat. Handgerät behält er, bis er
    /// ein anderes braucht oder aufsitzt.
    /// </summary>
    public sealed partial class IncidentOperations
    {
        private const double SecondsToTakeTool = 2;
        private const double DistanceBesideVehicle = 0.9;

        /// <summary>Ohne Notfallrucksack bleibt nur Erste Hilfe mit den Händen.</summary>
        private const double PaceWithoutTools = 0.5;

        private Tool? ToolFor(CrewTask task)
        {
            switch (task.Kind)
            {
                case CrewTaskKind.Explore:
                case CrewTaskKind.MopUp:
                    return Tool.EntryTools;
                case CrewTaskKind.StandBy:
                    return Tool.SafetyBag;
                case CrewTaskKind.Ventilate:
                    return Tool.Fan;
                case CrewTaskKind.Secure:
                    return Tool.Hoses;
                case CrewTaskKind.FreeTrapped:
                    return Tool.RescueTools;
                case CrewTaskKind.Work:
                    return ToolOf(ReadyWork?.Kind);
                case CrewTaskKind.OpenGate:
                    return Tool.CutOffSaw;
                case CrewTaskKind.CordonOff:
                    return Tool.Cones;
                case CrewTaskKind.LoadPatient:
                    return Tool.Stretcher;
                case CrewTaskKind.Treat:
                case CrewTaskKind.Triage:
                    return task.UnitIds.Any(id => _roster[id].Role == CrewRole.Doctor) ? Tool.DoctorCase : Tool.EmergencyBag;
                default:
                    return null;
            }
        }

        private void FetchTool(CrewTask task, Tool tool)
        {
            task.Tool = tool;
            if (_roster.ToolOf(task.UnitIds[0]) == tool)
            {
                task.HasEquipment = true;
                return;
            }

            // Ohne passendes Fahrzeug in der Nähe geht der Trupp mit leeren Händen los.
            task.ToolVehicleId = task.SupplierId ?? NearestWith(tool, task.Destination);
            if (task.ToolVehicleId != null)
                task.Stops.Enqueue((PlaceToTake(tool, task.ToolVehicleId, task.Destination), IsHandheld(tool) ? SecondsToTakeTool : SecondsToEquip));
        }

        /// <summary>Fahrzeuge hinter dem Hallentor zählen nicht, an ihre Fächer kommt der Trupp nicht heran.</summary>
        private string NearestWith(Tool tool, MapPoint point) => _traffic.Vehicles
            .Where(vehicle => VehicleLoad.Of(vehicle.Type).Contains(tool) && !_traffic.IsMoving(vehicle.Id) && !_traffic.IsInHall(vehicle.Id)
                && DistanceTo(vehicle.Id, point) <= MaxDistanceToAmbulance)
            .OrderBy(vehicle => DistanceTo(vehicle.Id, point)).FirstOrDefault()?.Id;

        /// <summary>Schweres liegt am Heck, Handgerät und Taschen in den Fächern der Seite, die zur Einsatzstelle zeigt.</summary>
        private MapPoint PlaceToTake(Tool tool, string vehicleId, MapPoint towards)
        {
            if (!IsHandheld(tool) || tool == Tool.Cones)
                return RearOf(vehicleId);

            double beside = _traffic.VehicleOf(vehicleId).Type.Width / 2 + DistanceBesideVehicle;
            return new[] { -beside, beside }.Select(side => _traffic.PoseOf(vehicleId).Local(-1, side)).OrderBy(towards.DistanceTo).First();
        }

        private static bool IsHandheld(Tool tool) => tool is not (Tool.Hoses or Tool.Fan or Tool.Stretcher or Tool.PortableLadder or Tool.JumpCushion);

        /// <returns>false, wenn das Fahrzeug inzwischen weggefahren ist.</returns>
        private bool TakeTool(CrewTask task)
        {
            if (_traffic.IsMoving(task.ToolVehicleId) || DistanceTo(task.ToolVehicleId, task.Destination) > MaxDistanceToAmbulance)
                return false;

            Tool tool = task.Tool.Value;
            if (IsHandheld(tool))
                _roster.Take(task.SquadId, tool);
            else if (tool == Tool.Stretcher)
                _roster.PutAwayOf(task.UnitIds[0]);
            return true;
        }

        /// <summary>Ist der Weg an die Fahrzeugseite versperrt, versucht es der Trupp am Heck.</summary>
        private bool GetsAroundObstacle(CrewTask task)
        {
            if (task.TriesRear || !IsHandheld(task.Tool.Value) || task.UnitIds.Any(id => _orders.LatestOrderOf(id).Status == OrderStatus.Cancelled))
                return false;

            task.TriesRear = true;
            double seconds = task.Stops.Dequeue().Seconds;
            task.Stops.Clear();
            task.Stops.Enqueue((RearOf(task.ToolVehicleId), seconds));
            _orders.Move(task.UnitIds, task.CurrentPlace);
            return true;
        }
    }
}
