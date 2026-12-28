using System;

namespace FireCommand.Domain.Incidents
{
    public enum PatientState
    {
        /// <summary>Liegt am Einsatzort und braucht Hilfe.</summary>
        OnScene,
        Aboard,
        Delivered,
        Dead
    }

    /// <summary>Sichtungskategorie, die dringendste zuerst.</summary>
    public enum TriageCategory
    {
        /// <summary>Akut vitale Bedrohung, sofort behandeln (Rot).</summary>
        Immediate,
        /// <summary>Schwer verletzt, aufgeschobene Dringlichkeit (Gelb).</summary>
        Delayed,
        /// <summary>Leicht verletzt, spätere Behandlung (Grün).</summary>
        Minor
    }

    /// <summary>Verletzte Person einer Einsatzlage, bevor jemand sie gesichtet hat.</summary>
    /// <param name="IsSevere">Lebensbedrohlich verletzt, braucht einen Notarzt.</param>
    /// <param name="Health">Lebenswert beim Notruf, 0 bis 1.</param>
    public readonly record struct Injury(bool IsSevere, double Health);

    /// <summary>Verletzte oder erkrankte Person, um die sich der Rettungsdienst kümmert.</summary>
    public sealed class Patient
    {
        /// <summary>Darunter ist auch ein harmloser Fall lebensbedrohlich geworden.</summary>
        private const double HealthOfSevere = 0.6;
        private const double SecondsToLiveSevere = 540;
        private const double SecondsToLive = 1500;
        private const double SecondsOfCare = 40;
        private const double CareWithoutDoctor = 0.5;
        private const double WeightOfHealth = 0.6;
        private const double HealthOfDelayed = 0.75;

        private readonly bool _isStable;
        private bool _isTreated;
        private bool _hadDoctor;

        /// <param name="isStable">Der Zustand verschlechtert sich nicht, etwa bei einem Krankentransport.</param>
        public Patient(bool isSevere, double health = 1, bool isStable = false)
        {
            _isStable = isStable;
            IsSevere = isSevere;
            Health = health;
            CanSit = !isSevere && health >= HealthOfDelayed;
        }

        /// <summary>Lebensbedrohlich. Bleibt Hilfe zu lange aus, wird es jeder Fall.</summary>
        public bool IsSevere { get; private set; }

        /// <summary>Leicht verletzt genug, um zu sitzen und selbst zu gehen.</summary>
        public bool CanSit { get; }

        public PatientState State { get; private set; }

        /// <summary>Verletzte Einsatzkraft, für die diese Person steht, sonst null.</summary>
        public string UnitId { get; init; }

        /// <summary>Einsatzkraft, die die verletzte Person gerade vom Feuer wegträgt, sonst null.</summary>
        public string CarriedBy { get; internal set; }

        /// <summary>null, solange die Person nicht gesichtet ist.</summary>
        public TriageCategory? Category { get; private set; }

        /// <summary>1 stabil, 0 verstorben.</summary>
        public double Health { get; private set; }

        /// <summary>Fortschritt der Versorgung, 0 bis 1. Bei Lebensgefahr geht ohne Notarzt nur die Hälfte.</summary>
        public double Care { get; private set; }

        /// <summary>Mehr kann das anwesende Personal vor Ort nicht tun.</summary>
        public bool IsReadyForTransport => Care >= Limit;

        public bool NeedsDoctor => IsSevere && !_hadDoctor;

        /// <summary>Vom Einsatzort abgeholt oder verstorben.</summary>
        public bool IsResolved => State != PatientState.OnScene;

        /// <summary>Wie gut die Person versorgt in die Klinik kommt, 0 bis 1.</summary>
        public double Outcome => State == PatientState.Dead ? 0 : Health * WeightOfHealth + Care * (1 - WeightOfHealth);

        private double Limit => NeedsDoctor ? CareWithoutDoctor : 1;

        /// <summary>Ordnet die Person nach ihrem jetzigen Zustand ein. Eine zweite Sichtung stuft nie herunter.</summary>
        public void Assess()
        {
            TriageCategory now = IsSevere ? TriageCategory.Immediate
                : Health < HealthOfDelayed ? TriageCategory.Delayed : TriageCategory.Minor;
            if (Category == null || now < Category)
                Category = now;
        }

        public void Treat(double seconds, bool byDoctor)
        {
            _isTreated = true;
            _hadDoctor |= byDoctor;
            // Wer behandelt, sichtet dabei noch einmal.
            Assess();
            Care = Math.Max(Care, Math.Min(Limit, Care + seconds / SecondsOfCare));
        }

        public void Load()
        {
            if (State != PatientState.OnScene)
                throw new InvalidOperationException($"Patient kann im Zustand {State} nicht eingeladen werden.");
            State = PatientState.Aboard;
        }

        public void Deliver()
        {
            if (State != PatientState.Aboard)
                throw new InvalidOperationException($"Patient kann im Zustand {State} nicht übergeben werden.");
            State = PatientState.Delivered;
        }

        /// <summary>Ohne Hilfe verschlechtert sich der Zustand, unter Behandlung kaum noch.</summary>
        public void Tick(double seconds)
        {
            if (State != PatientState.OnScene)
                return;

            if (!_isTreated && !_isStable && Care < 1)
                Health -= seconds * (1 - Care) / (IsSevere ? SecondsToLiveSevere : SecondsToLive);
            _isTreated = false;
            IsSevere |= Health < HealthOfSevere && Care < 1;
            if (Health > 0)
                return;

            Health = 0;
            State = PatientState.Dead;
        }
    }
}
