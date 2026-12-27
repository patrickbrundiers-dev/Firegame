using System;
using System.Linq;
using FireCommand.Application.CameraControl;
using FireCommand.Domain.World;
using FireCommand.Game.Navigation;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game;

/// <summary>
/// Testszene für Phase 1: Stadtgebiet, Kamera und eine Testfigur.
/// Rechtsklick schickt die Figur los, die Leertaste pausiert.
/// </summary>
public partial class DistrictScene : Node3D
{
    private const string ScreenshotArgument = "--screenshot=";

    private StrategyCameraController _view;
    private PersonWalker _walker;
    private Label _status;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        CityLayout layout = StarterDistrict.Create();

        Node3D city = GreyboxCityBuilder.Build(layout);
        AddChild(city);
        WalkableArea.Bake(city);
        AddLight();

        MapPoint start = layout.Roads.PositionOf(layout.Station.RoadNodeId);
        var camera = new StrategyCamera(layout.Width, layout.Depth, 15, 160);
        camera.LookAt(start);
        camera.Zoom(6);
        _view = new StrategyCameraController { Name = "Kamera" };
        AddChild(_view);
        _view.Initialize(camera);

        _walker = CreateFigure(start.ToWorld());
        AddChild(_walker);

        _status = new Label { Position = new Vector2(20, 16) };
        _status.AddThemeFontSizeOverride("font_size", 22);
        _status.AddThemeConstantOverride("outline_size", 6);
        _status.AddThemeColorOverride("font_outline_color", Colors.Black);
        var overlay = new CanvasLayer();
        overlay.AddChild(_status);
        AddChild(overlay);

        GD.Print("Testszene bereit");

        string screenshot = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(ScreenshotArgument, StringComparison.Ordinal));
        if (screenshot != null)
            TakeScreenshot(screenshot[ScreenshotArgument.Length..], camera, layout);
    }

    public override void _Process(double delta)
    {
        string pause = GetTree().Paused ? "PAUSE" : "läuft";
        _status.Text =
            $"FIRE COMMAND – Testszene Phase 1 ({pause}, {Engine.GetFramesPerSecond():0} Bilder/s)\n" +
            $"Testfigur: {Describe(_walker.State)}\n" +
            "Rechtsklick: gehen | Mausrad: Zoom | Mittlere Taste: drehen\n" +
            "Bildschirmrand oder WASD: verschieben | Leertaste: Pause";
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space })
            GetTree().Paused = !GetTree().Paused;

        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } click
            && GroundPointAt(click.Position) is { } target)
        {
            _walker.MoveTo(target);
        }
    }

    private Vector3? GroundPointAt(Vector2 screenPosition)
    {
        Vector3 from = _view.ProjectRayOrigin(screenPosition);
        Vector3 to = from + _view.ProjectRayNormal(screenPosition) * _view.Far;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to));
        return hit.Count > 0 ? hit["position"].AsVector3() : null;
    }

    private static PersonWalker CreateFigure(Vector3 position)
    {
        var figure = new PersonWalker
        {
            Name = "Testfigur",
            Position = position,
            ProcessMode = ProcessModeEnum.Pausable
        };
        figure.AddChild(new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = 0.3f, Height = 1.8f },
            Position = Vector3.Up * 0.9f,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.90f, 0.70f, 0.05f) }
        });
        return figure;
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

    /// <summary>
    /// Für Berichte: Aufruf mit "-- --screenshot=Pfad.png". Schickt die Figur zum ersten Einsatzort,
    /// speichert Bilder von Stadt, Wache und Figur und beendet das Spiel.
    /// </summary>
    private async void TakeScreenshot(string path, StrategyCamera camera, CityLayout layout)
    {
        await WalkableArea.WaitUntilReady(this);

        MapPoint site = layout.Roads.PositionOf(layout.IncidentSites[0].RoadNodeId);
        _walker.MoveTo(site.ToWorld());

        camera.LookAt(new MapPoint(0, 0));
        camera.Zoom(-100);
        await SaveFrame(path.Replace(".png", "-stadt.png"), 10);

        camera.LookAt(new MapPoint(-80, -14));
        camera.Rotate(-35);
        camera.Zoom(10);
        await SaveFrame(path.Replace(".png", "-wache.png"), 60);

        camera.Rotate(75);
        camera.LookAt(site);
        camera.Zoom(2);
        // Während des Fußwegs nicht zeichnen, das spart ohne Grafikkarte viel Zeit.
        RenderingServer.RenderLoopEnabled = false;
        while (_walker.State == WalkState.Moving)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        RenderingServer.RenderLoopEnabled = true;
        await SaveFrame(path.Replace(".png", "-einsatzort.png"), 5);
        GetTree().Quit();
    }

    private async System.Threading.Tasks.Task SaveFrame(string path, int framesToWait)
    {
        for (int i = 0; i < framesToWait; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Error error = GetViewport().GetTexture().GetImage().SavePng(path);
        if (error != Error.Ok)
            GD.PushError($"Bild nicht gespeichert: {path} ({error})");
    }

    private static string Describe(WalkState state) => state switch
    {
        WalkState.Moving => "unterwegs",
        WalkState.Arrived => "Ziel erreicht",
        WalkState.Unreachable => "Ziel nicht erreichbar",
        _ => "wartet"
    };
}
