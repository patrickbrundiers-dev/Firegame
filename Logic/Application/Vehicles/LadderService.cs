using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Vehicles
{
    public enum LadderState
    {
        Stowed,
        Raising,
        Raised,
        Lowering
    }

    /// <summary>Bringt Drehleitern am Gebäude in Stellung. Mit ausgefahrener Leiter darf nicht gefahren werden.</summary>
    public sealed class LadderService
    {
        public const double SecondsToRaise = 8;

        private readonly CityLayout _layout;
        private readonly RoadTraffic _traffic;
        private readonly CrewService _crew;
        private readonly CommandFeedback _feedback;
        private readonly Dictionary<string, Ladder> _ladders = new Dictionary<string, Ladder>();

        public LadderService(CityLayout layout, RoadTraffic traffic, CrewService crew, CommandFeedback feedback)
        {
            _layout = layout;
            _traffic = traffic;
            _crew = crew;
            _feedback = feedback;
        }

        /// <summary>Brennt es in diesem Gebäude? Dann zeigt die Leiter dorthin, auch wenn ein anderes näher steht.</summary>
        public Func<string, bool> IsOnFire { get; set; } = _ => false;

        public LadderState StateOf(string vehicleId)
        {
            return _ladders.TryGetValue(vehicleId, out Ladder ladder) ? ladder.State : LadderState.Stowed;
        }

        /// <summary>0 eingefahren, 1 in Stellung.</summary>
        public double ProgressOf(string vehicleId)
        {
            return _ladders.TryGetValue(vehicleId, out Ladder ladder) ? ladder.Progress : 0;
        }

        /// <summary>Punkt an der Fassade, auf den die Leiter zeigt.</summary>
        public MapPoint TargetOf(string vehicleId) => _ladders[vehicleId].Target;

        /// <summary>Geschoss, vor dem der Korb steht, null für die übliche Höhe.</summary>
        public int? FloorOf(string vehicleId) => _ladders.TryGetValue(vehicleId, out Ladder ladder) ? ladder.Floor : null;

        /// <summary>Fährt die Leiter vor ein Fenster aus oder schwenkt sie dorthin. Die Dauer des Schwenks bestimmt der Auftraggeber.</summary>
        internal void Aim(string vehicleId, MapPoint facade, int floor)
        {
            if (StateOf(vehicleId) is LadderState.Stowed or LadderState.Lowering)
                _ladders[vehicleId] = new Ladder(facade, ProgressOf(vehicleId));
            _ladders[vehicleId].Target = facade;
            _ladders[vehicleId].Floor = floor;
        }

        /// <summary>Fährt die Leiter ein, falls sie ausgefahren ist.</summary>
        internal void Lower(string vehicleId)
        {
            if (StateOf(vehicleId) is LadderState.Raised or LadderState.Raising)
                _ladders[vehicleId].State = LadderState.Lowering;
        }

        /// <summary>Richtet die Leiter auf das nächste Gebäude aus oder fährt sie wieder ein.</summary>
        public void Toggle(string vehicleId)
        {
            if (ObstacleToToggle(vehicleId) is { } reason)
                _feedback.Refuse(vehicleId, reason);
            else if (IsUp(vehicleId))
                _ladders[vehicleId].State = LadderState.Lowering;
            else
                _ladders[vehicleId] = new Ladder(FacadeNear(vehicleId).Value, ProgressOf(vehicleId));
        }

        /// <summary>Warum sich die Leiter gerade weder auf- noch abbauen lässt, oder null.</summary>
        public RefusalReason? ObstacleToToggle(string vehicleId) =>
            !_traffic.VehicleOf(vehicleId).Type.HasLadder ? RefusalReason.NoLadder
            : _traffic.IsMoving(vehicleId) ? RefusalReason.VehicleMoving
            : IsUp(vehicleId) ? (RefusalReason?)null
            : _crew.CrewOf(vehicleId).Count == 0 ? RefusalReason.NoCrew
            : FacadeNear(vehicleId) == null ? RefusalReason.NoBuildingInReach : (RefusalReason?)null;

        private bool IsUp(string vehicleId) => StateOf(vehicleId) is LadderState.Raised or LadderState.Raising;

        private MapPoint? FacadeNear(string vehicleId) =>
            NearestFacade(_traffic.PoseOf(vehicleId).Position, _traffic.VehicleOf(vehicleId).Type.LadderReach);

        public void Tick(double seconds)
        {
            foreach (Ladder ladder in _ladders.Values)
            {
                if (ladder.State == LadderState.Raising)
                {
                    ladder.Progress = Math.Min(1, ladder.Progress + seconds / SecondsToRaise);
                    if (ladder.Progress >= 1) ladder.State = LadderState.Raised;
                }
                else if (ladder.State == LadderState.Lowering)
                {
                    ladder.Progress = Math.Max(0, ladder.Progress - seconds / SecondsToRaise);
                    if (ladder.Progress <= 0) ladder.State = LadderState.Stowed;
                }
            }
        }

        private MapPoint? NearestFacade(MapPoint from, double reach) =>
            NearestFacade(from, reach, _layout.Buildings.Where(building => IsOnFire(building.Id))) ?? NearestFacade(from, reach, _layout.Buildings);

        private static MapPoint? NearestFacade(MapPoint from, double reach, IEnumerable<Building> buildings)
        {
            MapPoint? nearest = null;
            foreach (Building building in buildings)
            {
                var facade = new MapPoint(
                    Math.Clamp(from.X, building.Center.X - building.Width / 2, building.Center.X + building.Width / 2),
                    Math.Clamp(from.Z, building.Center.Z - building.Depth / 2, building.Center.Z + building.Depth / 2));
                double distance = facade.DistanceTo(from);
                if (distance > reach)
                    continue;

                nearest = facade;
                reach = distance;
            }

            return nearest;
        }

        private sealed class Ladder
        {
            public Ladder(MapPoint target, double progress)
            {
                Target = target;
                Progress = progress;
                State = LadderState.Raising;
            }

            public MapPoint Target { get; set; }
            public int? Floor { get; set; }
            public double Progress { get; set; }
            public LadderState State { get; set; }
        }
    }
}
