using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Zustände auf Baustelle, Spielplatz, Landstraße und an der Ladesäule.</summary>
public partial class SiteProps
{
    /// <summary>Kinder sind kleiner als die Erwachsenen, von denen das Modell stammt.</summary>
    public const float ChildScale = 0.66f;

    private const float SittingHeight = 0.12f;

    /// <summary>Trübes Wasser, durch das die Fahrbahn noch schimmert.</summary>
    private static readonly Material Flood = new StandardMaterial3D
    {
        AlbedoColor = new Color(0.20f, 0.21f, 0.18f, 0.78f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.03f, Metallic = 0.25f
    };

    private static readonly Material Leaves = CityMaterials.Plain("laubmatsch", new Color(0.24f, 0.16f, 0.07f), 0.95f);

    /// <summary>Weißer Dampf über dem heißen Akku, beim Kühlen am stärksten.</summary>
    private void BuildElectricCar()
    {
        Vector3 car = new MapPoint(_incident.SouthSideOf(_incident.Fire.CellAt(0, _incident.Scenario.FireStart.Column)).X, _incident.Area.Center.Z).ToWorld() - _incident.Area.Center.ToWorld();
        Node3D charger = SiteModels.CreateCharger();
        charger.Position = car + new Vector3(-1.25f, 0, -2.75f);
        AddChild(charger);
        CpuParticles3D steam = ParticleFactory.CreateSteam();
        steam.EmissionBoxExtents = new Vector3(0.9f, 0.1f, 1.5f);
        steam.Position = car + Vector3.Up * 0.35f;
        AddChild(steam);
        _show = _ => steam.Emitting = _incident.IsBatteryHot;
    }

    private void BuildDeer(float width, float depth)
    {
        BuildSecuredVehicle(width, depth);
        System.Action<float> showGear = _show;
        Node3D deer = SiteModels.CreateDeer();
        deer.Position = new Vector3(-3.6f, GroundTop, depth / 2 + 1.4f);
        deer.Rotation = new Vector3(0, 0.7f, 0);
        AddChild(deer);
        _show = delta =>
        {
            showGear(delta);
            deer.Visible = ProgressOf(WorkKind.ClearRoad) < 1;
        };
    }

    private void BuildDamagedWall(float width, float depth)
    {
        BuildSecuredVehicle(width, depth);
        System.Action<float> showGear = _show;
        AddChild(SiteModels.CreateWallDamage(depth / 2));
        Node3D props = SiteModels.CreateWallProps(depth / 2);
        AddChild(props);
        _show = delta =>
        {
            showGear(delta);
            props.Visible = ProgressOf(WorkKind.PropWall) > 0.6f;
        };
    }

    /// <summary>Das Kind sitzt auf einer Stange, bis es frei ist.</summary>
    private void BuildTrappedChild()
    {
        FigureModel child = FigureModel.CreateCivilian(_incident.Scenario.Id.Length);
        child.Scale = Vector3.One * ChildScale;
        child.Position = new Vector3(0, SiteModels.FrameStep + SittingHeight, SiteModels.FrameStep * 0.55f);
        AddChild(child);
        _show = delta =>
        {
            child.Visible = ProgressOf(WorkKind.FreeChild) < 1;
            child.Animate(FigureActivity.SitOnChair, 0, delta);
        };
    }

    /// <summary>Der Ast hängt an der Bruchstelle und schwankt im Wind. Abgesägt liegt er zerlegt am Boden.</summary>
    private void BuildBranch()
    {
        Node3D branch = SiteModels.CreateBranch();
        AddChild(branch);
        Node3D logs = SiteModels.CreateLogs();
        logs.Position = new Vector3(1.9f, 0, 0.8f);
        AddChild(logs);
        _show = _ =>
        {
            float sawn = ProgressOf(WorkKind.SawBranch);
            branch.Visible = sawn < 1;
            logs.Visible = sawn >= 1;
            branch.Position = new Vector3(0.22f, SiteModels.BranchHeight - 0.4f, 0.35f);
            branch.Rotation = new Vector3(0, -0.6f, -0.95f + 0.07f * Mathf.Sin((float)_seconds * SwingSpeed));
        };
    }

    /// <summary>Große Lache um zwei verstopfte Gullys. Sind sie frei, läuft das Wasser ab und zurück bleibt Schlamm.</summary>
    private void BuildFloodedStreet(float width, float depth)
    {
        var surfaces = new SurfaceBuilder();
        for (int i = 0; i < 7; i++)
            AddBlot(surfaces, Leaves, new Vector3((i - 3) * width / 7.5f, GroundTop + 0.003f, Mathf.Sin(i * 2.4f) * depth * 0.3f), 0.55f + 0.1f * (i % 3), 0.35f, i);
        MeshInstance3D mud = surfaces.Build("Schlamm");
        AddChild(mud);
        foreach (float side in new[] { -1f, 1f })
        {
            Node3D drain = SiteModels.CreateDrain();
            drain.Position = new Vector3(side * width * 0.27f, 0, depth * 0.40f);
            AddChild(drain);
        }

        Node3D water = new();
        var lake = new SurfaceBuilder();
        AddBlot(lake, Flood, new Vector3(0, GroundTop + 0.03f, 0), width * 0.56f, depth * 0.62f, 2);
        AddBlot(lake, Flood, new Vector3(-width * 0.38f, GroundTop + 0.031f, 0.3f), width * 0.26f, depth * 0.48f, 5);
        water.AddChild(lake.Build("Wasser"));
        AddChild(water);
        _show = _ =>
        {
            float drained = ProgressOf(WorkKind.ClearDrains);
            water.Visible = drained < 0.98f;
            water.Scale = new Vector3(1 - 0.75f * drained, 1, 1 - 0.75f * drained);
            mud.Visible = ProgressOf(WorkKind.ClearRoad) < 1;
        };
    }

    /// <summary>Aus der Grube bläst Gas mit aufgewirbeltem Staub, bis die Leitung abgequetscht ist.</summary>
    private void BuildBrokenPipe()
    {
        Node3D clamps = SiteModels.CreatePipeClamps();
        clamps.Position = SiteObject.TrenchPlace;
        AddChild(clamps);
        CpuParticles3D gas = ParticleFactory.CreateSteam();
        gas.EmissionBoxExtents = new Vector3(0.12f, 0.05f, 0.1f);
        gas.Amount = 70;
        gas.Spread = 14;
        gas.InitialVelocityMin = 2.2f;
        gas.InitialVelocityMax = 3.6f;
        gas.Lifetime = 1.3f;
        gas.Position = SiteObject.TrenchPlace + Vector3.Up * 0.25f;
        AddChild(gas);
        _show = _ =>
        {
            float squeezed = ProgressOf(WorkKind.SqueezePipe);
            clamps.Visible = squeezed > 0.5f;
            gas.Emitting = squeezed < 1 && _incident.Phase == IncidentPhase.Active && !_incident.Fire.IsBurning;
        };
    }
}
