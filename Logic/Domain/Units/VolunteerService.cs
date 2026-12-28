using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Management;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Domain.Units
{
    /// <summary>
    /// Freiwillige Feuerwehr Wiesenbrück. Der Spieler alarmiert und führt sie, sie gehört aber der Gemeinde und kostet
    /// ihn nichts. Ihre Leute sind zu Hause und kommen erst nach dem Alarm mit dem eigenen Auto zum Gerätehaus.
    /// </summary>
    public static class VolunteerService
    {
        public static readonly Vehicle Engine = new Vehicle("vehicle.hlf-03", "Florian 3/46-1",
            new VehicleType("HLF 20", seats: 9, maxSpeed: 14, length: 8.5, width: 2.5, tankLiters: 2000, hasRescueTools: true));

        public static readonly Vehicle SmallEngine = new Vehicle("vehicle.lf-03", "Florian 3/43-1",
            new VehicleType("LF 10", seats: 9, maxSpeed: 14, length: 7.5, width: 2.5, tankLiters: 1200));

        public static readonly Vehicle Tanker = new Vehicle("vehicle.tlf-03", "Florian 3/24-1",
            new VehicleType("TLF 4000", seats: 3, maxSpeed: 12, length: 8, width: 2.5, tankLiters: 4000));

        /// <summary>Gerätewagen Logistik, bringt gefüllte Atemluftflaschen und Material.</summary>
        public static readonly Vehicle Logistics = new Vehicle("vehicle.gwl-03", "Florian 3/74-1",
            new VehicleType("GW-L", seats: 3, maxSpeed: 13, length: 8.8, width: 2.5, carriesAirSupply: true));

        /// <summary>Mannschaftswagen.</summary>
        public static readonly Vehicle CrewVan = new Vehicle("vehicle.mtw-03", "Florian 3/19-1",
            new VehicleType("MTW", seats: 9, maxSpeed: 16, length: 4.9, width: 2));

        /// <summary>Trupps mit ihrem Fahrzeug. Im jeweils letzten Trupp fehlt an manchen Tagen jemand.</summary>
        private static readonly (Squad Squad, Vehicle Vehicle)[] Teams =
        {
            (new Squad("squad.v-hlf-attack", "Angriffstrupp HLF Wiesenbrück"), Engine),
            (new Squad("squad.v-hlf-water", "Wassertrupp HLF Wiesenbrück"), Engine),
            (new Squad("squad.v-hlf-hose", "Schlauchtrupp HLF Wiesenbrück"), Engine),
            (new Squad("squad.v-lf-attack", "Angriffstrupp LF Wiesenbrück"), SmallEngine),
            (new Squad("squad.v-lf-water", "Wassertrupp LF Wiesenbrück"), SmallEngine),
            (new Squad("squad.v-lf-hose", "Schlauchtrupp LF Wiesenbrück"), SmallEngine),
            (new Squad("squad.v-tlf", "Trupp TLF Wiesenbrück"), Tanker)
        };

        private static readonly string[] Names =
        {
            "Hendrik Lammers", "Sabrina Pohl", "Mattis Feldkamp", "Yusuf Demir", "Anke Brinkmann", "Jule Hagemann", "Olaf Westhoff",
            "Merle Tiemann", "Piet Overbeck", "Lara Stein", "Ralf Holtkamp", "Zoe Niehaus", "Karsten Buschmann", "Ines Rottmann"
        };

        public static readonly StationProfile Station = new StationProfile
        {
            Id = VillageDistrict.StationId,
            Name = "Freiwillige Feuerwehr Wiesenbrück",
            Squads = Teams.Select(team => team.Squad).ToList(),
            Vehicles = new[] { Engine, SmallEngine, Tanker },
            Reserve = new[] { Logistics, CrewVan }
        };

        public static readonly IReadOnlyList<Firefighter> Crew = Names.Select((name, i) => new Firefighter(
            $"volunteer.{i + 1:00}", name, Teams[i / 2].Squad.Id, hasBreathingApparatus: !Teams[i / 2].Squad.Id.EndsWith("hose", StringComparison.Ordinal))).ToList();

        public static bool Includes(string unitId) => Crew.Any(unit => unit.Id == unitId);

        public static bool Owns(string vehicleId) => Station.AllVehicles.Any(vehicle => vehicle.Id == vehicleId);

        /// <summary>Fahrzeug, zu dem ein Trupp gehört.</summary>
        internal static Vehicle VehicleOf(string squadId) => Teams.Single(team => team.Squad.Id == squadId).Vehicle;

        /// <summary>Kann bei einem Alarm verhindert sein, etwa bei der Arbeit.</summary>
        internal static bool MayBeAbsent(Firefighter unit) => unit.SquadId.EndsWith("hose", StringComparison.Ordinal);
    }
}
