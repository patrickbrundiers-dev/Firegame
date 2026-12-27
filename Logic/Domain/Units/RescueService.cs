using System.Collections.Generic;
using FireCommand.Domain.Management;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Domain.Units
{
    /// <summary>
    /// Rettungsdienst des Landkreises an der Klinik. Der Spieler alarmiert und führt ihn, Personal und Kosten
    /// trägt der Kreis. Er gehört deshalb nicht zur Verwaltung der Feuerwehr.
    /// </summary>
    public static class RescueService
    {
        private static readonly VehicleType Ambulance = new VehicleType("RTW", seats: 3, maxSpeed: 15, length: 6.6, width: 2.2, carriesPatients: true);
        private static readonly VehicleType DoctorCar = new VehicleType("NEF", seats: 2, maxSpeed: 17, length: 4.9, width: 2, carriesDoctor: true);

        public static readonly Vehicle Ambulance1 = new Vehicle("vehicle.rtw-01", "Rettung 1/83-1", Ambulance);
        public static readonly Vehicle Ambulance2 = new Vehicle("vehicle.rtw-02", "Rettung 1/83-2", Ambulance);
        public static readonly Vehicle Doctor = new Vehicle("vehicle.nef-01", "Rettung 1/82-1", DoctorCar);

        public static readonly StationProfile Station = new StationProfile
        {
            Id = StarterDistrict.ClinicId,
            Name = "Klinik mit Rettungswache",
            Squads = new[]
            {
                new Squad("squad.rtw-01", "Besatzung RTW 1"), new Squad("squad.rtw-02", "Besatzung RTW 2"), new Squad("squad.nef-01", "Notarzt")
            },
            Vehicles = new[] { Ambulance1, Ambulance2, Doctor }
        };

        public static readonly IReadOnlyList<Firefighter> Crew = new[]
        {
            Medic("medic.01", "Sina Hartmann", "squad.rtw-01"),
            Medic("medic.02", "Deniz Aydin", "squad.rtw-01"),
            Medic("medic.03", "Lukas Berg", "squad.rtw-02"),
            Medic("medic.04", "Nele Sommer", "squad.rtw-02"),
            Medic("medic.05", "Dr. Amira Haddad", "squad.nef-01", CrewRole.Doctor),
            Medic("medic.06", "Jan Reuter", "squad.nef-01")
        };

        private static Firefighter Medic(string id, string name, string squadId, CrewRole role = CrewRole.Paramedic) =>
            new Firefighter(id, name, squadId, hasBreathingApparatus: false, role: role);
    }
}
