namespace FireCommand.Domain.Vehicles
{
    /// <summary>Technische Daten eines Fahrzeugtyps. Maße in Metern, Geschwindigkeit in Metern pro Sekunde.</summary>
    public sealed class VehicleType
    {
        public VehicleType(string name, int seats, double maxSpeed, double length, double width, double ladderReach = 0, double tankLiters = 0,
            bool hasRescueTools = false, bool carriesPatients = false, bool carriesDoctor = false,
            bool hasHeavyRescueTools = false, bool carriesAirSupply = false, bool isPolice = false, bool isCommand = false)
        {
            Name = name;
            Seats = seats;
            MaxSpeed = maxSpeed;
            Length = length;
            Width = width;
            LadderReach = ladderReach;
            TankLiters = tankLiters;
            HasRescueTools = hasRescueTools || hasHeavyRescueTools;
            HasHeavyRescueTools = hasHeavyRescueTools;
            CarriesAirSupply = carriesAirSupply;
            IsPolice = isPolice;
            IsCommand = isCommand;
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

        /// <summary>Tanklöschfahrzeug, das vor allem Wasser bringt.</summary>
        public bool IsTanker => TankLiters >= 3000;

        /// <summary>Hydraulisches Rettungsgerät für eingeklemmte Personen.</summary>
        public bool HasRescueTools { get; }

        /// <summary>Großer Rüstsatz, mit dem eine Befreiung schneller geht.</summary>
        public bool HasHeavyRescueTools { get; }

        /// <summary>Bringt gefüllte Atemluftflaschen zum Einsatzort.</summary>
        public bool CarriesAirSupply { get; }

        public bool IsPolice { get; }

        /// <summary>Einsatzleitwagen, an dem die Führungsstelle entsteht.</summary>
        public bool IsCommand { get; }

        /// <summary>Rettungswagen mit Platz für einen Patienten.</summary>
        public bool CarriesPatients { get; }

        /// <summary>Bringt den Notarzt zum Einsatzort.</summary>
        public bool CarriesDoctor { get; }

        public bool IsMedical => CarriesPatients || CarriesDoctor;

        /// <summary>Fahrzeug der Feuerwehr, also weder Rettungsdienst noch Polizei.</summary>
        public bool IsFireService => !IsMedical && !IsPolice;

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
