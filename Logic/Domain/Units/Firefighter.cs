namespace FireCommand.Domain.Units
{
    public enum CrewRole
    {
        Firefighter,
        Paramedic,
        Doctor,
        PoliceOfficer,
        /// <summary>Führt die Gruppe eines Löschfahrzeugs. Erkundet und leitet an, arbeitet aber nicht selbst mit.</summary>
        GroupLeader,
        /// <summary>Führt mit dem Einsatzleitwagen den ganzen Einsatz.</summary>
        IncidentCommander
    }

    /// <summary>Feste Angaben zu einer Einsatzkraft. Ihr Auftrag wird getrennt verwaltet.</summary>
    public sealed class Firefighter
    {
        public Firefighter(string id, string name, string squadId, bool hasBreathingApparatus, int level = 0,
            CrewRole role = CrewRole.Firefighter)
        {
            Role = role;
            Level = level;
            HasBreathingApparatus = hasBreathingApparatus;
            Id = id;
            Name = name;
            SquadId = squadId;
        }

        public string Id { get; }
        public string Name { get; }
        public string SquadId { get; }
        public CrewRole Role { get; }
        public bool IsMedical => Role == CrewRole.Paramedic || Role == CrewRole.Doctor;
        public bool IsPolice => Role == CrewRole.PoliceOfficer;
        public bool IsLeader => Role == CrewRole.GroupLeader || Role == CrewRole.IncidentCommander;

        /// <summary>Gehört zu einem Trupp, der selbst löscht und rettet.</summary>
        public bool IsFireService => Role == CrewRole.Firefighter;

        /// <summary>Ausgebildet und ausgerüstet für den Einsatz unter Atemschutz.</summary>
        public bool HasBreathingApparatus { get; }

        /// <summary>Stufe der Fortbildung. Jede Stufe streckt die Atemluft um zehn Prozent.</summary>
        public int Level { get; }
    }

    /// <summary>Trupp aus mehreren Einsatzkräften.</summary>
    public sealed class Squad
    {
        public Squad(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }
        public string Name { get; }
    }
}
