using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Orders;
using FireCommand.Domain.World;

namespace FireCommand.Application.Orders
{
    /// <summary>
    /// Nimmt Aufträge des Spielers an und führt sie aus. Bei einer Blockade wird begrenzt oft neu
    /// versucht, danach schlägt der Auftrag fehl. Ziele wechselt der Dienst nie von sich aus.
    /// </summary>
    public sealed class OrderService
    {
        public const int MaxRetries = 3;
        public const double SecondsBetweenRetries = 2;

        private readonly IUnitNavigator _navigator;
        private readonly Dictionary<string, ActiveOrder> _current = new Dictionary<string, ActiveOrder>();

        public OrderService(IUnitNavigator navigator)
        {
            _navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
        }

        /// <summary>Wird nach jedem Statuswechsel ausgelöst.</summary>
        public event Action<MoveOrder> StatusChanged;

        /// <summary>Letzter Auftrag der Einheit, auch wenn er beendet ist. null, wenn es noch keinen gab.</summary>
        public MoveOrder LatestOrderOf(string unitId)
        {
            return _current.TryGetValue(unitId, out ActiveOrder active) ? active.Order : null;
        }

        /// <summary>Schickt Einheiten zu einem Ziel. Laufende Aufträge dieser Einheiten werden abgebrochen.</summary>
        /// <param name="focus">Blickpunkt, falls sich die Einheiten hintereinander aufstellen, etwa an einem Strahlrohr.</param>
        public void Move(IReadOnlyCollection<string> unitIds, MapPoint target, MapPoint? focus = null)
        {
            Cancel(unitIds);

            IReadOnlyList<MapPoint> places = focus is MapPoint point
                ? Formation.InLine(target, point, unitIds.Count)
                : Formation.Around(target, unitIds.Count);
            int index = 0;
            foreach (string unitId in unitIds)
            {
                // Liegt der Platz in der Formation z. B. in einer Wand, geht die Einheit direkt zum Ziel.
                MapPoint place = places[index++];
                bool started = _navigator.TryMove(unitId, place);
                if (!started)
                {
                    place = target;
                    started = _navigator.TryMove(unitId, place);
                }

                var active = new ActiveOrder(new MoveOrder(unitId, place));
                _current[unitId] = active;
                ChangeStatus(active.Order, OrderStatus.Validated);
                ChangeStatus(active.Order, OrderStatus.Accepted);
                ChangeStatus(active.Order, started ? OrderStatus.Executing : OrderStatus.Blocked);
            }
        }

        /// <summary>Bricht laufende Aufträge ab. Einheiten ohne laufenden Auftrag bleiben unberührt.</summary>
        public void Cancel(IEnumerable<string> unitIds)
        {
            foreach (string unitId in unitIds)
            {
                if (!_current.TryGetValue(unitId, out ActiveOrder active) || active.Order.IsFinished)
                    continue;

                _navigator.Stop(unitId);
                ChangeStatus(active.Order, OrderStatus.Cancelled);
            }
        }

        /// <summary>Gleicht die Aufträge mit der Bewegung ab. Aufruf je Simulationsschritt.</summary>
        public void Tick(double seconds)
        {
            foreach (ActiveOrder active in _current.Values.ToList())
            {
                if (active.Order.Status == OrderStatus.Executing)
                    CheckMovement(active);
                else if (active.Order.Status == OrderStatus.Blocked)
                    Retry(active, seconds);
            }
        }

        private void CheckMovement(ActiveOrder active)
        {
            switch (_navigator.StateOf(active.Order.UnitId))
            {
                case MovementState.Arrived:
                    ChangeStatus(active.Order, OrderStatus.Completed);
                    break;
                case MovementState.Blocked:
                    active.SecondsBlocked = 0;
                    ChangeStatus(active.Order, OrderStatus.Blocked);
                    break;
            }
        }

        private void Retry(ActiveOrder active, double seconds)
        {
            active.SecondsBlocked += seconds;
            if (active.SecondsBlocked < SecondsBetweenRetries)
                return;

            active.SecondsBlocked = 0;
            active.Retries++;
            if (_navigator.TryMove(active.Order.UnitId, active.Order.Target))
                ChangeStatus(active.Order, OrderStatus.Executing);
            else if (active.Retries >= MaxRetries)
                ChangeStatus(active.Order, OrderStatus.Failed);
        }

        private void ChangeStatus(MoveOrder order, OrderStatus status)
        {
            order.ChangeStatus(status);
            StatusChanged?.Invoke(order);
        }

        private sealed class ActiveOrder
        {
            public ActiveOrder(MoveOrder order)
            {
                Order = order;
            }

            public MoveOrder Order { get; }
            public int Retries { get; set; }
            public double SecondsBlocked { get; set; }
        }
    }
}
