using System;
using FireCommand.Domain.Vehicles;

namespace FireCommand.Domain.Management
{
    /// <summary>Zustand eines Fahrzeugs über Einsätze hinweg.</summary>
    public sealed class VehicleRecord
    {
        public const double MinCondition = 0.3;

        public VehicleRecord(Vehicle vehicle)
        {
            Vehicle = vehicle;
        }

        public Vehicle Vehicle { get; }

        /// <summary>1 neuwertig, 0 schrottreif.</summary>
        public double Condition { get; internal set; } = 1;

        /// <summary>Verbleibende Tage in der Werkstatt.</summary>
        public int WorkshopDaysLeft { get; internal set; }

        public bool IsInWorkshop => WorkshopDaysLeft > 0;

        public bool IsDeployable => !IsInWorkshop && Condition >= MinCondition;

        internal void Wear(double amount) => Condition = Math.Max(0, Condition - amount);
    }
}
