using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using FireCommand.Game.Vehicles;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Stellt Feuer, Rauch, Person, Schläuche und Wasserstrahlen dar. Verändert die Simulation nie.</summary>
public partial class IncidentView : Node3D
{
    private const float WindowShare = 0.55f;
    private const float CarFireHeight = 1.2f;
    private const float NozzleHeight = 1.3f;

    private readonly Dictionary<FireCell, CellEffects> _cells = new();
    private readonly Dictionary<string, CpuParticles3D> _jets = new();
    private readonly Dictionary<string, Label3D> _squadLabels = new();
    private readonly Node3D _casualty = new() { Visible = false };
    private readonly Label3D _casualtyLabel = ParticleFactory.CreateLabel("Person", new Color(1f, 0.9f, 0.3f));

    private readonly Node3D _figure = new() { Visible = false };

    private TacticalCommands _commands;
    private IReadOnlyDictionary<string, FirefighterNode> _units;
    private IReadOnlyDictionary<string, VehicleNode> _vehicles;
    private IReadOnlyList<CarBody> _cars;
    private float _floorHeight;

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
            _floorHeight = GreyboxCityBuilder.WallHeightOf(building) / Incident.Fire.Floors;
            AddDoor();
        }

        ProcessMode = ProcessModeEnum.Pausable;

        foreach (FireCell cell in Incident.Fire.Cells)
        {
            CellEffects effects = Incident.Scenario.HasInterior
                ? CellEffects.Create(FacadesOf(cell))
                : CellEffects.CreateOpen(_cars[cell.Column].ToGlobal(new Vector3(0, CarFireHeight, -1.4f)), _cars[cell.Column].ToGlobal(new Vector3(0, CarFireHeight + 0.4f, 0.4f)));
            _cells.Add(cell, effects);
            AddChild(effects);
        }

        AddCasualty();

        var hoses = new GroundPathView { Name = "Schlaeuche" };
        AddChild(hoses);
        hoses.Initialize(HosePaths, new Color(0.85f, 0.82f, 0.70f), 0.28f, markEnd: false);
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
            _casualty.Position = _vehicles.TryGetValue(id, out VehicleNode ladder)
                ? ladder.GlobalPosition + ladder.GlobalBasis.X * 3
                : Incident.Entrance.ToWorld() + new Vector3(-3, 0, 1);
            _figure.Visible = true;
            _casualty.Visible = true;
        }
    }

    private void ShowJets()
    {
        var active = new HashSet<string>();
        foreach (CrewTask task in _commands.Operations.Tasks)
        {
            if (task.Kind != CrewTaskKind.AttackOutside || !task.IsSpraying)
                continue;

            active.Add(task.SquadId);
            if (!_jets.TryGetValue(task.SquadId, out CpuParticles3D jet))
            {
                jet = ParticleFactory.CreateJet();
                _jets.Add(task.SquadId, jet);
                AddChild(jet);
            }

            Vector3 from = _units[task.UnitIds[0]].GlobalPosition + Vector3.Up * NozzleHeight;
            ParticleFactory.Aim(jet, from, SouthSideOf(task.Cell));
        }

        foreach ((string squadId, CpuParticles3D jet) in _jets)
            jet.Emitting = active.Contains(squadId);
    }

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
        float height = Incident.Scenario.HasInterior ? (cell.Floor + WindowShare) * _floorHeight : CarFireHeight;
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

    private void AddDoor()
    {
        Vector3 wall = new MapPoint(Incident.Entrance.X, Incident.Area.South).ToWorld(1.2f);
        AddChild(new MeshInstance3D
        {
            Name = "Eingang",
            Mesh = new BoxMesh { Size = new Vector3(1.8f, 2.4f, 0.2f) },
            Position = wall,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.09f, 0.05f) }
        });
    }

    private void AddCasualty()
    {
        AddChild(_casualty);
        _casualty.AddChild(_figure);
        _figure.AddChild(new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = 0.3f, Height = 1.6f },
            Position = Vector3.Up * 0.8f,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.45f, 0.65f) }
        });
        _figure.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.24f, Height = 0.44f },
            Position = Vector3.Up * 1.7f,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.80f, 0.62f, 0.50f) }
        });
        _casualtyLabel.Position = Vector3.Up * 3;
        _casualty.AddChild(_casualtyLabel);
    }
}
