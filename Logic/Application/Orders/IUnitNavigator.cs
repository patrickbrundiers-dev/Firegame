using FireCommand.Domain.World;

namespace FireCommand.Application.Orders
{
    public enum MovementState
    {
        Idle,
        Moving,
        Arrived,
        Blocked
    }

    /// <summary>Bewegt Einheiten in der Spielwelt. Wird von der Engine-Seite umgesetzt.</summary>
    public interface IUnitNavigator
    {
        /// <returns>false, wenn es keinen vollständigen Weg gibt. Die Einheit bleibt dann stehen.</returns>
        bool TryMove(string unitId, MapPoint target);

        MovementState StateOf(string unitId);

        void Stop(string unitId);
    }
}
