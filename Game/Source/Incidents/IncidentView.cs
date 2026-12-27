using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using FireCommand.Game.Vehicles;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Stellt Feuer, Rauch, Person, Schläuche und Wasserstrahlen dar. Verändert die Simulation nie.</summary>
public partial class IncidentView : Node3D
{
    private const float CarFireHeight = 1.2f;

    private readonly Dictionary<FireCell, CellEffects> _cells = new();
    private readonly Dictionary<string, (CpuParticles3D Jet, CpuParticles3D Spray)> _jets = new();
    private readonly Dictionary<string, Label3D> _squadLabels = new();
    private readonly Node3D _casualty = new() { Visible = false };
    private readonly Label3D _casualtyLabel = ParticleFactory.CreateLabel("Person", new Color(1f, 0.9f, 0.3f));

    /// <summary>Lage der getragenen Person vor der Einsatzkraft: Kopf nach links, Gesicht nach oben.</summary>
    private static readonly Transform3D InArms = new(new Basis(Vector3.Back, Vector3.Right, Vector3.Up), new Vector3(-0.95f, 1.12f, 0.36f));

    private const double SecondsToCarry = 5;

    private readonly Node3D _figure = new() { Visible = false };
    private FigureModel _civilian;
    private FirefighterNode _carrier;
    private double _carrySeconds;

    private TacticalCommands _commands;
    private IReadOnlyDictionary<string, FirefighterNode> _units;
    private IReadOnlyDictionary<string, VehicleNode> _vehicles;
    private IReadOnlyList<CarBody> _cars;
    private FacadePlan _plan;

    private Incident Incident => _commands.Operations.Incident;

    public void Initialize(
        TacticalCommands commands, IReadOnlyDictionary<string, FirefighterNode> units,
        IReadOnlyDictionary<string, VehicleNode> vehicles, CityLayout layout, IReadOnlyList<CarBody> cars)
    {
        _commands = commands;
        _units = units;
        _vehicles = vehicles;
        _cars = cars;
        if (Incident.Scenario.HasInterior)
        {
            Building building = layout.Buildings.Single(b => b.Id == Incident.Site.BuildingId);
            _plan = FacadePlan.Of(layout, building);
        }

        ProcessMode = ProcessModeEnum.Pausable;

        foreach (FireCell cell in Incident.Fire.Cells)
        {
            CellEffects effects = Incident.Scenario.HasInterior
                ? CellEffects.Create(FacadesOf(cell), _plan)
                : CellEffects.CreateOpen(_cars[cell.Column].ToGlobal(new Vector3(0, CarFireHeight, -1.4f)), _cars[cell.Column].ToGlobal(new Vector3(0, CarFireHeight + 0.4f, 0.4f)));
            _cells.Add(cell, effects);
            AddChild(effects);
        }

        AddCasualty();

        var hoses = new GroundPathView { Name = "Schlaeuche" };
        AddChild(hoses);
        hoses.Initialize(HosePaths, new Color(0.78f, 0.56f, 0.07f), 0.15f, markEnd: false, rounded: true);
        _commands.Operations.Notified += OnNotified;
    }

    public override void _ExitTree() => _commands.Operations.Notified -= OnNotified;

    public override void _Process(double delta)
    {
        foreach ((FireCell cell, CellEffects effects) in _cells)
            effects.Show(cell);
        for (int i = 0; i < _cars.Count; i++)
            _cars[i].ShowDamage(Incident.Fire.CellAt(0, i));

        Casualty person = Incident.Casualty;
        if (person?.State is CasualtyState.BeingRescued or CasualtyState.Lost)
            _casualty.Visible = false;
        _casualtyLabel.Visible = person?.State == CasualtyState.Located;

        ShowJets();
        ShowActivities();
        ShowCasualty((float)delta);
        ShowSquadsInside();
    }

    private void OnNotified(IncidentNotice notice, string id)
    {
        if (notice == IncidentNotice.PersonLocated)
        {
            // Im Auto ist die Person nicht zu sehen, dort zeigt nur die Beschriftung den Ort.
            FireCell cell = Incident.Casualty.Cell;
            _figure.Visible = Incident.Scenario.HasInterior;
            _casualty.Position = Incident.Scenario.HasInterior
                ? OutermostWindowOf(cell) + Vector3.Down
                : _cars[cell.Column].GlobalPosition;
            _casualty.Visible = true;
        }
        else if (notice == IncidentNotice.PersonRescued)
        {
            if (_vehicles.TryGetValue(id, out VehicleNode ladder))
            {
                _figure.Transform = Transform3D.Identity;
                _casualty.Position = ladder.GlobalPosition + ladder.GlobalBasis.X * 3;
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
        FigureActivity activity = state == CasualtyState.Rescued ? FigureActivity.Sit : FigureActivity.Idle;
        string ladderId = _commands.Operations.RescueLadder;
        if (ladderId != null)
        {
            _casualty.Position = Vector3.Zero;
            _figure.GlobalTransform = _vehicles[ladderId].BasketPlace;
            _figure.Visible = true;
            _casualty.Visible = true;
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

        if (_figure.Visible)
            _civilian.Animate(activity, 0, delta);
    }

    private void ShowJets()
    {
        var active = new HashSet<string>();
        foreach (CrewTask task in _commands.Operations.Tasks)
        {
            if (task.Kind != CrewTaskKind.AttackOutside || !task.IsSpraying)
                continue;

            active.Add(task.SquadId);
            if (!_jets.TryGetValue(task.SquadId, out (CpuParticles3D Jet, CpuParticles3D Spray) water))
            {
                water = (ParticleFactory.CreateJet(), ParticleFactory.CreateSpray());
                _jets.Add(task.SquadId, water);
                AddChild(water.Jet);
                AddChild(water.Spray);
            }

            Vector3 target = SouthSideOf(task.Cell);
            ParticleFactory.Aim(water.Jet, _units[task.UnitIds[0]].NozzleTip, target);
            water.Spray.GlobalPosition = target + Vector3.Back * 0.4f;
        }

        foreach ((string squadId, (CpuParticles3D jet, CpuParticles3D spray)) in _jets)
            jet.Emitting = spray.Emitting = active.Contains(squadId);
    }

    private void ShowActivities()
    {
        var busy = new HashSet<string>();
        foreach (CrewTask task in _commands.Operations.Tasks.Where(task => task.Phase == CrewTaskPhase.Working && !task.IsInside))
        {
            (FigureActivity first, FigureActivity second, Vector3 focus) = ActivityOf(task);
            for (int i = 0; i < task.UnitIds.Count; i++)
            {
                busy.Add(task.UnitIds[i]);
                _units[task.UnitIds[i]].ShowActivity(i == 0 ? first : second, focus);
            }
        }

        if (_carrier != null && busy.Add(_carrier.Unit.Id))
            _carrier.ShowActivity(FigureActivity.Carry, _carrier.GlobalPosition * 2 - Incident.Area.Center.ToWorld());

        foreach ((string id, FirefighterNode node) in _units)
        {
            if (!busy.Contains(id) && node.Activity != FigureActivity.Idle)
                node.ShowActivity(FigureActivity.Idle, null);
        }
    }

    private (FigureActivity First, FigureActivity Second, Vector3 Focus) ActivityOf(CrewTask task) => task.Kind switch
    {
        CrewTaskKind.AttackOutside => (FigureActivity.Spray, FigureActivity.BraceHose,
            task.Cell == null ? Incident.Area.Center.ToWorld() : SouthSideOf(task.Cell)),
        CrewTaskKind.ConnectHydrant => (FigureActivity.Kneel, FigureActivity.BraceHose, task.Hydrant.Position.ToWorld()),
        CrewTaskKind.Secure => (FigureActivity.Spray, FigureActivity.BraceHose, Incident.Area.Center.ToWorld()),
        CrewTaskKind.FreeTrapped => (FigureActivity.UseTool, FigureActivity.Kneel, Incident.Area.Center.ToWorld()),
        _ => (FigureActivity.Idle, FigureActivity.Idle, Incident.Area.Center.ToWorld())
    };

    private void ShowSquadsInside()
    {
        foreach (Label3D label in _squadLabels.Values)
            label.Visible = false;

        foreach (CrewTask task in _commands.Operations.Tasks.Where(task => task.IsInside))
        {
            if (!_squadLabels.TryGetValue(task.SquadId, out Label3D label))
            {
                label = ParticleFactory.CreateLabel(string.Empty, new Color(0.5f, 1f, 0.55f));
                _squadLabels.Add(task.SquadId, label);
                AddChild(label);
            }

            string names = string.Join(" + ", task.UnitIds.Select(id => _units[id].Unit.Name.Split(' ')[^1]));
            double air = task.UnitIds.Min(_commands.Operations.AirOf);
            label.Text = $"{names}\nLuft {air * 100:0} %";
            label.Position = task.Phase == CrewTaskPhase.Working
                ? SouthSideOf(task.Cell) + new Vector3(0, 0, 1.5f)
                : Incident.Entrance.ToWorld(3.5f);
            label.Visible = true;
        }
    }

    private IEnumerable<List<Vector3>> HosePaths()
    {
        foreach ((string vehicleId, Hydrant hydrant) in _commands.Operations.Water.Hydrants)
            yield return LayHose(hydrant.Position.ToWorld(), PumpOutletOf(vehicleId));

        // Auch der Brandschutz am Unfallort und das Rettungsgerät hängen an einer Leitung zum Fahrzeug.
        foreach (CrewTask task in _commands.Operations.Tasks.Where(task => task.SupplierId != null && task.Kind != CrewTaskKind.ConnectHydrant))
        {
            Vector3 end = task.IsInside ? Incident.Entrance.ToWorld() : _units[task.UnitIds[0]].GlobalPosition;
            yield return LayHose(PumpOutletOf(task.SupplierId), end);
        }
    }

    /// <summary>Schläuche liegen wie die Laufwege um Gebäude herum.</summary>
    private List<Vector3> LayHose(Vector3 from, Vector3 to)
    {
        Vector3[] path = NavigationServer3D.MapGetPath(GetWorld3D().NavigationMap, from, to, true);
        return path.Prepend(from).Append(to).ToList();
    }

    private Vector3 PumpOutletOf(string vehicleId)
    {
        VehicleNode node = _vehicles[vehicleId];
        return node.GlobalPosition + node.GlobalBasis.Z * ((float)node.Vehicle.Type.Length / 2);
    }

    private Vector3 SouthSideOf(FireCell cell)
    {
        float height = Incident.Scenario.HasInterior ? (cell.Floor + FacadePlan.WindowShare) * _plan.FloorHeight : CarFireHeight;
        return Incident.SouthSideOf(cell).ToWorld(height);
    }

    /// <summary>Fenster am Giebel, falls die Einheit dort liegt, sonst auf der Südseite. Etwas vor der Wand.</summary>
    private Vector3 OutermostWindowOf(FireCell cell)
    {
        List<Transform3D> facades = FacadesOf(cell);
        Transform3D facade = facades.Count > 2 ? facades[2] : facades[0];
        return facade.Origin - facade.Basis.Z * 0.25f;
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
        _casualty.AddChild(_figure);
        _civilian = FigureModel.CreateCivilian(Incident.Scenario.Id.Length);
        _figure.AddChild(_civilian);
        _casualtyLabel.Position = Vector3.Up * 3;
        _casualty.AddChild(_casualtyLabel);
    }
}
