using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.CameraControl;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Übersichtskarte mit Einheiten und Einsatzort. Ein Klick oder Ziehen verschiebt die Kamera dorthin.</summary>
public partial class MiniMap : Control
{
    private const double SecondsPerRefresh = 0.1;

    private static readonly Color Ground = new(0.20f, 0.27f, 0.19f, 0.96f);
    private static readonly Color Road = new(0.47f, 0.49f, 0.52f);
    private static readonly Color BuildingColor = new(0.72f, 0.70f, 0.66f);
    private static readonly Color StationColor = new(0.82f, 0.22f, 0.17f);
    private static readonly Color ClinicColor = new(0.20f, 0.68f, 0.70f);
    private static readonly Color PoliceColor = new(0.24f, 0.45f, 0.95f);
    private static readonly Color VehicleColor = new(1f, 0.32f, 0.24f);
    private static readonly Color MedicalColor = new(0.96f, 0.96f, 1f);
    private static readonly Color CrewColor = new(1f, 0.93f, 0.42f);
    private static readonly Color HydrantColor = new(0.35f, 0.62f, 1f);
    private static readonly Color SelectedColor = new(0.30f, 1f, 0.40f);

    private CityLayout _layout;
    private TacticalCommands _commands;
    private StrategyCamera _camera;
    private IReadOnlyDictionary<string, FirefighterNode> _units;
    private double _seconds;
    private double _sinceRefresh;

    public void Initialize(
        CityLayout layout, TacticalCommands commands, StrategyCamera camera, IReadOnlyDictionary<string, FirefighterNode> units, float width)
    {
        _layout = layout;
        _commands = commands;
        _camera = camera;
        _units = units;
        ProcessMode = ProcessModeEnum.Always;
        ClipContents = true;
        CustomMinimumSize = new Vector2(width, width * (float)(layout.Area.Depth / layout.Area.Width));
    }

    /// <summary>Punkt auf der Karte für einen Ort in der Stadt.</summary>
    public Vector2 PlaceOf(MapPoint point) => new(
        (float)((point.X - _layout.Area.West) / _layout.Area.Width) * Size.X,
        (float)((_layout.Area.North - point.Z) / _layout.Area.Depth) * Size.Y);

    public override void _Process(double delta)
    {
        _seconds += delta;
        _sinceRefresh += delta;
        if (_sinceRefresh < SecondsPerRefresh)
            return;

        _sinceRefresh = 0;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent input)
    {
        Vector2? place = input switch
        {
            InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click => click.Position,
            InputEventMouseMotion motion when (motion.ButtonMask & MouseButtonMask.Left) != 0 => motion.Position,
            _ => null
        };
        if (place is not { } at)
            return;

        _camera.LookAt(new MapPoint(
            _layout.Area.West + at.X / Size.X * _layout.Area.Width,
            _layout.Area.North - at.Y / Size.Y * _layout.Area.Depth));
        AcceptEvent();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Ground);
        float scale = Size.X / (float)_layout.Area.Width;
        foreach (GroundArea ground in _layout.Grounds)
        {
            var size = new Vector2((float)ground.Area.Width, (float)ground.Area.Depth) * scale;
            DrawRect(new Rect2(PlaceOf(ground.Area.Center) - size / 2, size), ground.Kind switch
            {
                GroundKind.River or GroundKind.Pond => new Color(0.16f, 0.32f, 0.42f),
                GroundKind.Park or GroundKind.SportsField => new Color(0.20f, 0.36f, 0.17f),
                GroundKind.Forest => new Color(0.13f, 0.25f, 0.12f),
                GroundKind.Field => new Color(0.37f, 0.33f, 0.19f),
                GroundKind.Railway => new Color(0.30f, 0.25f, 0.22f),
                _ => new Color(0.36f, 0.35f, 0.32f)
            });
        }

        foreach (RoadSegment road in _layout.Roads.Segments)
        {
            double width = road.IsDriveway ? _layout.DrivewayWidth : _layout.RoadWidth;
            DrawLine(PlaceOf(_layout.Roads.PositionOf(road.FromId)), PlaceOf(_layout.Roads.PositionOf(road.ToId)), Road, (float)width * scale);
        }

        foreach (Building building in _layout.Buildings)
        {
            var size = new Vector2((float)building.Width, (float)building.Depth) * scale;
            DrawRect(new Rect2(PlaceOf(building.Center) - size / 2, size), building.Kind switch
            {
                BuildingKind.FireStation or BuildingKind.VolunteerStation => StationColor,
                BuildingKind.Clinic => ClinicColor,
                BuildingKind.Police => PoliceColor,
                _ => BuildingColor
            });
        }

        foreach (Hydrant hydrant in _layout.Hydrants)
            DrawCircle(PlaceOf(hydrant.Position), 1.6f, HydrantColor);

        DrawView();
        foreach (IncidentOperations operations in _commands.Center.Reported)
            DrawIncident(operations);
        foreach ((string id, FirefighterNode unit) in _units)
        {
            if (unit.Visible || unit.IsIndoors)
                DrawMarker(PlaceOf(unit.GlobalPosition.ToMap()), 2.2f, id, CrewColor);
        }

        foreach (var vehicle in _commands.Traffic.Vehicles)
            DrawMarker(PlaceOf(_commands.Traffic.PoseOf(vehicle.Id).Position), 4f, vehicle.Id, vehicle.Type.IsMedical ? MedicalColor : vehicle.Type.IsPolice ? PoliceColor : VehicleColor);
    }

    private void DrawMarker(Vector2 place, float radius, string id, Color color)
    {
        DrawCircle(place, radius + 1.3f, _commands.Selection.Contains(id) ? SelectedColor : Colors.Black);
        DrawCircle(place, radius, color);
    }

    /// <summary>Orange pulsierend, ein noch nicht angenommener Notruf blinkt rot.</summary>
    private void DrawIncident(IncidentOperations operations)
    {
        Incident incident = operations.Incident;
        if (incident.Phase != IncidentPhase.Active)
            return;

        float pulse = 0.5f + 0.5f * Mathf.Sin((float)_seconds * 5);
        Vector2 place = PlaceOf(incident.Area.Center);
        Color color = _commands.Center.IsAnswered(operations) ? new Color(1, 0.55f, 0.12f) : new Color(1, 0.12f, 0.1f);
        DrawCircle(place, 5 + pulse * 5, new Color(color, 0.35f));
        DrawArc(place, 5 + pulse * 5, 0, Mathf.Tau, 24, color, operations == _commands.Operations ? 2.5f : 1.2f, true);
    }

    /// <summary>Ungefährer Bildausschnitt der Kamera.</summary>
    private void DrawView()
    {
        double yaw = _camera.YawDegrees * System.Math.PI / 180;
        MapPoint At(double right, double forward) => new(
            _camera.Focus.X + right * System.Math.Cos(yaw) + forward * System.Math.Sin(yaw),
            _camera.Focus.Z - right * System.Math.Sin(yaw) + forward * System.Math.Cos(yaw));
        double size = _camera.Distance;
        Vector2[] corners = new[] { At(-0.72, -0.52), At(0.72, -0.52), At(1.45, 1.05), At(-1.45, 1.05), At(-0.72, -0.52) }
            .Select(corner => PlaceOf(new MapPoint(
                _camera.Focus.X + (corner.X - _camera.Focus.X) * size, _camera.Focus.Z + (corner.Z - _camera.Focus.Z) * size)))
            .ToArray();
        DrawPolyline(corners, new Color(1, 1, 1, 0.75f), 1.2f, true);
    }
}
