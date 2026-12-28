using System;
using System.Collections.Generic;
using System.Linq;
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

        /// <summary>Verletzte und Gerettete insgesamt.</summary>
        public int PeopleHurt { get; init; } = 1;
        public int PeopleSaved { get; init; } = 1;

        /// <summary>Worauf das Feuer übergegriffen hat.</summary>
        public IReadOnlyList<ExposureKind> SpreadTo { get; init; } = Array.Empty<ExposureKind>();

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

        public int RescuePoints => PersonRescued ? (int)Math.Round(MaxRescuePoints * (0.5 + PatientOutcome / 2) * PeopleSaved / PeopleHurt) : 0;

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
        private const double HealthOfHurtFirefighter = 0.85;
        private const int PatientsPerRow = 3;
        private const double PatientSpacing = 2.4;
        private const double BesideCar = 2.5;

        /// <summary>So stark brennt es, wenn sich Gas oder Ruß entzündet.</summary>
        private const double FlashIntensity = 0.5;

        private readonly List<Patient> _patients = new List<Patient>();
        private readonly bool _burnsAtStart;
        private bool _patientAfterWork;
        private bool _hasFlashed;
        private readonly double _ignitionAt;
        private readonly double _secondsBeforeAlarm;
        private readonly bool _withRescueService;
        private double _unstableSeconds;
        private double _secondsUncooled;
        private double _cooled;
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
            Fire = new BuildingFire(scenario.Floors, scenario.Columns, random, isEnclosed: scenario.HasInterior || scenario.HasGates, hasGates: scenario.HasGates) { GrowthFactor = scenario.FireGrowth };
            if (scenario.CasualtyAt is { } place)
                Casualty = new Casualty(Fire.CellAt(place.Floor, place.Column), scenario.IsCasualtyTrapped);
            HasFuelLeak = scenario.HasFuelLeak;
            if (Casualty?.IsTrapped == true)
                TechnicalRescue = new TechnicalRescue();
            _ignitionAt = MinSecondsToIgnition + (MaxSecondsToIgnition - MinSecondsToIgnition) * random.NextDouble();
            Works = scenario.Works.Select(kind => new SiteWork(kind)).ToList();
            _burnsAtStart = scenario.InitialIntensity > 0 && (scenario.FireChance >= 1 || random.NextDouble() < scenario.FireChance);
            _patientAfterWork = scenario.ChanceOfPatientAfterWork > 0 && random.NextDouble() < scenario.ChanceOfPatientAfterWork;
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

        /// <summary>Häuser, Bäume und Autos daneben, auf die das Feuer übergreifen kann.</summary>
        public Surroundings Surroundings { get; } = new Surroundings();

        /// <summary>null, wenn niemand in Gefahr ist.</summary>
        public Casualty Casualty { get; }

        /// <summary>Ablauf der Befreiung, null ohne eingeklemmte Person.</summary>
        public TechnicalRescue TechnicalRescue { get; }

        /// <summary>Alle Personen, zu denen der Rettungsdienst kann.</summary>
        public IReadOnlyList<Patient> Patients => _patients;

        /// <summary>Person, die am dringendsten Hilfe braucht. Ist niemand mehr hier, die zuletzt versorgte, sonst null.</summary>
        public Patient Patient => Waiting.FirstOrDefault() ?? _patients.LastOrDefault();

        /// <summary>Wer noch am Einsatzort ist, nach Dringlichkeit. Nicht gesichtete Personen kommen zuerst.</summary>
        public IEnumerable<Patient> Waiting => _patients.Where(patient => patient.State == PatientState.OnScene)
            .OrderBy(patient => patient.Category.HasValue ? (int)patient.Category.Value : -1);

        /// <summary>Verletzte, die noch niemand gesichtet hat.</summary>
        public Patient Unassessed => _patients.Find(patient => patient.State == PatientState.OnScene && patient.Category == null);

        /// <summary>Die gerettete oder befreite Person, sobald sie beim Rettungsdienst ist, sonst null.</summary>
        public Patient PatientOfCasualty { get; private set; }

        /// <summary>Platz einer Person in der Verletztenablage.</summary>
        public MapPoint PlaceOf(Patient patient)
        {
            int index = Math.Max(0, _patients.IndexOf(patient));
            return new MapPoint(PatientPlace.X + index % PatientsPerRow * PatientSpacing, PatientPlace.Z + (Scenario.IsReachedFromNorth ? 1 : -1) * (index / PatientsPerRow) * PatientSpacing);
        }

        /// <summary>Arbeitsschritte der technischen Hilfe.</summary>
        public IReadOnlyList<SiteWork> Works { get; }

        /// <summary>Nächster offener Arbeitsschritt oder null. In einem einsturzgefährdeten Haus gibt es nichts mehr zu richten.</summary>
        public SiteWork OpenWork => IsUnsafe && Scenario.HasInterior ? null : Works.FirstOrDefault(work => !work.IsDone);

        /// <summary>Die Oberleitung über dem Brand steht noch unter Spannung, niemand darf Wasser geben.</summary>
        public bool IsLineLive => Phase == IncidentPhase.Active && OpenWork?.Kind == WorkKind.EarthLine;

        /// <summary>Gas oder Ruß kann sich noch entzünden.</summary>
        public bool CanFlash => Scenario.SecondsToIgnition > 0 && !_hasFlashed && !Works[0].IsDone;

        /// <summary>Das Feuer ist aus, aber der Akku ist noch heiß und entzündet sich ohne Kühlung wieder.</summary>
        public bool IsBatteryHot => Scenario.SecondsToRekindle > 0 && Fire.Damage > 0 && !Fire.IsBurning && !Works[0].IsDone;

        /// <summary>Platz, an dem der Rettungsdienst arbeitet, abseits des Eingangs.</summary>
        public MapPoint PatientPlace => Scenario.IsMedical ? Area.Center
            : Scenario.IsOnSidewalk ? new MapPoint(Area.East + BesideCar, Area.Center.Z)
            // Gefunden wird die Person am Ende des abgesuchten Geländes.
            : Scenario.Kind == IncidentKind.MissingPerson ? new MapPoint(Area.East - 2, Area.Center.Z)
            : Before(5, Scenario.IsReachedFromNorth ? 1.5 : 3);

        /// <summary>Platz, von dem aus die Polizei absperrt.</summary>
        public MapPoint CordonPlace => Scenario.IsOnSidewalk ? new MapPoint(Area.West - BesideCar, Area.Center.Z) : Before(-6, 3);

        /// <summary>Die Polizei hat den Einsatzort abgesperrt.</summary>
        public bool IsCordoned { get; private set; }

        /// <summary>Schaulustige stehen im Weg, solange niemand absperrt.</summary>
        public bool HasOnlookers => Phase == IncidentPhase.Active && _seconds >= SecondsToOnlookers && !IsCordoned;

        /// <summary>Arbeitstempo am Patienten und an der Unfallstelle, 1 ohne Behinderung.</summary>
        public double WorkPace => HasOnlookers ? PaceWithOnlookers : 1;

        /// <summary>Das Gebäude droht einzustürzen, niemand darf mehr hinein.</summary>
        public bool IsCollapseImminent => Scenario.HasInterior && !Fire.HasCollapsed && Fire.IsUnstable;

        /// <summary>Einsturzgefahr oder eingestürzt. Ist alles gelöscht, dürfen Trupps wieder hinein und nach Vermissten suchen.</summary>
        public bool IsUnsafe => (IsCollapseImminent || Fire.HasCollapsed) && (Fire.IsBurning || Fire.HasEmbers);

        public IncidentPhase Phase { get; private set; }
        public bool IsExplored { get; private set; }

        /// <summary>Jemand aus dem Haus steht davor und weiß, ob noch jemand drin ist.</summary>
        public bool HasWitness { get; set; }

        /// <summary>Der Zeuge winkt, bis ihn jemand befragt hat.</summary>
        public bool IsWitnessWaiting => HasWitness && Phase == IncidentPhase.Active && !IsExplored;

        /// <summary>Auslaufender Kraftstoff kann sich noch entzünden.</summary>
        public bool HasFuelLeak { get; private set; }

        public int EmergencyRetreats { get; set; }

        /// <summary>null, solange der Einsatz läuft.</summary>
        public IncidentReport Report { get; private set; }

        /// <summary>Zeit bis zum Alarm, 0 sobald er eingegangen ist.</summary>
        public double SecondsToAlarm => Phase == IncidentPhase.Waiting ? Math.Max(0, _secondsBeforeAlarm - _seconds) : 0;

        /// <summary>Sekunden seit dem Alarm.</summary>
        public double Seconds => Phase == IncidentPhase.Waiting ? 0 : _seconds;

        /// <summary>Zugang in der Mitte der Südseite, bei Einsatzorten südlich der Straße auf der Nordseite.</summary>
        public MapPoint Entrance => new MapPoint(Area.Center.X, Scenario.IsReachedFromNorth ? Area.North + EntranceDistance : Area.South - EntranceDistance);

        /// <summary>Punkt vor dem Zugang, vom Einsatzort weg.</summary>
        public MapPoint Before(double beside, double distance) =>
            new MapPoint(Entrance.X + beside, Entrance.Z + (Scenario.IsReachedFromNorth ? distance : -distance));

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
            if (_burnsAtStart)
                Ignite(Scenario.InitialIntensity);
            if (Scenario.IsMedical)
                AddPatients(Scenario.Injured.Count > 0 ? Scenario.Injured : new[] { new Injury(Scenario.IsSevere, 1) });
            else if (_withRescueService)
                AddPatients(Scenario.Injured);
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

            if (CanFlash && _seconds >= Scenario.SecondsToIgnition)
            {
                _hasFlashed = true;
                Ignite(FlashIntensity);
            }

            Fire.Tick(seconds);
            WatchBattery(seconds);
            Surroundings.Tick(Fire, Area, Scenario.HasInterior || Scenario.HasGates, seconds);
            // Wer das Feuer unter dem Dach rechtzeitig löscht, verhindert den Einsturz.
            if (IsCollapseImminent && Fire.IsBurningBelowRoof && (_unstableSeconds += seconds) >= SecondsFromWarningToCollapse)
                Fire.Collapse();
            Casualty?.Tick(seconds);
            foreach (Patient patient in _patients)
                patient.Tick(seconds);
            if (_withRescueService && PatientOfCasualty == null && Casualty?.State == CasualtyState.Rescued)
            {
                // Der Trupp, der die Person gebracht hat, sagt gleich, wie es ihr geht.
                PatientOfCasualty = new Patient(Casualty.IsTrapped || Casualty.Health < HealthWithoutSevereInjury, Casualty.Health);
                PatientOfCasualty.Assess();
                _patients.Add(PatientOfCasualty);
            }

            if (_withRescueService && _patientAfterWork && (OpenWork == null || (Scenario.WorksUntilPatient > 0 && Works.Count(work => work.IsDone) >= Scenario.WorksUntilPatient)))
            {
                _patientAfterWork = false;
                AddPatients(new[] { new Injury(Scenario.IsSevere, 1) });
            }
        }

        /// <summary>Solange jemand kühlt, bleibt der Akku ruhig.</summary>
        private void WatchBattery(double seconds)
        {
            if (!IsBatteryHot || Works[0].Progress > _cooled)
            {
                _secondsUncooled = 0;
                _cooled = Works.Count > 0 ? Works[0].Progress : 0;
                return;
            }

            _secondsUncooled += seconds;
            if (_secondsUncooled < Scenario.SecondsToRekindle)
                return;

            _secondsUncooled = 0;
            Fire.Rekindle(Fire.CellAt(Scenario.FireStart.Floor, Scenario.FireStart.Column));
        }

        /// <summary>Schließt den Einsatz ab, sobald nichts mehr brennt, glimmt oder ausläuft und niemand mehr in Gefahr ist.</summary>
        public bool TryClose(double litersUsed)
        {
            if (Phase != IncidentPhase.Active || Fire.IsBurning || Surroundings.IsBurning || Fire.HasEmbers || HasFuelLeak || Casualty?.IsResolved == false || OpenWork != null || IsPatientWaiting)
                return false;

            Phase = IncidentPhase.Closed;
            // Ohne Rettungsdienst zählt die gerettete Person selbst, sonst ihr Zustand bei der Abfahrt.
            int hurt = _patients.Count + (Casualty != null && PatientOfCasualty == null ? 1 : 0);
            List<Patient> alive = _patients.FindAll(patient => patient.State != PatientState.Dead);
            int saved = alive.Count + (PatientOfCasualty == null && Casualty?.State == CasualtyState.Rescued ? 1 : 0);
            Report = new IncidentReport(
                saved > 0, Math.Min(1, Fire.Damage + Surroundings.Damage), EmergencyRetreats, _seconds, litersUsed,
                hurt > 0, alive.Count > 0 ? alive.Average(patient => patient.Outcome) : 1, Scenario.IsMedical, Fire.HasCollapsed)
            {
                PeopleHurt = hurt, PeopleSaved = saved,
                SpreadTo = Surroundings.All.Where(exposure => exposure.State != ExposureState.Safe).Select(exposure => exposure.Kind).ToList()
            };
            return true;
        }

        private bool IsPatientWaiting => _patients.Exists(patient => !patient.IsResolved)
            || (_withRescueService && _patientAfterWork)
            || (_withRescueService && Casualty?.State == CasualtyState.Rescued && PatientOfCasualty == null);

        /// <summary>Eine Einsatzkraft ist leicht verletzt und braucht den Rettungsdienst.</summary>
        /// <returns>null, wenn es in diesem Dienst keinen Rettungsdienst gibt.</returns>
        public Patient AddHurtFirefighter(string unitId)
        {
            if (!_withRescueService)
                return null;

            var patient = new Patient(false, HealthOfHurtFirefighter) { UnitId = unitId };
            patient.Assess();
            _patients.Add(patient);
            return patient;
        }

        private void AddPatients(IReadOnlyList<Injury> injured)
        {
            _patients.AddRange(injured.Select(injury => new Patient(injury.IsSevere, injury.Health, Scenario.Kind == IncidentKind.PatientTransfer)));
            // Bei einer einzelnen Person gibt es nichts zu sichten.
            if (_patients.Count == 1 && Casualty == null)
                _patients[0].Assess();
        }

        private void Ignite(double intensity)
        {
            Fire.Ignite(Fire.CellAt(Scenario.FireStart.Floor, Scenario.FireStart.Column), intensity);
        }
    }
}
