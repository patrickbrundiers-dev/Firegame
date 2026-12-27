using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Orders;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Tests
{
    /// <summary>Ersetzt die Spielwelt: Kräfte kommen erst auf Zuruf an.</summary>
    internal sealed class TestWorld : IUnitNavigator, ICrewPlacement
    {
        private readonly Dictionary<string, MovementState> _states = new Dictionary<string, MovementState>();

        public HashSet<string> Hidden { get; } = new HashSet<string>();
        public Dictionary<string, MapPoint> Shown { get; } = new Dictionary<string, MapPoint>();

        public void ArriveAll()
        {
            foreach (string id in _states.Keys.ToList())
                if (_states[id] == MovementState.Moving)
                    _states[id] = MovementState.Arrived;
        }

        public bool TryMove(string unitId, MapPoint target)
        {
            _states[unitId] = MovementState.Moving;
            return true;
        }

        public MovementState StateOf(string unitId) => _states[unitId];

        public void Stop(string unitId) => _states[unitId] = MovementState.Idle;

        public void Hide(string unitId) => Hidden.Add(unitId);

        public void Show(string unitId, MapPoint position)
        {
            Hidden.Remove(unitId);
            Shown[unitId] = position;
        }
    }
}
