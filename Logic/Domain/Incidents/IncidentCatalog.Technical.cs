using System.Collections.Generic;

namespace FireCommand.Domain.Incidents
{
    public static partial class IncidentCatalog
    {
        /// <summary>Kleinere Brände und technische Hilfe, die zwischen den großen Einsätzen kommen.</summary>
        public static readonly IReadOnlyList<IncidentScenario> Technical = new[]
        {
            AutomaticAlarm("incident.alarm-01", "location.store-01", "Kaufhaus, Innenstadt", 3, 5),
            AutomaticAlarm("incident.alarm-02", "location.school-01", "Schule, Nordstadt", 2, 6),
            AutomaticAlarm("incident.alarm-03", "location.commercial-02", "Einkaufsmarkt, Oststadt", 1, 5),
            AutomaticAlarm("incident.alarm-04", "location.industrial-01", "Lagerhalle, Oststadt", 1, 6),
            SmokeDetector("incident.detector-01", "location.apartments-02", "Mehrfamilienhaus, Oststadt", 3, 4),
            SmokeDetector("incident.detector-02", "location.townhouse-01", "Altbau, Innenstadt", 4, 2),
            SmokeDetector("incident.detector-03", "location.house-01", "Einfamilienhaus, Weststadt", 2, 2),
            Object("incident.bins-01", IncidentKind.BinFire, "location.bins-01", "Müllplatz am Mehrfamilienhaus, Weststadt", 3),
            Object("incident.bins-02", IncidentKind.BinFire, "location.bins-02", "Müllplatz am Bahnhof, Nordstadt", 3),
            Object("incident.container-01", IncidentKind.ContainerFire, "location.container-01", "Containerplatz, Hafen", 3),
            Object("incident.garage-01", IncidentKind.GarageFire, "location.garage-01", "Garagen an der Uferstraße, Weststadt", 4),
            Object("incident.field-01", IncidentKind.FieldFire, "location.field-01", "Stoppelfeld an der Landstraße, Wiesenbrück", 4),
            new IncidentScenario
            {
                Id = "incident.roof-01", Kind = IncidentKind.RoofFire, SiteId = "location.townhouse-01", Place = "Altbau, Innenstadt",
                Floors = 4, Columns = 2, FireStart = (3, 0), InitialIntensity = 0.3, Weight = 1
            },
            new IncidentScenario
            {
                Id = "incident.roof-02", Kind = IncidentKind.RoofFire, SiteId = "location.house-02", Place = "Einfamilienhaus, Oststadt",
                Floors = 2, Columns = 2, FireStart = (1, 1), InitialIntensity = 0.3, Weight = 1
            },
            Work("incident.chimney-01", IncidentKind.ChimneyFire, "location.house-03", "Einfamilienhaus, Wiesenbrück", 2, 2, 420, WorkKind.SweepChimney),
            Work("incident.chimney-02", IncidentKind.ChimneyFire, "location.house-01", "Einfamilienhaus, Weststadt", 2, 2, 420, WorkKind.SweepChimney),
            Work("incident.gas-01", IncidentKind.GasLeak, "location.house-02", "Einfamilienhaus, Oststadt", 2, 2, 360, WorkKind.ShutOffGas, WorkKind.MeasureGas),
            Work("incident.gas-02", IncidentKind.GasLeak, "location.apartments-01", "Mehrfamilienhaus, Weststadt", 3, 4, 360, WorkKind.ShutOffGas, WorkKind.MeasureGas),
            Work("incident.lift-01", IncidentKind.StuckLift, "location.store-01", "Kaufhaus, Innenstadt", 3, 5, 0, WorkKind.FreeLift),
            Work("incident.lift-02", IncidentKind.StuckLift, "location.apartments-02", "Mehrfamilienhaus, Oststadt", 3, 4, 0, WorkKind.FreeLift),
            Work("incident.cellar-01", IncidentKind.FloodedCellar, "location.house-01", "Einfamilienhaus, Weststadt", 2, 2, 0, WorkKind.PumpWater),
            Work("incident.cellar-02", IncidentKind.FloodedCellar, "location.house-03", "Einfamilienhaus, Wiesenbrück", 2, 2, 0, WorkKind.PumpWater),
            Work("incident.loose-roof-01", IncidentKind.LooseRoofPart, "location.townhouse-01", "Altbau, Innenstadt", 4, 2, 0, WorkKind.SecureRoofPart),
            DoorOpening("incident.door-01", "location.apartments-01", "Mehrfamilienhaus, Weststadt", 3, 4),
            DoorOpening("incident.door-02", "location.townhouse-01", "Altbau, Innenstadt", 4, 2),
            DoorOpening("incident.door-03", "location.house-03", "Einfamilienhaus, Wiesenbrück", 2, 2),
            Work("incident.oil-01", IncidentKind.OilSpill, "location.oil-01", "Uferstraße, Innenstadt", 1, 1, 0, WorkKind.SpreadBinder, WorkKind.SweepBinder),
            Work("incident.oil-02", IncidentKind.OilSpill, "location.oil-02", "Landstraße, Weststadt", 1, 1, 0, WorkKind.SpreadBinder, WorkKind.SweepBinder),
            Work("incident.tree-01", IncidentKind.FallenTree, "location.tree-01", "Straße am Stadtpark, Nordstadt", 1, 1, 0, WorkKind.SawTree, WorkKind.ClearRoad),
            Work("incident.tree-02", IncidentKind.FallenTree, "location.tree-02", "Landstraße vor Wiesenbrück", 1, 1, 0, WorkKind.SawTree, WorkKind.ClearRoad),
            Work("incident.animal-01", IncidentKind.AnimalRescue, "location.animal-01", "Baum im Stadtpark, Nordstadt", 1, 1, 0, WorkKind.RescueAnimal),
            Work("incident.hazmat-01", IncidentKind.HazmatLeak, "location.hazmat-01", "Hafenlager, Nordstadt", 1, 1, 0, WorkKind.SealLeak, WorkKind.CollectHazmat),
            new IncidentScenario
            {
                Id = "incident.water-01", Kind = IncidentKind.WaterRescue, SiteId = "location.water-01", Place = "Teich im Stadtpark, Nordstadt",
                InitialIntensity = 0, Works = new[] { WorkKind.RescueFromWater }, ChanceOfPatientAfterWork = 1, IsSevere = true, Weight = 1
            },
            new IncidentScenario
            {
                Id = "incident.collision-01", Kind = IncidentKind.RearEndCollision, SiteId = "location.collision-01", Place = "Uferstraße an der Schule, Nordstadt",
                Columns = 2, InitialIntensity = 0, Injured = new[] { new Injury(false, 0.9) }, Works = new[] { WorkKind.SecureVehicle }, Weight = 3
            },
            new IncidentScenario
            {
                Id = "incident.sidewalk-01", Kind = IncidentKind.SidewalkCrash, SiteId = "location.sidewalk-01", Place = "Uferstraße am Marktplatz, Innenstadt",
                InitialIntensity = 0, Injured = new[] { new Injury(true, 0.95), new Injury(false, 0.9) }, Works = new[] { WorkKind.SecureVehicle }
            },
            new IncidentScenario
            {
                Id = "incident.load-01", Kind = IncidentKind.PersonUnderLoad, SiteId = "location.load-01", Place = "Baustelle an der Lagerhalle, Oststadt",
                InitialIntensity = 0, CasualtyAt = (0, 0)
            },
            new IncidentScenario
            {
                Id = "incident.electric-01", Kind = IncidentKind.ElectricCarFire, SiteId = "location.electric-01", Place = "Ladesäule am Bürohaus, Oststadt",
                Columns = 3, FireStart = (0, 0), InitialIntensity = 0.4, Works = new[] { WorkKind.CoolBattery }, SecondsToRekindle = 75
            },
            new IncidentScenario
            {
                Id = "incident.deer-01", Kind = IncidentKind.WildlifeCrash, SiteId = "location.deer-01", Place = "Landstraße vor Wiesenbrück",
                InitialIntensity = 0, Injured = new[] { new Injury(false, 0.95) }, Works = new[] { WorkKind.SecureVehicle, WorkKind.ClearRoad }
            },
            new IncidentScenario
            {
                Id = "incident.wall-01", Kind = IncidentKind.WallCrash, SiteId = "location.sidewalk-02", Place = "Häuserzeile an der Uferstraße, Innenstadt",
                InitialIntensity = 0, Injured = new[] { new Injury(true, 0.9) }, Works = new[] { WorkKind.SecureVehicle, WorkKind.PropWall }
            },
            new IncidentScenario
            {
                Id = "incident.child-01", Kind = IncidentKind.TrappedChild, SiteId = "location.child-01", Place = "Klettergerüst auf dem Schulhof, Nordstadt",
                InitialIntensity = 0, Works = new[] { WorkKind.FreeChild }, ChanceOfPatientAfterWork = 1
            },
            Work("incident.branch-01", IncidentKind.HangingBranch, "location.branch-01", "Weg im Stadtpark, Nordstadt", 1, 1, 0, WorkKind.SawBranch),
            Work("incident.flood-01", IncidentKind.FloodedStreet, "location.flood-01", "Südstraße, Oststadt", 1, 1, 0, WorkKind.ClearDrains, WorkKind.ClearRoad),
            Work("incident.pipe-01", IncidentKind.BrokenGasPipe, "location.pipe-01", "Baugrube am Mehrfamilienhaus, Oststadt", 1, 1, 360, WorkKind.SqueezePipe),
            new IncidentScenario
            {
                Id = "incident.scaffold-01", Kind = IncidentKind.ScaffoldCollapse, SiteId = "location.scaffold-01", Place = "Baugerüst am Möbelhaus, Weststadt",
                InitialIntensity = 0, CasualtyAt = (0, 0), Injured = new[] { new Injury(false, 0.9) }
            },
            new IncidentScenario
            {
                Id = "incident.truck-01", Kind = IncidentKind.TruckFire, SiteId = "location.truck-01", Place = "Sattelzug an der Landstraße, Wiesenbrück",
                Columns = 2, FireStart = (0, 0), InitialIntensity = 0.45, Works = new[] { WorkKind.SpreadBinder, WorkKind.SweepBinder }
            },
            Object("incident.forest-01", IncidentKind.ForestFire, "location.forest-01", "Waldrand an der Kreisstraße, Wiesenbrück", 5),
            new IncidentScenario
            {
                Id = "incident.train-01", Kind = IncidentKind.TrainFire, SiteId = "location.train-01", Place = "Rangierlok an der Güterhalle, Nordstadt",
                Columns = 4, FireStart = (0, 0), InitialIntensity = 0.3, FireGrowth = 0.45, Works = new[] { WorkKind.EarthLine }, Weight = 1
            },
            Search("incident.search-01", "location.search-01", "Stadtpark, Nordstadt"),
            Search("incident.search-02", "location.search-02", "Wald an der Kreisstraße, Wiesenbrück"),
            new IncidentScenario
            {
                Id = "incident.river-01", Kind = IncidentKind.RiverRescue, SiteId = "location.quay-01", Place = "Bootssteg am Fluss, Weststadt",
                InitialIntensity = 0, Works = new[] { WorkKind.LaunchBoat, WorkKind.RescueFromWater }, ChanceOfPatientAfterWork = 1, IsSevere = true, Weight = 1
            },
            new IncidentScenario
            {
                Id = "incident.submerged-01", Kind = IncidentKind.CarInWater, SiteId = "location.shore-01", Place = "Fluss an der Kreisstraße, Wiesenbrück",
                InitialIntensity = 0, Works = new[] { WorkKind.DiveForPerson, WorkKind.PullOutCar }, WorksUntilPatient = 1,
                ChanceOfPatientAfterWork = 1, IsSevere = true, Weight = 1
            },
            new IncidentScenario
            {
                Id = "incident.tram-01", Kind = IncidentKind.TramCrash, SiteId = "location.tram-01", Place = "Straßenbahn an der Uferstraße, Nordstadt",
                InitialIntensity = 0, CasualtyAt = (0, 0), Injured = new[] { new Injury(false, 0.9), new Injury(false, 0.95) },
                Works = new[] { WorkKind.SecureVehicle }, IsReachedFromNorth = true, Weight = 1
            },
            new IncidentScenario
            {
                Id = "incident.plane-01", Kind = IncidentKind.PlaneCrash, SiteId = "location.plane-01", Place = "Feld an der Kreisstraße, Wiesenbrück",
                InitialIntensity = 0, CasualtyAt = (0, 0), Injured = new[] { new Injury(false, 0.85) }, IsReachedFromNorth = true, Weight = 1
            },
            new IncidentScenario
            {
                Id = "incident.bus-01", Kind = IncidentKind.BusAccident, SiteId = "location.bus-01", Place = "Reisebus auf der Landstraße, Wiesenbrück",
                InitialIntensity = 0, Works = new[] { WorkKind.SecureVehicle }, Weight = 1,
                Injured = new[]
                {
                    new Injury(true, 1), new Injury(false, 0.95), new Injury(false, 0.7), new Injury(true, 1), new Injury(false, 0.9), new Injury(false, 0.95)
                }
            }
        };

        private static IncidentScenario AutomaticAlarm(string id, string siteId, string place, int floors, int columns) => new IncidentScenario
        {
            Id = id, Kind = IncidentKind.AutomaticAlarm, SiteId = siteId, Place = place, Floors = floors, Columns = columns, FireStart = (0, columns / 2),
            InitialIntensity = 0.15, FireChance = 0.2, Works = new[] { WorkKind.ResetAlarm }, Weight = 3
        };

        private static IncidentScenario SmokeDetector(string id, string siteId, string place, int floors, int columns) => new IncidentScenario
        {
            Id = id, Kind = IncidentKind.SmokeDetector, SiteId = siteId, Place = place, Floors = floors, Columns = columns, FireStart = (floors - 1, 0),
            InitialIntensity = 0.12, FireChance = 0.5, Works = new[] { WorkKind.SilenceDetector }, Weight = 3
        };

        private static IncidentScenario DoorOpening(string id, string siteId, string place, int floors, int columns) => new IncidentScenario
        {
            Id = id, Kind = IncidentKind.DoorOpening, SiteId = siteId, Place = place, Floors = floors, Columns = columns, InitialIntensity = 0,
            Works = new[] { WorkKind.OpenDoor }, ChanceOfPatientAfterWork = 0.7, IsSevere = true, Weight = 3
        };

        private static IncidentScenario Search(string id, string siteId, string place) => new IncidentScenario
        {
            Id = id, Kind = IncidentKind.MissingPerson, SiteId = siteId, Place = place, InitialIntensity = 0,
            Works = new[] { WorkKind.SearchArea }, ChanceOfPatientAfterWork = 1, IsReachedFromNorth = siteId == "location.search-01", Weight = 1
        };

        private static IncidentScenario Object(string id, IncidentKind kind, string siteId, string place, int columns) => new IncidentScenario
        {
            Id = id, Kind = kind, SiteId = siteId, Place = place, Columns = columns, FireStart = (0, 0), InitialIntensity = 0.4
        };

        private static IncidentScenario Work(
            string id, IncidentKind kind, string siteId, string place, int floors, int columns, double secondsToIgnition, params WorkKind[] works) => new IncidentScenario
        {
            Id = id, Kind = kind, SiteId = siteId, Place = place, Floors = floors, Columns = columns, FireStart = (floors - 1, 0), InitialIntensity = 0,
            Works = works, SecondsToIgnition = secondsToIgnition
        };
    }
}
