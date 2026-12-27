namespace FireCommand.Domain.Vehicles
{
    /// <summary>Fahrzeuge der Wachen. Werte sind für das Spiel gerundet.</summary>
    public static class StarterFleet
    {
        public static readonly Vehicle Engine = new Vehicle(
            "vehicle.hlf-01", "Florian 1/46-1", new VehicleType("HLF 20", seats: 9, maxSpeed: 14, length: 8.5, width: 2.5, tankLiters: 2000, hasRescueTools: true));

        public static readonly Vehicle Ladder = new Vehicle(
            "vehicle.dlk-01", "Florian 1/33-1", new VehicleType("DLK 23/12", seats: 3, maxSpeed: 12, length: 10, width: 2.5, ladderReach: 23));

        /// <summary>Kleineres Löschfahrzeug der Ostwache ohne Rettungsgerät.</summary>
        public static readonly Vehicle EastEngine = new Vehicle(
            "vehicle.lf-02", "Florian 2/43-1", new VehicleType("LF 10", seats: 9, maxSpeed: 14, length: 7.5, width: 2.5, tankLiters: 1200));

        /// <summary>Tanklöschfahrzeug für Orte, an denen das Wasser aus dem HLF nicht reicht.</summary>
        public static readonly Vehicle Tanker = new Vehicle(
            "vehicle.tlf-01", "Florian 1/24-1", new VehicleType("TLF 4000", seats: 3, maxSpeed: 12, length: 8, width: 2.5, tankLiters: 4000));

        /// <summary>Rüstwagen für eingeklemmte Personen.</summary>
        public static readonly Vehicle RescueTruck = new Vehicle(
            "vehicle.rw-01", "Florian 1/52-1", new VehicleType("RW", seats: 3, maxSpeed: 12, length: 8.2, width: 2.5, hasHeavyRescueTools: true));

        /// <summary>Gerätewagen Atemschutz mit gefüllten Flaschen.</summary>
        public static readonly Vehicle AirSupplyTruck = new Vehicle(
            "vehicle.gw-01", "Florian 1/56-1", new VehicleType("GW-Atemschutz", seats: 3, maxSpeed: 13, length: 7.4, width: 2.5, carriesAirSupply: true));
    }
}
