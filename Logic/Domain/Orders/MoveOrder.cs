using System;
using FireCommand.Domain.World;

namespace FireCommand.Domain.Orders
{
    /// <summary>Lebenszyklus eines Auftrags nach Docs/CONTROL_SYSTEM.md.</summary>
    public enum OrderStatus
    {
        Created,
        Validated,
        Accepted,
        Executing,
        /// <summary>Vorübergehend unterbrochen, wird erneut versucht.</summary>
        Blocked,
        Completed,
        Failed,
        Cancelled
    }

    /// <summary>Bewegungsauftrag für eine Einsatzkraft. Lässt nur gültige Statuswechsel zu.</summary>
    public sealed class MoveOrder
    {
        public MoveOrder(string unitId, MapPoint target)
        {
            UnitId = unitId;
            Target = target;
        }

        public string UnitId { get; }

        public MapPoint Target { get; }

        public OrderStatus Status { get; private set; } = OrderStatus.Created;

        public bool IsFinished =>
            Status == OrderStatus.Completed || Status == OrderStatus.Failed || Status == OrderStatus.Cancelled;

        public void ChangeStatus(OrderStatus next)
        {
            if (!IsAllowed(next))
                throw new InvalidOperationException($"Auftrag kann nicht von {Status} nach {next} wechseln.");
            Status = next;
        }

        private bool IsAllowed(OrderStatus next)
        {
            if (next == OrderStatus.Cancelled)
                return !IsFinished;

            switch (Status)
            {
                case OrderStatus.Created: return next == OrderStatus.Validated || next == OrderStatus.Failed;
                case OrderStatus.Validated: return next == OrderStatus.Accepted;
                case OrderStatus.Accepted: return next == OrderStatus.Executing || next == OrderStatus.Blocked;
                case OrderStatus.Executing: return next == OrderStatus.Completed || next == OrderStatus.Blocked;
                case OrderStatus.Blocked: return next == OrderStatus.Executing || next == OrderStatus.Failed;
                default: return false;
            }
        }
    }
}
