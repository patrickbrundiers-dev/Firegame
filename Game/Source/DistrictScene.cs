using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.CameraControl;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Application.Vehicles;
using FireCommand.Core;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.Audio;
using FireCommand.Game.City;
using FireCommand.Game.Incidents;
using FireCommand.Game.Navigation;
using FireCommand.Game.Presentation;
using FireCommand.Game.Settings;
using FireCommand.Game.Stations;
using FireCommand.Game.Units;
using FireCommand.Game.Vehicles;
using Godot;

namespace FireCommand.Game;

/// <summary>
/// Ein Dienst in der Stadt: setzt Kamera, Einsatzkräfte, Fahrzeuge und Anzeige zusammen.
/// Ohne Wache gestartet, etwa in Tests, rückt die volle Startbesetzung aus.
/// </summary>
public partial class DistrictScene : Node3D
{
    /// <summary>Sekunden je Schritt der Simulation.</summary>
    public const double SimulationStep = 0.1;

    private const int MaxStepsPerFrame = 10;

    /// <summary>Ab dieser Dunkelheit brennen Scheinwerfer.</summary>
    private const float NightForLights = 0.3f;

    private readonly SimulationClock _clock = new(SimulationStep, MaxStepsPerFrame);
    private readonly CommandFeedback _feedback = new();
    private List<string> _parkedVehicles = new();
    private readonly Dictionary<string, string> _aboard = new();
    /// <summary>So nah am Stellplatz öffnet sich das Tor für Heimkehrer.</summary>
    private const double GateRange = 40;

    private readonly List<(StationSite Site, StationGates Gates)> _gates = new();
    private readonly Dictionary<string, string> _squadLeaders = new();

    /// <summary>Punkt, auf den jede ausgefahrene Leiter gerade zeigt.</summary>
    private readonly Dictionary<string, Vector3> _baskets = new();

    /// <summary>Beim Löschen steht der Korb so weit vor dem Fenster, dass ihn Flammen und Hitze nicht treffen.</summary>
    private const float BasketBeforeWindow = 3.5f;
    private const float BasketAboveSill = 0.5f;

    private readonly List<IncidentView> _incidentViews = new();
    private readonly List<StationInterior> _interiors = new();
    private readonly Dictionary<IncidentOperations, List<SiteObject>> _objects = new();
    private readonly Dictionary<Exposure, ScatteredThing> _exposed = new();
    private readonly RainView _rain = new() { Name = "Regen" };

    /// <summary>Baumkrone oder Auto, vereinfacht als Quadrat.</summary>
    private const double WidthOfExposure = 3;
    private SceneEquipment _sceneEquipment;
    private Daylight _daylight;
    private StreetLamps _streetLamps;
    private StrategyCameraController _view;

    /// <summary>Der Spieler verlässt den ausgewerteten Dienst.</summary>
    public event Action Left;

    /// <summary>Der Spieler möchte das Pausemenü oder die Hilfe sehen.</summary>
    public event Action MenuRequested;
    public event Action HelpRequested;

    /// <summary>Einstellungen des Spielers. Vor dem Einhängen in den Szenenbaum festlegen.</summary>
    public GameSettings Settings { get; set; } = new();

    /// <summary>Ausrückende Kräfte. Vor dem Einhängen in den Szenenbaum festlegen.</summary>
    public Deployment Deployment { get; set; } = Deployment.Starter();

    public CityLayout Layout { get; private set; }
    public DistrictSound Sound { get; private set; }
    public Node3D City { get; private set; }
    public WalkableArea Walkable { get; private set; }
    public StrategyCamera StrategyCamera { get; private set; }
    public TacticalCommands Commands { get; private set; }
    public IReadOnlyDictionary<string, FirefighterNode> Units { get; private set; }
    public IReadOnlyDictionary<string, VehicleNode> Vehicles { get; private set; }

    /// <summary>Autos der freiwilligen Einsatzkräfte.</summary>
    public IReadOnlyDictionary<string, PrivateCarNode> PrivateCars { get; private set; }

    /// <summary>Autos der Anwohner.</summary>
    public CivilTrafficView Civil { get; private set; }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Layout = Domain.World.City.Create();
        City = CityBuilder.Build(Layout);
        AddChild(City);
        _daylight = new Daylight();
        AddChild(_daylight);
        AddChild(_rain);
        _streetLamps = StreetLamps.In(City);
        ApplySettings();
        Settings.Changed += ApplySettings;
        GetWindow().SizeChanged += ApplySettings;
        foreach (StationSite site in Layout.BayGroups)
        {
            if (!site.HasHall)
                continue;

            StationGates gates = StationGates.Create(site, Layout.Roads, Layout.Buildings.Single(b => b.Id == site.HallId));
            _gates.Add((site, gates));
            AddChild(gates);
        }

        StrategyCamera = new StrategyCamera(Layout.Area, 9, 160);
        StrategyCamera.LookAt(Layout.Stations[0].CrewStart);
        StrategyCamera.Zoom(14);
        _view = new StrategyCameraController { Name = "Kamera" };
        AddChild(_view);
        _view.Initialize(StrategyCamera, Settings);

        CreateUnits();
        CreateCommands();
        Civil = CivilTrafficView.Create(
            Layout, Commands.Traffic, Commands.Center, (TrafficSignals)City.FindChild("Ampeln", true, false),
            () => Units.Values.Where(unit => unit.Visible).Select(unit => unit.GlobalPosition.ToMap()), Settings.Quality, SimulationStep);
        AddChild(Civil);
        CreateInterface();
        foreach (Tram tram in Tram.CreateAll(Layout, () => Units.Values.Where(unit => unit.Visible).Select(unit => unit.GlobalPosition.ToMap())
            .Concat(Commands.Traffic.Vehicles.Select(vehicle => Commands.Traffic.PoseOf(vehicle.Id).Position))))
            AddChild(tram);
        CreateStationInteriors();
        ShowConditions(0);

        Walkable = new WalkableArea { Name = "BegehbareFlaeche" };
        AddChild(Walkable);
        Walkable.Build(City, Layout.Area);
        UpdateObstacles();
        AddChild(new FrameRateLog(Settings));
        GD.Print("Testszene bereit");
    }

    public override void _Process(double delta)
    {
        // In der Pause ruht auch die Physik. Fahrzeugkörper dürfen dann nicht gesetzt werden.
        _clock.IsPaused = GetTree().Paused;
        if (_clock.IsPaused)
            return;

        _clock.Advance(delta, _ =>
        {
            Commands.Tick(SimulationStep);
            Civil.Advance();
        });
        bool isDark = _daylight.Night > NightForLights;

        foreach ((string id, VehicleNode node) in Vehicles)
        {
            node.ShowPose(Commands.Traffic.PreviousPoseOf(id), Commands.Traffic.PoseOf(id), _clock.StepFraction, delta);
            node.ShowMotion(Commands.Traffic.MotionOf(id), SimulationStep, isDark, delta);
            node.ShowBeacons(Commands.Center.IsOnEmergencyRun(id), _clock.ElapsedSeconds);
            node.ShowDamage(Commands.Center.Heat.Of(id));
            node.ShowWater(Commands.Center.Water.LitersIn(id), Commands.Center.Water.PumpOf(id) != PumpStage.Off);
            ShowLadder(id, node, delta);
        }

        foreach ((string id, PrivateCarNode node) in PrivateCars)
        {
            node.ShowPose(Commands.Traffic.PreviousPoseOf(id), Commands.Traffic.PoseOf(id), _clock.StepFraction);
            node.ShowMotion(Commands.Traffic.MotionOf(id), SimulationStep, isDark, delta);
        }

        Civil.Show(_clock.StepFraction, isDark, delta);
        foreach (string id in Commands.Center.Volunteers.UnitIds)
            Units[id].WearsCivilianClothes = Commands.Center.Volunteers.WearsCivilianClothes(id);

        ShowConditions(delta);
        _daylight.FitShadows(StrategyCamera.Distance);
        ShowTools();
        MoveGates(delta);
        ShowStationLife();
        UpdateObstacles();
    }

    /// <summary>Tageslicht, Regen, Laternen und Scheinwerfer nach Uhrzeit und Wetter.</summary>
    private void ShowConditions(double delta)
    {
        ControlCenter center = Commands.Center;
        _rain.Show(center.Weather, _view, _daylight.Night);
        if (_daylight.Show(center.Hour, center.Weather))
            _streetLamps.Show(_daylight.Night);

        bool isDark = _daylight.Night > NightForLights;
        foreach ((string id, VehicleNode node) in Vehicles)
            node.ShowLights(isDark && Commands.Traffic.IsMoving(id), isDark && center.MissionOf(id) == VehicleMission.OnScene);
        _sceneEquipment.Show(isDark, _clock.ElapsedSeconds, (float)delta);
        _incidentViews.ForEach(view => view.ShowFloodlight(_sceneEquipment.MastAt(view.Operations)));
        foreach ((string id, PrivateCarNode node) in PrivateCars)
            node.ShowHeadlights(isDark && Commands.Traffic.IsMoving(id));
    }

    private void ShowTools()
    {
        foreach ((string id, FirefighterNode node) in Units)
        {
            string squadId = node.Unit.SquadId;
            node.Carry(Commands.Center.Roster.ToolOf(id), _squadLeaders[squadId] != id, GearOf(id));
        }
    }

    /// <summary>Material, das jemand gerade vom Fahrzeug zum Verteiler, zum Hydranten oder vor das Haus trägt.</summary>
    private SetupGear? GearOf(string unitId)
    {
        CrewTask task = Commands.Center.All.Select(operations => operations.TaskOf(unitId)).FirstOrDefault(task => task != null);
        if (task is not { HasEquipment: true, Phase: CrewTaskPhase.Approaching })
            return null;

        return task.Kind switch
        {
            CrewTaskKind.LayAttackLines => SetupGear.HoseBasket,
            CrewTaskKind.PlaceDistributor when unitId == task.UnitIds[0] => SetupGear.Distributor,
            CrewTaskKind.ConnectHydrant when unitId == task.UnitIds[0] => SetupGear.Standpipe,
            _ => null
        };
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.Space:
                GetTree().Paused = !GetTree().Paused;
                break;
            case Key.Escape:
                MenuRequested?.Invoke();
                break;
            case Key.F1:
                HelpRequested?.Invoke();
                break;
        }
    }

    public override void _ExitTree()
    {
        Settings.Changed -= ApplySettings;
        GetWindow().SizeChanged -= ApplySettings;
    }

    /// <summary>Nur im Dienst mit Leitstelle hält sich das Personal in den Wachen auf.</summary>
    private void CreateStationInteriors()
    {
        if (Commands.Center.Life == null)
            return;

        foreach (StationSite site in Layout.Stations)
        {
            StationQuarters quarters = StationQuarters.Of(site, Layout);
            if (quarters == null || _interiors.Any(interior => interior.BuildingId == quarters.BuildingId) || !Commands.Center.Life.HasPeopleIn(quarters.BuildingId))
                continue;

            StationGates gates = _gates.Where(entry => entry.Site.HallId == quarters.BuildingId).Select(entry => entry.Gates).FirstOrDefault();
            var interior = StationInterior.Create(Layout.Buildings.Single(building => building.Id == quarters.BuildingId), City, gates);
            _interiors.Add(interior);
            AddChild(interior);
        }
    }

    private void ShowStationLife()
    {
        if (Commands.Center.Life is not { } life)
            return;

        foreach (StationInterior interior in _interiors)
            interior.Follow(StrategyCamera, Settings.ShowInterior);
        foreach ((string id, FirefighterNode node) in Units)
        {
            if (!life.IsInside(id))
            {
                node.GoOutside();
                continue;
            }

            Vector3 place = life.PreviousPlaceOf(id).ToWorld().Lerp(life.PlaceOf(id).ToWorld(), (float)_clock.StepFraction);
            bool isOpen = _interiors.Any(interior => interior.IsOpen && interior.BuildingId == life.BuildingOf(id));
            float heading = Mathf.Pi - Mathf.DegToRad((float)life.HeadingOf(id));
            (FigureActivity activity, float speed) = StationPose.Of(life, id);
            node.StayInside(place, heading, speed, activity, life.WearsGear(id), isOpen);
        }
    }

    private void ApplySettings()
    {
        AudioChannels.Apply(Settings);
        DisplaySettings.ApplyQuality(GetViewport(), Settings.Quality, GetWindow().Size.Y);
        _daylight.SetQuality(Settings.Quality);
    }

    private void CreateUnits()
    {
        var units = new Dictionary<string, FirefighterNode>();
        foreach (var crew in Deployment.Crew.GroupBy(member => StationCatalog.OfSquad(member.SquadId).Id))
        {
            List<Firefighter> members = crew.ToList();
            IReadOnlyList<MapPoint> places = Formation.Around(SiteOf(crew.Key).CrewStart, members.Count);
            for (int i = 0; i < members.Count; i++)
            {
                FirefighterNode node = FirefighterNode.Create(members[i], places[i].ToWorld());
                units.Add(members[i].Id, node);
                _squadLeaders.TryAdd(members[i].SquadId, members[i].Id);
                AddChild(node);
            }
        }

        Units = units;
    }

    private void CreateCommands()
    {
        var traffic = new RoadTraffic(Layout.Roads)
        {
            IsGateOpen = IsGateOpen,
            Ground = new OpenGround(Layout, CityDecoration.ObstaclesIn(City))
        };
        foreach (Vehicle vehicle in Deployment.Vehicles)
        {
            (StationSite home, string bay) = StationCatalog.OfVehicle(vehicle.Id).PlaceOf(vehicle, Layout);
            traffic.Add(vehicle, bay, home.BayHeading, home.HasHall);
        }

        Vehicles = traffic.Vehicles.ToDictionary(vehicle => vehicle.Id, VehicleNode.Create);
        foreach (VehicleNode node in Vehicles.Values)
            AddChild(node);

        var world = new CrewWorld(Units);
        var crewOrders = new OrderService(world);
        var crew = new CrewService(crewOrders, traffic, world, _feedback);
        crew.Changed += unitId => ShowTransfer(crew, unitId);
        var ladders = new LadderService(Layout, traffic, crew, _feedback);
        var selection = new UnitSelection(Units.Keys.Concat(Vehicles.Keys));
        var vehicleOrders = new OrderService(traffic);
        var center = new ControlCenter(Layout, Deployment, crewOrders, vehicleOrders, world, traffic, crew, ladders, _feedback);
        PrivateCars = traffic.PrivateCars.Select((car, i) => PrivateCarNode.Create(car.Id, i)).ToDictionary(node => node.Id);
        foreach (PrivateCarNode node in PrivateCars.Values)
            AddChild(node);
        foreach (IncidentOperations operations in center.All)
        {
            // Autos und andere Gegenstände gehören zur Stadt, damit Personen um sie herumgehen.
            _objects[operations] = SiteObject.CreateFor(operations.Incident);
            _objects[operations].ForEach(body => City.AddChild(body));
            if (!operations.Incident.Scenario.IsMedical)
                AddSurroundings(operations.Incident);
        }

        Commands = new TacticalCommands(selection, crewOrders, vehicleOrders, traffic, crew, ladders, center, _feedback);

        _sceneEquipment = new SceneEquipment(Commands, Vehicles, Layout, this);

        selection.Changed += () =>
        {
            foreach ((string id, FirefighterNode node) in Units)
                node.IsSelected = selection.Contains(id);
            foreach ((string id, VehicleNode node) in Vehicles)
                node.IsSelected = selection.Contains(id);
        };
    }

    private const int TreesAroundForestFire = 3;

    /// <summary>Bäume und geparkte Autos am Einsatzort können Feuer fangen. Die Häuser kennt die Logik schon.</summary>
    private void AddSurroundings(Incident incident)
    {
        // Im Wald stehen ringsum Bäume. Nur die nächsten fangen Feuer, sonst brennt der ganze Wald, bevor der erste Trupp Wasser hat.
        int free = incident.Scenario.Kind == IncidentKind.ForestFire ? TreesAroundForestFire : int.MaxValue;
        foreach (string field in new[] { "Ausstattung", "ParkendeAutos" })
        {
            foreach (ScatteredThing thing in ((ScatterField)City.FindChild(field, true, false)).Things
                .OrderBy(thing => thing.Place.Origin.DistanceSquaredTo(incident.Area.Center.ToWorld())))
            {
                bool isCar = thing.Model.StartsWith("Auto", StringComparison.Ordinal);
                if (!isCar && !CityDecoration.IsTree(thing.Model))
                    continue;

                MapPoint place = thing.Place.Origin.ToMap();
                var exposure = new Exposure($"{thing.Model} {place.X:0}/{place.Z:0}", isCar ? ExposureKind.Car : ExposureKind.Tree, new MapArea(place, WidthOfExposure, WidthOfExposure));
                if (free <= 0 || !incident.Surroundings.Add(incident.Area, exposure))
                    continue;
                _exposed.Add(exposure, thing);
                free--;
            }
        }
    }

    /// <summary>Zeigt an der Fahrzeugtür, was die Logik gerade entschieden hat.</summary>
    private void ShowTransfer(CrewService crew, string unitId)
    {
        string vehicleId = crew.VehicleOf(unitId);
        if (vehicleId != null)
        {
            _aboard[unitId] = vehicleId;
            Units[unitId].ShowBoarding(Vehicles[vehicleId]);
        }
        else if (_aboard.Remove(unitId, out vehicleId))
        {
            // Es steigt immer die ganze Besatzung aus, die verbleibende Zahl gibt die Reihenfolge vor.
            Units[unitId].ShowLeaving(Vehicles[vehicleId], _aboard.Values.Count(id => id == vehicleId));
        }
    }

    /// <summary>Schwenkt den Korb gleichmäßig von Fenster zu Fenster. Zum Löschen bleibt er vor der Wand stehen.</summary>
    private void ShowLadder(string id, VehicleNode node, double delta)
    {
        double progress = Commands.Ladders.ProgressOf(id);
        if (progress <= 0)
        {
            _baskets.Remove(id);
            node.ShowLadder(0, default);
            return;
        }

        Vector3 target = LadderAim.At(Layout, Commands.Ladders.TargetOf(id), FloorFor(id));
        if (LadderAttackOf(id) is { Cell: not null } && FloorOfPerson(id) == null)
        {
            Vector3 way = (node.GlobalPosition - target) with { Y = 0 };
            target += way.Normalized() * Mathf.Min(BasketBeforeWindow, way.Length() / 3) + Vector3.Up * BasketAboveSill;
        }

        if (progress >= 1 && _baskets.TryGetValue(id, out Vector3 before))
            target = before.MoveToward(target, (float)(IncidentOperations.BasketSpeed * delta));
        _baskets[id] = target;
        node.ShowLadder(progress, target);
    }

    private LadderAttack LadderAttackOf(string ladderId) =>
        Commands.Center.All.Select(operations => operations.LadderAttackOf(ladderId)).FirstOrDefault(attack => attack != null);

    private int? FloorFor(string ladderId) => FloorOfPerson(ladderId) ?? LadderAttackOf(ladderId)?.Cell?.Floor;

    /// <summary>Geschoss der Person, die über diese Leiter zu retten ist, null ohne eine.</summary>
    private int? FloorOfPerson(string ladderId) => Commands.Center.All
        .FirstOrDefault(operations => operations.LadderAtCasualty == ladderId || operations.RescueLadder == ladderId)?.Incident.Casualty.Cell.Floor;

    /// <summary>Jedes Tor öffnet, sobald sein Fahrzeug ausrücken soll oder heimkommt, und schließt danach wieder.</summary>
    private void MoveGates(double delta)
    {
        ControlCenter center = Commands.Center;
        bool alarmed = !center.HasCalls && center.Focused.Incident.Phase == IncidentPhase.Active;
        foreach ((StationSite site, StationGates gates) in _gates)
        {
            for (int bay = 0; site.HasHall && bay < site.Bays.Count; bay++)
            {
                MapPoint place = Layout.Roads.PositionOf(site.Bays[bay]);
                gates.SetOpen(bay, Vehicles.Keys.Any(id => Commands.Traffic.HomeOf(id).DistanceTo(place) < 1 && NeedsGate(id, alarmed)));
            }

            gates.Move(delta);
        }
    }

    private bool NeedsGate(string vehicleId, bool alarmed)
    {
        RoadTraffic traffic = Commands.Traffic;
        if (traffic.IsInHall(vehicleId))
            return alarmed || traffic.IsMoving(vehicleId) || Commands.Center.MissionOf(vehicleId) == VehicleMission.Turnout
                || Commands.Crew.IsBoarding(vehicleId);
        return traffic.IsMoving(vehicleId) && traffic.PoseOf(vehicleId).Position.DistanceTo(traffic.HomeOf(vehicleId)) < GateRange;
    }

    /// <summary>Frei ist der Weg aus der Halle, wenn das Tor offen ist und alle Türen geschlossen sind.</summary>
    private bool IsGateOpen(string vehicleId)
    {
        if (Vehicles[vehicleId].DoorOpening > 0)
            return false;

        foreach ((StationSite site, StationGates gates) in _gates)
        {
            for (int bay = 0; site.HasHall && bay < site.Bays.Count; bay++)
            {
                if (Layout.Roads.PositionOf(site.Bays[bay]).DistanceTo(Commands.Traffic.HomeOf(vehicleId)) < 1)
                    return gates.OpeningOf(bay) > 0.95f;
            }
        }

        return true;
    }

    private void CreateInterface()
    {
        var paths = new GroundPathView { Name = "Wege" };
        AddChild(paths);
        paths.Initialize(SelectedPaths, new Color(1f, 0.75f, 0.1f), 0.18f, markEnd: true);

        foreach ((IncidentOperations operations, List<SiteObject> objects) in _objects)
        {
            var incidentView = new IncidentView { Name = "Einsatz" };
            _incidentViews.Add(incidentView);
            AddChild(incidentView);
            incidentView.Initialize(Commands, operations, Units, Vehicles, Layout, City, objects, _exposed, Settings);
        }

        var inputLayer = new CanvasLayer { Layer = 0 };
        AddChild(inputLayer);
        var input = new UnitCommandInput { Name = "Eingabe" };
        inputLayer.AddChild(input);
        var menu = new ContextMenu { Name = "Menue" };
        inputLayer.AddChild(menu);
        input.Initialize(Units.Values.ToList(), Vehicles.Values.ToList(), Commands, StrategyCamera, Layout, menu);

        var map = new MiniMap { Name = "Karte" };
        map.Initialize(Layout, Commands, StrategyCamera, Units, CommandHud.MapWidth);
        var hud = new CommandHud { Name = "Anzeige" };
        AddChild(hud);
        hud.Initialize(StationCatalog.WithPartners.SelectMany(station => station.AllSquads).ToList(), Deployment.Crew, Commands, _feedback, Settings, map, () => MenuRequested?.Invoke());
        var bar = new ActionBar { Name = "Befehle" };
        AddChild(bar);
        bar.Initialize(Commands, hud.NameOf);

        var panel = new IncidentPanel { Name = "Lage" };
        AddChild(panel);
        panel.Initialize(Commands, StrategyCamera, Settings, () => Left?.Invoke());

        var interfaceSound = new InterfaceSound { Name = "Meldetoene" };
        AddChild(interfaceSound);
        if (Commands.Center.HasCalls)
        {
            var center = new ControlCenterPanel { Name = "Leitstelle" };
            AddChild(center);
            center.Initialize(Commands, StrategyCamera, hud.NameOf, interfaceSound);
        }

        Sound = new DistrictSound { Name = "Geraeusche" };
        AddChild(Sound);
        Sound.Initialize(Commands, _feedback, Vehicles, _gates.Select(gate => gate.Gates), StrategyCamera, interfaceSound);
    }

    private StationSite SiteOf(string stationId) => Layout.Stations.Single(site => site.Id == stationId);

    private IEnumerable<List<Vector3>> SelectedPaths()
    {
        foreach (string id in Commands.Selection.UnitIds)
        {
            yield return Units.TryGetValue(id, out FirefighterNode unit)
                ? unit.RemainingPath.Prepend(unit.GlobalPosition).ToList()
                : Commands.Traffic.RemainingPath(id).Select(p => p.ToWorld()).Prepend(Vehicles[id].GlobalPosition).ToList();
        }
    }

    /// <summary>Stehende Fahrzeuge versperren Personen den Weg, fahrende nicht.</summary>
    private void UpdateObstacles()
    {
        List<string> parked = Vehicles.Keys.Concat(PrivateCars.Keys).Where(id => !Commands.Traffic.IsMoving(id)).ToList();
        if (parked.SequenceEqual(_parkedVehicles))
            return;

        _parkedVehicles = parked;
        Walkable.SetObstacles(parked.Select(OutlineOf));
    }

    private Vector3[] OutlineOf(string vehicleId)
    {
        VehicleType type = Commands.Traffic.VehicleOf(vehicleId).Type;
        VehiclePose pose = Commands.Traffic.PoseOf(vehicleId);
        double front = type.Length / 2;
        double side = type.Width / 2;
        return new[]
        {
            pose.Local(front, -side).ToWorld(), pose.Local(front, side).ToWorld(),
            pose.Local(-front, side).ToWorld(), pose.Local(-front, -side).ToWorld()
        };
    }
}
