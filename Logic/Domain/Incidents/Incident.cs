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
        public const int MaxSafetyPoints = 15;
        public const int MaxTimePoints = 10;

        private const int PointsPerRetreat = 5;
        private const double QuickSeconds = 300;
        private const double SlowSeconds = 900;

        public IncidentReport(bool personRescued, double damage, int emergencyRetreats, double seconds, double liters, bool hadCasualty = true)
        {
            HadCasualty = hadCasualty;
            PersonRescued = personRescued;
            Damage = damage;
            EmergencyRetreats = emergencyRetreats;
            Seconds = seconds;
            Liters = liters;
        }

        public bool HadCasualty { get; }
        public bool PersonRescued { get; }
        public double Damage { get; }
        public int EmergencyRetreats { get; }
        public double Seconds { get; }
        public double Liters { get; }

        public int MaxRescuePoints => HadCasualty ? 50 : 0;

        /// <summary>War niemand in Gefahr, zählt der Schutz der Sachwerte entsprechend mehr.</summary>
        public int MaxDamagePoints => HadCasualty ? 25 : 75;

        public int RescuePoints => PersonRescued ? MaxRescuePoints : 0;

        /// <summary>Ist die Hälfte zerstört, gibt es keine Punkte mehr.</summary>
        public int DamagePoints => (int)Math.Round(MaxDamagePoints * Math.Clamp(1 - Damage * 2, 0, 1));

        public int SafetyPoints => Math.Max(0, MaxSafetyPoints - EmergencyRetreats * PointsPerRetreat);

        /// <summary>Zeit zählt bewusst am wenigsten, damit sich riskantes Eilen nicht lohnt.</summary>
        public int TimePoints =>
            (int)Math.Round(MaxTimePoints * Math.Clamp((SlowSeconds - Seconds) / (SlowSeconds - QuickSeconds), 0, 1));

        public int Points => RescuePoints + DamagePoints + SafetyPoints + TimePoints;
    }

    /// <summary>Ein laufender Einsatz. Einsatzart, Ort und Ausgangslage kommen aus dem <see cref="IncidentScenario"/>.</summary>
    public sealed class Incident
    {
        private const double SecondsBeforeAlarm = 8;
        private const double EntranceDistance = 1.5;
        private const double MinSecondsToIgnition = 150;
        private const double MaxSecondsToIgnition = 240;
        private const double IgnitionIntensity = 0.1;

        private readonly double _ignitionAt;
        private double _seconds;

        public Incident(IncidentScenario scenario, MapLocation site, SeededRandom random)
        {
            if (scenario.SiteId != site.Id)
                throw new ArgumentException($"{scenario.Id} gehört nicht zu {site.Id}.", nameof(site));

            Scenario = scenario;
            Site = site;
            Fire = new BuildingFire(scenario.Floors, scenario.Columns, random);
            if (scenario.CasualtyAt is { } place)
                Casualty = new Casualty(Fire.CellAt(place.Floor, place.Column), scenario.IsCasualtyTrapped);
            HasFuelLeak = scenario.HasFuelLeak;
            _ignitionAt = MinSecondsToIgnition + (MaxSecondsToIgnition - MinSecondsToIgnition) * random.NextDouble();
        }

        public IncidentScenario Scenario { get; }
        public MapLocation Site { get; }
        public MapArea Area => Site.Area;
        public BuildingFire Fire { get; }

        /// <summary>null, wenn niemand in Gefahr ist.</summary>
        public Casualty Casualty { get; }

        public IncidentPhase Phase { get; private set; }
        public bool IsExplored { get; private set; }

        /// <summary>Auslaufender Kraftstoff kann sich noch entzünden.</summary>
        public bool HasFuelLeak { get; private set; }

        public int EmergencyRetreats { get; set; }

        /// <summary>null, solange der Einsatz läuft.</summary>
        public IncidentReport Report { get; private set; }

        /// <summary>Sekunden seit dem Alarm.</summary>
        public double Seconds => Phase == IncidentPhase.Waiting ? 0 : _seconds;

        /// <summary>Zugang in der Mitte der Südseite.</summary>
        public MapPoint Entrance => new MapPoint(Area.Center.X, Area.South - EntranceDistance);

        /// <summary>Südseite einer Einheit, bei Gebäuden das Fenster.</summary>
        public MapPoint SouthSideOf(FireCell cell)
        {
            return new MapPoint(Area.West + (cell.Column + 0.5) * Area.Width / Fire.Columns, Area.South);
        }

        public void RaiseAlarm()
        {
            if (Phase != IncidentPhase.Waiting)
                return;

            Phase = IncidentPhase.Active;
            _seconds = 0;
            if (Scenario.InitialIntensity > 0)
                Ignite(Scenario.InitialIntensity);
        }

        public void Explore()
        {
            IsExplored = true;
            Casualty?.Locate();
        }

        /// <summary>Stellt den Brandschutz sicher und bindet ausgelaufenen Kraftstoff.</summary>
        public void Secure() => HasFuelLeak = false;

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

            if (HasFuelLeak && _seconds >= _ignitionAt)
            {
                HasFuelLeak = false;
                Ignite(IgnitionIntensity);
            }

            Fire.Tick(seconds);
            Casualty?.Tick(seconds);
        }

        /// <summary>Schließt den Einsatz ab, sobald nichts mehr brennt oder ausläuft und niemand mehr in Gefahr ist.</summary>
        public bool TryClose(double litersUsed)
        {
            if (Phase != IncidentPhase.Active || Fire.IsBurning || HasFuelLeak || Casualty?.IsResolved == false)
                return false;

            Phase = IncidentPhase.Closed;
            Report = new IncidentReport(
                Casualty?.State == CasualtyState.Rescued, Fire.Damage, EmergencyRetreats, _seconds, litersUsed, Casualty != null);
            return true;
        }

        private void Ignite(double intensity)
        {
            Fire.Ignite(Fire.CellAt(Scenario.FireStart.Floor, Scenario.FireStart.Column), intensity);
        }
    }
}
