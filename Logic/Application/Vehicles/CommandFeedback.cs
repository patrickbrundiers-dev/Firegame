using System;

namespace FireCommand.Application.Vehicles
{
    public enum RefusalReason
    {
        NoCrew,
        NoRoadNearby,
        LadderRaised,
        VehicleMoving,
        VehicleFull,
        VehicleLeft,
        NoLadder,
        NoBuildingInReach,
        UnitAboard
    }

    /// <summary>Meldet dem Spieler, warum ein Befehl nicht ausgeführt wird.</summary>
    public sealed class CommandFeedback
    {
        /// <summary>ID der Einsatzkraft oder des Fahrzeugs und der Grund.</summary>
        public event Action<string, RefusalReason> Refused;

        public void Refuse(string id, RefusalReason reason) => Refused?.Invoke(id, reason);
    }
}
