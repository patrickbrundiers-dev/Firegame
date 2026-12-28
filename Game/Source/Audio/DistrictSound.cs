using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.CameraControl;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using FireCommand.Game.Vehicles;
using Godot;

namespace FireCommand.Game.Audio;

/// <summary>Geräusche eines Einsatzes: Fahrzeuge, Feuer, Wasser, Tore und Meldungen. Verändert die Simulation nie.</summary>
public partial class DistrictSound : Node3D
{
    /// <summary>Gehört wird näher am Geschehen, als die Kamera steht, sonst wäre beim Herauszoomen alles still.</summary>
    private const float ListenerShare = 0.4f;
    private const float IdlePitch = 0.75f;
    private const float PitchPerSpeed = 0.065f;

    private readonly Dictionary<string, VehicleSound> _vehicles = new();
    private readonly Dictionary<string, string> _aboard = new();
    private readonly List<(StationGates Gates, AudioStreamPlayer3D Player)> _gates = new();
    private readonly AudioListener3D _listener = new() { Name = "Ohr" };
    private readonly AudioStreamPlayer _city = Sound.CreateLoop("stadt", AudioChannels.Ambience);
    private readonly AudioStreamPlayer3D _fire = Sound.CreateAt("feuer", AudioChannels.Effects, loops: true);
    private readonly AudioStreamPlayer3D _water = Sound.CreateAt("wasser", AudioChannels.Effects, loops: true, volumeDb: -6);
    private readonly AudioStreamPlayer3D _tools = Sound.CreateAt("rettungsgeraet", AudioChannels.Effects, loops: true, volumeDb: -4);

    private TacticalCommands _commands;
    private CommandFeedback _feedback;
    private StrategyCamera _camera;
    private InterfaceSound _interface;

    public void Initialize(
        TacticalCommands commands, CommandFeedback feedback, IReadOnlyDictionary<string, VehicleNode> vehicles,
        IEnumerable<StationGates> gates, StrategyCamera camera, InterfaceSound interfaceSound)
    {
        _commands = commands;
        _feedback = feedback;
        _camera = camera;
        _interface = interfaceSound;
        ProcessMode = ProcessModeEnum.Pausable;

        foreach ((string id, VehicleNode node) in vehicles)
            _vehicles.Add(id, new VehicleSound(node));
        foreach (StationGates gate in gates)
        {
            AudioStreamPlayer3D player = Sound.CreateAt("tor", AudioChannels.Effects, loops: true, volumeDb: -4);
            gate.AddChild(player);
            _gates.Add((gate, player));
        }

        AddChild(_listener);
        _listener.MakeCurrent();
        AddChild(_city);
        _city.Play();
        foreach (AudioStreamPlayer3D player in new[] { _fire, _water, _tools })
            AddChild(player);

        _commands.Center.Notified += OnNotified;
        _commands.Crew.Changed += OnCrewChanged;
        _commands.Selection.Changed += OnSelectionChanged;
        _feedback.Refused += OnRefused;
    }

    /// <summary>Hörbar ist der Einsatzort, der der Kamera am nächsten liegt.</summary>
    private IncidentOperations Nearest => _commands.Center.Reported
        .Where(operations => operations.Incident.Phase == IncidentPhase.Active)
        .MinBy(operations => operations.Incident.Entrance.DistanceTo(_camera.Focus)) ?? _commands.Operations;

    /// <summary>Fahrzeug, das gerade mit Martinhorn fährt, sonst null.</summary>
    public string SirenVehicle { get; private set; }

    public bool IsFireAudible => _fire.Playing;

    public bool IsWaterAudible => _water.Playing;

    public override void _ExitTree()
    {
        _commands.Center.Notified -= OnNotified;
        _commands.Crew.Changed -= OnCrewChanged;
        _commands.Selection.Changed -= OnSelectionChanged;
        _feedback.Refused -= OnRefused;
        foreach (AudioStreamPlayer3D player in new[] { _fire, _water, _tools }.Concat(_gates.Select(gate => gate.Player)))
            player.Stop();
        _city.Stop();
        foreach (VehicleSound vehicle in _vehicles.Values)
            vehicle.Stop();
    }

    public override void _Process(double delta)
    {
        Camera3D view = GetViewport().GetCamera3D();
        if (view != null)
            _listener.GlobalTransform = new Transform3D(view.GlobalBasis, _camera.Focus.ToWorld().Lerp(view.GlobalPosition, ListenerShare));

        // Mehrere Martinhörner gleichzeitig wären nur Lärm, das vorderste genügt.
        SirenVehicle = _vehicles.Keys.Where(_commands.Center.IsOnEmergencyRun)
            .MinBy(id => _commands.Traffic.PoseOf(id).Position.DistanceTo(_camera.Focus));
        foreach ((string id, VehicleSound vehicle) in _vehicles)
        {
            bool running = _commands.Crew.CrewOf(id).Count > 0 || _commands.Traffic.IsMoving(id) || _commands.Operations.Water.HasHoses(id);
            double speed = _commands.Traffic.PreviousPoseOf(id).Position.DistanceTo(_commands.Traffic.PoseOf(id).Position) / DistrictScene.SimulationStep;
            vehicle.Update(running, IdlePitch + (float)speed * PitchPerSpeed, SirenVehicle == id, (float)delta);
        }

        foreach ((StationGates gate, AudioStreamPlayer3D player) in _gates)
            Sound.Keep(player, gate.IsMoving);

        IncidentOperations nearest = Nearest;
        foreach (AudioStreamPlayer3D player in new[] { _fire, _water, _tools })
            player.Position = nearest.Incident.Area.Center.ToWorld(3);
        double heat = nearest.Incident.Phase == IncidentPhase.Waiting ? 0 : nearest.Incident.Fire.Cells.Where(cell => cell.State == FireCellState.Burning).Sum(cell => cell.Intensity);
        Sound.Keep(_fire, heat > 0);
        _fire.VolumeDb = Mathf.LinearToDb(Mathf.Clamp(0.25f + (float)heat * 0.35f, 0, 1.3f));
        Sound.Keep(_water, nearest.Tasks.Any(task => task.IsSpraying) || nearest.Monitors.Any(monitor => monitor.IsSpraying) || nearest.LadderAttacks.Any(attack => attack.IsSpraying));
        Sound.Keep(_tools, nearest.Tasks.Any(task => task.Kind is CrewTaskKind.FreeTrapped or CrewTaskKind.OpenGate && task.Phase == CrewTaskPhase.Working));
    }

    private void OnNotified(IncidentOperations operations, IncidentNotice notice, string id) => _interface.Play(notice switch
    {
        // Notrufe klingeln erst in der Leitstelle, der Gong folgt mit der Alarmierung.
        IncidentNotice.Alarm => _commands.Center.HasCalls ? "notruf" : "alarm",
        IncidentNotice.PersonRescued or IncidentNotice.FireOut or IncidentNotice.EmbersOut or IncidentNotice.PatientLoaded => "erfolg",
        IncidentNotice.PersonLost or IncidentNotice.PatientDied => "verlust",
        IncidentNotice.CollapseImminent or IncidentNotice.RoofCollapsed or IncidentNotice.VehicleTooClose or IncidentNotice.DoctorNeeded or IncidentNotice.FuelIgnited or IncidentNotice.Rekindled or IncidentNotice.Flashover or IncidentNotice.SmokeIgnited or IncidentNotice.TankEmpty or IncidentNotice.TankLow or IncidentNotice.RetreatNoWater or IncidentNotice.GateFlashUnprotected or IncidentNotice.FirefighterHurt or IncidentNotice.RetreatHeat or IncidentNotice.RetreatLowAir
            or IncidentNotice.AirCheckLate or IncidentNotice.SafetySquadMissing or IncidentNotice.SecondSquadMissing or IncidentNotice.LadderNeedsPump or IncidentNotice.RescueWithoutLine or IncidentNotice.RetreatOrdered or IncidentNotice.PersonTooWeak or IncidentNotice.FanFeedsFire => "warnung",
        _ => "funk"
    });

    private void OnCrewChanged(string unitId)
    {
        string vehicleId = _commands.Crew.VehicleOf(unitId);
        if (vehicleId != null)
            _aboard[unitId] = vehicleId;
        else
            _aboard.Remove(unitId, out vehicleId);
        _vehicles[vehicleId].SlamDoor();
    }

    private void OnSelectionChanged() => _interface.Play("klick");

    private void OnRefused(string id, RefusalReason reason) => _interface.Play("abgelehnt");
}
