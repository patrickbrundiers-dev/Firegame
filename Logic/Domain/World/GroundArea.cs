namespace FireCommand.Domain.World
{
    public enum GroundKind
    {
        /// <summary>Fluss quer durch die ganze Karte, Straßen führen auf Brücken hinüber.</summary>
        River,

        /// <summary>Teich mit ovalem Ufer.</summary>
        Pond,

        Park,

        /// <summary>Gepflasterter Platz.</summary>
        Plaza,

        CarPark,
        SportsField,
        ContainerYard,

        /// <summary>Kleingärten mit Lauben, Beeten und Hecken.</summary>
        Allotments,

        /// <summary>Zapfsäulen unter einem Dach.</summary>
        FuelStation,

        /// <summary>Acker mit Getreide, Rüben oder Stoppeln.</summary>
        Field,

        /// <summary>Dichter Wald, den Fahrzeuge nicht befahren.</summary>
        Forest,

        /// <summary>Hof mit Silo und Strohballen.</summary>
        Farmyard,

        /// <summary>Freie Stellplätze für die Autos der Freiwilligen Feuerwehr.</summary>
        AlarmParking,

        /// <summary>Straßenbahn auf Rasengleisen am Fluss.</summary>
        Tramway,

        /// <summary>Gleise quer durch die ganze Karte.</summary>
        Railway
    }

    /// <summary>Fläche ohne Gebäude, etwa ein Platz, ein Park oder ein Gewässer.</summary>
    public sealed class GroundArea
    {
        public GroundArea(string id, GroundKind kind, MapPoint center, double width, double depth)
        {
            Id = id;
            Kind = kind;
            Area = new MapArea(center, width, depth);
        }

        public string Id { get; }
        public GroundKind Kind { get; }
        public MapArea Area { get; }

        /// <summary>Läuft die Fläche über den Kartenrand hinaus weiter?</summary>
        public bool CrossesMap => Kind == GroundKind.River || Kind == GroundKind.Railway;
    }
}
