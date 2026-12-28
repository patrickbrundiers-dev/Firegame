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
        MedicalEmergency,
        /// <summary>Liegender Patient ohne Eile, etwa von der Praxis in die Klinik.</summary>
        PatientTransfer,
        /// <summary>Die Brandmeldeanlage hat ausgelöst, meist ohne Feuer.</summary>
        AutomaticAlarm,
        /// <summary>Nachbarn hören einen Rauchmelder.</summary>
        SmokeDetector,
        BinFire,
        /// <summary>Brand auf einem Feld.</summary>
        FieldFire,
        ContainerFire,
        /// <summary>Reihe verschlossener Garagen.</summary>
        GarageFire,
        RoofFire,
        ChimneyFire,
        OilSpill,
        FallenTree,
        DoorOpening,
        /// <summary>Auffahrunfall ohne Eingeklemmte.</summary>
        RearEndCollision,
        /// <summary>Ein Auto ist von der Fahrbahn auf den Gehweg geraten und hat jemanden erfasst.</summary>
        SidewalkCrash,
        /// <summary>Busunfall mit vielen Verletzten.</summary>
        BusAccident,
        PersonUnderLoad,
        GasLeak,
        StuckLift,
        FloodedCellar,
        LooseRoofPart,
        AnimalRescue,
        HazmatLeak,
        WaterRescue,
        /// <summary>Elektroauto: Der Akku entzündet sich wieder, bis er lange genug gekühlt ist.</summary>
        ElectricCarFire,
        /// <summary>Auto gegen ein Reh.</summary>
        WildlifeCrash,
        /// <summary>Ein Auto ist gegen eine Hauswand gefahren, die Wand muss abgestützt werden.</summary>
        WallCrash,
        /// <summary>Kind steckt im Klettergerüst fest.</summary>
        TrappedChild,
        /// <summary>Angebrochener Ast über einem Weg.</summary>
        HangingBranch,
        FloodedStreet,
        /// <summary>Ein Bagger hat eine Gasleitung erwischt.</summary>
        BrokenGasPipe,
        /// <summary>Eingestürztes Baugerüst mit einem Verschütteten.</summary>
        ScaffoldCollapse,
        /// <summary>Brennender Sattelzug, aus dem Diesel läuft.</summary>
        TruckFire,
        ForestFire,
        /// <summary>Rangierlok unter der Oberleitung. Vor dem Löschen muss die Leitung geerdet sein.</summary>
        TrainFire,
        /// <summary>Die Feuerwehr sucht ein Gelände ab.</summary>
        MissingPerson,
        /// <summary>Person treibt im Fluss, nur mit dem Boot zu erreichen.</summary>
        RiverRescue,
        /// <summary>Auto im Fluss, ein Taucher holt den Fahrer heraus.</summary>
        CarInWater,
        /// <summary>Straßenbahn gegen Auto.</summary>
        TramCrash,
        /// <summary>Abgestürztes Sportflugzeug.</summary>
        PlaneCrash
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

        /// <summary>Wie schnell ein Brand im Freien größer wird, bezogen auf offenen Brand. Hinter Blech weniger als 1.</summary>
        public double FireGrowth { get; init; } = 1;

        /// <summary>Einheit mit einer Person in Gefahr oder null.</summary>
        public (int Floor, int Column)? CasualtyAt { get; init; }

        /// <summary>Ein Gebäude lässt sich betreten, ein Auto nicht.</summary>
        public bool HasInterior => Kind is IncidentKind.ApartmentFire or IncidentKind.HouseFire or IncidentKind.CommercialFire or IncidentKind.RoofFire
            or IncidentKind.ChimneyFire or IncidentKind.AutomaticAlarm or IncidentKind.SmokeDetector or IncidentKind.DoorOpening or IncidentKind.GasLeak
            or IncidentKind.StuckLift or IncidentKind.FloodedCellar or IncidentKind.LooseRoofPart;

        /// <summary>Verschlossene Tore: Gelöscht wird erst, wenn ein Trupp das Tor aufgeschnitten hat.</summary>
        public bool HasGates => Kind == IncidentKind.GarageFire;

        public bool IsMedical => Kind is IncidentKind.MedicalEmergency or IncidentKind.PatientTransfer;

        /// <summary>Am Einsatzort im Freien steht etwas, das brennen oder jemanden einklemmen kann.</summary>
        public bool HasObjects => Kind is IncidentKind.VehicleFire or IncidentKind.BinFire
            or IncidentKind.FieldFire or IncidentKind.ContainerFire or IncidentKind.GarageFire or IncidentKind.PersonUnderLoad
            or IncidentKind.ElectricCarFire or IncidentKind.BrokenGasPipe or IncidentKind.ScaffoldCollapse
            or IncidentKind.TruckFire or IncidentKind.ForestFire or IncidentKind.TrainFire or IncidentKind.PlaneCrash || IsCrash;

        /// <summary>In Wohnhäusern kennt jemand die Nachbarn und wartet vor der Tür auf die Feuerwehr.</summary>
        public bool CanHaveWitness => Kind is IncidentKind.ApartmentFire or IncidentKind.HouseFire or IncidentKind.RoofFire;

        /// <summary>Unfall mit Autos auf der Straße.</summary>
        public bool IsCrash => Kind is IncidentKind.TrafficAccident or IncidentKind.RearEndCollision or IncidentKind.SidewalkCrash or IncidentKind.BusAccident
            or IncidentKind.WildlifeCrash or IncidentKind.WallCrash or IncidentKind.TramCrash;

        /// <summary>Vor dem Notruf ist am Einsatzort noch nichts zu sehen.</summary>
        public bool AppearsWithCall => IsCrash || Kind is IncidentKind.ScaffoldCollapse or IncidentKind.PlaneCrash;

        /// <summary>Verletzte und Trupps müssen auf dem Gehweg bleiben, gleich südlich beginnt die Fahrbahn.</summary>
        public bool IsOnSidewalk => Kind is IncidentKind.SidewalkCrash or IncidentKind.WallCrash;

        /// <summary>Die Straße liegt nördlich, dort arbeiten die Trupps und dort liegen die Verletzten.</summary>
        public bool IsReachedFromNorth { get; init; }

        /// <summary>Technische Hilfe, bei der es zu Beginn nicht brennt.</summary>
        public bool IsTechnical => Works.Count > 0 && InitialIntensity <= 0;

        /// <summary>Arbeitsschritte der Feuerwehr in dieser Reihenfolge, nachdem ein Feuer aus ist.</summary>
        public IReadOnlyList<WorkKind> Works { get; init; } = Array.Empty<WorkKind>();

        /// <summary>Wie wahrscheinlich es zu Beginn wirklich brennt.</summary>
        public double FireChance { get; init; } = 1;

        /// <summary>Hinter der Tür, im Aufzug oder im Wasser ist jemand, der danach den Rettungsdienst braucht.</summary>
        public double ChanceOfPatientAfterWork { get; init; }

        /// <summary>Nach so vielen Arbeitsschritten ist diese Person gefunden oder gerettet. 0, wenn dafür alles erledigt sein muss.</summary>
        public int WorksUntilPatient { get; init; }

        /// <summary>Nach dieser Zeit entzündet sich ausströmendes Gas oder Ruß, wenn der erste Arbeitsschritt nicht fertig ist. 0 ohne Gefahr.</summary>
        public double SecondsToIgnition { get; init; }

        /// <summary>So lange nach dem Löschen flammt ein Akku wieder auf, wenn ihn niemand kühlt. 0 ohne Akku.</summary>
        public double SecondsToRekindle { get; init; }

        /// <summary>Häufigkeit im Vergleich zu anderen Einsätzen.</summary>
        public int Weight { get; init; } = 2;

        /// <summary>Beschwerden bei einem medizinischen Notfall, wie sie der Anrufer schildert.</summary>
        public string Complaint { get; init; }

        /// <summary>Lebensbedrohlich, hier sollte ein Notarzt dabei sein.</summary>
        public bool IsSevere { get; init; }

        /// <summary>Weitere Verletzte, um die sich der Rettungsdienst kümmert. Bei einem Notfall ersetzen sie die eine Person.</summary>
        public IReadOnlyList<Injury> Injured { get; init; } = Array.Empty<Injury>();

        /// <summary>Eingeklemmte Person, die nur mit hydraulischem Rettungsgerät freikommt.</summary>
        public bool IsCasualtyTrapped => Kind is IncidentKind.TrafficAccident or IncidentKind.PersonUnderLoad or IncidentKind.ScaffoldCollapse
            or IncidentKind.TramCrash or IncidentKind.PlaneCrash;

        /// <summary>Auslaufender Kraftstoff entzündet sich, wenn niemand den Brandschutz sicherstellt.</summary>
        public bool HasFuelLeak => (IsCrash && Kind != IncidentKind.TramCrash) || Kind == IncidentKind.PlaneCrash;
    }

    /// <summary>Alle Einsatzlagen. Neue Lagen kommen nur hier und bei den Einsatzorten der Stadt dazu.</summary>
    public static partial class IncidentCatalog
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
            Transfer("incident.transfer-01", "location.transfer-01", "Ärztehaus, Weststadt", "Verlegung in die Klinik, der Patient liegt"),
            Transfer("incident.transfer-02", "location.medical-11", "Dorfplatz, Wiesenbrück", "Fahrt zur Dialyse, der Patient kann nicht laufen"),
            Emergency("incident.medical-13", "location.collision-01", "Uferstraße, Nordstadt", "Schlaganfall, das Gesicht hängt herab", true),
            Emergency("incident.medical-14", "location.medical-06", "Südstraße, Oststadt", "Lebensmittelvergiftung, die Person erbricht sich", false),
            Emergency("incident.medical-15", "location.medical-03", "Nordstraße, Weststadt", "Betrunken und kaum ansprechbar", false),
            Emergency("incident.medical-12", "location.medical-12", "Bauernhof, Wiesenbrück", "Von der Leiter gestürzt, die Person ist bewusstlos", true)
        };

        public static bool Contains(string id) => All.Concat(Technical).Any(scenario => scenario.Id == id);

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

        private static IncidentScenario Transfer(string id, string siteId, string place, string complaint) => new IncidentScenario
        {
            Id = id, Kind = IncidentKind.PatientTransfer, SiteId = siteId, Place = place, InitialIntensity = 0, Complaint = complaint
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
