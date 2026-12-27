using System;
using System.Collections.Generic;
using System.Linq;

namespace FireCommand.Domain.Incidents
{
    public enum IncidentKind
    {
        ApartmentFire,
        HouseFire,
        CommercialFire,
        VehicleFire,
        TrafficAccident
    }

    /// <summary>Beschreibung einer Einsatzlage. Den Verlauf bestimmen dieselben Regeln für alle Einsatzarten.</summary>
    public sealed class IncidentScenario
    {
        public string Id { get; init; }
        public IncidentKind Kind { get; init; }

        /// <summary>ID des Einsatzorts in der Stadt.</summary>
        public string SiteId { get; init; }

        /// <summary>Name des Orts für den Spieler.</summary>
        public string Place { get; init; }

        /// <summary>Aufteilung des Objekts: Geschosse und Einheiten von West nach Ost.</summary>
        public int Floors { get; init; } = 1;
        public int Columns { get; init; } = 1;

        /// <summary>Wo das Feuer beginnt oder beim Unfall beginnen kann.</summary>
        public (int Floor, int Column) FireStart { get; init; }

        /// <summary>0, wenn es zu Beginn nicht brennt.</summary>
        public double InitialIntensity { get; init; } = 0.35;

        /// <summary>Einheit mit einer Person in Gefahr oder null.</summary>
        public (int Floor, int Column)? CasualtyAt { get; init; }

        /// <summary>Ein Gebäude lässt sich betreten, ein Auto nicht.</summary>
        public bool HasInterior => Kind != IncidentKind.VehicleFire && Kind != IncidentKind.TrafficAccident;

        /// <summary>Eingeklemmte Person, die nur mit hydraulischem Rettungsgerät freikommt.</summary>
        public bool IsCasualtyTrapped => Kind == IncidentKind.TrafficAccident;

        /// <summary>Auslaufender Kraftstoff entzündet sich, wenn niemand den Brandschutz sicherstellt.</summary>
        public bool HasFuelLeak => Kind == IncidentKind.TrafficAccident;
    }

    /// <summary>Alle Einsatzlagen. Neue Lagen kommen nur hier und bei den Einsatzorten der Stadt dazu.</summary>
    public static class IncidentCatalog
    {
        /// <summary>Erster Einsatz jeder neuen Wache.</summary>
        public static readonly IncidentScenario First = Apartments("incident.apartments-01", "location.apartments-01", "Weststadt");

        public static readonly IReadOnlyList<IncidentScenario> All = new[]
        {
            First,
            House("incident.house-01", "location.house-01", "Weststadt"),
            new IncidentScenario
            {
                Id = "incident.commercial-01", Kind = IncidentKind.CommercialFire, SiteId = "location.commercial-01",
                Place = "Möbelhaus, Weststadt", Columns = 5, FireStart = (0, 3), CasualtyAt = (0, 1)
            },
            CarPark("incident.parking-01", "location.parking-01", "Parkplatz am Möbelhaus, Weststadt"),
            Apartments("incident.apartments-02", "location.apartments-02", "Oststadt"),
            House("incident.house-02", "location.house-02", "Oststadt"),
            new IncidentScenario
            {
                Id = "incident.industrial-01", Kind = IncidentKind.CommercialFire, SiteId = "location.industrial-01",
                Place = "Lagerhalle, Oststadt", Columns = 6, FireStart = (0, 2), InitialIntensity = 0.5
            },
            CarPark("incident.parking-02", "location.parking-02", "Parkplatz am Markt, Oststadt"),
            new IncidentScenario
            {
                Id = "incident.accident-01", Kind = IncidentKind.TrafficAccident, SiteId = "location.accident-01",
                Place = "Landstraße, Oststadt", Columns = 2, FireStart = (0, 0), InitialIntensity = 0, CasualtyAt = (0, 0)
            }
        };

        public static bool Contains(string id) => All.Any(scenario => scenario.Id == id);

        /// <summary>Wählt eine Lage, die sich vom letzten Einsatz unterscheidet.</summary>
        public static IncidentScenario Next(string lastId, ulong seed)
        {
            if (lastId == null)
                return First;

            List<IncidentScenario> others = All.Where(scenario => scenario.Id != lastId).ToList();
            return others[(int)(seed % (ulong)others.Count)];
        }

        private static IncidentScenario Apartments(string id, string siteId, string district) => new IncidentScenario
        {
            Id = id, Kind = IncidentKind.ApartmentFire, SiteId = siteId, Place = "Mehrfamilienhaus, " + district,
            Floors = 3, Columns = 4, FireStart = (1, 1), CasualtyAt = (2, 0)
        };

        private static IncidentScenario House(string id, string siteId, string district) => new IncidentScenario
        {
            Id = id, Kind = IncidentKind.HouseFire, SiteId = siteId, Place = "Einfamilienhaus, " + district,
            Floors = 2, Columns = 2, FireStart = (0, 0), CasualtyAt = (1, 1)
        };

        private static IncidentScenario CarPark(string id, string siteId, string place) => new IncidentScenario
        {
            Id = id, Kind = IncidentKind.VehicleFire, SiteId = siteId, Place = place, Columns = 3, FireStart = (0, 1), InitialIntensity = 0.5
        };
    }
}
