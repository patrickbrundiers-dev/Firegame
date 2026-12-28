using System.Collections.Generic;
using FireCommand.Domain.Management;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Domain.Units
{
    /// <summary>
    /// Führungsdienst der Stadt mit dem Einsatzleitwagen. Der Spieler alarmiert ihn, am Einsatzort richtet er
    /// selbstständig die Führungsstelle ein. Er gehört nicht zur Verwaltung der Wachen und kostet nichts.
    /// </summary>
    public static class CommandService
    {
        public static readonly Vehicle CommandCar = new Vehicle("vehicle.elw-01", "Florian 1/11-1",
            new VehicleType("ELW 1", seats: 4, maxSpeed: 16, length: 5.9, width: 2.1, isCommand: true));

        public static readonly StationProfile Station = new StationProfile
        {
            Id = StarterDistrict.CommandId,
            Name = "Führungsdienst",
            Squads = new[] { new Squad("squad.command", "Führungstrupp") },
            Vehicles = new[] { CommandCar }
        };

        public static readonly IReadOnlyList<Firefighter> Crew = new[]
        {
            Commander("command.01", "Ruth Adler"),
            Commander("command.02", "Bogdan Nowak")
        };

        private static Firefighter Commander(string id, string name) =>
            new Firefighter(id, name, "squad.command", hasBreathingApparatus: false, role: CrewRole.IncidentCommander);
    }
}
