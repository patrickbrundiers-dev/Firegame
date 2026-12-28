using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using FireCommand.Game.Settings;
using FireCommand.Game.Units;
using FireCommand.Game.Vehicles;
using FireCommand.Game.Navigation;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Stellt an einem Einsatzort Feuer, Rauch, Schäden, Patient, Schläuche und Wasserstrahlen dar. Verändert die Simulation nie.</summary>
public partial class IncidentView : Node3D
{
    /// <summary>Wasserwerfer auf dem Dach hinter dem Fahrerhaus.</summary>
    private static readonly Vector3 MonitorPlace = new(0, 3.3f, -1.5f);
    private const float ObjectHeight = 1.2f;

    private const float LightOfMast = 2.2f;
    private OmniLight3D _floodlight;
    private readonly Dictionary<FireCell, CellEffects> _cells = new();
    private readonly Dictionary<string, (CpuParticles3D Jet, CpuParticles3D Spray)> _jets = new();
    private readonly Dictionary<string, Label3D> _squadLabels = new();
    private readonly Node3D _casualty = new() { Visible = false };
    private readonly Dictionary<Patient, PatientFigure> _otherPatients = new();
    private readonly Dictionary<Exposure, ExposureView> _exposures = new();
    private readonly Label3D _casualtyLabel = ParticleFactory.CreateLabel("Person", new Color(1f, 0.9f, 0.3f));

    /// <summary>Lage der getragenen Person vor der Einsatzkraft: Kopf nach links, Gesicht nach oben.</summary>
    internal static readonly Transform3D InArms = new(new Basis(Vector3.Back, Vector3.Right, Vector3.Up), new Vector3(-0.95f, 1.12f, 0.36f));

    private const double SecondsToCarry = 5;
    private const float WalkingSpeed = 1.3f;

    /// <summary>So weit reichen die Beine einer Person am Fenster unter die Fensterbank.</summary>
    private const float HeightBelowSill = 0.88f;
    /// <summary>Lage am Boden oder auf der Trage: Kopf nach vorn, Gesicht nach oben.</summary>
    private static readonly Basis OnBack = new(Vector3.Left, Vector3.Forward, Vector3.Up);

    private const float LyingHeight = 0.13f;
    private const float StretcherDistance = 1.55f;
    private static readonly Vector3 BesidePatient = new(0.95f, 0, 0.7f);

    /// <summary>Beim Aufrichten steht schon jemand im Korb, beim Abstützen noch nicht.</summary>
    private const double ProgressWithCrew = 0.25;
    private const float HoseAboveLadder = 0.45f;
    private Vector3 _gatePlace;
    private readonly Dictionary<string, FigureModel> _basketCrews = new();
    private readonly Dictionary<string, PumpOperator> _pumpOperators = new();
    private CpuParticles3D _grinding;
    private CpuParticles3D _flash;

    private const float PumpHeight = 0.72f;
    private const float LongestReach = 2.2f;
    private const float DistributorPump = 0.55f;
    private const float HydrantPump = 0.95f;
    private const float HydrantOutletHeight = 0.74f;
    private const float HydrantOutletReach = 0.23f;

    /// <summary>Welcher Trupp an welchem Abgang des Verteilers hängt.</summary>
    private readonly Dictionary<string, int> _outlets = new();
    private readonly Node3D _figure = new() { Visible = false };
    private FigureModel _civilian;
    private MeshInstance3D _opening;
    private bool _isAtWindow;
    private FirefighterNode _carrier;
    private double _carrySeconds;
    private readonly Node3D _stretcher = Stretcher.Create();
    private readonly Node3D _distributor = Manifold.Create();
    private EntranceDoor _door;
    private readonly HoseView _hoses = new() { Name = "Schlaeuche" };
    private readonly HashSet<string> _busy = new();
    private readonly Blower _blower = Blower.Create();
    private WindowRescueView _windowRescue;
    private InteriorView _interior;
    private GameSettings _settings;
    private MeshInstance3D _shell;
    private RoofHoles _roofHoles;
    private Building _building;
    private const double DamageWithoutPower = 0.15;
    private const double DamageWithSoot = 0.1;
    private const float MostSoot = 0.6f;

    private bool _showsCollapse;
    private Mesh _darkened;
    private ShaderMaterial _soot;

    private TacticalCommands _commands;
    private IReadOnlyDictionary<string, FirefighterNode> _units;
    private IReadOnlyDictionary<string, VehicleNode> _vehicles;
    private IReadOnlyList<SiteObject> _objects;
    private FacadePlan _plan;
    private List<string> _onWater = new();

    private IncidentOperations _operations;

    public IncidentOperations Operations => _operations;

    private Incident Incident => _operations.Incident;

    public void Initialize(
        TacticalCommands commands, IncidentOperations operations, IReadOnlyDictionary<string, FirefighterNode> units,
        IReadOnlyDictionary<string, VehicleNode> vehicles, CityLayout layout, Node3D city, IReadOnlyList<SiteObject> objects,
        IReadOnlyDictionary<Exposure, ScatteredThing> scattered, GameSettings settings)
    {
        _settings = settings;
        _commands = commands;
        _operations = operations;
        _units = units;
        _vehicles = vehicles;
        _objects = objects;
        if (Incident.Scenario.HasInterior)
        {
            _building = layout.Buildings.Single(b => b.Id == Incident.Site.BuildingId);
            _plan = FacadePlan.Of(layout, _building);
            Node body = city.FindChildren("*", nameof(StaticBody3D), true, false)
                .First(node => node.HasMeta("id") && node.GetMeta("id").AsString() == _building.Id);
            _shell = (MeshInstance3D)body.FindChild("Huelle", true, false);
            _interior = InteriorView.Create(commands, operations, _building, _plan, _shell);
            AddChild(_interior);
            _roofHoles = new RoofHoles(Incident, _shell);
            _door = EntranceDoor.Create(_building);
            AddChild(_door);
        }

        ProcessMode = ProcessModeEnum.Pausable;

        foreach (FireCell cell in Incident.Scenario.HasInterior || Incident.Scenario.HasObjects ? Incident.Fire.Cells : Enumerable.Empty<FireCell>())
        {
            CellEffects effects = Incident.Scenario.HasInterior
                ? CellEffects.Create(FacadesOf(cell), _plan)
                : Incident.Scenario.HasGates
                ? CellEffects.CreateGarage(new Transform3D(Basis.Identity, Incident.SouthSideOf(cell).ToWorld()), Garage.Opening)
                : CellEffects.CreateOpen(_objects[cell.Column].FirePlaces.Select(_objects[cell.Column].ToGlobal).ToArray());
            _cells.Add(cell, effects);
            AddChild(effects);
        }

        AddFloodlight();
        AddCasualty();
        if (Incident.HasWitness)
            AddChild(Witness.Create(Incident, layout));
        AddChild(SiteProps.Create(Incident, _building));
        foreach (Exposure exposure in Incident.Surroundings.All)
        {
            var view = new ExposureView(exposure, scattered.GetValueOrDefault(exposure), city, Incident.Area.Center);
            _exposures.Add(exposure, view);
            AddChild(view);
        }

        MapPoint[] parkedCars = ((ScatterField)city.FindChild("ParkendeAutos", true, false)).Things.Select(thing => thing.Place.Origin.ToMap()).ToArray();
        AddChild(Onlookers.Create(Incident, layout, parkedCars));
        AddChild(_hoses);
        AddChild(_distributor);
        AddChild(_blower);
        if (Incident.Scenario.HasGates)
        {
            AddChild(_grinding = ParticleFactory.CreateGrindingSparks());
            AddChild(_flash = ParticleFactory.CreateFlash());
        }

        if (Incident.Scenario.HasInterior)
            AddChild(_windowRescue = WindowRescueView.Create());
        _operations.Notified += OnNotified;
    }

    /// <summary>Licht vom Mast eines Löschfahrzeugs. Es kommt von dort, wo der Mast steht.</summary>
    /// <param name="mast">null, solange an diesem Einsatzort kein Mast leuchtet.</param>
    public void ShowFloodlight(LightMast mast)
    {
        _floodlight.Visible = mast != null;
        if (mast == null)
            return;

        _floodlight.GlobalPosition = mast.Head + Vector3.Up * 0.4f;
        _floodlight.LightEnergy = LightOfMast * mast.Light;
    }

    private void AddFloodlight()
    {
        _floodlight = new OmniLight3D
        {
            LightColor = new Color(0.95f, 0.97f, 1f),
            // Ohne Schatten bleibt der Vorplatz hell, auch wenn das Löschfahrzeug um die Ecke steht. Auf Grafik im Prozessor spart das viel.
            OmniRange = 60,
            OmniAttenuation = 0.65f,
            Visible = false
        };
        AddChild(_floodlight);
    }

    public override void _ExitTree() => _operations.Notified -= OnNotified;

    public override void _Process(double delta)
    {
        Vector3 drift = ParticleFactory.DriftOf(RainView.WindOf(_commands.Center.Weather));
        foreach ((FireCell cell, CellEffects effects) in _cells)
        {
            effects.Drift = drift;
            effects.Show(cell);
            // Über dem Schnitt gibt es keine Fenster, aus denen Flammen schlagen könnten.
            effects.Visible = _interior?.OpenFloor == null || cell.Floor < _interior.OpenFloor;
        }

        _roofHoles?.Show();
        for (int i = 0; i < _objects.Count; i++)
        {
            _objects[i].ShowDamage(Incident.Fire.CellAt(0, i));
            if (Incident.TechnicalRescue is { } rescue && Incident.Casualty.Cell.Column == i)
                _objects[i].ShowRescue(rescue);
            // Vor dem Notruf ist auf der Straße noch nichts passiert.
            _objects[i].Visible = !Incident.Scenario.AppearsWithCall || Incident.Phase != IncidentPhase.Waiting;
        }

        if (Incident.Fire.HasCollapsed && !_showsCollapse)
            ShowCollapse();
        if (_shell != null && _darkened != _shell.Mesh && (_showsCollapse || Incident.Fire.Damage > DamageWithoutPower))
            TurnOffLights();
        if (_shell != null && Incident.Fire.Damage > DamageWithSoot)
        {
            _soot ??= SootOverlay.CoverWalls(_shell);
            SootOverlay.SetStrength(_soot, Mathf.Min(MostSoot, (float)(Incident.Fire.Damage - DamageWithSoot)));
        }

        Casualty person = Incident.Casualty;
        if (person?.State is CasualtyState.BeingRescued or CasualtyState.Lost)
            _casualty.Visible = false;
        bool isInCollection = Incident.Patients.Count > 1 && MainPatient?.State == PatientState.OnScene;
        _casualtyLabel.Visible = person?.State == CasualtyState.Located || isInCollection;
        if (isInCollection)
            PatientFigure.Mark(_casualtyLabel, MainPatient);
        ShowAtWindow(person);
        CrewTask atWindow = _operations.Tasks.FirstOrDefault(task => task.IsWindowRescue);
        _windowRescue?.Show(atWindow, atWindow == null ? default : SouthWindowOf(atWindow.Cell), _plan, _units, Incident.Phase == IncidentPhase.Closed);

        // Die Haustür bleibt offen, solange ein Trupp oder eine Leitung hindurch muss.
        if (_door != null)
            _door.Visible = _interior.OpenFloor != 0 && !Incident.Fire.HasCollapsed && _operations.Tasks.Any(task => task.IsInside);

        _distributor.Visible = _operations.Distributor != null;
        if (_operations.Distributor is { } distributor)
            _distributor.GlobalTransform = PlaceOf(distributor);
        ShowBasketCrews((float)delta);
        _hoses.Show(MainLines().Concat(AttackLines()).Concat(BasketLines()));

        ShowJets();
        ShowActivities();
        ShowPumpOperators((float)delta);
        ShowGrinding();
        ShowBlower();
        // An einer offenen Fassade könnte keine Leiter lehnen.
        _interior?.Show(_settings.ShowInterior && !IsAtWindowNow, (float)delta);
        ShowCasualty((float)delta);
        ShowOtherPatients((float)delta);
        ShowSquadsInside();
    }

    /// <summary>Funken an der Scheibe, solange ein Trupp das Tor aufschneidet.</summary>
    private void ShowGrinding()
    {
        if (_grinding == null)
            return;

        CrewTask cutting = _operations.Tasks.FirstOrDefault(task => task.Kind == CrewTaskKind.OpenGate && task.Phase == CrewTaskPhase.Working);
        _grinding.Emitting = cutting != null;
        if (cutting != null)
            _grinding.GlobalPosition = _gatePlace = SouthSideOf(cutting.Cell) with { Y = 1.05f };
    }

    /// <summary>Je Löschfahrzeug steht der Maschinist am Pumpenstand, solange die Pumpe gebraucht wird.</summary>
    private void ShowPumpOperators(float delta)
    {
        foreach ((string id, VehicleNode vehicle) in _vehicles.Where(entry => entry.Value.Vehicle.Type.TankLiters > 0))
        {
            bool isHere = !_commands.Center.HasCalls || _commands.Center.AssignmentOf(id) == _operations;
            bool isNeeded = isHere && _operations.Water.PumpOf(id) != PumpStage.Off;
            if (!_pumpOperators.TryGetValue(id, out PumpOperator known))
            {
                if (!isNeeded)
                    continue;
                AddChild(known = PumpOperator.Create());
                _pumpOperators.Add(id, known);
            }

            known.Show(vehicle, isNeeded, isHere && !_commands.Traffic.IsMoving(id), delta);
        }
    }

    private void OnNotified(IncidentNotice notice, string id)
    {
        if (notice is IncidentNotice.GateFlash or IncidentNotice.GateFlashUnprotected && _flash != null)
        {
            _flash.GlobalPosition = _gatePlace;
            _flash.Restart();
            _flash.Emitting = true;
        }

        if (notice == IncidentNotice.PersonLocated)
        {
            // Bis eine Leiter da ist, liegt die Person im Raum. Von außen zeigt nur die Beschriftung den Ort.
            FireCell cell = Incident.Casualty.Cell;
            _casualty.Position = Incident.Scenario.HasInterior
                ? SouthSideOf(cell) + Vector3.Down
                : _objects[cell.Column].GlobalPosition;
            _casualty.Visible = true;
        }
        else if (notice == IncidentNotice.PersonRescued)
        {
            if (_vehicles.TryGetValue(id, out VehicleNode ladder))
            {
                _figure.Transform = Transform3D.Identity;
                _casualty.Position = ladder.GlobalPosition + ladder.GlobalBasis.X * 3;
            }
            else if (_windowRescue?.Landing is { } landing)
            {
                _figure.Transform = Transform3D.Identity;
                _casualty.Position = landing;
            }
            else
            {
                _carrier = _units.Values.First(unit => unit.Unit.SquadId == id);
                _carrySeconds = SecondsToCarry;
            }

            _figure.Visible = true;
            _casualty.Visible = true;
        }
    }

    /// <summary>Die Person wartet am Fenster, fährt im Korb mit oder wird ins Freie getragen und dort abgesetzt.</summary>
    private void ShowCasualty(float delta)
    {
        CasualtyState? state = Incident.Casualty?.State;
        FigureActivity activity = state == CasualtyState.Rescued ? FigureActivity.Sit : _isAtWindow ? FigureActivity.Wave : FigureActivity.Idle;
        float speed = 0;
        string ladderId = _operations.RescueLadder;
        if (ladderId != null)
        {
            _casualty.Position = Vector3.Zero;
            _figure.GlobalTransform = _vehicles[ladderId].BasketPlace;
            _figure.Visible = true;
            _casualty.Visible = true;
        }
        else if (_windowRescue?.Person is { } place)
        {
            _casualty.Position = Vector3.Zero;
            _figure.GlobalTransform = place;
            _figure.Visible = true;
            _casualty.Visible = true;
            activity = _windowRescue.IsJumping ? FigureActivity.BeCarried : FigureActivity.Climb;
        }
        else if (_carrier != null)
        {
            _carrySeconds -= delta;
            if (_carrySeconds > 0 && _carrier.Visible)
            {
                _casualty.Position = Vector3.Zero;
                _figure.GlobalTransform = _carrier.FigureTransform * InArms;
                activity = FigureActivity.BeCarried;
            }
            else
            {
                _casualty.Position = _carrier.GlobalPosition + _carrier.FigureTransform.Basis.Z * 1.1f;
                _figure.Transform = Transform3D.Identity;
                _carrier = null;
                activity = FigureActivity.Sit;
            }
        }

        else if (Incident.Casualty is { IsTrapped: true, State: CasualtyState.Located } trapped && _objects[trapped.Cell.Column].OpenSeat is { } seat)
        {
            // Ohne Dach sieht man die Person im Wagen sitzen.
            _figure.GlobalTransform = seat;
            _figure.Visible = true;
            activity = FigureActivity.Sit;
        }
        else if (MainPatient is { } patient)
        {
            (activity, speed) = ShowPatient(patient, delta);
        }

        if (_figure.Visible)
            _civilian.Animate(activity, speed, delta);
    }

    /// <summary>Person, für die die Figur der vermissten oder eingeklemmten Person steht. Beim Notfall ist es die erste.</summary>
    private Patient MainPatient => Incident.Casualty != null ? Incident.PatientOfCasualty : Incident.Patients.FirstOrDefault(patient => patient.UnitId == null);

    /// <summary>Weitere Verletzte liegen oder sitzen in der Verletztenablage.</summary>
    private void ShowOtherPatients(float delta)
    {
        Patient main = MainPatient;
        foreach (Patient patient in Incident.Patients)
        {
            if (patient != main && !_otherPatients.ContainsKey(patient))
            {
                var figure = new PatientFigure(patient, patient.UnitId == null
                    ? FigureModel.CreateCivilian(_otherPatients.Count + 2)
                    : FigureModel.CreateFirefighter(_units[patient.UnitId].Unit.HasBreathingApparatus, 0));
                AddChild(figure);
                _otherPatients.Add(patient, figure);
            }
        }

        foreach ((Patient patient, PatientFigure figure) in _otherPatients)
        {
            // Statt der Einsatzkraft ist ab jetzt die verletzte Person zu sehen.
            if (patient.UnitId != null)
                _units[patient.UnitId].Visible = false;
            if (patient.CarriedBy != null)
            {
                figure.ShowInArms(_units[patient.CarriedBy].FigureTransform * InArms, delta);
                continue;
            }

            CrewTask bearers = _operations.Tasks.FirstOrDefault(task => task.Kind == CrewTaskKind.LoadPatient && task.Patient == patient && task.HasEquipment);
            figure.Show(Incident.PlaceOf(patient).ToWorld(), bearers, bearers == null ? default : _units[bearers.UnitIds[0]].FigureTransform, delta);
        }
    }

    /// <summary>Wer kann, geht selbst zum Behandlungsplatz, sonst liegt die Person dort. Danach geht es auf der Trage weiter.</summary>
    private (FigureActivity Activity, float Speed) ShowPatient(Patient patient, float delta)
    {
        CrewTask carrying = _operations.Tasks.FirstOrDefault(task => task.Kind == CrewTaskKind.LoadPatient && task.Patient == patient && task.HasEquipment);
        _stretcher.Visible = carrying != null && patient.State == PatientState.OnScene;
        _casualty.Visible = _figure.Visible = patient.State == PatientState.OnScene;
        if (_stretcher.Visible)
        {
            Transform3D bearer = _units[carrying.UnitIds[0]].FigureTransform;
            _stretcher.GlobalTransform = bearer.TranslatedLocal(new Vector3(0, 0, StretcherDistance));
        }

        if (_stretcher.Visible && !carrying.CarriesStretcher)
        {
            // Zum Umlagern steht die Trage neben der Person.
            if (carrying.Phase == CrewTaskPhase.Working)
                _stretcher.GlobalTransform = new Transform3D(new Basis(Vector3.Up, 0.7f), Incident.PlaceOf(patient).ToWorld() + new Basis(Vector3.Up, 0.7f) * BesidePatient);
        }
        else if (_stretcher.Visible)
        {
            _casualty.Position = Vector3.Zero;
            _figure.GlobalTransform = _stretcher.GlobalTransform
                * new Transform3D(new Basis(Vector3.Up, Mathf.Pi) * OnBack, new Vector3(0, Stretcher.Height + LyingHeight, -0.85f));
            return (FigureActivity.Lie, 0);
        }

        Vector3 place = Incident.PlaceOf(patient).ToWorld();
        Vector3 way = place - _casualty.Position;
        if (Incident.Casualty != null && !patient.IsSevere && way.Length() > 0.3f)
        {
            _casualty.Position += way.Normalized() * Mathf.Min(way.Length(), WalkingSpeed * delta);
            _figure.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(way.X, way.Z)), Vector3.Zero);
            return (FigureActivity.Idle, WalkingSpeed);
        }

        _casualty.Position = place;
        _figure.Transform = patient.IsSevere
            ? new Transform3D(new Basis(Vector3.Up, 0.7f) * OnBack, Vector3.Up * LyingHeight)
            : Transform3D.Identity;
        return (patient.IsSevere ? FigureActivity.Lie : FigureActivity.Sit, 0);
    }

    /// <summary>Ein stark brennendes Haus hat keinen Strom mehr, alle Fenster ohne Feuer werden dunkel.</summary>
    private void TurnOffLights()
    {
        _darkened = _shell.Mesh;
        for (int i = 0; i < _darkened.GetSurfaceCount(); i++)
        {
            if (_darkened.SurfaceGetMaterial(i) == CityMaterials.Glass)
                _shell.SetSurfaceOverrideMaterial(i, CityMaterials.DarkGlass);
        }
    }

    /// <summary>Ersetzt das Dach durch verkohlte Reste und lässt eine Staubwolke aufsteigen.</summary>
    private void ShowCollapse()
    {
        _showsCollapse = true;
        if (_shell.FindChild(BuildingBuilder.Roof, false, false) is Node3D roof)
            roof.Visible = false;
        _shell.AddChild(RoofWreck.Create(_building));
        for (int i = 0; i < 6; i++)
        {
            CpuParticles3D dust = ParticleFactory.CreateSmoke();
            dust.Color = new Color(0.42f, 0.38f, 0.34f, 0.8f);
            dust.OneShot = true;
            dust.Explosiveness = 0.85f;
            dust.ScaleAmountMax = 4.5f;
            dust.Position = Incident.Area.Center.ToWorld((float)_building.Height) + Vector3.Right * (i - 2.5f) * (float)Incident.Area.Width / 6;
            AddChild(dust);
            dust.Emitting = true;
        }
    }

    /// <summary>Erst wenn die Drehleiter bis zu ihr reicht, steht die Person an dem Fenster, vor dem der Korb wartet.</summary>
    private void ShowAtWindow(Casualty person)
    {
        if (!Incident.Scenario.HasInterior || person == null || person.State == CasualtyState.Rescued)
        {
            _opening.Visible = false;
            _civilian.HideBelow(null);
            return;
        }

        string ladder = _operations.RescueLadder == null && _interior.OpenFloor == null ? _operations.LadderAtCasualty : null;
        _isAtWindow = person.State == CasualtyState.Located && (ladder != null || IsAtWindowNow);
        _opening.Visible = _isAtWindow || IsAtWindowNow;
        if (_operations.RescueLadder == null)
            _figure.Visible = _isAtWindow;
        if (!_opening.Visible)
        {
            _civilian.HideBelow(null);
            return;
        }

        Transform3D window = IsAtWindowNow ? SouthWindowOf(person.Cell) : NearestWindowOf(person.Cell, _vehicles[ladder].BasketPlace.Origin);
        float sill = window.Origin.Y - _plan.WindowSize.Y / 2;
        _opening.GlobalTransform = window.TranslatedLocal(new Vector3(0, 0, 0.06f));
        if (!_isAtWindow)
        {
            _civilian.HideBelow(null);
            return;
        }

        _civilian.HideBelow(sill + 0.04f);
        _figure.GlobalTransform = window.TranslatedLocal(new Vector3(0, -_plan.WindowSize.Y / 2 - HeightBelowSill, 0.12f));
    }

    /// <summary>Lehnt gerade eine Leiter am Fenster oder liegt das Sprungpolster darunter?</summary>
    private bool IsAtWindowNow => _operations.Tasks.Any(task => task.RescueStage != WindowRescueStage.None && task.Phase == CrewTaskPhase.Working);

    /// <summary>Fenster auf der Südseite, an dem tragbare Leitern und Sprungpolster stehen.</summary>
    private Transform3D SouthWindowOf(FireCell cell)
    {
        Vector3 south = SouthSideOf(cell);
        return NearestWindowOf(cell, south + new Vector3(-_plan.Spacing, 0, 1));
    }

    /// <summary>Mitte des Fensters einer Einheit, das einem Punkt am nächsten liegt. +Z zeigt nach draußen.</summary>
    private Transform3D NearestWindowOf(FireCell cell, Vector3 from) => FacadesOf(cell)
        .SelectMany(facade => new[] { -0.5f, 0.5f }.Select(side => facade.TranslatedLocal(new Vector3(side * _plan.Spacing, 0, 0)).RotatedLocal(Vector3.Up, Mathf.Pi)))
        .MinBy(window => window.Origin.DistanceSquaredTo(from));

    private void ShowJets()
    {
        var active = new HashSet<string>();
        foreach (CrewTask task in _operations.Tasks)
        {
            if (task.Kind is not (CrewTaskKind.AttackOutside or CrewTaskKind.Shield) || !task.IsSpraying)
                continue;

            active.Add(task.SquadId);
            FirefighterNode carrier = _units[task.UnitIds[0]];
            AimJet(task.SquadId, carrier.NozzleTip, task.Exposure == null ? WindowFor(task.Cell, carrier.GlobalPosition) : _exposures[task.Exposure].Target);
        }

        foreach (WaterMonitor monitor in _operations.Monitors.Where(monitor => monitor.IsSpraying))
        {
            active.Add(monitor.VehicleId);
            Vector3 nozzle = _vehicles[monitor.VehicleId].ToGlobal(MonitorPlace);
            AimJet(monitor.VehicleId, nozzle, WindowFor(monitor.Cell, nozzle));
        }

        foreach (LadderAttack attack in _operations.LadderAttacks.Where(attack => attack.IsSpraying))
        {
            active.Add(attack.VehicleId);
            Vector3 nozzle = _basketCrews[attack.VehicleId].NozzleEnds.Tip;
            AimJet(attack.VehicleId, nozzle, NearestWindowOf(attack.Cell, nozzle).Origin);
        }

        foreach ((string squadId, (CpuParticles3D jet, CpuParticles3D spray)) in _jets)
            jet.Emitting = spray.Emitting = active.Contains(squadId);
    }

    /// <param name="source">Trupp oder Fahrzeug, von dem der Strahl kommt.</param>
    private void AimJet(string source, Vector3 from, Vector3 target)
    {
        if (!_jets.TryGetValue(source, out (CpuParticles3D Jet, CpuParticles3D Spray) water))
        {
            water = (ParticleFactory.CreateJet(), ParticleFactory.CreateSpray());
            _jets.Add(source, water);
            AddChild(water.Jet);
            AddChild(water.Spray);
        }

        ParticleFactory.Aim(water.Jet, from, target);
        water.Spray.GlobalPosition = target + Vector3.Back * 0.4f;
    }

    /// <summary>Wer den Korb besetzt, zeigt sich dort mit dem Strahlrohr. Für die Spiellogik sitzt die Besatzung im Fahrzeug.</summary>
    private void ShowBasketCrews(float delta)
    {
        foreach (string id in _operations.LadderAttacks.Select(attack => attack.VehicleId).Where(id => !_basketCrews.ContainsKey(id)))
        {
            FigureModel created = FigureModel.CreateFirefighter(withApparatus: true, phase: 0);
            AddChild(created);
            _basketCrews.Add(id, created);
        }

        foreach ((string vehicleId, FigureModel figure) in _basketCrews)
        {
            LadderAttack attack = _operations.LadderAttackOf(vehicleId);
            figure.Visible = attack?.Cell != null && _operations.RescueLadder != vehicleId && _commands.Ladders.ProgressOf(vehicleId) > ProgressWithCrew;
            if (!figure.Visible)
                continue;

            Transform3D basket = _vehicles[vehicleId].BasketPlace;
            Vector3 way = NearestWindowOf(attack.Cell, basket.Origin).Origin - basket.Origin;
            figure.GlobalTransform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(way.X, way.Z)), basket.Origin);
            figure.HoldsNozzle = attack.PumpId != null;
            figure.Animate(attack.IsSpraying ? FigureActivity.Spray : FigureActivity.Idle, 0, delta);
        }
    }

    /// <summary>Leitung vom Löschfahrzeug zum Drehkranz und über die Leiter bis in den Korb.</summary>
    private IEnumerable<HoseLine> BasketLines()
    {
        foreach (LadderAttack attack in _operations.LadderAttacks.Where(attack => attack.PumpId != null && attack.Cell != null))
        {
            VehicleNode ladder = _vehicles[attack.VehicleId];
            HosePort foot = PumpOf(attack.VehicleId, _vehicles[attack.PumpId].GlobalPosition, HydrantPump);
            HoseLine line = Lay($"korb/{attack.VehicleId}", PumpOf(attack.PumpId, foot.Position, HydrantPump), foot, isMain: false, _operations.Water.HasPressure(attack.PumpId));
            Vector3 onLadder = Vector3.Up * HoseAboveLadder;
            HosePath.Extend(line.Points, ladder.LadderFoot + onLadder, ladder.BasketPlace.Origin + onLadder, _basketCrews[attack.VehicleId].NozzleEnds.Rear);
            yield return line;
        }
    }

    private void ShowActivities()
    {
        List<string> before = _busy.ToList();
        _busy.Clear();
        foreach (CrewTask task in _operations.Tasks.Where(task => task.Phase is CrewTaskPhase.Working or CrewTaskPhase.Equipping && !task.IsInside))
        {
            (FigureActivity first, FigureActivity second, Vector3 focus) = ActivityOf(task);
            for (int i = 0; i < task.UnitIds.Count; i++)
            {
                _busy.Add(task.UnitIds[i]);
                _units[task.UnitIds[i]].ShowActivity(i == 0 ? first : second, focus);
            }
        }

        if (_carrier != null && _busy.Add(_carrier.Unit.Id))
            _carrier.ShowActivity(FigureActivity.Carry, _carrier.GlobalPosition * 2 - Incident.Area.Center.ToWorld());

        foreach (string bearer in Incident.Patients.Where(patient => patient.CarriedBy != null).Select(patient => patient.CarriedBy))
        {
            _busy.Add(bearer);
            _units[bearer].ShowActivity(FigureActivity.Carry, null);
        }

        // Andere Einsatzorte zeigen ihre Kräfte selbst.
        foreach (string id in before.Where(id => !_busy.Contains(id)))
            _units[id].ShowActivity(FigureActivity.Idle, null);
        ShowCrewOnWater();
    }

    /// <summary>Wer im Boot sitzt oder taucht, steht nicht zugleich am Ufer. Boot und Taucher zeigt <see cref="SiteProps"/>.</summary>
    private void ShowCrewOnWater()
    {
        List<string> away = _operations.Tasks.Where(task => task.Kind == CrewTaskKind.Work && task.Phase == CrewTaskPhase.Working)
            .Take(1).SelectMany(task => task.UnitIds).Take(SiteProps.CrewOnWater(Incident)).ToList();
        foreach (string id in _onWater.Except(away))
            _units[id].IsOnWater = false;
        foreach (string id in away)
            _units[id].IsOnWater = true;
        _onWater = away;
    }

    private (FigureActivity First, FigureActivity Second, Vector3 Focus) ActivityOf(CrewTask task) => task.Kind switch
    {
        _ when task.Phase == CrewTaskPhase.Equipping && task.IsFetching => (FigureActivity.TakeOut, FigureActivity.TakeOut, FocusWhileEquipping(task)),
        // Am Fahrzeug nimmt einer das Gerät aus dem Fach, der andere kuppelt die Leitung an oder nimmt ebenfalls Schläuche auf.
        CrewTaskKind.ConnectHydrant or CrewTaskKind.PlaceDistributor or CrewTaskKind.LayMainLine when task.Phase == CrewTaskPhase.Equipping =>
            (FigureActivity.TakeOut, FigureActivity.Kneel, FocusWhileEquipping(task)),
        CrewTaskKind.LayAttackLines when task.Phase == CrewTaskPhase.Equipping => (FigureActivity.TakeOut, FigureActivity.TakeOut, FocusWhileEquipping(task)),
        _ when task.Phase == CrewTaskPhase.Equipping => (FigureActivity.Kneel, FigureActivity.Kneel, FocusWhileEquipping(task)),
        // Einer richtet den Verteiler aus und bedient ihn, der andere kuppelt.
        CrewTaskKind.PlaceDistributor or CrewTaskKind.LayMainLine => (FigureActivity.UseTool, FigureActivity.Kneel, task.CurrentPlace.ToWorld()),
        CrewTaskKind.LayAttackLines => (FigureActivity.Kneel, FigureActivity.UseTool, Incident.Entrance.ToWorld()),
        // Einer behält die Lage im Blick, der andere hält Leitung und Rettungstasche bereit.
        CrewTaskKind.StandBy => (FigureActivity.Idle, FigureActivity.Kneel, Incident.Entrance.ToWorld()),
        CrewTaskKind.RescueByLadder => (FigureActivity.UseTool, FigureActivity.BraceHose, SouthSideOf(task.Cell)),
        CrewTaskKind.RescueByCushion => (FigureActivity.Idle, FigureActivity.Idle, SouthSideOf(task.Cell)),
        CrewTaskKind.AttackOutside or CrewTaskKind.Shield => (FigureActivity.Spray, FigureActivity.BraceHose,
            task.Exposure != null ? _exposures[task.Exposure].Target : task.Cell == null ? Incident.Area.Center.ToWorld() : SouthSideOf(task.Cell)),
        // Einer schneidet, der andere leuchtet und sichert ihn.
        CrewTaskKind.OpenGate => (FigureActivity.UseTool, FigureActivity.Idle, SouthSideOf(task.Cell)),
        // Einer öffnet den Hydranten mit dem Schlüssel, der andere kuppelt die Leitung an.
        CrewTaskKind.ConnectHydrant => (FigureActivity.UseTool, FigureActivity.Kneel, task.Hydrant.Position.ToWorld()),
        CrewTaskKind.Secure => (FigureActivity.Spray, FigureActivity.BraceHose, Incident.Area.Center.ToWorld()),
        // Einer startet den Lüfter, der andere hält die Tür auf.
        CrewTaskKind.Ventilate => (FigureActivity.Kneel, FigureActivity.TakeOut, Incident.Entrance.ToWorld()),
        CrewTaskKind.CordonOff => (FigureActivity.Idle, FigureActivity.Idle, Incident.CordonPlace.ToWorld() * 2 - Incident.Entrance.ToWorld()),
        CrewTaskKind.FreeTrapped => (FigureActivity.UseTool, FigureActivity.Kneel, Incident.Area.Center.ToWorld()),
        CrewTaskKind.Treat or CrewTaskKind.LoadPatient when !task.CarriesStretcher =>
            (FigureActivity.Kneel, FigureActivity.Kneel, Incident.PlaceOf(task.Patient).ToWorld()),
        CrewTaskKind.Work => (IsHeavyWork ? FigureActivity.UseTool : FigureActivity.Kneel, IsHeavyWork ? FigureActivity.UseTool : FigureActivity.Idle, Incident.Area.Center.ToWorld()),
        CrewTaskKind.Triage => (FigureActivity.Kneel, FigureActivity.Idle, task.CurrentPlace.ToWorld()),
        _ => (FigureActivity.Idle, FigureActivity.Idle, Incident.Area.Center.ToWorld())
    };

    /// <summary>Sägen, Kehren und Hebeln geht im Stehen, Messen und Abdichten im Knien.</summary>
    private bool IsHeavyWork => Incident.OpenWork?.Kind is WorkKind.OpenDoor or WorkKind.SpreadBinder or WorkKind.SweepBinder or WorkKind.SawTree
        or WorkKind.ClearRoad or WorkKind.FreeLift or WorkKind.RescueFromWater or WorkKind.CoolBattery or WorkKind.PropWall or WorkKind.FreeChild or WorkKind.SawBranch
        or WorkKind.ClearDrains or WorkKind.EarthLine or WorkKind.LaunchBoat or WorkKind.PullOutCar;

    /// <summary>Der Lüfter wird vor dem Trupp hergeschoben und läuft dann vor der Tür.</summary>
    private void ShowBlower()
    {
        CrewTask bringing = _operations.Tasks.FirstOrDefault(task => task.Kind == CrewTaskKind.Ventilate && task.HasEquipment);
        _blower.IsRunning = _operations.Fan != null;
        _blower.Visible = _blower.IsRunning || bringing != null;
        if (_operations.Fan is { } fan)
        {
            Vector3 way = Incident.Entrance.ToWorld() - fan.ToWorld();
            _blower.GlobalTransform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(way.X, way.Z)), fan.ToWorld());
        }
        else if (bringing != null)
        {
            _blower.GlobalTransform = _units[bringing.UnitIds[0]].FigureTransform.TranslatedLocal(new Vector3(0, 0, 0.85f));
        }
    }

    private void ShowSquadsInside()
    {
        foreach (Label3D label in _squadLabels.Values)
            label.Visible = false;

        foreach (CrewTask task in _operations.Tasks.Where(task => task.IsInside))
        {
            if (!_squadLabels.TryGetValue(task.SquadId, out Label3D label))
            {
                label = ParticleFactory.CreateLabel(string.Empty, new Color(0.5f, 1f, 0.55f));
                _squadLabels.Add(task.SquadId, label);
                AddChild(label);
            }

            string names = string.Join(" + ", task.UnitIds.Select(id => _units[id].Unit.Name.Split(' ')[^1]));
            double air = task.UnitIds.Min(_operations.AirOf);
            label.Text = $"{names}\n{BreathingAir.BarOf(air):0} bar";
            bool isSeen = _interior != null && _interior.Shows(task.UnitIds[0]);
            label.Position = isSeen ? _interior.PlaceOf(task.UnitIds[0]) + Vector3.Up * 2.9f : task.Phase == CrewTaskPhase.Working
                ? SouthSideOf(task.Cell) + new Vector3(0, 0, 1.5f)
                : Incident.Entrance.ToWorld(3.5f);
            label.Visible = true;
        }
    }

    private Vector3 FocusWhileEquipping(CrewTask task) =>
        _vehicles.TryGetValue(task.ToolVehicleId ?? task.SupplierId ?? string.Empty, out VehicleNode vehicle) && !task.UsesNozzle
            ? vehicle.GlobalPosition
            : Incident.Entrance.ToWorld();

    /// <summary>Der Verteiler zeigt mit seinen Abgängen zum Gebäude.</summary>
    private Transform3D PlaceOf(HoseDistributor distributor)
    {
        Vector3 way = Incident.Entrance.ToWorld() - distributor.Position.ToWorld();
        return Manifold.PlaceAt(distributor.Position.ToWorld(), Mathf.Atan2(way.X, way.Z));
    }

    /// <summary>Dicke Leitungen vom Hydranten zum Fahrzeug und weiter zum Verteiler, auch während sie gerade verlegt werden.</summary>
    private IEnumerable<HoseLine> MainLines()
    {
        // Hydranten gelten für alle Einsatzorte, jeder zeigt nur die Leitungen in seiner Nähe.
        foreach ((string vehicleId, Hydrant hydrant) in _operations.Water.Hydrants.Where(entry => IsNearest(entry.Value)))
        {
            HosePort pump = PumpOf(vehicleId, hydrant.Position.ToWorld(), HydrantPump);
            Vector3 way = (pump.Position - hydrant.Position.ToWorld()) with { Y = 0 };
            var outlet = new HosePort(hydrant.Position.ToWorld(HydrantOutletHeight) + way.Normalized() * HydrantOutletReach, way.Normalized());
            yield return Lay($"hydrant/{vehicleId}", pump, outlet, isMain: true, hasWater: true);
        }

        foreach ((string tanker, string pump) in _operations.Water.Feeds.Where(feed => _commands.Center.AssignmentOf(feed.Key) == _operations))
        {
            HosePort outlet = PumpOf(tanker, _vehicles[pump].GlobalPosition, DistributorPump);
            yield return Lay($"einspeisung/{tanker}", PumpOf(pump, outlet.Position, HydrantPump), outlet, isMain: true, _operations.Water.HasPressure(tanker));
        }

        if (_operations.Distributor is { IsConnected: true } distributor)
        {
            HosePort inlet = Manifold.Inlet.In(PlaceOf(distributor));
            yield return Lay("verteiler", PumpOf(distributor.VehicleId, inlet.Position, DistributorPump), inlet, isMain: true, _operations.Water.HasPressure(distributor.VehicleId));
        }

        foreach (CrewTask task in _operations.Tasks.Where(task => task.HasEquipment && (task.Kind is CrewTaskKind.ConnectHydrant or CrewTaskKind.LayMainLine
            || (task.Kind == CrewTaskKind.PlaceDistributor && task.UnitIds.Count > 1))))
        {
            FirefighterNode carrier = _units[task.HoseCarrierId];
            float place = task.Kind == CrewTaskKind.ConnectHydrant ? HydrantPump : DistributorPump;
            yield return Lay(task.Kind == CrewTaskKind.ConnectHydrant ? $"hydrant/{task.SupplierId}" : "verteiler",
                PumpOf(task.SupplierId, carrier.GlobalPosition, place), carrier.HoseEnd, isMain: true, hasWater: false);
        }
    }

    /// <summary>Dünnere Leitungen vom Verteiler zu den Strahlrohren, bei brennenden Autos direkt vom Fahrzeug.</summary>
    private IEnumerable<HoseLine> AttackLines()
    {
        if (_operations.Distributor is { } distributor)
        {
            Transform3D place = PlaceOf(distributor);
            bool hasWater = distributor.IsConnected && _operations.Water.HasPressure(distributor.VehicleId);
            List<CrewTask> nozzles = _operations.Tasks.Where(task => task.UsesNozzle && !task.IsQuick && task.HasEquipment).ToList();
            foreach ((CrewTask task, int outlet) in nozzles.Zip(OutletsFor(nozzles, place)))
            {
                _outlets[task.SquadId] = outlet;
                HosePort start = Manifold.Outlet(outlet).In(place);
                yield return task.IsInside
                    ? LayThroughDoor($"rohr/{outlet}", start, hasWater)
                    : LayToNozzle($"rohr/{outlet}", start, task, hasWater);
            }

            foreach (string gone in _outlets.Keys.Where(squad => nozzles.All(task => task.SquadId != squad)).ToList())
                _outlets.Remove(gone);

            // Fertig ausgelegte Leitungen warten vor dem Verteiler auf einen Trupp.
            foreach (int outlet in new[] { 1, 0, 2 }.Where(outlet => !_outlets.ContainsValue(outlet)).Take(distributor.Lines - nozzles.Count))
                yield return ReadyLine(outlet, place);
        }

        // Auch der Brandschutz am Unfallort und das Rettungsgerät hängen an einer Leitung zum Fahrzeug.
        foreach (CrewTask task in _operations.Tasks.Where(task => (task.HasEquipment && (task.Kind is CrewTaskKind.Secure or CrewTaskKind.FreeTrapped))
            || (task.UsesNozzle && (task.IsQuick ? task.HasEquipment : !_operations.NeedsDistributor))))
        {
            FirefighterNode carrier = _units[task.UnitIds[0]];
            if (task.IsInside)
            {
                Vector3 entrance = Incident.Entrance.ToWorld();
                yield return LayThroughDoor($"direkt/{task.SquadId}", PumpOf(task.SupplierId, entrance, HydrantPump), _operations.Water.HasPressure(task.SupplierId));
                continue;
            }

            yield return LayToNozzle($"direkt/{task.SquadId}", PumpOf(task.SupplierId, carrier.GlobalPosition, task.Kind == CrewTaskKind.FreeTrapped ? DistributorPump : HydrantPump),
                task, task.Phase == CrewTaskPhase.Working && (!task.UsesNozzle || _operations.Water.HasPressure(task.SupplierId)));
        }
    }

    /// <summary>Leitung bis hinter die Haustür. Von dort führt <see cref="InteriorView"/> sie weiter.</summary>
    private HoseLine LayThroughDoor(string key, HosePort start, bool hasWater)
    {
        Vector3 inside = _interior.Threshold + Vector3.Up * InteriorView.HoseGround;
        Vector3 entrance = Incident.Entrance.ToWorld(GroundOf(isMain: false, hasWater));
        HoseLine line = Lay(key, start, new HosePort(entrance, Vector3.Back), isMain: false, hasWater);
        HosePath.Extend(line.Points, inside with { Z = entrance.Z - 0.35f }, inside);
        return line;
    }

    /// <summary>Leitung bis zum Trupp. Steht der zweite dahinter, läuft sie durch dessen Hände.</summary>
    private HoseLine LayToNozzle(string key, HosePort start, CrewTask task, bool hasWater)
    {
        FirefighterNode first = _units[task.UnitIds[0]];
        FirefighterNode second = task.UnitIds.Count > 1 ? _units[task.UnitIds[1]] : null;
        if (second?.Activity != FigureActivity.BraceHose || second.GlobalPosition.DistanceTo(first.GlobalPosition) > LongestReach)
            return Lay(key, start, first.HoseEnd, isMain: false, hasWater);

        HoseLine line = Lay(key, start, second.HelpingGrip, isMain: false, hasWater);
        HosePath.Extend(line.Points, second.HelpingGrip, first.HoseEnd);
        return line;
    }

    /// <summary>Jeder Trupp behält seinen Abgang. Ein neuer bekommt den freien, der am besten zu seinem Ziel zeigt, damit sich die Leitungen nicht kreuzen.</summary>
    private List<int> OutletsFor(List<CrewTask> nozzles, Transform3D place)
    {
        var result = new List<int>();
        foreach (CrewTask task in nozzles)
        {
            if (!_outlets.TryGetValue(task.SquadId, out int outlet))
            {
                Vector3 target = task.IsInside || task.Cell == null ? Incident.Entrance.ToWorld() : SouthSideOf(task.Cell);
                Vector3 way = (target - place.Origin) with { Y = 0 };
                outlet = Enumerable.Range(0, HoseDistributor.Outlets)
                    .Where(index => !_outlets.Any(entry => entry.Value == index && nozzles.Any(other => other.SquadId == entry.Key)) && !result.Contains(index))
                    .MaxBy(index => Manifold.Outlet(index).In(place).Direction.Dot(way.Normalized()));
            }

            result.Add(outlet);
        }

        return result;
    }

    /// <summary>In Buchten ausgelegt, damit sich die Leitung ohne Knick nachziehen lässt.</summary>
    private static HoseLine ReadyLine(int outlet, Transform3D place)
    {
        HosePort port = Manifold.Outlet(outlet).In(place);
        Basis turn = place.Basis.Orthonormalized();
        float side = (outlet - 1) * 1.9f;
        var way = new List<Vector3> { place.Origin };
        foreach ((float x, float z) in new[] { (0.3f, 1.5f), (0.75f, 2.4f), (0.75f, 4.4f), (0.25f, 4.4f), (0.25f, 2.4f), (-0.25f, 2.4f), (-0.25f, 4.4f), (-0.75f, 4.4f), (-0.75f, 2.2f) })
            way.Add(place.Origin + turn * new Vector3(side + x, 0, z));
        return new HoseLine($"rohr/{outlet}", HosePath.Create(port, way, null, GroundOf(false, false), 0), IsMain: false, HasWater: false);
    }

    /// <summary>Schläuche liegen wie die Laufwege um Gebäude herum.</summary>
    /// <param name="end">Anschluss am Ende. Ohne ihn endet der Schlauch am Boden bei <paramref name="target"/>.</param>
    private HoseLine Lay(string key, HosePort start, HosePort? end, bool isMain, bool hasWater, Vector3 target = default)
    {
        Vector3 from = start.Position with { Y = 0 };
        Vector3 to = (end?.Position ?? target) with { Y = 0 };
        IEnumerable<Vector3> path = WalkableArea.PathBetween(GetWorld3D().NavigationMap, from, to).Prepend(from).Append(to);
        float phase = key.Sum(letter => letter) % 7;
        return new HoseLine(key, HosePath.Create(start, path.ToList(), end, GroundOf(isMain, hasWater), phase), isMain, hasWater);
    }

    /// <summary>Höhe der Schlauchmitte. Platten und Bordsteine liegen wenige Zentimeter über dem Rasen.</summary>
    private static float GroundOf(bool isMain, bool hasWater) => 0.035f + HoseView.RadiusOf(isMain) * (hasWater ? 1 : 0.3f);

    private bool IsNearest(Hydrant hydrant) => _commands.Center.All
        .MinBy(operations => operations.Incident.Entrance.DistanceTo(hydrant.Position)) == _operations;

    /// <summary>Pumpenabgang hinten an der Fahrzeugseite, die zum Ziel zeigt.</summary>
    /// <param name="fromRear">Abstand vom Heck, damit mehrere Leitungen nebeneinander Platz haben.</param>
    private HosePort PumpOf(string vehicleId, Vector3 target, float fromRear)
    {
        VehicleNode node = _vehicles[vehicleId];
        float side = node.ToLocal(target).X < 0 ? -1 : 1;
        var outlet = new Vector3(side * ((float)node.Vehicle.Type.Width / 2 + 0.02f), PumpHeight, (float)node.Vehicle.Type.Length / 2 - fromRear);
        return new HosePort(outlet, new Vector3(side, -0.35f, 0)).In(node.GlobalTransform);
    }

    private Vector3 SouthSideOf(FireCell cell)
    {
        float height = Incident.Scenario.HasInterior ? (cell.Floor + FacadePlan.WindowShare) * _plan.FloorHeight : ObjectHeight;
        return Incident.SouthSideOf(cell).ToWorld(height);
    }

    /// <summary>Das Fenster einer Einheit, das dem Trupp am nächsten liegt. An Autos zielt er auf die Mitte.</summary>
    private Vector3 WindowFor(FireCell cell, Vector3 from)
    {
        Vector3 middle = SouthSideOf(cell);
        // Der Einsatzort reicht bei Lok und Waldrand weit vor den brennenden Gegenstand.
        if (Incident.Scenario.Kind is IncidentKind.TrainFire or IncidentKind.ForestFire)
            return _objects[cell.Column].ToGlobal(_objects[cell.Column].FirePlaces[0]);
        if (!Incident.Scenario.HasInterior)
            return middle;
        return middle + Vector3.Right * _plan.Spacing / 2 * (from.X < middle.X ? -1 : 1);
    }

    /// <summary>Mitte und Blickrichtung (-Z) jeder Außenwand einer Einheit: Süden, Norden und gegebenenfalls Giebel.</summary>
    private List<Transform3D> FacadesOf(FireCell cell)
    {
        MapArea area = Incident.Area;
        Vector3 south = SouthSideOf(cell);
        var facades = new List<Transform3D>
        {
            new(new Basis(Vector3.Up, Mathf.Pi), south),
            new(Basis.Identity, south + Vector3.Forward * (float)area.Depth)
        };
        Vector3 center = area.Center.ToWorld(south.Y);
        float halfWidth = (float)area.Width / 2;
        if (cell.Column == 0)
            facades.Add(new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), center + Vector3.Left * halfWidth));
        else if (cell.Column == Incident.Fire.Columns - 1)
            facades.Add(new Transform3D(new Basis(Vector3.Up, -Mathf.Pi / 2), center + Vector3.Right * halfWidth));
        return facades;
    }

    private void AddCasualty()
    {
        AddChild(_casualty);
        AddChild(_stretcher);
        _stretcher.Visible = false;
        _casualty.AddChild(_figure);
        _civilian = FigureModel.CreateCivilian(Incident.Scenario.Id.Length);
        if (Incident.Scenario.Kind == IncidentKind.TrappedChild)
            _civilian.Scale = Vector3.One * SiteProps.ChildScale;
        _figure.AddChild(_civilian);
        // Geöffnetes Fenster: dunkler Raum hinter der Person.
        _opening = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = _plan?.WindowSize ?? Vector2.One }, MaterialOverride = CityMaterials.Dark, Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_opening);
        _casualtyLabel.Position = Vector3.Up * 3;
        _casualty.AddChild(_casualtyLabel);
    }
}
