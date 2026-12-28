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
            : this(personRescued, damage, emergencyRetreats, seconds, liters, hadCasualty, 1, isMedical: false, hasCollapsed: false)
        {
        }

        /// <param name="patientOutcome">Wie gut die Person versorgt in die Klinik kam, 0 bis 1.</param>
        public IncidentReport(
            bool personRescued, double damage, int emergencyRetreats, double seconds, double liters, bool hadCasualty,
            double patientOutcome, bool isMedical, bool hasCollapsed)
        {
            PatientOutcome = patientOutcome;
            IsMedical = isMedical;
            HasCollapsed = hasCollapsed;
            HadCasualty = hadCasualty;
            PersonRescued = personRescued;
            Damage = damage;
            EmergencyRetreats = emergencyRetreats;
            Seconds = seconds;
            Liters = liters;
        }

        public bool HadCasualty { get; }
        public double PatientOutcome { get; }
        public bool IsMedical { get; }
        public bool HasCollapsed { get; }
        public bool PersonRescued { get; }
        public double Damage { get; }
        public int EmergencyRetreats { get; }
        public double Seconds { get; }
        public double Liters { get; }

        public int MaxRescuePoints => IsMedical ? 75 : HadCasualty ? 50 : 0;

        /// <summary>War niemand in Gefahr, zählt der Schutz der Sachwerte entsprechend mehr.</summary>
        public int MaxDamagePoints => IsMedical ? 0 : HadCasualty ? 25 : 75;

        public int RescuePoints => PersonRescued ? (int)Math.Round(MaxRescuePoints * (0.5 + PatientOutcome / 2)) : 0;

        /// <summary>Ist die Hälfte zerstört, gibt es keine Punkte mehr. Ein eingestürztes Dach halbiert sie.</summary>
        public int DamagePoints => (int)Math.Round(MaxDamagePoints * Math.Clamp(1 - Damage * 2, 0, 1) * (HasCollapsed ? 0.5 : 1));

        public int SafetyPoints => Math.Max(0, MaxSafetyPoints - EmergencyRetreats * PointsPerRetreat);

        /// <summary>Zeit zählt bewusst am wenigsten, damit sich riskantes Eilen nicht lohnt.</summary>
        public int TimePoints =>
            (int)Math.Round(MaxTimePoints * Math.Clamp((SlowSeconds - Seconds) / (SlowSeconds - QuickSeconds), 0, 1));

        public int Points => RescuePoints + DamagePoints + SafetyPoints + TimePoints;
    }

    /// <summary>Ein laufender Einsatz. Einsatzart, Ort und Ausgangslage kommen aus dem <see cref="IncidentScenario"/>.</summary>
    public sealed class Incident
    {
        public const double DefaultSecondsBeforeAlarm = 8;
        private const double EntranceDistance = 1.5;
        private const double MinSecondsToIgnition = 150;
        private const double MaxSecondsToIgnition = 240;
        private const double IgnitionIntensity = 0.1;

        private const double SecondsFromWarningToCollapse = 45;
        /// <summary>Nach dieser Zeit haben sich Schaulustige versammelt.</summary>
        private const double SecondsToOnlookers = 90;
        private const double PaceWithOnlookers = 0.75;
        private const double HealthWithoutSevereInjury = 0.6;

        private readonly double _ignitionAt;
        private readonly double _secondsBeforeAlarm;
        private readonly bool _withRescueService;
        private double _unstableSeconds;
        private double _seconds;

        /// <param name="withRescueService">Gerettete müssen vom Rettungsdienst versorgt und abgeholt werden.</param>
        public Incident(
            IncidentScenario scenario, MapLocation site, SeededRandom random,
            double secondsBeforeAlarm = DefaultSecondsBeforeAlarm, bool withRescueService = false, EmergencyCall call = null)
        {
            Call = call ?? EmergencyCall.Accurate(scenario);
            _secondsBeforeAlarm = secondsBeforeAlarm;
            _withRescueService = withRescueService;
            if (scenario.SiteId != site.Id)
                throw new ArgumentException($"{scenario.Id} gehört nicht zu {site.Id}.", nameof(site));

            Scenario = scenario;
            Site = site;
            Fire = new BuildingFire(scenario.Floors, scenario.Columns, random, isEnclosed: scenario.HasInterior);
            if (scenario.CasualtyAt is { } place)
                Casualty = new Casualty(Fire.CellAt(place.Floor, place.Column), scenario.IsCasualtyTrapped);
            HasFuelLeak = scenario.HasFuelLeak;
            _ignitionAt = MinSecondsToIgnition + (MaxSecondsToIgnition - MinSecondsToIgnition) * random.NextDouble();
        }

        public IncidentScenario Scenario { get; }

        /// <summary>Meldung des Anrufers. Sie gilt, bis Kräfte vor Ort sind.</summary>
        public EmergencyCall Call { get; }

        /// <summary>Was die Leitstelle über den Einsatz weiß: zuerst die Meldung, dann die Lage vor Ort.</summary>
        public EmergencyCall Known => IsExplored ? EmergencyCall.Accurate(Scenario) : Call;

        /// <summary>Weiß die Leitstelle, was passiert ist? Auf Sicht erkennt das schon das erste Fahrzeug.</summary>
        public bool IsKindKnown => IsReached || IsExplored || Call.IsKeywordClear;

        /// <summary>Das erste Fahrzeug steht am Einsatzort.</summary>
        public bool IsReached { get; private set; }

        public MapLocation Site { get; }
        public MapArea Area => Site.Area;
        public BuildingFire Fire { get; }

        /// <summary>null, wenn niemand in Gefahr ist.</summary>
        public Casualty Casualty { get; }

        /// <summary>Person für den Rettungsdienst, sobald er zu ihr kann. Sonst null.</summary>
        public Patient Patient { get; private set; }

        /// <summary>Platz, an dem der Rettungsdienst arbeitet, abseits des Eingangs.</summary>
        public MapPoint PatientPlace => Scenario.IsMedical ? Area.Center : new MapPoint(Entrance.X + 5, Entrance.Z - 3);

        /// <summary>Platz, von dem aus die Polizei absperrt.</summary>
        public MapPoint CordonPlace => new MapPoint(Entrance.X - 6, Entrance.Z - 3);

        /// <summary>Die Polizei hat den Einsatzort abgesperrt.</summary>
        public bool IsCordoned { get; private set; }

        /// <summary>Schaulustige stehen im Weg, solange niemand absperrt.</summary>
        public bool HasOnlookers => Phase == IncidentPhase.Active && _seconds >= SecondsToOnlookers && !IsCordoned;

        /// <summary>Arbeitstempo am Patienten und an der Unfallstelle, 1 ohne Behinderung.</summary>
        public double WorkPace => HasOnlookers ? PaceWithOnlookers : 1;

        /// <summary>Das Gebäude droht einzustürzen, niemand darf mehr hinein.</summary>
        public bool IsCollapseImminent => Scenario.HasInterior && !Fire.HasCollapsed && Fire.IsUnstable;

        /// <summary>Einsturzgefahr oder schon eingestürzt.</summary>
        public bool IsUnsafe => IsCollapseImminent || Fire.HasCollapsed;

        public IncidentPhase Phase { get; private set; }
        public bool IsExplored { get; private set; }

        /// <summary>Auslaufender Kraftstoff kann sich noch entzünden.</summary>
        public bool HasFuelLeak { get; private set; }

        public int EmergencyRetreats { get; set; }

        /// <summary>null, solange der Einsatz läuft.</summary>
        public IncidentReport Report { get; private set; }

        /// <summary>Zeit bis zum Alarm, 0 sobald er eingegangen ist.</summary>
        public double SecondsToAlarm => Phase == IncidentPhase.Waiting ? Math.Max(0, _secondsBeforeAlarm - _seconds) : 0;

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
            if (Scenario.IsMedical)
                Patient = new Patient(Scenario.IsSevere);
        }

        /// <summary>Das erste Fahrzeug trifft ein.</summary>
        public void Reach() => IsReached = true;

        public void Explore()
        {
            IsReached = true;
            IsExplored = true;
            Casualty?.Locate();
        }

        /// <summary>Stellt den Brandschutz sicher und bindet ausgelaufenen Kraftstoff.</summary>
        public void Secure() => HasFuelLeak = false;

        public void CordonOff() => IsCordoned = true;

        public void Tick(double seconds)
        {
            if (Phase == IncidentPhase.Closed)
            {
                // Der Rauch zieht auch nach dem Einsatz noch ab.
                Fire.Tick(seconds);
                return;
            }

            _seconds += seconds;
            if (Phase == IncidentPhase.Waiting)
            {
                if (_seconds >= _secondsBeforeAlarm)
                    RaiseAlarm();
                return;
            }

            if (HasFuelLeak && _seconds >= _ignitionAt)
            {
                HasFuelLeak = false;
                Ignite(IgnitionIntensity);
            }

            Fire.Tick(seconds);
            if (IsCollapseImminent && (_unstableSeconds += seconds) >= SecondsFromWarningToCollapse)
                Fire.Collapse();
            Casualty?.Tick(seconds);
            Patient?.Tick(seconds);
            if (_withRescueService && Patient == null && Casualty?.State == CasualtyState.Rescued)
                Patient = new Patient(Casualty.IsTrapped || Casualty.Health < HealthWithoutSevereInjury, Casualty.Health);
        }

        /// <summary>Schließt den Einsatz ab, sobald nichts mehr brennt, glimmt oder ausläuft und niemand mehr in Gefahr ist.</summary>
        public bool TryClose(double litersUsed)
        {
            if (Phase != IncidentPhase.Active || Fire.IsBurning || Fire.HasEmbers || HasFuelLeak || Casualty?.IsResolved == false || IsPatientWaiting)
                return false;

            Phase = IncidentPhase.Closed;
            bool rescued = Casualty == null ? Patient != null : Casualty.State == CasualtyState.Rescued;
            Report = new IncidentReport(
                rescued && Patient?.State != PatientState.Dead, Fire.Damage, EmergencyRetreats, _seconds, litersUsed,
                Casualty != null || Patient != null, Patient?.Outcome ?? 1, Scenario.IsMedical, Fire.HasCollapsed);
            return true;
        }

        private bool IsPatientWaiting => Patient != null
            ? !Patient.IsResolved
            : _withRescueService && Casualty?.State == CasualtyState.Rescued;

        private void Ignite(double intensity)
        {
            Fire.Ignite(Fire.CellAt(Scenario.FireStart.Floor, Scenario.FireStart.Column), intensity);
        }
    }
}
