using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.World;
using FireCommand.Game.Settings;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>
/// Misst, was ein ganzer Dienst je Bild kostet. Aufruf mit -- --sekunden=60, wahlweise --grafik=Low, --hour=22 und
/// --blick=x,z,Abstand,Drehung. Ohne Bildschirm (--headless --fixed-fps 60) bleibt nur die Rechenzeit der Spiellogik übrig,
/// mit Bildschirm kommen Zeichenaufrufe und Dreiecke dazu. Die Bildrate hängt vom Rechner ab, die Zählwerte nicht.
/// </summary>
public partial class PerformancePreview : Node
{
    private const int SecondsPerLine = 10;

    private readonly Stopwatch _watch = new();
    private readonly List<double> _milliseconds = new();
    private DistrictScene _district;
    private double _seconds;
    private double _length;
    private long _allocated;
    private Rid _viewport;

    private ControlCenter Center => _district.Commands.Center;

    public override void _Ready()
    {
        _length = (Value("--sekunden") ?? "60").ToFloat();
        _district = GD.Load<PackedScene>("res://Scenes/DistrictTest.tscn").Instantiate<DistrictScene>();
        _district.Settings.Quality = Enum.Parse<GraphicsQuality>(Value("--grafik") ?? nameof(GraphicsQuality.High));
        Deployment shift = FireDepartment.CreateNew(1).CreateDeployment();
        ShiftConditions conditions = new((Value("--hour") ?? "14").ToFloat(), WeatherKind.Clear, 0, CityEvent.None, 1);
        IncidentScenario fire = IncidentCatalog.All.Single(scenario => scenario.Id == "incident.apartments-01");
        _district.Deployment = new Deployment(shift.Crew, shift.Vehicles, 1, new[] { new PlannedCall(SecondsPerLine, fire) }, conditions);
        AddChild(_district);
        if (Value("--blick") is { } view)
        {
            double[] place = view.Split(',').Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray();
            _district.StrategyCamera.LookAt(new MapPoint(place[0], place[1]));
            _district.StrategyCamera.Zoom(-100);
            _district.StrategyCamera.Zoom(Math.Log(place[2] / 160) / Math.Log(0.9));
            _district.StrategyCamera.Rotate(place[3] - _district.StrategyCamera.YawDegrees);
        }

        _viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewport, true);
        GD.Print($"{shift.Crew.Count} Personen, {shift.Vehicles.Count} Fahrzeuge");
    }

    public override void _Process(double delta)
    {
        if (_watch.IsRunning)
            _milliseconds.Add(_watch.Elapsed.TotalMilliseconds);
        _watch.Restart();
        AnswerCalls();
        double before = _seconds;
        _seconds += delta;
        if ((int)(before / SecondsPerLine) != (int)(_seconds / SecondsPerLine))
            Report();
        if (_seconds >= _length)
            OS.Kill(OS.GetProcessId()); // Das Abräumen der ganzen Stadt dauert sonst länger als die Messung.
    }

    private void AnswerCalls()
    {
        foreach (IncidentOperations operations in Center.Reported.Where(o => o.Incident.Phase == IncidentPhase.Active && !Center.IsAnswered(o)).ToList())
        {
            Center.Answer(operations);
            Center.Dispatch(Center.FreeVehicles.Where(vehicle => Center.MembersOf(vehicle.Id).Any()).Select(vehicle => vehicle.Id).ToList(), operations);
        }
    }

    private void Report()
    {
        _milliseconds.Sort();
        long allocated = GC.GetTotalAllocatedBytes();
        string line = $"{_seconds,4:0} s: Mittel {_milliseconds.Average():0.0} ms, 95 % {_milliseconds[_milliseconds.Count * 95 / 100]:0.0} ms, längstes {_milliseconds[^1]:0.0} ms, "
            + $"{(allocated - _allocated) / 1024 / _milliseconds.Count} KB je Bild";
        int Count(RenderingServer.ViewportRenderInfoType type, RenderingServer.ViewportRenderInfo info) => RenderingServer.ViewportGetRenderInfo(_viewport, type, info);
        if (DisplayServer.GetName() != "headless")
        {
            line += $" | Bild {Count(RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.DrawCallsInFrame)} Aufrufe "
                + $"{Count(RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame) / 1000} T Dreiecke, "
                + $"Schatten {Count(RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.DrawCallsInFrame)} Aufrufe "
                + $"{Count(RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame) / 1000} T Dreiecke, "
                + $"Zeichnen Prozessor {RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport):0.0} ms, Grafik {RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport):0} ms, "
                + $"{RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576} MB";
        }

        GD.Print(line);
        _allocated = allocated;
        _milliseconds.Clear();
    }

    private static string Value(string name) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(name + "="))?.Split('=')[1];
}
