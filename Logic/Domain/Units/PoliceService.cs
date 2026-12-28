using System.Collections.Generic;
using FireCommand.Domain.Management;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Domain.Units
{
    /// <summary>
    /// Streifen der Polizei. Der Spieler alarmiert sie, am Einsatzort sperren sie selbstständig ab.
    /// Wie der Rettungsdienst gehören sie nicht zur Verwaltung der Feuerwehr.
    /// </summary>
    public static class PoliceService
    {
        private static readonly VehicleType PatrolCar = new VehicleType("Streifenwagen", seats: 2, maxSpeed: 17, length: 4.9, width: 2, isPolice: true);

        public static readonly Vehicle Patrol1 = new Vehicle("vehicle.streife-01", "Polizei 1/1", PatrolCar);
        public static readonly Vehicle Patrol2 = new Vehicle("vehicle.streife-02", "Polizei 1/2", PatrolCar);

        public static readonly StationProfile Station = new StationProfile
        {
            Id = StarterDistrict.PoliceId,
            Name = "Polizeiwache",
            Squads = new[] { new Squad("squad.streife-01", "Streife 1"), new Squad("squad.streife-02", "Streife 2") },
            Vehicles = new[] { Patrol1, Patrol2 }
        };

        public static readonly IReadOnlyList<Firefighter> Crew = new[]
        {
            Officer("police.01", "Mira Lang", "squad.streife-01"),
            Officer("police.02", "Tarek Simon", "squad.streife-01"),
            Officer("police.03", "Svenja Roth", "squad.streife-02"),
            Officer("police.04", "Emil Kaya", "squad.streife-02")
        };

        private static Firefighter Officer(string id, string name, string squadId) =>
            new Firefighter(id, name, squadId, hasBreathingApparatus: false, role: CrewRole.PoliceOfficer);
    }
}
