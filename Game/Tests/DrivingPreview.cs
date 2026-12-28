using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.World;
using FireCommand.Game.Settings;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>
/// Filmt eine Alarmfahrt aus der Verfolgung, ein Bild je Schritt. Aufruf mit --fixed-fps 20 und -- --folge=vehicle.hlf-01 --ab=20 --dauer=10
/// --bild=Ordner, wahlweise --einsatz=Kennung, --abstand=Meter, --drehung=Grad gegen die Fahrtrichtung, --ort=x,z für eine feste Kamera, --hour=22
/// und --grafik=Medium. Ohne --bild meldet es jede Sekunde, wo das Fahrzeug ist und wer ihm Platz macht.
/// </summary>
public partial class DrivingPreview : Node
{
    private DistrictScene _district;
    private string _followed;
    private string _folder;
    private double _seconds;
    private double _from;
    private double _until;
    private double _yaw;
    private double _turn;
    private MapPoint? _place;
    private int _frame;

    private ControlCenter Center => _district.Commands.Center;

    public override void _Ready()
    {
        _followed = Value("--folge") ?? "vehicle.hlf-01";
        _folder = Value("--bild");
        _from = Number("--ab", 0);
        _until = _from + Number("--dauer", 60);
        _turn = Number("--drehung", 25);
        _district = GD.Load<PackedScene>("res://Scenes/DistrictTest.tscn").Instantiate<DistrictScene>();
        _district.Settings.Quality = System.Enum.Parse<GraphicsQuality>(Value("--grafik") ?? nameof(GraphicsQuality.Medium));
        Deployment shift = FireDepartment.CreateNew(1).CreateDeployment();
        IncidentScenario call = IncidentCatalog.All.Concat(IncidentCatalog.Technical).First(scenario => scenario.Id == (Value("--einsatz") ?? "incident.apartments-01"));
        _district.Deployment = new Deployment(shift.Crew, shift.Vehicles, 1, new[] { new PlannedCall(2, call) },
            new ShiftConditions(Number("--hour", 14), WeatherKind.Clear, 0, CityEvent.None, 1));
        AddChild(_district);
        foreach (CanvasLayer layer in _district.FindChildren("*", nameof(CanvasLayer), true, false).Cast<CanvasLayer>())
            layer.Visible = false;
        _district.StrategyCamera.Zoom(-100);
        _district.StrategyCamera.Zoom(Mathf.Log(Number("--abstand", 30) / 160) / Mathf.Log(0.9));
        if (Value("--ort") is { } place)
        {
            double[] at = place.Split(',').Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray();
            _place = new MapPoint(at[0], at[1]);
        }

        RenderingServer.RenderLoopEnabled = false;
        ProcessPriority = 1;
    }

    public override void _Process(double delta)
    {
        foreach (IncidentOperations operations in Center.Reported.Where(o => o.Incident.Phase == IncidentPhase.Active && !Center.IsAnswered(o)).ToList())
        {
            Center.Answer(operations);
            Center.Dispatch(Center.FreeVehicles.Where(vehicle => Center.MembersOf(vehicle.Id).Any()).Select(vehicle => vehicle.Id).ToList(), operations);
        }

        double before = _seconds;
        _seconds += delta;
        RoadTraffic traffic = _district.Commands.Traffic;
        VehiclePose pose = traffic.PoseOf(_followed);
        double wanted = _place == null ? pose.HeadingDegrees + _turn : _turn;
        double off = (wanted - _yaw + 540) % 360 - 180;
        _yaw = _frame == 0 && _seconds < _from ? wanted : _yaw + off * System.Math.Min(1, delta * 0.8);
        _district.StrategyCamera.Rotate(_yaw - _district.StrategyCamera.YawDegrees);
        Node3D node = _district.Vehicles[_followed];
        MapPoint middle = new(node.Position.X, -node.Position.Z);
        _district.StrategyCamera.LookAt(_place ?? middle);
        if (_folder == null && (int)before != (int)_seconds)
            Report(traffic, pose);
        if (_seconds >= _until)
            OS.Kill(OS.GetProcessId());
        if (_folder == null || _seconds < _from)
            return;

        // Das vorige Bild ist jetzt fertig gezeichnet. Erst ab hier wird überhaupt gezeichnet.
        if (RenderingServer.RenderLoopEnabled)
            GetViewport().GetTexture().GetImage().SaveJpg($"{_folder}/{_frame++:0000}.jpg", 0.92f);
        RenderingServer.RenderLoopEnabled = true;
    }

    private void Report(RoadTraffic traffic, VehiclePose pose)
    {
        CivilTraffic civil = _district.Civil.Traffic;
        IEnumerable<string> near = Enumerable.Range(0, civil.Count).Where(i => civil.PoseOf(i).Position.DistanceTo(pose.Position) < 50)
            .Select(i => $"{i}:{civil.PoseOf(i).Position.X:0}/{civil.PoseOf(i).Position.Z:0}{(civil.IsMakingWay(i) ? " macht Platz" : "")}{(civil.IsQueuing(i) ? " Stau" : "")}");
        GD.Print($"{_seconds:0} s, Wachampeln {string.Join("/", _district.Civil.StationSignals.Select(signal => signal.Phase))}, bewegt {traffic.IsMoving(_followed)}, {pose.Position.X:0}/{pose.Position.Z:0} {pose.HeadingDegrees:0}° {traffic.MotionOf(_followed).Speed:0.0} m/s | {string.Join(", ", near)}");
    }

    private static string Value(string name) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(name + "="))?.Split('=')[1];

    private static float Number(string name, float otherwise) => Value(name)?.ToFloat() ?? otherwise;
}
