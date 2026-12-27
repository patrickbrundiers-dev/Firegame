namespace FireCommand.Domain.Units
{
    /// <summary>Feste Angaben zu einer Einsatzkraft. Ihr Auftrag wird getrennt verwaltet.</summary>
    public sealed class Firefighter
    {
        public Firefighter(string id, string name, string squadId)
        {
            Id = id;
            Name = name;
            SquadId = squadId;
        }

        public string Id { get; }
        public string Name { get; }
        public string SquadId { get; }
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
