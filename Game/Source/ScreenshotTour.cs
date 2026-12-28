using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Application.Units;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Application.CameraControl;
using FireCommand.Game.Incidents;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game;

/// <summary>
/// Nimmt Spielbilder für Berichte auf und beendet das Spiel. Aufruf mit "-- --screenshot=Pfad.png",
/// dazu wahlweise "--only=wohnhaus" für einen einzelnen Teil, "--hour=22" und "--weather=Storm".
/// </summary>
public partial class ScreenshotTour : Node
{
    private const string Argument = "--screenshot=";
    private const string OnlyArgument = "--only=";

    private const int MaxWaitSeconds = 700;

    private readonly MainScene _main;
    private readonly string _path;
    private DistrictScene _district;

    // Godot verlangt einen Konstruktor ohne Parameter.
    public ScreenshotTour()
    {
    }

    public ScreenshotTour(MainScene main, string path)
    {
        _main = main;
        _path = path;
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <returns>Pfad aus der Kommandozeile oder null, wenn keine Bilder gewünscht sind.</returns>
    public static string RequestedPath()
    {
        string argument = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(Argument, StringComparison.Ordinal));
        return argument?[Argument.Length..];
    }

    public override async void _Ready()
    {
        FireDepartment department = _main.Station.Department;
        while (department.Budget < StationCatalog.East.Price + 4 * FireDepartment.HiringCost || department.Vehicles.Any(vehicle => !vehicle.IsDeployable))
        {
            department.CompleteShift(new[] { new IncidentReport(true, 0.08, 1, 340, 1200) }, Deployment.Starter());
            foreach (VehicleRecord vehicle in department.Vehicles.Where(vehicle => vehicle.Condition < 0.5).ToList())
                department.Repair(vehicle);
        }

        department.OpenStation(StationCatalog.East);
        for (int i = 0; i < 3; i++)
            department.Hire(department.Applicants[0]);
        department.Assign(department.Members[2], "squad.east-attack");
        department.Assign(department.Members[3], "squad.east-attack");
        department.Assign(department.Members[6], "squad.water");
        department.Assign(department.Members[7], "squad.water");
        while (department.Members.Any(member => member.IsExhausted))
            department.EndDay();
        _main.Station.ShowNews(new[] { "Feuerwache Ost ist eröffnet, teile ihr jetzt Kräfte zu" });
        await Save("wache");

        _main.Station.Visible = false;
        Deployment ready = department.CreateDeployment();
        if (IsWanted("wohnhaus"))
            await ShowApartments();
        if (IsWanted("leiter"))
            await ShowLadderRescue();
        if (IsWanted("korb"))
            await ShowLadderAttack();
        if (IsWanted("aufbau"))
            await ShowSetup();
        if (IsWanted("zweiter-trupp"))
            await ShowSecondSquad(ready);
        if (IsWanted("rettung"))
            await ShowRescue();
        if (IsWanted("innen"))
            await ShowInterior();
        if (IsWanted("befehle"))
            await ShowCommands();
        if (IsWanted("taktik"))
            await ShowTactics();
        if (IsWanted("fuehrung"))
            await ShowCommand(ready);
        if (IsWanted("gelaende"))
            await ShowGround();
        if (IsWanted("unfall"))
            await ShowAccident(ready);
        if (IsWanted("lagerhalle"))
            await ShowWarehouse(ready);
        if (IsWanted("geraete"))
            await ShowTools(ready);
        if (IsWanted("leitstelle"))
            await ShowControlCenter(ready);
        if (IsWanted("nacht"))
            await ShowNight(ready);
        if (IsWanted("wachleben"))
            await ShowStationLife(ready);
        if (IsWanted("polizei"))
            await ShowPolice(ready);
        if (IsWanted("uebergriff"))
            await ShowSpread(ready);
        if (IsWanted("sichtung"))
            await ShowTriage(ready);
        if (IsWanted("dorf"))
            await ShowVillage(ready);
        if (IsWanted("aufstellung"))
            await ShowPlaces(ready);
        if (IsWanted("garage"))
        {
            await ShowGarage(ready);
            await ShowHastyOpening(ready);
        }

        if (IsWanted("kaufhaus"))
            await ShowBurntStore(ready);
        if (IsWanted("leerer-tank"))
            await ShowEmptyTank(ready);

        foreach (IncidentScenario scenario in IncidentCatalog.Technical)
        {
            // Der ganze Rundgang zeigt nur eine Auswahl, einzeln geht jeder Einsatz.
            if (IsWanted(scenario.Id) && (TourOfTechnical.Contains(scenario.Id) || OS.GetCmdlineUserArgs().Contains(OnlyArgument + scenario.Id)))
                await ShowTechnical(ready, scenario);
        }

        if (IsWanted("schaden"))
            await ShowDamage();
        GetTree().Quit();
    }

    private static readonly string[] TourOfTechnical = { "incident.tree-01", "incident.oil-01", "incident.bins-01", "incident.bus-01" };

    private static bool IsWanted(string part) =>
        OS.GetCmdlineUserArgs().All(a => !a.StartsWith(OnlyArgument, StringComparison.Ordinal) || a == OnlyArgument + part);

    private async Task ShowApartments()
    {
        Deployment starter = Deployment.Starter();
        await Load(starter, "incident.apartments-01");
        TacticalCommands commands = _district.Commands;
        string[] vehicles = _district.Vehicles.Keys.ToArray();
        _district.StrategyCamera.LookAt(new MapPoint(-68, -17));
        _district.StrategyCamera.Rotate(-52);
        Zoom(24);
        await Save("wache-nah");

        await PlayUntil(() => commands.Operations.Incident.Phase == IncidentPhase.Active);
        BoardStarters(starter);
        await PlayUntil(() => _district.Units.Values.Any(unit => !unit.Visible));
        await Play(1);
        _district.StrategyCamera.LookAt(new MapPoint(-75, -17));
        _district.StrategyCamera.Rotate(-38);
        Zoom(17);
        await Save("ausruecken");
        _district.StrategyCamera.Rotate(38);
        await PlayUntil(() => _district.Units.Values.All(unit => !unit.Visible));
        commands.Selection.Set(vehicles);
        commands.Move(_district.Layout.Roads.PositionOf(commands.Operations.Incident.Site.RoadNodeId));
        _district.StrategyCamera.Rotate(-52);
        await PlayUntil(() => !commands.Traffic.IsInHall(StarterFleet.Engine.Id));
        await Play(1.2);
        await Save("ausfahrt");
        _district.StrategyCamera.Rotate(52);
        await Play(3);
        _district.StrategyCamera.LookAt(commands.Traffic.PoseOf(StarterFleet.Engine.Id).Position);
        Zoom(17);
        await Save("blaulicht");
        await PlayUntil(() => vehicles.All(id => !commands.Traffic.IsMoving(id)));
        commands.Selection.Set(new[] { StarterFleet.Ladder.Id });
        commands.ToggleLadder();
        await PlayUntil(() => commands.Ladders.StateOf(StarterFleet.Ladder.Id) == LadderState.Raised);
        _district.StrategyCamera.LookAt(commands.Traffic.PoseOf(StarterFleet.Ladder.Id).Local(5, 0));
        Zoom(22);
        await Save("drehleiter");
        commands.Selection.Set(new[] { StarterFleet.Engine.Id });
        commands.Leave();
        await Play(1.5);
        _district.StrategyCamera.LookAt(commands.Traffic.PoseOf(StarterFleet.Engine.Id).Local(1, 1));
        _district.StrategyCamera.Rotate(-110);
        Zoom(12);
        await Save("aussteigen");
        _district.StrategyCamera.Rotate(110);
        await _district.Walkable.WaitUntilReady();
        commands.Selection.Set(CrewOf(starter, "squad.attack"));
        commands.Explore();
        await PlayUntil(() => commands.Operations.Incident.IsExplored);
        commands.Selection.Set(new[] { StarterFleet.Ladder.Id });
        commands.Leave();
        commands.Selection.Set(starter.Crew.Where(unit => unit.IsFireService).Select(unit => unit.Id));
        commands.StartFireAttack();
        await PlayUntil(() => commands.Operations.Distributor?.IsConnected == true && commands.Operations.Tasks.Any(task => task.Kind == CrewTaskKind.ConnectHydrant && task.HasEquipment));
        await Play(2);
        LookAtSetup(commands.Operations.Distributor.Position, 24);
        await Save("aufbau");
        LookAtSetup(commands.Operations.Distributor.Position, 8);
        await Save("verteiler");
        await PlayUntil(() => commands.Operations.Water.Hydrants.Count > 0 && commands.Operations.Tasks.Any(task => task.IsSpraying && !task.IsInside));
        await Play(2);
        MapPoint entrance = commands.Operations.Incident.Entrance;
        _district.StrategyCamera.LookAt(new MapPoint(entrance.X - 17, entrance.Z + 1));
        _district.StrategyCamera.Rotate(52 + 28);
        Zoom(42);
        await Save("wohnhaus");

        FirefighterNode nozzle = _district.Units[commands.Operations.Tasks.First(task => task.IsSpraying && !task.IsInside).UnitIds[0]];
        _district.StrategyCamera.LookAt(nozzle.GlobalPosition.ToMap());
        _district.StrategyCamera.Rotate(-75);
        Zoom(9);
        await Save("trupp-nah");
    }

    private void LookAtSetup(MapPoint place, double distance)
    {
        _district.StrategyCamera.LookAt(place);
        Zoom(distance);
    }

    /// <summary>Fährt mit Löschfahrzeug und Drehleiter zum Wohnhausbrand, die Besatzungen bleiben noch sitzen.</summary>
    private async Task<IncidentOperations> ArriveAtApartments()
    {
        Deployment starter = Deployment.Starter();
        await Load(starter, "incident.apartments-01");
        TacticalCommands commands = _district.Commands;
        await PlayUntil(() => commands.Operations.Incident.Phase == IncidentPhase.Active);
        BoardStarters(starter);
        await PlayUntil(() => _district.Units.Values.All(unit => !unit.Visible));
        commands.Selection.Set(new[] { StarterFleet.Engine.Id, StarterFleet.Ladder.Id });
        commands.DriveToIncident();
        await Play(1);
        await PlayUntil(() => !commands.Traffic.IsMoving(StarterFleet.Engine.Id) && !commands.Traffic.IsMoving(StarterFleet.Ladder.Id));
        await _district.Walkable.WaitUntilReady();
        return commands.Operations;
    }

    /// <summary>Löschangriff aus dem Korb der Drehleiter, zugleich gehen die Trupps innen vor.</summary>
    private async Task ShowLadderAttack()
    {
        IncidentOperations operations = await ArriveAtApartments();
        TacticalCommands commands = _district.Commands;
        string ladder = StarterFleet.Ladder.Id;
        commands.Selection.Set(new[] { ladder });
        commands.ToggleLadderAttack();
        await PlayUntil(() => operations.LadderAttackOf(ladder)?.IsSpraying == true, step: 0.5);
        await Play(1.5);
        MapPoint place = commands.Traffic.PoseOf(ladder).Position;
        MapPoint house = operations.Incident.Area.Center;
        LookAtSetup(new MapPoint((place.X + house.X) / 2, (place.Z + house.Z) / 2), 34);
        await Save("korb-angriff");
        LookAtSetup(new MapPoint(place.X * 0.4 + house.X * 0.6, place.Z * 0.4 + house.Z * 0.6), 17);
        await Save("korb-nah");
        commands.Selection.Set(new[] { StarterFleet.Engine.Id });
        commands.StartFireAttack();
        await PlayUntil(() => operations.Tasks.Any(task => task.Kind == CrewTaskKind.AttackInside && task.IsInside && task.IsSpraying)
            || !operations.Incident.Fire.IsBurning, step: 0.5);
        LookAtSetup(new MapPoint((place.X + house.X) / 2, (place.Z + house.Z) / 2), 34);
        commands.Selection.Set(new[] { ladder });
        await Save("korb-und-innen");
    }

    /// <summary>Aufbau des Löschangriffs: Jeder im Trupp hat seine eigene Aufgabe.</summary>
    private async Task ShowSetup()
    {
        IncidentOperations operations = await ArriveAtApartments();
        TacticalCommands commands = _district.Commands;
        commands.Selection.Set(new[] { StarterFleet.Engine.Id, StarterFleet.Ladder.Id });
        commands.Leave();
        await Play(5);
        commands.Selection.Set(operations.Units.Where(unit => unit.IsFireService && _district.Units[unit.Id].Visible).Select(unit => unit.Id).ToList());
        commands.StartFireAttack();
        commands.Selection.Set(Array.Empty<string>());
        foreach ((CrewTaskKind kind, CrewTaskPhase phase, string name, double wait) in new[]
        {
            (CrewTaskKind.PlaceDistributor, CrewTaskPhase.Equipping, "aufbau-fahrzeug", 1.2),
            (CrewTaskKind.PlaceDistributor, CrewTaskPhase.Approaching, "aufbau-tragen", 1.2),
            (CrewTaskKind.LayMainLine, CrewTaskPhase.Working, "aufbau-verteiler", 1.0),
            (CrewTaskKind.LayAttackLines, CrewTaskPhase.Approaching, "aufbau-schlauchkoerbe", 1.0),
            (CrewTaskKind.ConnectHydrant, CrewTaskPhase.Approaching, "aufbau-standrohr", 1.5),
            (CrewTaskKind.LayAttackLines, CrewTaskPhase.Working, "aufbau-leitungen", 1.0),
            (CrewTaskKind.ConnectHydrant, CrewTaskPhase.Working, "aufbau-hydrant", 1.0)
        })
        {
            CrewTask Current() => operations.Tasks.FirstOrDefault(task => task.Kind == kind && task.Phase == phase
                && (phase != CrewTaskPhase.Approaching || task.HasEquipment));
            await PlayUntil(() => Current() != null, step: 0.2);
            if (Current() is not { } task)
                continue;

            await Play(wait);
            Vector3 middle = (_district.Units[task.UnitIds[0]].GlobalPosition + _district.Units[task.HoseCarrierId].GlobalPosition) / 2;
            LookAtSetup(middle.ToMap(), 9);
            await Save(name);
        }
    }

    /// <summary>Starker Brand: Ein zweiter Trupp geht mit hinein, vor der Tür steht der Sicherheitstrupp.</summary>
    private async Task ShowSecondSquad(Deployment ready)
    {
        // Drei Trupps mit Atemschutz, so wie nach dem Eintreffen eines weiteren Löschfahrzeugs.
        await Load(new Deployment(ready.Crew.Select(unit => new Firefighter(unit.Id, unit.Name, unit.SquadId, unit.IsFireService || unit.HasBreathingApparatus)).ToList(),
            ready.Vehicles, ready.Seed, IncidentCatalog.All.Single(scenario => scenario.Id == "incident.apartments-01")));
        TacticalCommands commands = _district.Commands;
        await DriveEveryoneToIncident();
        IncidentOperations operations = commands.Operations;
        foreach (FireCell cell in operations.Incident.Fire.Cells.Take(2))
            operations.Incident.Fire.Ignite(cell, 0.3);
        commands.Selection.Set(operations.Units.Where(unit => unit.IsFireService && unit.HasBreathingApparatus).Select(unit => unit.Id).ToList());
        commands.StartFireAttack();
        await PlayUntil(() => operations.Tasks.Count(task => task.Kind == CrewTaskKind.AttackInside && task.IsInside && task.IsSpraying) > 1
            || !operations.Incident.Fire.IsBurning, step: 0.25);
        MapPoint entrance = operations.Incident.Entrance;
        LookAtSetup(new MapPoint(entrance.X - 9, entrance.Z + 5), 27);
        await Save("zweiter-trupp");
        await Play(25);
        await Save("zweiter-trupp-spaeter");
    }

    private async Task ShowRescue()
    {
        Deployment starter = Deployment.Starter();
        await Load(starter, "incident.apartments-01");
        TacticalCommands commands = _district.Commands;
        await PlayUntil(() => commands.Operations.Incident.Phase == IncidentPhase.Active);
        BoardStarters(starter);
        await PlayUntil(() => _district.Units.Values.All(unit => !unit.Visible));
        commands.Selection.Set(new[] { StarterFleet.Engine.Id });
        commands.Move(_district.Layout.Roads.PositionOf(commands.Operations.Incident.Site.RoadNodeId));
        await Play(1);
        await PlayUntil(() => !commands.Traffic.IsMoving(StarterFleet.Engine.Id));
        commands.Leave();
        await Play(2);
        await _district.Walkable.WaitUntilReady();
        commands.Selection.Set(CrewOf(starter, "squad.attack"));
        commands.Explore();
        await PlayUntil(() => commands.Operations.Incident.IsExplored);
        commands.RescueInside();
        await PlayUntil(() => commands.Operations.Incident.Casualty.State == CasualtyState.Rescued, step: 0.5);
        await Play(1);
        LookAtIncident(zoom: 0);
        Zoom(10);
        await Save("rettung");
        await Play(6);
        await Save("in-sicherheit");
    }

    /// <summary>Person am Fenster vor dem Korb der Drehleiter.</summary>
    private async Task ShowLadderRescue()
    {
        Deployment starter = Deployment.Starter();
        await Load(starter, "incident.apartments-01");
        TacticalCommands commands = _district.Commands;
        await PlayUntil(() => commands.Operations.Incident.Phase == IncidentPhase.Active);
        BoardStarters(starter);
        await PlayUntil(() => _district.Units.Values.All(unit => !unit.Visible));
        commands.Selection.Set(new[] { StarterFleet.Engine.Id, StarterFleet.Ladder.Id });
        commands.DriveToIncident();
        await Play(1);
        await PlayUntil(() => !commands.Traffic.IsMoving(StarterFleet.Engine.Id) && !commands.Traffic.IsMoving(StarterFleet.Ladder.Id));
        commands.Selection.Set(new[] { StarterFleet.Engine.Id });
        commands.Leave();
        await Play(1);
        await _district.Walkable.WaitUntilReady();
        commands.Selection.Set(CrewOf(starter, "squad.attack"));
        commands.Explore();
        await PlayUntil(() => commands.Operations.Incident.IsExplored, step: 0.5);
        MapPoint corner = commands.Operations.Incident.Area.Center;
        _district.StrategyCamera.Rotate(70);
        LookAtSetup(new MapPoint(corner.X - 17, corner.Z + 2), 26);
        await Play(0.5);
        await Save("leiter-vorher");
        commands.Selection.Set(new[] { StarterFleet.Ladder.Id });
        commands.ToggleLadder();
        await PlayUntil(() => commands.Operations.LadderAtCasualty != null, step: 0.5);
        await Play(1);
        await Save("leiter-fenster");
        LookAtSetup(new MapPoint(corner.X - 15.5, corner.Z + 1), 17);
        await Save("leiter-fenster-nah");
        commands.RescueWithLadder();
        await Play(2);
        await Save("leiter-korb");
    }

    /// <summary>Befehlsleiste mit Icons für Fahrzeuge und Trupps, dazu der Name unter der ruhenden Maus.</summary>
    private async Task ShowCommands()
    {
        Deployment starter = Deployment.Starter();
        await Load(starter, "incident.apartments-01");
        TacticalCommands commands = _district.Commands;
        await PlayUntil(() => commands.Operations.Incident.Phase == IncidentPhase.Active);
        BoardStarters(starter);
        await PlayUntil(() => _district.Units.Values.All(unit => !unit.Visible));
        string[] vehicles = { StarterFleet.Engine.Id, StarterFleet.Ladder.Id };
        commands.Selection.Set(vehicles);
        commands.DriveToIncident();
        await Play(1);
        await PlayUntil(() => vehicles.All(id => !commands.Traffic.IsMoving(id)));
        LookAtIncident(8);
        await Save("befehle-fahrzeuge");
        commands.Leave();
        await Play(2);
        await _district.Walkable.WaitUntilReady();
        commands.Selection.Set(starter.Crew.Where(unit => unit.IsFireService).Select(unit => unit.Id));
        await Play(0.5);
        await Save("befehle-trupps");
        Button button = _district.FindChild("Befehle", true, false).FindChildren("*", nameof(Button), true, false).Cast<Button>()
            .First(candidate => candidate.TooltipText.StartsWith("Innenangriff", StringComparison.Ordinal));
        Vector2 place = button.GetGlobalRect().GetCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position = place, GlobalPosition = place, Relative = Vector2.One }, true);
        await Play(1.5);
        await Save("befehle-hinweis");
        LookAtIncident(14);
        await Play(0.3);
        MapPoint entrance = commands.Operations.Incident.Entrance;
        Vector2 door = GetViewport().GetCamera3D().UnprojectPosition(new MapPoint(entrance.X - 5, entrance.Z + 3).ToWorld(3));
        GetViewport().PushInput(new InputEventMouseMotion { Position = door, GlobalPosition = door, Relative = Vector2.One }, true);
        await Play(0.5);
        await Save("befehle-mauszeiger");
        commands.Explore();
        await PlayUntil(() => commands.Operations.Incident.IsExplored);
        commands.StartFireAttack();
        await Play(3);
        await Save("befehle-abbrechen");
    }

    /// <summary>Innenangriff im geöffneten Haus, danach Lüfter und Glutnester.</summary>
    private async Task ShowInterior()
    {
        Deployment starter = Deployment.Starter();
        await Load(starter, "incident.apartments-01");
        TacticalCommands commands = _district.Commands;
        await PlayUntil(() => commands.Operations.Incident.Phase == IncidentPhase.Active);
        BoardStarters(starter);
        await PlayUntil(() => _district.Units.Values.All(unit => !unit.Visible));
        commands.Selection.Set(new[] { StarterFleet.Engine.Id, StarterFleet.Ladder.Id });
        commands.DriveToIncident();
        await Play(1);
        await PlayUntil(() => !commands.Traffic.IsMoving(StarterFleet.Engine.Id) && !commands.Traffic.IsMoving(StarterFleet.Ladder.Id));
        await _district.Walkable.WaitUntilReady();
        commands.Selection.Set(new[] { StarterFleet.Engine.Id, StarterFleet.Ladder.Id });
        commands.StartFireAttack();
        IncidentOperations operations = commands.Operations;
        MapPoint entrance = operations.Incident.Entrance;
        LookAtSetup(new MapPoint(entrance.X - 5, entrance.Z + 6), 24);
        await PlayUntil(() => operations.Tasks.Any(task => task.Kind == CrewTaskKind.RescueInside && task.Phase == CrewTaskPhase.Entering && task.WayShare > 0.35), step: 0.25);
        await Save("innen-treppe");
        await PlayUntil(() => operations.Tasks.Any(task => task.Kind == CrewTaskKind.RescueInside && task.Phase == CrewTaskPhase.Working), step: 0.25);
        await Play(1.5);
        await Save("innen-person");
        LookAtSetup(new MapPoint(entrance.X - 4, entrance.Z + 9.5), 13);
        await PlayUntil(() => operations.Tasks.Any(task => task.IsCoolingSmoke) || !operations.Incident.Fire.IsBurning, step: 0.25);
        await Play(1.9);
        await Save("innen-rauchkuehlung");
        await Play(4);
        await Save("innen-tuer");
        LookAtSetup(new MapPoint(entrance.X - 7, entrance.Z + 4), 13);
        await PlayUntil(() => operations.Tasks.Any(task => task.IsInside && task.IsSpraying && !task.IsAtDoor) || !operations.Incident.Fire.IsBurning, step: 0.25);
        await Play(3);
        await Save("innenangriff-nah");
        LookAtSetup(new MapPoint(entrance.X - 5, entrance.Z + 6), 24);
        await Save("innenangriff");
        LookAtSetup(new MapPoint(entrance.X - 1, entrance.Z + 2.5), 12);
        await Save("innen-schlauch");
        LookAtSetup(new MapPoint(entrance.X - 7, entrance.Z + 4), 13);
        await Play(9);
        await Save("innen-dampf");
        await PlayUntil(() => operations.HasSafetySquad || !operations.Incident.Fire.IsBurning, step: 0.25);
        LookAtSetup(entrance, 13);
        await Save("sicherheitstrupp");
        LookAtSetup(new MapPoint(entrance.X - 7, entrance.Z + 4), 12);
        await PlayUntil(() => operations.Tasks.Any(task => task.IsMoppingUp), step: 0.25);
        await Play(1);
        await Save("glutnester");
        await PlayUntil(() => operations.Fan != null || operations.Incident.Phase == IncidentPhase.Closed, step: 0.25);
        await Play(1);
        LookAtSetup(entrance, 11);
        await Save("luefter");
    }

    /// <summary>Lagebeurteilung, Rettung über Steckleiter und Sprungpolster, danach Rückzug und Riegelstellung.</summary>
    private async Task ShowTactics()
    {
        foreach (bool byLadder in new[] { true, false })
        {
            Deployment starter = Deployment.Starter();
            await ArriveAtApartments(starter);
            TacticalCommands commands = _district.Commands;
            IncidentOperations operations = commands.Operations;
            commands.Selection.Set(CrewOf(starter, "squad.attack"));
            commands.Explore();
            await PlayUntil(() => operations.Incident.IsExplored, step: 0.5);
            await Play(1);
            MapPoint window = operations.Incident.SouthSideOf(operations.Incident.Casualty.Cell);
            _district.StrategyCamera.Rotate(50);
            LookAtSetup(new MapPoint(window.X - 1, window.Z - 1), 21);
            if (byLadder)
                await Save("lagebeurteilung");
            commands.Selection.Set(CrewOf(starter, "squad.water").Concat(byLadder ? CrewOf(starter, "squad.attack") : Array.Empty<string>()));
            if (byLadder)
                commands.RescueByLadder();
            else
                commands.RescueByCushion();
            CrewTask task = operations.Tasks.Single();
            string name = byLadder ? "steckleiter" : "sprungpolster";
            await PlayUntil(() => task.HasEquipment, step: 0.2);
            await Play(2);
            await Save(name + "-tragen");
            await PlayUntil(() => task.RescueStage == WindowRescueStage.SettingUp && task.WayShare > 0.6, step: 0.1);
            await Save(name + "-aufbau");
            await PlayUntil(() => task.RescueStage == WindowRescueStage.ComingDown && task.WayShare > 0.35, step: 0.1);
            await Save(name);
            await PlayUntil(() => operations.Incident.Casualty.State == CasualtyState.Rescued, step: 0.2);
            await Play(1);
            await Save(name + "-danach");
            if (byLadder)
                continue;

            commands.Selection.Set(new[] { StarterFleet.Engine.Id });
            commands.StartFireAttack();
            await PlayUntil(() => operations.Tasks.Any(crew => crew.IsInside) || !operations.Incident.Fire.IsBurning, step: 0.25);
            await Play(1);
            commands.OrderRetreat();
            await Play(2.5);
            _district.StrategyCamera.Rotate(-50);
            LookAtSetup(new MapPoint(operations.Incident.Entrance.X - 8, operations.Incident.Entrance.Z - 1), 34);
            await Save("rueckzug");
            commands.Selection.Set(CrewOf(starter, "squad.water").Concat(CrewOf(starter, "squad.attack")));
            commands.Shield();
            await PlayUntil(() => operations.Tasks.Any(crew => crew.Kind == CrewTaskKind.Shield && crew.IsSpraying) || !operations.Incident.Fire.IsBurning, step: 0.25);
            await Play(5);
            await Save("riegelstellung");
        }
    }

    /// <summary>Beide Fahrzeuge stehen vor dem Wohnhaus, die Besatzungen sind abgesessen.</summary>
    private async Task ArriveAtApartments(Deployment starter)
    {
        await Load(starter, "incident.apartments-01");
        TacticalCommands commands = _district.Commands;
        await PlayUntil(() => commands.Operations.Incident.Phase == IncidentPhase.Active);
        BoardStarters(starter);
        await PlayUntil(() => _district.Units.Values.All(unit => !unit.Visible));
        string[] vehicles = { StarterFleet.Engine.Id, StarterFleet.Ladder.Id };
        commands.Selection.Set(vehicles);
        commands.DriveToIncident();
        await Play(1);
        await PlayUntil(() => vehicles.All(id => !commands.Traffic.IsMoving(id)));
        commands.Leave();
        await Play(1);
        await _district.Walkable.WaitUntilReady();
    }

    /// <summary>Gruppenführer erkundet, der Einsatzleiter richtet am ELW die Führungsstelle ein, dann führt er den Löschangriff.</summary>
    private async Task ShowCommand(Deployment ready)
    {
        await Load(ready, "incident.apartments-01");
        TacticalCommands commands = _district.Commands;
        ControlCenter center = commands.Center;
        IncidentOperations operations = commands.Operations;
        await PlayUntil(() => operations.Incident.Phase == IncidentPhase.Active);
        center.Answer(operations);
        string leader = StationCatalog.Main.Leader.Id;
        string car = CommandService.CommandCar.Id;
        string[] sent = { StarterFleet.Engine.Id, StarterFleet.Ladder.Id, car };
        center.Dispatch(sent, operations);
        await PlayUntil(() => operations.TaskOf(leader)?.Phase == CrewTaskPhase.Working, step: 0.25);
        LookAtSetup(_district.Units[leader].GlobalPosition.ToMap(), 13);
        await Save("gruppenfuehrer-erkundet");
        await PlayUntil(() => operations.TaskOf(CommandService.Crew[0].Id)?.Kind == CrewTaskKind.SetUpCommandPost
            && operations.TaskOf(CommandService.Crew[0].Id).Phase == CrewTaskPhase.Working, step: 0.25);
        commands.Selection.Set(CommandService.Crew.Select(unit => unit.Id));
        LookAtSetup(_district.Units[CommandService.Crew[0].Id].GlobalPosition.ToMap(), 15);
        await Play(1);
        await Save("fuehrungsstelle-aufbau");
        await PlayUntil(() => operations.HasCommandPost);
        await Play(2);
        await Save("fuehrungsstelle");
        commands.Selection.Set(new[] { StarterFleet.Engine.Id, StarterFleet.Ladder.Id });
        commands.StartFireAttack();
        await PlayUntil(() => operations.Tasks.Any(task => task.UsesNozzle && task.IsSpraying), step: 0.5);
        MapPoint entrance = operations.Incident.Entrance;
        LookAtSetup(new MapPoint(entrance.X + 2, entrance.Z - 8), 34);
        await Save("einsatz-gefuehrt");

        string tanker = StarterFleet.Tanker.Id;
        await Load(ready, "incident.commercial-01");
        commands = _district.Commands;
        operations = commands.Operations;
        await PlayUntil(() => operations.Incident.Phase == IncidentPhase.Active);
        commands.Center.Answer(operations);
        commands.Center.Dispatch(new[] { tanker, StarterFleet.Engine.Id }, operations);
        await PlayUntil(() => commands.Center.MissionOf(tanker) == VehicleMission.OnScene);
        commands.Selection.Set(new[] { tanker });
        commands.DriveCloser();
        await Play(2);
        await PlayUntil(() => !commands.Traffic.IsMoving(tanker));
        commands.ToggleMonitor();
        await Play(3);
        MapPoint place = commands.Traffic.PoseOf(tanker).Position;
        LookAtSetup(new MapPoint((place.X + operations.Incident.Entrance.X) / 2, (place.Z + operations.Incident.Entrance.Z) / 2), 34);
        await Save("wasserwerfer");
    }

    /// <summary>Fahrzeuge auf der Wiese vor dem Haus und der Schnellangriff vom Löschfahrzeug.</summary>
    private async Task ShowGround()
    {
        Deployment starter = Deployment.Starter();
        await Load(starter, "incident.apartments-01");
        TacticalCommands commands = _district.Commands;
        await PlayUntil(() => commands.Operations.Incident.Phase == IncidentPhase.Active);
        BoardStarters(starter);
        await PlayUntil(() => _district.Units.Values.All(unit => !unit.Visible));
        commands.Selection.Set(new[] { StarterFleet.Engine.Id, StarterFleet.Ladder.Id });
        commands.DriveCloser();
        MapPoint entrance = commands.Operations.Incident.Entrance;
        await PlayUntil(() => commands.Traffic.IsOnGround(StarterFleet.Engine.Id), step: 0.25);
        LookAtSetup(new MapPoint(entrance.X - 15, entrance.Z - 18), 34);
        await Save("wiese-anfahrt");
        await PlayUntil(() => !commands.Traffic.IsMoving(StarterFleet.Engine.Id) && !commands.Traffic.IsMoving(StarterFleet.Ladder.Id));
        LookAtSetup(new MapPoint(entrance.X, entrance.Z - 12), 32);
        await Save("wiese-am-ziel");
        LookAtSetup(commands.Traffic.PoseOf(StarterFleet.Engine.Id).Position, 13);
        await Save("hlf-nah");
        double yaw = _district.StrategyCamera.YawDegrees;
        commands.Selection.Set(Array.Empty<string>());
        _district.StrategyCamera.Rotate(commands.Traffic.PoseOf(StarterFleet.Engine.Id).HeadingDegrees + 215 - yaw);
        LookAtSetup(commands.Traffic.PoseOf(StarterFleet.Engine.Id).Position, 11);
        await Save("hlf-vorn");
        _district.StrategyCamera.Rotate(yaw - _district.StrategyCamera.YawDegrees);
        await _district.Walkable.WaitUntilReady();
        commands.Selection.Set(new[] { StarterFleet.Engine.Id });
        commands.Leave();
        await Play(1);
        commands.Selection.Set(_district.Units.Values.Where(unit => unit.Unit.SquadId == "squad.attack").Select(unit => unit.Unit.Id));
        commands.QuickAttack();
        await PlayUntil(() => commands.Operations.Tasks.Any(task => task.IsQuick && task.IsSpraying), step: 0.25);
        await Play(1);
        LookAtSetup(new MapPoint(entrance.X - 1, entrance.Z - 6), 26);
        await Save("schnellangriff");
    }

    private void BoardStarters(Deployment starter)
    {
        TacticalCommands commands = _district.Commands;
        commands.Selection.Set(CrewOf(starter, "squad.attack").Concat(CrewOf(starter, "squad.water")));
        commands.Board(StarterFleet.Engine.Id);
        commands.Selection.Set(CrewOf(starter, "squad.hose"));
        commands.Board(StarterFleet.Ladder.Id);
    }

    private void Zoom(double distance)
    {
        StrategyCamera camera = _district.StrategyCamera;
        camera.Zoom(Math.Log(distance / camera.Distance) / Math.Log(0.9));
    }

    private async Task ShowAccident(Deployment ready)
    {
        await Load(ready, "incident.accident-01");
        TacticalCommands commands = _district.Commands;
        await DriveEveryoneToIncident();
        commands.Selection.Set(CrewOf(ready, "squad.attack"));
        commands.Explore();
        commands.Selection.Set(CrewOf(ready, "squad.east-attack"));
        commands.Secure();
        await PlayUntil(() => commands.Operations.Incident.IsExplored && !commands.Operations.Incident.HasFuelLeak);
        commands.Selection.Set(CrewOf(ready, "squad.attack"));
        commands.FreeTrapped();
        await PlayUntil(() => commands.Operations.Tasks.Any(task => task.Phase == CrewTaskPhase.Working));
        LookAtIncident(zoom: 17);
        await Play(3);
        await Save("unfall");
        await ShowCrash("unfall");
    }

    /// <summary>Schäden aus der Nähe und die Leute am Straßenrand.</summary>
    private async Task ShowCrash(string name)
    {
        Incident incident = _district.Commands.Operations.Incident;
        _district.StrategyCamera.LookAt(incident.Area.Center);
        Zoom(Math.Max(8, incident.Area.Width * 0.9));
        await Play(0.5);
        await Save(name + "-nah");
        _district.StrategyCamera.Rotate(205);
        await Play(0.5);
        await Save(name + "-vorn");
        _district.StrategyCamera.Rotate(-205);
        Onlookers onlookers = _district.FindChildren("Schaulustige*", nameof(Node3D), true, false).Cast<Onlookers>().FirstOrDefault(group => group.Visible);
        if (onlookers == null)
            return;
        _district.StrategyCamera.LookAt(onlookers.GlobalPosition.ToMap());
        Zoom(16);
        await Play(0.5);
        await Save(name + "-passanten");
    }

    /// <summary>Geräte vom Fahrzeug bis zur Arbeit: Spreizer und Schere am Unfall, danach Notfallrucksack und Trage.</summary>
    private async Task ShowTools(Deployment ready)
    {
        await Load(ready, "incident.accident-01");
        TacticalCommands commands = _district.Commands;
        IncidentOperations operations = commands.Operations;
        await PlayUntil(() => operations.Incident.Phase == IncidentPhase.Active);
        string[] sent = { StarterFleet.Engine.Id, RescueService.Ambulance1.Id };
        commands.Center.Answer(operations);
        commands.Center.Dispatch(sent, operations);
        await PlayUntil(() => sent.All(id => commands.Center.MissionOf(id) == VehicleMission.OnScene));
        commands.Selection.Set(sent);
        commands.Leave();
        await Play(1);
        await _district.Walkable.WaitUntilReady();
        string[] squad = CrewOf(ready, "squad.attack").ToArray();
        commands.Selection.Set(squad);
        commands.Explore();
        await PlayUntil(() => operations.TaskOf(squad[0])?.HasEquipment == true, 0.1);
        await SaveUnit(squad[0], "geraet-axt", 0.8);
        await PlayUntil(() => operations.Incident.IsExplored);
        commands.FreeTrapped();
        await PlayUntil(() => operations.TaskOf(squad[0])?.Phase == CrewTaskPhase.Equipping, 0.1);
        await SaveUnit(squad[0], "geraet-holen", 0.6);
        await PlayUntil(() => operations.TaskOf(squad[0])?.HasEquipment == true, 0.1);
        await SaveUnit(squad[0], "geraet-spreizer", 0.8);
        await PlayUntil(() => operations.TaskOf(squad[0])?.Phase == CrewTaskPhase.Working, 0.1);
        await SaveUnit(squad[0], "geraet-befreiung", 2);
        operations.Incident.Secure();
        await PlayUntil(() => operations.Incident.TechnicalRescue is { Stage: RescueStage.Free, Share: > 0.55 }, 0.2);
        await SaveUnit(squad[0], "unfall-dach", 0.5);
        await PlayUntil(() => operations.Incident.Casualty.State == CasualtyState.Rescued);

        string[] medics = CrewOf(ready, RescueService.Crew[0].SquadId).ToArray();
        commands.Selection.Set(medics);
        commands.Treat();
        await PlayUntil(() => operations.TaskOf(medics[0])?.HasEquipment == true, 0.1);
        await SaveUnit(medics[0], "geraet-rucksack", 0.8);
        await PlayUntil(() => operations.TaskOf(medics[0])?.Phase == CrewTaskPhase.Working, 0.1);
        await SaveUnit(medics[0], "geraet-versorgung", 2);
        await PlayUntil(() => operations.TaskOf(medics[0]) == null);
        commands.LoadPatient();
        await PlayUntil(() => operations.TaskOf(medics[0])?.HasEquipment == true, 0.1);
        await SaveUnit(medics[0], "geraet-trage", 0.8);
        await PlayUntil(() => operations.TaskOf(medics[0])?.CarriesStretcher == true, 0.1);
        await SaveUnit(medics[0], "geraet-transport", 1);
    }

    /// <summary>Ein Fahrzeugbrand greift auf die Umgebung über, dann hält eine Riegelstellung ihn auf.</summary>
    private async Task ShowSpread(Deployment ready)
    {
        await Load(ready, "incident.parking-01");
        TacticalCommands commands = _district.Commands;
        IncidentOperations operations = commands.Operations;
        GD.Print("Umgebung: " + string.Join(", ", operations.Incident.Surroundings.All.Select(exposure => exposure.Id)));
        await PlayUntil(() => operations.Incident.Phase == IncidentPhase.Active);
        await PlayUntil(() => operations.Incident.Surroundings.IsBurning, 0.5);
        GD.Print($"Übergegriffen nach {operations.Incident.Seconds:0} s");
        commands.Center.Answer(operations);
        commands.Center.Dispatch(new[] { StarterFleet.Engine.Id }, operations);
        LookAtIncident(zoom: 12);
        await Play(6);
        await Save("uebergriff");
        await PlayUntil(() => commands.Center.MissionOf(StarterFleet.Engine.Id) == VehicleMission.OnScene);
        commands.Selection.Set(new[] { StarterFleet.Engine.Id });
        commands.Leave();
        await Play(1);
        await _district.Walkable.WaitUntilReady();
        commands.Selection.Set(CrewOf(ready, "squad.attack").Concat(CrewOf(ready, "squad.water")));
        commands.Shield();
        await PlayUntil(() => operations.Tasks.Any(task => task.Exposure != null && task.IsSpraying), 0.3);
        await Play(1.5);
        await Save("riegelstellung");
    }

    /// <summary>Unfall mit mehreren Verletzten: Sichtung, Versorgung und Transport nach Dringlichkeit.</summary>
    private async Task ShowTriage(Deployment ready)
    {
        await Load(ready, "incident.accident-02");
        TacticalCommands commands = _district.Commands;
        IncidentOperations operations = commands.Operations;
        await PlayUntil(() => operations.Incident.Phase == IncidentPhase.Active);
        operations.Incident.Secure();
        commands.Center.Answer(operations);
        commands.Center.Dispatch(new[] { RescueService.Ambulance1.Id, RescueService.Ambulance2.Id }, operations);
        await PlayUntil(() => operations.Tasks.Any(task => task.Kind == CrewTaskKind.Triage && task.Phase == CrewTaskPhase.Working), 0.2);
        LookAtSetup(operations.Incident.PatientPlace, 13);
        await Play(0.5);
        await Save("sichtung");
        await PlayUntil(() => operations.Tasks.Count(task => task.Kind == CrewTaskKind.Treat && task.Phase == CrewTaskPhase.Working) == 2, 0.2);
        await Play(2);
        await Save("versorgung");
        await PlayUntil(() => operations.Incident.Patients.All(patient => patient.IsReadyForTransport), 0.5);
        commands.Selection.Set(RescueService.Crew.Select(unit => unit.Id));
        commands.LoadPatient();
        await PlayUntil(() => operations.Tasks.Any(task => task.CarriesStretcher), 0.2);
        await Play(0.6);
        await Save("transport");
    }

    private async Task SaveUnit(string unitId, string name, double seconds)
    {
        await Play(seconds);
        Vector3 place = _district.Units[unitId].GlobalPosition;
        LookAtSetup(new MapPoint(place.X, -place.Z), 9.5);
        await Save(name);
    }

    private async Task ShowWarehouse(Deployment ready)
    {
        await Load(ready, "incident.industrial-01");
        TacticalCommands commands = _district.Commands;
        await DriveEveryoneToIncident();
        commands.Selection.Set(CrewOf(ready, "squad.attack").Concat(CrewOf(ready, "squad.east-attack")));
        commands.AttackOutside();
        await PlayUntil(() => commands.Operations.Tasks.Count(task => task.IsSpraying) == 2);
        LookAtIncident(zoom: 10);
        await Play(4);
        await Save("lagerhalle");

        _district.StrategyCamera.LookAt(new MapPoint(330, -25));
        _district.StrategyCamera.Zoom(-20);
        await Save("oststadt");
    }

    /// <summary>Freiwillige Feuerwehr: vom Alarm über die eigenen Autos bis zur Aufstellung am Brandort.</summary>
    private async Task ShowVillage(Deployment ready)
    {
        await Load(ready, "incident.house-03");
        ControlCenter center = _district.Commands.Center;
        IncidentOperations fire = _district.Commands.Operations;
        await PlayUntil(() => fire.Incident.Phase == IncidentPhase.Active);
        center.Answer(fire);
        _district.StrategyCamera.LookAt(VolunteerPlace);
        _district.StrategyCamera.Rotate(180);
        Zoom(42);
        string[] engines = { VolunteerService.Engine.Id, VolunteerService.SmallEngine.Id, VolunteerService.Tanker.Id };
        center.Dispatch(engines, fire);
        await PlayUntil(() => VolunteerService.Crew.Count(unit => center.Volunteers.StateOf(unit.Id) == VolunteerState.WalkingToStation) >= 2, 0.5);
        await Save("dorf-anfahrt");
        await PlayUntil(() => engines.Any(id => center.MissionOf(id) == VehicleMission.Driving));
        await Play(2.5);
        await Save("dorf-ausruecken");
        await PlayUntil(() => engines.All(id => center.MissionOf(id) == VehicleMission.OnScene));
        await SavePlaces(fire, "dorf-einsatz");
    }

    private static readonly MapPoint VolunteerPlace = new MapPoint(-355, 0);

    private async Task ShowPlaces(Deployment ready)
    {
        await ShowPlacesAt(ready, "incident.townhouse-01", "aufstellung-brand");
        await ShowPlacesAt(ready, "incident.accident-01", "aufstellung-unfall");
    }

    private async Task ShowPlacesAt(Deployment ready, string scenarioId, string name)
    {
        await Load(ready, scenarioId);
        ControlCenter center = _district.Commands.Center;
        IncidentOperations operations = _district.Commands.Operations;
        await PlayUntil(() => operations.Incident.Phase == IncidentPhase.Active);
        center.Answer(operations);
        string[] sent =
        {
            StarterFleet.Engine.Id, StarterFleet.EastEngine.Id, StarterFleet.Ladder.Id, RescueService.Ambulance1.Id, PoliceService.Patrol1.Id
        };
        center.Dispatch(sent, operations);
        await PlayUntil(() => sent.All(id => center.MissionOf(id) == VehicleMission.OnScene));
        await SavePlaces(operations, name);
    }

    private async Task SavePlaces(IncidentOperations operations, string name)
    {
        _district.StrategyCamera.LookAt(_district.Commands.Traffic.PositionOfNode(operations.Incident.Site.RoadNodeId));
        Zoom(62);
        await Play(1);
        await Save(name);
    }

    /// <summary>Technische Hilfe oder kleiner Brand mit den Kräften, die die Leitstelle vorschlägt.</summary>
    private async Task ShowTechnical(Deployment ready, IncidentScenario scenario)
    {
        await Load(new Deployment(ready.Crew, ready.Vehicles, ready.Seed, new[] { new PlannedCall(2, scenario) }));
        TacticalCommands commands = _district.Commands;
        ControlCenter center = commands.Center;
        IncidentOperations operations = center.All[0];
        await PlayUntil(() => operations.Incident.Phase == IncidentPhase.Active);
        center.Answer(operations);
        IReadOnlyList<string> sent = DispatchAdvice.For(operations.Incident, center);
        center.Dispatch(sent, operations);
        await PlayUntil(() => sent.All(id => center.MissionOf(id) == VehicleMission.OnScene));
        commands.Selection.Set(center.VehiclesAt(operations).Where(vehicle => vehicle.Type.TankLiters > 0 || vehicle.Type.HasRescueTools).Select(vehicle => vehicle.Id));
        commands.Leave();
        List<string> crew = operations.Units.Where(unit => unit.IsFireService && !unit.IsLeader && commands.Selection.Contains(unit.Id)).Select(unit => unit.Id).ToList();
        await Play(3);
        await Order(commands.Explore, () => operations.Incident.IsExplored);
        if (operations.Incident.HasFuelLeak)
            await Order(commands.Secure, () => !operations.Incident.HasFuelLeak);
        if (operations.Incident.Fire.IsBurning)
            await Order(commands.StartFireAttack, () => operations.Tasks.Any(task => task.IsSpraying));
        else if (operations.Incident.Casualty != null)
            await Order(commands.FreeTrapped, () => operations.Tasks.Any(task => task.Kind == CrewTaskKind.FreeTrapped && task.Phase == CrewTaskPhase.Working));
        else
            await Order(commands.Work, () => operations.Incident.Works.Any(work => work.Progress is > 0.3 and < 1));
        MapArea area = operations.Incident.Area;
        // Bei Einsatzorten südlich der Straße steht die Kamera auf der Nordseite, auf dem Wasser und am Gleis blickt sie auf die Mitte.
        bool isWide = scenario.Kind is IncidentKind.RiverRescue or IncidentKind.CarInWater;
        _district.StrategyCamera.LookAt(scenario.Kind == IncidentKind.TrainFire ? area.Center : new MapPoint(area.Center.X, isWide ? area.North + 4 : scenario.IsReachedFromNorth ? area.North + 1 : area.South - 1));
        Zoom(Math.Max(20, area.Width * 1.6));
        await Play(1);
        string name = scenario.Id.Replace("incident.", "technik-");
        await Save(name);
        if (scenario.IsCrash)
            await ShowCrash(name);
        if (isWide)
            await ShowOnWater(name);
        List<MapPoint> cones = WarningCones.For(_district.Commands.Center.VehiclesAt(operations)
            .Select(vehicle => (commands.Traffic.PoseOf(vehicle.Id), vehicle.Type)), operations.Incident.Entrance, _district.Layout).ToList();
        if (cones.Count > 0)
        {
            await Play(6);
            _district.StrategyCamera.LookAt(cones[cones.Count / 2]);
            Zoom(17);
            await Save(name + "-kegel");
        }

        async Task ShowOnWater(string start)
        {
            SiteWork first = operations.Incident.Works[0];
            await PlayUntil(() => first.Progress > 0.86);
            await Save(start + "-86");
            foreach (double progress in new[] { 0.45, 0.8 })
            {
                SiteWork last = operations.Incident.Works[^1];
                await PlayUntil(() => operations.Incident.Works[^2].IsDone);
                if (last.Progress <= 0)
                    await Order(commands.Work, () => last.Progress > 0);
                await PlayUntil(() => last.Progress > progress);
                await Save($"{start}-{progress * 100:0}");
            }
        }

        async Task Order(Action order, Func<bool> isDone)
        {
            commands.Selection.Set(crew);
            order();
            await PlayUntil(isDone);
        }
    }

    /// <summary>Garagenbrand auf einen Befehl: kühlen, Tor aufschneiden, Stichflamme, löschen.</summary>
    private async Task ShowGarage(Deployment ready)
    {
        IncidentOperations fire = await ArriveAtGarages(ready);
        TacticalCommands commands = _district.Commands;
        string engine = StarterFleet.Engine.Id;
        commands.Selection.Set(new[] { engine });
        commands.StartFireAttack();
        await PlayUntil(() => fire.Water.PumpOf(engine) == PumpStage.Running && fire.Tasks.Any(task => task.IsSpraying));
        await Play(6);
        VehiclePose pose = commands.Traffic.PoseOf(engine);
        _district.StrategyCamera.LookAt(pose.Local(-3, 0));
        Zoom(11);
        await Save("maschinist");
        await Play(4);
        _district.StrategyCamera.LookAt(pose.Local(0, 2));
        Zoom(17);
        await Save("wartende");
        await PlayUntil(() => fire.Tasks.Any(task => task.Kind == CrewTaskKind.OpenGate && task.Phase == CrewTaskPhase.Working));
        await Play(5);
        LookAtGarages(fire, 13);
        await Save("garage-tor");
        await PlayUntil(() => fire.Incident.Fire.Cells.Any(cell => !cell.HasLockedGate), 0.2);
        await Play(0.3);
        await Save("garage-stichflamme");
        await Play(5);
        await Save("garage-loeschen");
    }

    /// <summary>Voreiliger Einzelbefehl ohne Rohr: Die Stichflamme verletzt den am Tor, sein Kollege trägt ihn weg.</summary>
    private async Task ShowHastyOpening(Deployment ready)
    {
        IncidentOperations fire = await ArriveAtGarages(ready);
        TacticalCommands commands = _district.Commands;
        commands.Selection.Set(new[] { StarterFleet.Engine.Id });
        commands.Leave();
        await Play(3);
        commands.Selection.Set(CrewOf(ready, "squad.attack"));
        commands.Explore();
        await PlayUntil(() => fire.Incident.IsExplored);
        commands.OpenGate();
        await PlayUntil(() => fire.Incident.Patients.Any(), 0.2);
        await Play(1.6);
        MapPoint place = fire.Incident.PlaceOf(fire.Incident.Patients[0]);
        _district.StrategyCamera.LookAt(new MapPoint((place.X + fire.Incident.Area.West) / 2, place.Z + 2));
        Zoom(16);
        await Save("garage-verletzt");
    }

    private static readonly IncidentScenario BurningStore = new()
    {
        Id = "incident.alarm-01", Kind = IncidentKind.AutomaticAlarm, SiteId = "location.store-01", Place = "Kaufhaus, Innenstadt",
        Floors = 3, Columns = 5, FireStart = (1, 2), InitialIntensity = 0.5, Works = new[] { WorkKind.ResetAlarm }
    };

    /// <summary>Das Kaufhaus nach dem Einsturz des Dachs: Von außen wird die Glut abgelöscht.</summary>
    private async Task ShowBurntStore(Deployment ready)
    {
        await Load(new Deployment(ready.Crew, ready.Vehicles, ready.Seed, BurningStore));
        TacticalCommands commands = _district.Commands;
        IncidentOperations fire = commands.Operations;
        await DriveEveryoneToIncident();
        await PlayUntil(() => fire.Incident.Fire.HasCollapsed);
        commands.Selection.Set(new[] { StarterFleet.Engine.Id });
        commands.StartFireAttack();
        await PlayUntil(() => fire.Tasks.Count(task => task.IsSpraying) >= 2);
        await Play(3);
        LookAtSetup(new MapPoint(fire.Incident.Entrance.X, fire.Incident.Entrance.Z + 2), 48);
        await Play(0.5);
        await Save("kaufhaus-brennt");
        await PlayUntil(() => !fire.Incident.Fire.IsBurning && fire.Tasks.Any(task => task.IsSpraying));
        await Play(3);
        LookAtSetup(new MapPoint(fire.Incident.Entrance.X, fire.Incident.Entrance.Z + 2), 48);
        await Play(0.5);
        await Save("kaufhaus-glut");
    }

    /// <summary>Mehrere Rohre ohne Hydrant: Der Tank läuft leer, der Strahl reißt ab, die Schläuche liegen flach.</summary>
    private async Task ShowEmptyTank(Deployment ready)
    {
        await Load(new Deployment(ready.Crew, ready.Vehicles, ready.Seed, BurningStore));
        TacticalCommands commands = _district.Commands;
        IncidentOperations fire = commands.Operations;
        await DriveEveryoneToIncident();
        string[] crew = CrewOf(ready, "squad.attack").Concat(CrewOf(ready, "squad.water")).Concat(CrewOf(ready, "squad.hose")).ToArray();
        // Erst wenn der Brand groß ist, reicht ein Tank nicht mehr.
        await PlayUntil(() => fire.Incident.Fire.Cells.Count(cell => cell.State == FireCellState.Burning) >= 5);
        await PlayUntil(() => AttackAgain(commands, crew) >= 2);
        string engine = fire.Tasks.First(task => task.UsesNozzle).SupplierId;
        await PlayUntil(() => AttackAgain(commands, crew) >= 2 && fire.Water.LitersIn(engine) < 1200);
        commands.Selection.Set(new[] { engine });
        MapPoint pump = commands.Traffic.PoseOf(engine).Position;
        LookAtSetup(new MapPoint(pump.X, pump.Z + 7), 46);
        await Save("wasser-an");
        await PlayUntil(() => AttackAgain(commands, crew) >= 0 && fire.Tasks.Any(task => task.IsWithoutWater), 0.5);
        commands.Selection.Set(new[] { engine });
        await Play(2);
        await Save("tank-leer");
    }

    /// <summary>Schickt Trupps ohne Aufgabe wieder an das Feuer und zählt die Rohre, die gerade spritzen.</summary>
    private static int AttackAgain(TacticalCommands commands, string[] crew)
    {
        IncidentOperations fire = commands.Operations;
        if (fire.Tasks.Count == 0)
        {
            commands.Selection.Set(crew);
            commands.AttackOutside();
        }

        return fire.Tasks.Count(task => task.IsSpraying);
    }

    private async Task<IncidentOperations> ArriveAtGarages(Deployment ready)
    {
        IncidentScenario scenario = IncidentCatalog.Technical.Single(other => other.HasGates);
        await Load(new Deployment(ready.Crew, ready.Vehicles, ready.Seed, new[] { new PlannedCall(2, scenario) }));
        ControlCenter center = _district.Commands.Center;
        IncidentOperations fire = center.All[0];
        await PlayUntil(() => fire.Incident.Phase == IncidentPhase.Active);
        center.Answer(fire);
        center.Dispatch(new[] { StarterFleet.Engine.Id }, fire);
        await PlayUntil(() => center.MissionOf(StarterFleet.Engine.Id) == VehicleMission.OnScene);
        return fire;
    }

    private void LookAtGarages(IncidentOperations fire, double distance)
    {
        MapArea area = fire.Incident.Area;
        _district.StrategyCamera.LookAt(new MapPoint(area.Center.X - 2, area.South - 2));
        Zoom(distance);
    }

    /// <summary>Alltag in den drei Wachen, danach ein Alarm mit Umziehen und Aufsitzen.</summary>
    private async Task ShowStationLife(Deployment ready)
    {
        IncidentScenario fire = IncidentCatalog.All.Single(s => s.Id == "incident.house-01");
        await Load(new Deployment(ready.Crew, ready.Vehicles, ready.Seed, new[] { new PlannedCall(26, fire) }));
        TacticalCommands commands = _district.Commands;
        ControlCenter center = commands.Center;
        foreach ((string buildingId, string picture, double distance) in new[]
        {
            (_district.Layout.Stations[0].HallId ?? _district.Layout.Stations[0].BuildingId, "wache-innen", 40),
            (_district.Layout.Stations.Single(site => site.Id == StarterDistrict.ClinicId).HallId, "rettungswache-innen", 33),
            (_district.Layout.Stations.Single(site => site.Id == StarterDistrict.PoliceId).BuildingId, "polizeiwache-innen", 28.0)
        })
        {
            _district.StrategyCamera.LookAt(_district.Layout.Buildings.Single(building => building.Id == buildingId).Center);
            Zoom(distance);
            await Play(3);
            await Save(picture);
        }

        MapPoint station = _district.Layout.Buildings.Single(building => building.Id == "building.station-01").Center;
        _district.StrategyCamera.LookAt(new MapPoint(station.X - 4, station.Z + 5));
        Zoom(20);
        await Play(6);
        await Save("wache-aufenthalt");
        _district.StrategyCamera.LookAt(new MapPoint(station.X + 5, station.Z));
        await PlayUntil(() => center.Reported.Any());
        Press("Annehmen");
        await Play(0.3);
        Press("Alarmieren");
        await PlayUntil(() => ready.Crew.Count(unit => center.Life.IsInside(unit.Id) && center.Life.ActivityOf(unit.Id) == StationActivity.Dressing) >= 4);
        await Play(5);
        await Save("wache-umziehen");
        await PlayUntil(() => ready.Crew.Any(unit => commands.Crew.VehicleOf(unit.Id) != null));
        await Play(1);
        await Save("wache-aufsitzen");
    }

    /// <summary>Hausbrand mit Zeugen, dazu Lichtmast und Heckwarnlicht. Am besten mit "--hour=22".</summary>
    private async Task ShowNight(Deployment ready)
    {
        IncidentScenario fire = IncidentCatalog.All.Single(s => s.Id == "incident.house-01");
        await Load(new Deployment(ready.Crew, ready.Vehicles, ready.Seed, new[] { new PlannedCall(2, fire) }));
        TacticalCommands commands = _district.Commands;
        ControlCenter center = commands.Center;
        IncidentOperations operations = center.All[0];
        await PlayUntil(() => operations.Incident.Phase == IncidentPhase.Active);
        center.Answer(operations);
        string engine = StarterFleet.Engine.Id;
        center.Dispatch(new[] { engine }, operations);
        await PlayUntil(() => center.MissionOf(engine) == VehicleMission.OnScene);
        _district.StrategyCamera.LookAt(operations.Incident.Entrance);
        Zoom(17);
        await Play(1);
        await Save("zeuge");
        MapPoint place = commands.Traffic.PoseOf(engine).Position;
        _district.StrategyCamera.LookAt(new MapPoint(place.X, place.Z + 3));
        Zoom(24);
        await Play(6);
        await Save("lichtmast-faehrt-aus");
        await Play(7);
        MapPoint door = operations.Incident.Entrance;
        _district.StrategyCamera.LookAt(new MapPoint((place.X + door.X) / 2, (place.Z + door.Z) / 2 + 3));
        Zoom(38);
        await Save("lichtmast");
        commands.Selection.Set(new[] { engine });
        commands.StartFireAttack();
        await PlayUntil(() => operations.Incident.IsExplored);
        await Play(4);
        _district.StrategyCamera.LookAt(door);
        Zoom(22);
        await Save("zeuge-befragt");
    }

    /// <summary>Zwei Einsätze zugleich: Brand mit geretteter Person und ein Notfall für Rettungswagen und Notarzt.</summary>
    private async Task ShowControlCenter(Deployment ready)
    {
        IncidentScenario fire = IncidentCatalog.All.Single(s => s.Id == "incident.house-01");
        IncidentScenario emergency = IncidentCatalog.Medical.Single(s => s.Id == "incident.medical-02");
        await Load(new Deployment(ready.Crew, ready.Vehicles, ready.Seed, new[] { new PlannedCall(2, fire), new PlannedCall(4, emergency) }));
        TacticalCommands commands = _district.Commands;
        ControlCenter center = commands.Center;
        _district.StrategyCamera.LookAt(new MapPoint(62, -17));
        _district.StrategyCamera.Rotate(60);
        Zoom(34);
        await PlayUntil(() => center.Reported.Count() == 2);
        await Save("klinik");
        Press("Annehmen");
        await Play(0.3);
        await Save("notruf");
        Press("Alarmieren");
        await Play(0.3);
        Press("Annehmen");
        await Play(0.3);
        Press("Alarmieren");

        IncidentOperations patient = center.All[1];
        await PlayUntil(() => center.VehiclesAt(patient).Concat(commands.Traffic.Vehicles.Where(vehicle => vehicle.Type.CarriesPatients))
            .Any(vehicle => commands.Traffic.PoseOf(vehicle.Id).Position.DistanceTo(commands.Traffic.HomeOf(vehicle.Id)) > 4), step: 0.25);
        await Save("rettungshalle");
        await PlayUntil(() => patient.Tasks.Any(task => task.Kind == CrewTaskKind.Treat && task.Phase == CrewTaskPhase.Working));
        await Play(3);
        MapPoint place = patient.Incident.PatientPlace;
        MapPoint ambulance = commands.Traffic.PoseOf(center.VehiclesAt(patient).First(vehicle => vehicle.Type.CarriesPatients).Id).Position;
        _district.StrategyCamera.Rotate(-35);
        _district.StrategyCamera.LookAt(new MapPoint((place.X + ambulance.X) / 2, (place.Z + ambulance.Z) / 2));
        Zoom(18);
        await Save("rettungsdienst");
        await PlayUntil(() => patient.Incident.Patient.Care >= 1);
        center.Focus(patient);
        commands.Selection.Set(center.VehiclesAt(patient).Where(vehicle => vehicle.Type.CarriesPatients).Select(vehicle => vehicle.Id));
        commands.LoadPatient();
        await PlayUntil(() => patient.Tasks.Any(task => task.CarriesStretcher), step: 0.25);
        await Play(1);
        await Save("trage");
    }

    /// <summary>Verkehrsunfall mit Reserve und Polizei: Reservehalle, Polizeiwache, Schaulustige und Absperrung.</summary>
    private async Task ShowPolice(Deployment ready)
    {
        IncidentScenario accident = IncidentCatalog.All.Single(s => s.Id == "incident.accident-01");
        await Load(new Deployment(ready.Crew, ready.Vehicles, ready.Seed, new[] { new PlannedCall(2, accident) }));
        TacticalCommands commands = _district.Commands;
        ControlCenter center = commands.Center;
        IncidentOperations operations = center.All[0];
        _district.StrategyCamera.LookAt(new MapPoint(27, -75));
        _district.StrategyCamera.Rotate(150);
        Zoom(28);
        await PlayUntil(() => center.Reported.Any());
        await Save("polizeiwache");
        Press("Annehmen");
        _district.StrategyCamera.LookAt(new MapPoint(-70, -39));
        _district.StrategyCamera.Rotate(150);
        Zoom(24);
        await Play(0.3);
        await Save("alarmierung");
        Press("Alarmieren");
        string rescueTruck = StarterFleet.RescueTruck.Id;
        await PlayUntil(() => !commands.Traffic.IsInHall(rescueTruck), step: 0.25);
        await Play(0.8);
        await Save("reservehalle");
        await PlayUntil(() => operations.Incident.IsCordoned);
        await Play(5);
        _district.StrategyCamera.LookAt(operations.Incident.Entrance);
        Zoom(30);
        await Save("absperrung");
        center.Focus(operations);
        await PlayUntil(() => !commands.Traffic.IsMoving(StarterFleet.Engine.Id) && !commands.Traffic.IsMoving(rescueTruck));
        commands.Selection.Set(new[] { StarterFleet.Engine.Id });
        commands.Leave();
        await Play(4);
        await _district.Walkable.WaitUntilReady();
        commands.Selection.Set(CrewOf(ready, "squad.attack"));
        commands.Explore();
        await PlayUntil(() => operations.Incident.IsExplored);
        commands.FreeTrapped();
        await PlayUntil(() => operations.Tasks.Any(task => task.Kind == CrewTaskKind.FreeTrapped && task.Phase == CrewTaskPhase.Working));
        await Play(3);
        _district.StrategyCamera.LookAt(commands.Traffic.PoseOf(rescueTruck).Position);
        Zoom(15);
        await Save("ruestwagen");
    }

    /// <summary>Ein Hausbrand, um den sich niemand kümmert, und ein Fahrzeug, das zu nah steht.</summary>
    private async Task ShowDamage()
    {
        Deployment starter = Deployment.Starter();
        await Load(starter, "incident.house-01");
        TacticalCommands commands = _district.Commands;
        await PlayUntil(() => commands.Operations.Incident.Phase == IncidentPhase.Active);
        BoardStarters(starter);
        await PlayUntil(() => _district.Units.Values.All(unit => !unit.Visible));
        commands.Selection.Set(new[] { StarterFleet.Engine.Id });
        commands.DriveToIncident();
        await PlayUntil(() => commands.Operations.Incident.IsCollapseImminent);
        LookAtIncident(zoom: 17);
        await Play(1);
        await Save("dachbrand");
        await PlayUntil(() => commands.Operations.Incident.Fire.HasCollapsed);
        await Play(1);
        LookAtIncident(zoom: 19);
        await Save("einsturz");
        foreach (FireCell cell in commands.Operations.Incident.Fire.Cells)
            commands.Operations.Incident.Fire.ApplyWater(cell, 100000);
        await Play(75);
        await Save("ruine");

        await Load(starter, "incident.parking-01");
        await PlayUntil(() => _district.Commands.Operations.Incident.Fire.Cells.Any(cell => cell.Damage == DamageLevel.Gutted));
        LookAtIncident(zoom: 16);
        await Save("autowracks");

        // Vorschau: So sähen Einsatzfahrzeuge aus, die viel zu lange in der Hitze stehen.
        double heat = 0.45;
        foreach (string id in new[] { StarterFleet.Engine.Id, StarterFleet.Ladder.Id })
        {
            _district.Vehicles[id].ShowDamage(heat);
            heat += 0.4;
            _district.StrategyCamera.LookAt(_district.Commands.Traffic.PoseOf(id).Position);
            Zoom(11);
            await Play(0.5);
            await Save("hitze-" + id);
        }
    }

    private void Press(string text) => _district.FindChildren("*", nameof(Button), true, false).Cast<Button>()
        .First(button => button.IsVisibleInTree() && button.Text == text).EmitSignal(BaseButton.SignalName.Pressed);

    private Task Load(Deployment ready, string scenarioId) => Load(new Deployment(
        ready.Crew, ready.Vehicles, ready.Seed, IncidentCatalog.All.Single(s => s.Id == scenarioId)));

    /// <summary>Uhrzeit und Wetter aus "--hour=22" und "--weather=Storm" oder null.</summary>
    private static ShiftConditions RequestedConditions()
    {
        string hour = ValueOf("--hour=");
        string weather = ValueOf("--weather=");
        return hour == null && weather == null
            ? null
            : new ShiftConditions(hour?.ToFloat() ?? ShiftConditions.DefaultHour, Enum.Parse<WeatherKind>(weather ?? nameof(WeatherKind.Clear)), 60, CityEvent.None, 1);

        static string ValueOf(string name) =>
            OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(name, StringComparison.Ordinal))?[name.Length..];
    }

    private async Task Load(Deployment deployment)
    {
        _district?.QueueFree();
        _district = GD.Load<PackedScene>("res://Scenes/DistrictTest.tscn").Instantiate<DistrictScene>();
        _district.Deployment = RequestedConditions() is { } conditions
            ? new Deployment(deployment.Crew, deployment.Vehicles, deployment.Seed, deployment.Calls, conditions)
            : deployment;
        AddChild(_district);
        SetDrawing(false);
        await _district.Walkable.WaitUntilReady();
        SetDrawing(true);
    }

    private async Task DriveEveryoneToIncident()
    {
        TacticalCommands commands = _district.Commands;
        await PlayUntil(() => commands.Operations.Incident.Phase == IncidentPhase.Active);
        foreach (StationProfile station in FireStations)
        {
            commands.Selection.Set(_district.Deployment.Crew
                .Where(unit => StationCatalog.OfSquad(unit.SquadId) == station).Select(unit => unit.Id));
            commands.Board(station.Vehicles[0].Id);
        }

        await PlayUntil(() => _district.Units.Values.All(unit => !unit.Visible || !FireStations.Contains(StationCatalog.OfSquad(unit.Unit.SquadId))));
        string[] engines = FireStations.Select(station => station.Vehicles[0].Id).ToArray();
        commands.Selection.Set(engines);
        commands.Move(_district.Layout.Roads.PositionOf(commands.Operations.Incident.Site.RoadNodeId));
        await Play(1);
        await PlayUntil(() => engines.All(id => !commands.Traffic.IsMoving(id)));
        commands.Leave();
        await Play(1);
        await _district.Walkable.WaitUntilReady();
    }

    private static IEnumerable<StationProfile> FireStations => StationCatalog.All.Where(station => station != RescueService.Station);

    private void LookAtIncident(double zoom)
    {
        _district.StrategyCamera.LookAt(_district.Commands.Operations.Incident.Entrance);
        _district.StrategyCamera.Zoom(-50);
        _district.StrategyCamera.Zoom(zoom);
    }

    private static string[] CrewOf(Deployment deployment, string squadId) =>
        deployment.Crew.Where(unit => unit.SquadId == squadId).Select(unit => unit.Id).ToArray();

    private async Task PlayUntil(Func<bool> condition, double step = 1)
    {
        for (int i = 0; i < MaxWaitSeconds / step && !condition(); i++)
            await Play(step);
        if (!condition())
            GD.PushError("Die Aufnahme hat den gewünschten Moment nicht erreicht.");
    }

    /// <summary>Lässt das Spiel ohne Stadtansicht weiterlaufen, das spart ohne Grafikkarte viel Zeit.</summary>
    private async Task Play(double seconds)
    {
        SetDrawing(false);
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        SetDrawing(true);
    }

    private void SetDrawing(bool isOn)
    {
        // Mit OpenGL lässt sich das Zeichnen ganz abschalten. Mit Vulkan bleibt das Spiel dabei stehen.
        bool openGl = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        RenderingServer.RenderLoopEnabled = isOn || !openGl;
        GetViewport().Disable3D = !isOn && !openGl;
    }

    private async Task Save(string name)
    {
        for (int i = 0; i < 3; i++)
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        string path = $"{_path.TrimSuffix(".png")}-{name}.png";
        Error error = GetViewport().GetTexture().GetImage().SavePng(path);
        if (error != Error.Ok)
            GD.PushError($"Bild nicht gespeichert: {path} ({error})");
    }
}
