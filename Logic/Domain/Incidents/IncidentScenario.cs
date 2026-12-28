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
        TrafficAccident,
        /// <summary>Erkrankte oder verletzte Person ohne Feuer und Technik.</summary>
        MedicalEmergency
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
        public bool HasInterior => Kind != IncidentKind.VehicleFire && Kind != IncidentKind.TrafficAccident && !IsMedical;

        public bool IsMedical => Kind == IncidentKind.MedicalEmergency;

        /// <summary>Beschwerden bei einem medizinischen Notfall, wie sie der Anrufer schildert.</summary>
        public string Complaint { get; init; }

        /// <summary>Lebensbedrohlich, hier sollte ein Notarzt dabei sein.</summary>
        public bool IsSevere { get; init; }

        /// <summary>Weitere Verletzte, um die sich der Rettungsdienst kümmert. Bei einem Notfall ersetzen sie die eine Person.</summary>
        public IReadOnlyList<Injury> Injured { get; init; } = Array.Empty<Injury>();

        /// <summary>Alle Personen, für die ein Rettungswagen nötig sein kann.</summary>
        public int PeopleHurt => Injured.Count + (CasualtyAt != null || (IsMedical && Injured.Count == 0) ? 1 : 0);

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
            },
            new IncidentScenario
            {
                Id = "incident.townhouse-01", Kind = IncidentKind.ApartmentFire, SiteId = "location.townhouse-01",
                Place = "Altbau, Innenstadt", Floors = 4, Columns = 2, FireStart = (1, 1), CasualtyAt = (3, 0)
            },
            new IncidentScenario
            {
                Id = "incident.industrial-03", Kind = IncidentKind.CommercialFire, SiteId = "location.industrial-03",
                Place = "Hafenlager, Nordstadt", Columns = 6, FireStart = (0, 4), InitialIntensity = 0.5, CasualtyAt = (0, 1)
            },
            CarPark("incident.parking-03", "location.parking-03", "Parkplatz am Bahnhof, Nordstadt"),
            House("incident.house-03", "location.house-03", "Wiesenbrück"),
            new IncidentScenario
            {
                Id = "incident.barn-01", Kind = IncidentKind.CommercialFire, SiteId = "location.barn-01",
                Place = "Scheune, Wiesenbrück", Columns = 4, FireStart = (0, 1), InitialIntensity = 0.5
            },
            new IncidentScenario
            {
                Id = "incident.accident-02", Kind = IncidentKind.TrafficAccident, SiteId = "location.accident-02",
                Place = "Landstraße vor Wiesenbrück", Columns = 2, FireStart = (0, 1), InitialIntensity = 0, CasualtyAt = (0, 1),
                Injured = new[] { new Injury(false, 0.95), new Injury(false, 0.7) }
            }
        };

        /// <summary>Notfälle allein für den Rettungsdienst.</summary>
        public static readonly IReadOnlyList<IncidentScenario> Medical = new[]
        {
            Emergency("incident.medical-01", "location.medical-01", "Gehweg am Möbelhaus, Weststadt", "Sturz vom Fahrrad, der Arm ist gebrochen", false),
            Emergency("incident.medical-02", "location.medical-02", "Wohnstraße, Weststadt", "Starke Schmerzen in der Brust", true),
            Emergency("incident.medical-03", "location.medical-03", "Nordstraße, Weststadt", "Kreislaufkollaps, die Person ist wieder wach", false),
            Emergency("incident.medical-04", "location.medical-04", "Einkaufsmarkt, Oststadt", "Bewusstlos zusammengebrochen", true),
            Emergency("incident.medical-05", "location.medical-05", "Gewerbegebiet, Oststadt", "Schnittwunde, die Blutung ist stark", true),
            Emergency("incident.medical-06", "location.medical-06", "Südstraße, Oststadt", "Allergische Reaktion mit Atemnot", false),
            Emergency("incident.medical-07", "location.medical-07", "Marktplatz, Innenstadt", "Ohnmacht am Marktstand, die Person ist ansprechbar", false),
            Emergency("incident.medical-08", "location.medical-08", "Bahnhofsvorplatz, Nordstadt", "Krampfanfall, die Person reagiert nicht", true),
            Emergency("incident.medical-09", "location.medical-09", "Stadtpark, Nordstadt", "Beim Joggen zusammengebrochen, kein Puls", true),
            Emergency("incident.medical-10", "location.medical-10", "Schulhof, Nordstadt", "Vom Klettergerüst gefallen, das Bein ist gebrochen", false),
            Emergency("incident.medical-11", "location.medical-11", "Dorfplatz, Wiesenbrück", "Hitzschlag, die Person ist verwirrt", false),
            Emergency("incident.medical-12", "location.medical-12", "Bauernhof, Wiesenbrück", "Von der Leiter gestürzt, die Person ist bewusstlos", true)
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

        private static IncidentScenario Emergency(string id, string siteId, string place, string complaint, bool isSevere) => new IncidentScenario
        {
            Id = id, Kind = IncidentKind.MedicalEmergency, SiteId = siteId, Place = place, InitialIntensity = 0,
            Complaint = complaint, IsSevere = isSevere
        };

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
