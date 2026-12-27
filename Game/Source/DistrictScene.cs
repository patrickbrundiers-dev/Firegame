using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.CameraControl;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Core;
using FireCommand.Domain.Units;
using FireCommand.Domain.World;
using FireCommand.Game.Navigation;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game;

/// <summary>Setzt die spielbare Testszene zusammen: Stadtgebiet, Kamera, Einsatzkräfte und Anzeige.</summary>
public partial class DistrictScene : Node3D
{
    private const double SimulationStep = 0.1;
    private const int MaxStepsPerFrame = 10;

    private readonly SimulationClock _clock = new(SimulationStep, MaxStepsPerFrame);

    public CityLayout Layout { get; private set; }
    public Node3D City { get; private set; }
    public NavigationRegion3D Walkable { get; set; }
    public StrategyCamera StrategyCamera { get; private set; }
    public UnitSelection Selection { get; private set; }
    public OrderService Orders { get; private set; }
    public IReadOnlyDictionary<string, FirefighterNode> Units { get; private set; }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Layout = StarterDistrict.Create();
        City = GreyboxCityBuilder.Build(Layout);
        AddChild(City);
        Walkable = WalkableArea.Bake(City);
        AddLight();

        MapPoint start = Layout.Roads.PositionOf(Layout.Station.RoadNodeId);
        StrategyCamera = new StrategyCamera(Layout.Width, Layout.Depth, 15, 160);
        StrategyCamera.LookAt(start);
        StrategyCamera.Zoom(14);
        var view = new StrategyCameraController { Name = "Kamera" };
        AddChild(view);
        view.Initialize(StrategyCamera);

        CreateUnits(start);
        CreateInterface();
        GD.Print("Testszene bereit");

        if (ScreenshotTour.RequestedPath() is { } path)
            AddChild(new ScreenshotTour(this, path));
    }

    public override void _Process(double delta)
    {
        _clock.IsPaused = GetTree().Paused;
        _clock.Advance(delta, _ => Orders.Tick(SimulationStep));
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space })
            GetTree().Paused = !GetTree().Paused;
    }

    private void CreateUnits(MapPoint start)
    {
        IReadOnlyList<Firefighter> members = StarterCrew.Members;
        IReadOnlyList<MapPoint> places = Formation.Around(start, members.Count);
        var units = new Dictionary<string, FirefighterNode>();
        for (int i = 0; i < members.Count; i++)
        {
            FirefighterNode node = FirefighterNode.Create(members[i], places[i].ToWorld());
            units.Add(members[i].Id, node);
            AddChild(node);
        }

        Units = units;
        Orders = new OrderService(new UnitNavigator(units));
        Selection = new UnitSelection(units.Keys);
        Selection.Changed += () =>
        {
            foreach ((string id, FirefighterNode node) in units)
                node.IsSelected = Selection.Contains(id);
        };
    }

    private void CreateInterface()
    {
        List<FirefighterNode> nodes = Units.Values.ToList();
        var paths = new OrderPathView { Name = "Wege" };
        AddChild(paths);
        paths.Initialize(nodes, Selection);

        var inputLayer = new CanvasLayer { Layer = 0 };
        AddChild(inputLayer);
        var input = new UnitCommandInput { Name = "Eingabe" };
        inputLayer.AddChild(input);
        input.Initialize(nodes, Selection, Orders, StrategyCamera);

        var hud = new CommandHud { Name = "Anzeige" };
        AddChild(hud);
        hud.Initialize(StarterCrew.Squads, StarterCrew.Members, Selection, Orders);
    }

    private void AddLight()
    {
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-48, -50, 0),
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 350,
            LightColor = new Color(1, 0.95f, 0.87f),
            LightEnergy = 1.3f
        });
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.45f, 0.58f, 0.70f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.70f, 0.80f, 1),
                AmbientLightEnergy = 0.35f
            }
        });
    }
}
