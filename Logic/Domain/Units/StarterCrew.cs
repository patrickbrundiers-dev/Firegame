using System.Collections.Generic;

namespace FireCommand.Domain.Units
{
    /// <summary>Erste steuerbare Gruppe: sechs Einsatzkräfte in drei Trupps.</summary>
    public static class StarterCrew
    {
        public static readonly IReadOnlyList<Squad> Squads = new[]
        {
            new Squad("squad.attack", "Angriffstrupp"),
            new Squad("squad.water", "Wassertrupp"),
            new Squad("squad.hose", "Schlauchtrupp")
        };

        public static readonly IReadOnlyList<Firefighter> Members = new[]
        {
            new Firefighter("unit.01", "Kaya Brandt", "squad.attack"),
            new Firefighter("unit.02", "Jonas Weber", "squad.attack"),
            new Firefighter("unit.03", "Mira Schulz", "squad.water"),
            new Firefighter("unit.04", "Emre Yilmaz", "squad.water"),
            new Firefighter("unit.05", "Lena Vogt", "squad.hose"),
            new Firefighter("unit.06", "Tim Krüger", "squad.hose")
        };
    }
}
