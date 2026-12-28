using System.Globalization;
using System.Linq;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.World;
using FireCommand.Game.Settings;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>Kontrollbilder und Messwerte der Stadt. Aufruf mit -- --bild=Pfad --blick=x,z,Abstand,Drehung[;...], wahlweise --grafik=Low und --hour=22.</summary>
public partial class CityPreview : Node3D
{
    private const int FramesPerView = 3;

    private DistrictScene _district;
    private double[][] _views;
    private string _path;
    private int _frame;
    private ulong _started;

    public override void _Ready()
    {
        string Value(string name) => OS.GetCmdlineUserArgs().First(a => a.StartsWith(name)).Split('=')[1];
        _path = Value("--bild");
        _views = Value("--blick").Split(';').Select(v => v.Split(',').Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToArray();
        _district = GD.Load<PackedScene>("res://Scenes/DistrictTest.tscn").Instantiate<DistrictScene>();
        string quality = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--grafik="))?.Split('=')[1];
        if (quality != null)
            _district.Settings.Quality = System.Enum.Parse<GraphicsQuality>(quality);
        string hour = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--hour="))?.Split('=')[1];
        if (hour != null)
        {
            Deployment starter = _district.Deployment;
            _district.Deployment = new Deployment(starter.Crew, starter.Vehicles, starter.Seed, starter.Calls,
                new ShiftConditions(hour.ToFloat(), WeatherKind.Clear, 0, CityEvent.None, 1));
        }

        AddChild(_district);
        // Nur die Stadt ist gefragt: ohne Spielablauf entsteht jedes Bild deutlich schneller.
        ProcessMode = ProcessModeEnum.Always;
        _district.ProcessMode = ProcessModeEnum.Pausable;
        _district.GetNode("Kamera").ProcessMode = ProcessModeEnum.Always;
        GetTree().Paused = true;
        foreach (CanvasLayer layer in _district.GetChildren().OfType<CanvasLayer>())
            layer.Visible = false;
    }

    public override void _Process(double delta)
    {
        int view = _frame / FramesPerView;
        double[] place = _views[view];
        _district.StrategyCamera.LookAt(new MapPoint(place[0], place[1]));
        _district.StrategyCamera.Zoom(-100);
        _district.StrategyCamera.Zoom(System.Math.Log(place[2] / 160) / System.Math.Log(0.9));
        _district.StrategyCamera.Rotate(place[3] - _district.StrategyCamera.YawDegrees);
        if (_frame % FramesPerView == 1)
            _started = Time.GetTicksUsec();
        if (++_frame % FramesPerView != 0)
            return;

        double milliseconds = (Time.GetTicksUsec() - _started) / 1000.0 / (FramesPerView - 1);
        ulong Count(RenderingServer.RenderingInfo info) => RenderingServer.GetRenderingInfo(info);
        GD.Print($"Bild {view}: {Count(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} Zeichenaufrufe, "
            + $"{Count(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)} Dreiecke, {milliseconds:0} ms je Bild, Logik {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.0} ms, {Count(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576} MB Grafikspeicher");
        GetViewport().GetTexture().GetImage().SavePng($"{_path}{view}.png");
        if (view == _views.Length - 1)
            OS.Kill(OS.GetProcessId()); // Das Abräumen der ganzen Stadt dauert sonst länger als die Aufnahme.
    }
}
