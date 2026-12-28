using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.Incidents;
using FireCommand.Game.Navigation;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>
/// Prüft die erweiterte Stadt: Einsätze mit zwei Wachen, Verkehrsunfall und Fahrzeugbrand mit simulierten
/// Mausklicks, dazu den Start jeder Einsatzlage.
/// </summary>
public partial class CityTest : SceneTest
{
    private static readonly string Engine = StarterFleet.Engine.Id;
    private static readonly string EastEngine = StarterFleet.EastEngine.Id;
    private static readonly string[] Attack = { "unit.01", "unit.02" };
    private static readonly string[] East = { "unit.11", "unit.12" };

    private Incident Incident => Scene.Commands.Operations.Incident;

    protected override Task Prepare() => Load(TwoStations("incident.accident-01"));

    protected override async Task Run()
    {
        // Ohne Angabe läuft alles. „-- fahrten“, „-- lagen-1“, „-- lagen-2“, „-- wege-1“ bis „-- wege-4“ laufen nebeneinander in weniger Zeit.
        string part = OS.GetCmdlineUserArgs().FirstOrDefault();
        if (part is null or "fahrten")
        {
            await RescueFromAccident();
            await ExtinguishCars();
        }

        int half = (IncidentCatalog.All.Count + 1) / 2;
        if (part is null or "lagen-1")
            await StartEach(IncidentCatalog.All.Take(half));
        if (part is null or "lagen-2")
            await StartEach(IncidentCatalog.All.Skip(half));

        List<IncidentScenario> others = IncidentCatalog.Technical.Concat(IncidentCatalog.Medical).ToList();
        const int parts = 4;
        for (int i = 0; i < parts; i++)
        {
            int rest = i;
            if (part is null || part == $"wege-{i + 1}")
                await ReachEach(others.Where((_, index) => index % parts == rest));
        }
    }

    private async Task RescueFromAccident()
    {
        StationSite east = Scene.Layout.Stations.Single(s => s.Id == StationCatalog.East.Id);
        Check(Scene.Vehicles[EastEngine].GlobalPosition.ToMap().DistanceTo(Scene.Layout.Roads.PositionOf(east.Bays[0])) < 1, "Das zweite Löschfahrzeug steht in der Halle der Ostwache");
        await DriveToIncident(Engine, Attack);
        await DriveToIncident(EastEngine, East);
        Check(await Until(() => HasArrived(Engine) && HasArrived(EastEngine), 120), "Fahrzeuge beider Wachen treffen sich am Unfall");
        await LeaveVehicles();

        Vector3 car = Scene.City.GetChildren().OfType<SiteObject>().First().GlobalPosition + Vector3.Up * 0.8f;
        Select(Attack);
        await ChooseAt(car, "Lage erkunden");
        Select(East);
        await ChooseAt(car, "Brandschutz sicherstellen");
        Check(await Until(() => Incident.IsExplored && !Incident.HasFuelLeak), "Unfallstelle ist erkundet und gesichert");
        Select(Attack);
        await ChooseAt(car, "Person befreien (Rettungsgerät)");
        Check(await Until(() => Incident.Phase == IncidentPhase.Closed, 120), "Die eingeklemmte Person ist frei, der Einsatz endet");
        Report();
        Check(Incident.Report.PersonRescued && Incident.Report.Points >= 80, "Die Bewertung belohnt den gelungenen Einsatz");
    }

    private async Task ExtinguishCars()
    {
        await Load(TwoStations("incident.parking-02"));
        Check(await Until(() => Incident.Phase == IncidentPhase.Active), "Alarm zum Fahrzeugbrand");
        await DriveToIncident(EastEngine, East);
        Check(await Until(() => HasArrived(EastEngine)), "Das Löschfahrzeug der Ostwache ist vor Ort");
        await LeaveVehicles();
        Select(East);
        await ChooseAt(Scene.City.GetChildren().OfType<SiteObject>().First().GlobalPosition + Vector3.Up * 0.8f, "Feuer löschen");
        Check(await Until(() => East.Any(id => Scene.Units[id].Activity == FigureActivity.Spray)), "Eine Einsatzkraft hält beim Löschen das Strahlrohr");
        Check(await Until(() => Incident.Phase == IncidentPhase.Closed, 300), "Der Fahrzeugbrand ist gelöscht");
        Report();
        Check(Incident.Report.Points >= 60, "Ein schneller Löschangriff rettet die übrigen Autos");
    }

    private async Task StartEach(IEnumerable<IncidentScenario> scenarios)
    {
        foreach (IncidentScenario scenario in scenarios)
        {
            await Load(TwoStations(scenario));
            Incident.RaiseAlarm();
            Select(Attack);
            Building building = Scene.Layout.Buildings.SingleOrDefault(b => b.Id == Incident.Site.BuildingId);
            Vector3 target = building?.Center.ToWorld((float)building.Height - 0.5f)
                ?? Scene.City.GetChildren().OfType<SiteObject>().First().GlobalPosition + Vector3.Up * 0.8f;
            await ChooseAt(target, "Lage erkunden");
            await Frames(5);
            bool walking = Scene.Commands.Operations.TaskOf("unit.01") != null
                && Scene.Commands.CrewOrders.LatestOrderOf("unit.01").Status is not (OrderStatus.Blocked or OrderStatus.Failed);
            Check(walking, $"{scenario.Id}: Zu Fuß erreichbar und bedienbar");
            CheckWayTo(scenario);
        }
    }

    /// <summary>Alle übrigen Lagen: Führt der Weg wirklich bis zum Einsatzort?</summary>
    private async Task ReachEach(IEnumerable<IncidentScenario> scenarios)
    {
        foreach (IncidentScenario scenario in scenarios)
        {
            await Load(TwoStations(scenario));
            Incident.RaiseAlarm();
            await Scene.Walkable.WaitUntilReady();
            CheckWayTo(scenario);
        }
    }

    /// <summary>Ein Weg endet am nächstgelegenen Punkt, wenn etwas dazwischen steht. Das fällt sonst erst am Ziel auf.</summary>
    private void CheckWayTo(IncidentScenario scenario)
    {
        MapPoint goal = Incident.Entrance;
        Vector3[] way = WalkableArea.PathBetween(Scene.GetWorld3D().NavigationMap, Scene.Units["unit.01"].GlobalPosition, goal.ToWorld());
        double rest = way.Length == 0 ? double.PositiveInfinity : way[^1].ToMap().DistanceTo(goal);
        Check(rest < 4, $"{scenario.Id}: Weg führt bis zum Einsatzort (Rest {rest:0.0} m)");
    }

    private async Task DriveToIncident(string vehicle, string[] crew)
    {
        Select(crew);
        Scene.StrategyCamera.LookAt(Scene.Vehicles[vehicle].GlobalPosition.ToMap());
        await Frames(2);
        await Click(ScreenOf(vehicle), MouseButton.Right);
        Check(await Until(() => crew.All(id => !Scene.Units[id].Visible)), $"Besatzung sitzt im {Scene.Vehicles[vehicle].Vehicle.Type.Name}");

        MapPoint target = Scene.Layout.Roads.PositionOf(Incident.Site.RoadNodeId);
        Select(vehicle);
        Scene.StrategyCamera.LookAt(target);
        await Frames(2);
        await Click(ScreenOf(target.ToWorld()), MouseButton.Right);
    }

    private async Task LeaveVehicles()
    {
        Select(Scene.Vehicles.Keys.ToArray());
        await Press(Key.V);
        await Scene.Walkable.WaitUntilReady();
    }

    private bool HasArrived(string vehicle) =>
        Scene.Commands.VehicleOrders.LatestOrderOf(vehicle)?.Status == OrderStatus.Completed;

    private void Select(params string[] ids) => Scene.Commands.Selection.Set(ids);

    private void Report()
    {
        IncidentReport report = Incident.Report;
        GD.Print($"       {report.Points} Punkte, {report.Seconds:0} s, Schaden {report.Damage:P0}, {report.Liters:0} l");
    }

    private static Deployment TwoStations(string scenarioId) => TwoStations(IncidentCatalog.All.Single(s => s.Id == scenarioId));

    private static Deployment TwoStations(IncidentScenario scenario)
    {
        List<Firefighter> crew = StarterCrew.Members.ToList();
        crew.Add(new Firefighter("unit.11", "Ida Lorenz", "squad.east-attack", true));
        crew.Add(new Firefighter("unit.12", "Paul Graf", "squad.east-attack", true));
        return new Deployment(
            crew, StationCatalog.All.SelectMany(s => s.Vehicles).ToList(), 1, scenario);
    }
}
