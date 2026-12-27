using System;
using FireCommand.Core;
using FireCommand.Domain.Fire;
using FireCommand.Domain.World;

namespace FireCommand.Domain.Incidents
{
    public enum IncidentPhase
    {
        /// <summary>Noch kein Alarm.</summary>
        Waiting,
        Active,
        Closed
    }

    /// <summary>Bewertung nach dem Einsatz, höchstens 100 Punkte.</summary>
    public sealed class IncidentReport
    {
        public const int MaxRescuePoints = 50;
        public const int MaxDamagePoints = 25;
        public const int MaxSafetyPoints = 15;
        public const int MaxTimePoints = 10;

        private const int PointsPerRetreat = 5;
        private const double QuickSeconds = 300;
        private const double SlowSeconds = 900;

        public IncidentReport(bool personRescued, double damage, int emergencyRetreats, double seconds, double liters)
        {
            PersonRescued = personRescued;
            Damage = damage;
            EmergencyRetreats = emergencyRetreats;
            Seconds = seconds;
            Liters = liters;
        }

        public bool PersonRescued { get; }
        public double Damage { get; }
        public int EmergencyRetreats { get; }
        public double Seconds { get; }
        public double Liters { get; }

        public int RescuePoints => PersonRescued ? MaxRescuePoints : 0;

        /// <summary>Ab der Hälfte zerstörter Wohnungen gibt es keine Punkte mehr.</summary>
        public int DamagePoints => (int)Math.Round(MaxDamagePoints * Math.Clamp(1 - Damage * 2, 0, 1));

        public int SafetyPoints => Math.Max(0, MaxSafetyPoints - EmergencyRetreats * PointsPerRetreat);

        /// <summary>Zeit zählt bewusst am wenigsten, damit sich riskantes Eilen nicht lohnt.</summary>
        public int TimePoints =>
            (int)Math.Round(MaxTimePoints * Math.Clamp((SlowSeconds - Seconds) / (SlowSeconds - QuickSeconds), 0, 1));

        public int Points => RescuePoints + DamagePoints + SafetyPoints + TimePoints;
    }

    /// <summary>Wohnungsbrand mit einer vermissten Person.</summary>
    public sealed class Incident
    {
        private const int FloorCount = 3;
        private const int ColumnCount = 4;
        private const double SecondsBeforeAlarm = 8;
        private const double InitialIntensity = 0.35;

        private double _seconds;

        public Incident(string id, Building building, SeededRandom random)
        {
            Id = id;
            Building = building;
            Fire = new BuildingFire(FloorCount, ColumnCount, random);
            Casualty = new Casualty(Fire.CellAt(2, 0));
        }

        public string Id { get; }
        public Building Building { get; }
        public BuildingFire Fire { get; }
        public Casualty Casualty { get; }
        public IncidentPhase Phase { get; private set; }
        public bool IsExplored { get; private set; }
        public int EmergencyRetreats { get; set; }

        /// <summary>null, solange der Einsatz läuft.</summary>
        public IncidentReport Report { get; private set; }

        /// <summary>Sekunden seit dem Alarm.</summary>
        public double Seconds => Phase == IncidentPhase.Waiting ? 0 : _seconds;

        /// <summary>Hauseingang in der Mitte der Südseite.</summary>
        public MapPoint Entrance => new MapPoint(Building.Center.X, Building.Center.Z - Building.Depth / 2 - 1.5);

        /// <summary>Fenster einer Wohnung auf der Südseite.</summary>
        public MapPoint SouthWindowOf(FireCell cell)
        {
            double columnWidth = Building.Width / Fire.Columns;
            return new MapPoint(
                Building.Center.X - Building.Width / 2 + (cell.Column + 0.5) * columnWidth,
                Building.Center.Z - Building.Depth / 2);
        }

        public void RaiseAlarm()
        {
            if (Phase != IncidentPhase.Waiting)
                return;

            Phase = IncidentPhase.Active;
            _seconds = 0;
            Fire.Ignite(Fire.CellAt(1, 1), InitialIntensity);
        }

        public void Explore()
        {
            IsExplored = true;
            Casualty.Locate();
        }

        public void Tick(double seconds)
        {
            if (Phase == IncidentPhase.Closed)
                return;

            _seconds += seconds;
            if (Phase == IncidentPhase.Waiting)
            {
                if (_seconds >= SecondsBeforeAlarm)
                    RaiseAlarm();
                return;
            }

            Fire.Tick(seconds);
            Casualty.Tick(seconds);
        }

        /// <summary>Schließt den Einsatz ab, sobald das Feuer aus ist und niemand mehr vermisst wird.</summary>
        public bool TryClose(double litersUsed)
        {
            if (Phase != IncidentPhase.Active || Fire.IsBurning || !Casualty.IsResolved)
                return false;

            Phase = IncidentPhase.Closed;
            Report = new IncidentReport(
                Casualty.State == CasualtyState.Rescued, Fire.Damage, EmergencyRetreats, _seconds, litersUsed);
            return true;
        }
    }
}
