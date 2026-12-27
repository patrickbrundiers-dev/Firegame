namespace FireCommand.Domain.Vehicles
{
    /// <summary>Technische Daten eines Fahrzeugtyps. Maße in Metern, Geschwindigkeit in Metern pro Sekunde.</summary>
    public sealed class VehicleType
    {
        public VehicleType(string name, int seats, double maxSpeed, double length, double width, double ladderReach = 0, double tankLiters = 0,
            bool hasRescueTools = false, bool carriesPatients = false, bool carriesDoctor = false)
        {
            Name = name;
            Seats = seats;
            MaxSpeed = maxSpeed;
            Length = length;
            Width = width;
            LadderReach = ladderReach;
            TankLiters = tankLiters;
            HasRescueTools = hasRescueTools;
            CarriesPatients = carriesPatients;
            CarriesDoctor = carriesDoctor;
        }

        public string Name { get; }
        public int Seats { get; }
        public double MaxSpeed { get; }
        public double Length { get; }
        public double Width { get; }

        /// <summary>Waagerechte Reichweite der Drehleiter, 0 ohne Leiter.</summary>
        public double LadderReach { get; }

        /// <summary>Löschwasser an Bord, 0 ohne Pumpe.</summary>
        public double TankLiters { get; }

        /// <summary>Hydraulisches Rettungsgerät für eingeklemmte Personen.</summary>
        public bool HasRescueTools { get; }

        /// <summary>Rettungswagen mit Platz für einen Patienten.</summary>
        public bool CarriesPatients { get; }

        /// <summary>Bringt den Notarzt zum Einsatzort.</summary>
        public bool CarriesDoctor { get; }

        public bool IsMedical => CarriesPatients || CarriesDoctor;

        public bool HasLadder => LadderReach > 0;
    }

    public sealed class Vehicle
    {
        /// <param name="callSign">Funkrufname aus Wache, Fahrzeugart und laufender Nummer.</param>
        public Vehicle(string id, string callSign, VehicleType type)
        {
            Id = id;
            CallSign = callSign;
            Type = type;
        }

        public string Id { get; }
        public string CallSign { get; }
        public VehicleType Type { get; }
    }
}
