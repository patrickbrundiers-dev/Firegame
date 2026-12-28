using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;

namespace FireCommand.Application.Dispatch
{
    /// <summary>
    /// Wie viel gerade auf die Leitstelle einstürzt. Ein neuer Notruf kommt erst durch, wenn die Belastung unter der
    /// Grenze liegt. So folgen Einsätze schnell aufeinander, wenn wenig los ist, und lassen Luft bei einer großen Lage.
    /// </summary>
    public sealed class Workload
    {
        public const double NormalLimit = 150;

        private const double MinSecondsBetweenCalls = 30;
        private const double PointsPerVehicle = 5;
        private const double MaxPointsForVehicles = 100;
        private const double PointsPerFire = 20;
        private const double MaxPointsForFire = 70;
        private const double PointsPerPerson = 40;

        /// <summary>Die Belastung wirkt nach: So viele Punkte fallen je Sekunde ab.</summary>
        private const double ReliefPerSecond = 2;

        private double _secondsSinceCall = MinSecondsBetweenCalls;

        /// <summary>Höhere Grenzen bringen mehr Einsätze zugleich.</summary>
        public double Limit { get; set; } = NormalLimit;

        public double Points { get; private set; }

        public bool AllowsCall => Points < Limit && _secondsSinceCall >= MinSecondsBetweenCalls;

        internal void OnCall() => _secondsSinceCall = 0;

        internal void Tick(IEnumerable<IncidentOperations> all, int vehiclesOut, double seconds)
        {
            _secondsSinceCall += seconds;
            double now = Math.Min(MaxPointsForVehicles, vehiclesOut * PointsPerVehicle)
                + all.Where(operations => operations.Incident.Phase == IncidentPhase.Active).Sum(operations => PointsOf(operations.Incident));
            Points = Math.Max(now, Points - ReliefPerSecond * seconds);
        }

        private static double PointsOf(Incident incident)
        {
            double points = incident.IsExplored ? ValueOf(incident.Scenario) / 2 : ValueOf(incident.Scenario);
            points += Math.Min(MaxPointsForFire, PointsPerFire * incident.Fire.Cells.Count(cell => cell.State == FireCellState.Burning));
            if (incident.Casualty?.IsWaiting == true)
                points += PointsPerPerson;
            points += PointsPerPerson * incident.Patients.Count(patient => patient.State == PatientState.OnScene);
            return points;
        }

        private static double ValueOf(IncidentScenario scenario) => scenario.Kind switch
        {
            IncidentKind.MedicalEmergency => scenario.IsSevere ? 40 : 20,
            IncidentKind.PatientTransfer => 10,
            IncidentKind.VehicleFire or IncidentKind.BinFire or IncidentKind.RearEndCollision or IncidentKind.WildlifeCrash or IncidentKind.ElectricCarFire => 40,
            IncidentKind.TrafficAccident or IncidentKind.SidewalkCrash or IncidentKind.PersonUnderLoad or IncidentKind.HazmatLeak
                or IncidentKind.WallCrash or IncidentKind.ScaffoldCollapse or IncidentKind.BrokenGasPipe
                or IncidentKind.RiverRescue or IncidentKind.CarInWater or IncidentKind.TruckFire => 80,
            IncidentKind.TramCrash or IncidentKind.PlaneCrash => 120,
            IncidentKind.BusAccident => 150,
            _ => scenario.IsTechnical ? 30 : 100
        };
    }
}
