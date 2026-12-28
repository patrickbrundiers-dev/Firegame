using System;
using FireCommand.Domain.Units;

namespace FireCommand.Domain.Management
{
    public enum Course
    {
        None,
        /// <summary>Atemschutz: erlaubt den Einsatz im Gebäude.</summary>
        BreathingApparatus,
        /// <summary>Fortbildung: Die Atemluft reicht länger.</summary>
        Advanced
    }

    /// <summary>Einsatzkraft der Wache mit allem, was über einen Einsatz hinaus Bestand hat.</summary>
    public sealed class CrewMember
    {
        public const int MaxLevel = 3;
        public const double ExhaustedFrom = 0.8;

        public CrewMember(string id, string name, string squadId, bool hasBreathingApparatus)
        {
            Id = id;
            Name = name;
            SquadId = squadId;
            HasBreathingApparatus = hasBreathingApparatus;
        }

        public string Id { get; }
        public string Name { get; }

        /// <summary>null für Reserve.</summary>
        public string SquadId { get; internal set; }

        public bool HasBreathingApparatus { get; internal set; }

        /// <summary>Stufe der Fortbildung von 0 bis <see cref="MaxLevel"/>.</summary>
        public int Level { get; internal set; }

        /// <summary>0 ausgeruht, 1 völlig erschöpft.</summary>
        public double Fatigue { get; internal set; }

        public Course Course { get; internal set; }
        public int CourseDaysLeft { get; internal set; }
        public int IncidentCount { get; internal set; }

        public bool IsExhausted => Fatigue >= ExhaustedFrom;

        /// <summary>Rückt beim nächsten Einsatz mit aus.</summary>
        public bool IsDeployable => SquadId != null && Course == Course.None && !IsExhausted;

        public Firefighter ToFirefighter() => new Firefighter(Id, Name, SquadId, HasBreathingApparatus, Level);

        internal void Rest(double amount) => Fatigue = Math.Max(0, Fatigue - amount);

        internal void Strain(double amount) => Fatigue = Math.Min(1, Fatigue + amount);
    }
}
