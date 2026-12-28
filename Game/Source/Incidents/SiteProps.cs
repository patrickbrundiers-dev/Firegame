using System;
using System.Collections.Generic;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Zeigt, was bei der technischen Hilfe zu tun ist und wie weit die Arbeit ist: Ölspur, Baum, Wasser im Keller und mehr.</summary>
public partial class SiteProps : Node3D
{
    private const float GroundTop = 0.075f;
    private const float SwingSpeed = 1.7f;

    private static readonly Material Oil = CityMaterials.Plain("oelspur", new Color(0.02f, 0.02f, 0.025f), 0.06f, 0.2f);
    private static readonly Material Binder = CityMaterials.Plain("bindemittel", new Color(0.62f, 0.50f, 0.34f), 0.95f);
    private static readonly Material Puddle = CityMaterials.Plain("pfuetze", new Color(0.12f, 0.15f, 0.16f), 0.04f, 0.1f);
    private static readonly Material Chemical = CityMaterials.Plain("gefahrstoff", new Color(0.36f, 0.50f, 0.08f), 0.10f);
    private static readonly Material ConeOrange = CityMaterials.Plain("leitkegel", new Color(0.85f, 0.22f, 0.03f), 0.6f);

    private Incident _incident;
    private Action<float> _show = _ => { };
    private double _seconds;

    public static SiteProps Create(Incident incident, Building building)
    {
        var props = new SiteProps { Name = "Lage", _incident = incident };
        props.Position = incident.Area.Center.ToWorld();
        props.Build(building);
        if (CrashScene.CreateFor(incident) is { } traces)
            props.AddChild(traces);
        props._show(0);
        return props;
    }

    public override void _Process(double delta)
    {
        _seconds += delta;
        // Vor dem Notruf ist noch nichts passiert.
        Visible = _incident.Phase != IncidentPhase.Waiting;
        if (Visible)
            _show((float)delta);
    }

    private void Build(Building building)
    {
        float width = (float)_incident.Area.Width;
        float depth = (float)_incident.Area.Depth;
        switch (_incident.Scenario.Kind)
        {
            case IncidentKind.OilSpill:
                BuildOilSpill(width, depth);
                break;
            case IncidentKind.FallenTree:
                BuildFallenTree(depth);
                break;
            case IncidentKind.FloodedCellar:
                BuildFloodedCellar(depth);
                break;
            case IncidentKind.ChimneyFire:
                BuildChimneyFire(building);
                break;
            case IncidentKind.LooseRoofPart:
                BuildLooseSheet(building, depth);
                break;
            case IncidentKind.AnimalRescue:
                BuildCat();
                break;
            case IncidentKind.HazmatLeak:
                BuildLeak();
                break;
            case IncidentKind.WaterRescue:
                BuildSwimmer(depth);
                break;
            case IncidentKind.RearEndCollision or IncidentKind.SidewalkCrash or IncidentKind.BusAccident:
                BuildSecuredVehicle(width, depth);
                break;
            case IncidentKind.ElectricCarFire:
                BuildElectricCar();
                break;
            case IncidentKind.WildlifeCrash:
                BuildDeer(width, depth);
                break;
            case IncidentKind.WallCrash:
                BuildDamagedWall(width, depth);
                break;
            case IncidentKind.TrappedChild:
                BuildTrappedChild();
                break;
            case IncidentKind.HangingBranch:
                BuildBranch();
                break;
            case IncidentKind.FloodedStreet:
                BuildFloodedStreet(width, depth);
                break;
            case IncidentKind.BrokenGasPipe:
                BuildBrokenPipe();
                break;
            case IncidentKind.TruckFire:
                BuildTruckSpill(width, depth);
                break;
            case IncidentKind.TrainFire:
                BuildEarthing(width);
                break;
            case IncidentKind.MissingPerson:
                BuildSearch(width, depth);
                break;
            case IncidentKind.RiverRescue:
                BuildRiverRescue();
                break;
            case IncidentKind.CarInWater:
                BuildSunkenCar(depth);
                break;
            case IncidentKind.TramCrash:
                BuildTramCrash(width, depth);
                break;
            case IncidentKind.PlaneCrash:
                AddChild(SiteModels.CreateFurrow());
                break;
        }
    }

    private float ProgressOf(WorkKind kind)
    {
        foreach (SiteWork work in _incident.Works)
        {
            if (work.Kind == kind)
                return (float)work.Progress;
        }

        return 0;
    }

    /// <summary>Das Bindemittel wächst über die Ölspur und wird danach mit ihr zusammengekehrt.</summary>
    private void BuildOilSpill(float width, float depth)
    {
        Node3D oil = AddTrail(Oil, width, depth * 0.55f, GroundTop);
        Node3D binder = AddTrail(Binder, width * 1.06f, depth * 0.72f, GroundTop + 0.012f);
        _show = _ =>
        {
            float swept = 1 - ProgressOf(WorkKind.SweepBinder);
            float spread = ProgressOf(WorkKind.SpreadBinder);
            oil.Visible = binder.Visible = swept > 0.01f;
            binder.Visible &= spread > 0.01f;
            oil.Scale = new Vector3(Mathf.Max(0.01f, swept), 1, 1);
            binder.Scale = new Vector3(Mathf.Max(0.01f, Mathf.Min(spread, swept)), 1, 1);
        };
    }

    /// <summary>Unregelmäßige Lachen hintereinander. Der Nullpunkt liegt am Westende.</summary>
    private Node3D AddTrail(Material material, float width, float depth, float height)
    {
        var surfaces = new SurfaceBuilder();
        const int blots = 5;
        for (int i = 0; i < blots; i++)
        {
            float share = (i + 0.5f) / blots;
            AddBlot(surfaces, material, new Vector3(share * width, height + i * 0.001f, Mathf.Sin(i * 2.3f) * depth * 0.16f), width / blots * 0.85f, depth * (0.32f + 0.10f * Mathf.Sin(i * 1.7f)), i);
        }

        MeshInstance3D trail = surfaces.Build("Spur");
        trail.Position = Vector3.Left * width / 2;
        AddChild(trail);
        return trail;
    }

    private Node3D AddPuddle(Material material, Vector3 place, float radius)
    {
        var surfaces = new SurfaceBuilder();
        AddBlot(surfaces, material, Vector3.Zero, radius, radius * 0.7f, 3);
        MeshInstance3D puddle = surfaces.Build("Lache");
        puddle.Position = place + Vector3.Up * GroundTop;
        AddChild(puddle);
        return puddle;
    }

    /// <summary>Unregelmäßige Lache auf dem Boden.</summary>
    internal static void AddBlot(SurfaceBuilder surfaces, Material material, Vector3 center, float radiusX, float radiusZ, int seed)
    {
        const int points = 28;
        Vector3 At(int i)
        {
            float angle = Mathf.Tau * i / points;
            float wave = 1 + 0.13f * Mathf.Sin(angle * 3 + seed) + 0.07f * Mathf.Sin(angle * 5 + seed * 2.1f);
            return center + new Vector3(Mathf.Cos(angle) * radiusX * wave, 0, -Mathf.Sin(angle) * radiusZ * wave);
        }

        for (int i = 0; i < points; i += 2)
            surfaces.Quad(material, center, At(i), At(i + 1), At(i + 2));
    }

    /// <summary>Der Baum liegt mit der Krone auf der Straße. Erst wird der Stamm zerlegt, dann das Astwerk weggeräumt.</summary>
    private void BuildFallenTree(float depth)
    {
        Node3D tree = SiteModels.CreateTree();
        // Die Krone drückt sich am Boden flach.
        tree.Transform = new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2).Scaled(new Vector3(1, 0.62f, 1)), new Vector3(0, 0.45f, -depth / 2 + 2.2f));
        AddChild(tree);
        var trunk = tree.GetNode<Node3D>("Ahorn_Stamm");
        var crown = tree.GetNode<Node3D>("Ahorn_Laub");
        Node3D logs = SiteModels.CreateLogs();
        logs.Position = new Vector3(0, 0, -depth / 2 + 0.6f);
        AddChild(logs);
        _show = _ =>
        {
            float sawn = ProgressOf(WorkKind.SawTree);
            float cleared = ProgressOf(WorkKind.ClearRoad);
            trunk.Visible = sawn < 1;
            logs.Visible = sawn >= 1;
            crown.Visible = cleared < 0.95f;
            // Das Laub schrumpft um die Mitte der Krone.
            float size = (1 - 0.35f * sawn) * (1 - 0.9f * cleared);
            crown.Scale = Vector3.One * size;
            crown.Position = Vector3.Up * 5 * (1 - size);
        };
    }

    private void BuildFloodedCellar(float depth)
    {
        var entrance = new Vector3(0, 0, depth / 2 + 1.5f);
        Node3D water = AddPuddle(Puddle, entrance + new Vector3(-2.4f, 0, 0.6f), 2.1f);
        Node3D pump = SiteModels.CreatePump();
        pump.Position = entrance + new Vector3(-2.4f, 0, 0.2f);
        AddChild(pump);
        _show = _ =>
        {
            float pumped = ProgressOf(WorkKind.PumpWater);
            pump.Visible = pumped > 0;
            water.Scale = Vector3.One * Mathf.Max(0.01f, 1 - pumped);
        };
    }

    private void BuildChimneyFire(Building building)
    {
        float top = (float)building.Height + 1;
        CpuParticles3D sparks = ParticleFactory.CreateSparks();
        CpuParticles3D smoke = ParticleFactory.CreateSmoke();
        foreach (CpuParticles3D particles in new[] { sparks, smoke })
        {
            particles.Position = new Vector3((float)building.Width * 0.24f, top, 0);
            AddChild(particles);
        }

        _show = _ => sparks.Emitting = smoke.Emitting = ProgressOf(WorkKind.SweepChimney) < 1 && _incident.Phase == IncidentPhase.Active;
    }

    private void BuildLooseSheet(Building building, float depth)
    {
        Node3D sheet = SiteModels.CreateLooseSheet();
        sheet.Position = new Vector3((float)building.Width * 0.2f, FacadePlan.WallHeightOf(building), depth / 2 + 0.45f);
        AddChild(sheet);
        _show = _ =>
        {
            sheet.Visible = ProgressOf(WorkKind.SecureRoofPart) < 1;
            // Der Wind hebt das Blech immer wieder an.
            sheet.Rotation = new Vector3(-0.35f - 0.3f * Mathf.Sin((float)_seconds * SwingSpeed), 0, 0.10f * Mathf.Sin((float)_seconds * 2.3f));
        };
    }

    private void BuildCat()
    {
        Node3D cat = SiteModels.CreateCat();
        AddChild(cat);
        _show = _ => cat.Position = ProgressOf(WorkKind.RescueAnimal) < 1 ? new Vector3(0.55f, SiteModels.BranchHeight, 0.9f) : new Vector3(1.2f, 0, 1.6f);
    }

    /// <summary>Das lecke Fass wird abgedichtet, die Lache aufgenommen und das Fass kommt in ein Bergefass.</summary>
    private void BuildLeak()
    {
        Node3D puddle = AddPuddle(Chemical, new Vector3(1.7f, 0, 0.7f), 1.5f);
        Node3D barrel = SiteModels.CreateLeakingBarrel();
        barrel.Position = new Vector3(1.6f, 0, 0.3f);
        AddChild(barrel);
        Node3D drum = SiteModels.CreateSalvageDrum();
        drum.Position = barrel.Position;
        AddChild(drum);
        _show = _ =>
        {
            float collected = ProgressOf(WorkKind.CollectHazmat);
            puddle.Scale = Vector3.One * Mathf.Max(0.01f, 1 - collected);
            drum.Visible = collected > 0.5f;
            barrel.Visible = !drum.Visible;
        };
    }

    private void BuildSwimmer(float depth)
    {
        const float depthOfWater = 1.15f;
        FigureModel person = FigureModel.CreateCivilian(1);
        AddChild(person);
        _show = delta =>
        {
            float rescued = ProgressOf(WorkKind.RescueFromWater);
            person.Visible = rescued < 1;
            // Die Rettungsleine zieht die Person langsam ans Ufer.
            var place = new Vector3(0.6f, -depthOfWater + 0.05f * Mathf.Sin((float)_seconds * 2), Mathf.Lerp(-8.5f, -depth / 2 - 1.5f, rescued));
            person.Position = place;
            person.HideBelow(GroundTop);
            person.Animate(FigureActivity.Wave, 0, delta);
        };
    }

    /// <summary>Leitkegel vor der Unfallstelle, dazu rote Keile, sobald das Fahrzeug gesichert ist.</summary>
    /// <param name="depth">Negativ, wenn die Trupps von Norden kommen.</param>
    private void BuildSecuredVehicle(float width, float depth)
    {
        var surfaces = new SurfaceBuilder();
        foreach (float side in new[] { -1f, 0, 1f })
        {
            foreach (float at in new[] { -0.35f, 0.35f })
                surfaces.Box(CityMaterials.Red, new Vector3(side * width * 0.32f + at, 0.10f, depth * 0.42f), new Vector3(0.28f, 0.2f, 0.22f));
        }

        for (int i = 0; i < 4; i++)
        {
            var foot = new Vector3((i - 1.5f) * width / 3.4f, 0, depth / 2 + Mathf.Sign(depth) * (1.1f + (i % 2) * 0.3f));
            surfaces.Box(CityMaterials.Dark, foot + Vector3.Up * 0.02f, new Vector3(0.36f, 0.04f, 0.36f));
            surfaces.Lathe(ConeOrange, foot, Vector3.Up, 14, false, new Vector2(0.14f, 0.04f), new Vector2(0.10f, 0.24f));
            surfaces.Lathe(CityMaterials.White, foot, Vector3.Up, 14, false, new Vector2(0.10f, 0.24f), new Vector2(0.065f, 0.40f));
            surfaces.Lathe(ConeOrange, foot, Vector3.Up, 14, false, new Vector2(0.065f, 0.40f), new Vector2(0.03f, 0.55f), new Vector2(0.01f, 0.55f));
        }

        MeshInstance3D gear = surfaces.Build("Sicherung");
        AddChild(gear);
        _show = _ => gear.Visible = ProgressOf(WorkKind.SecureVehicle) >= 1;
    }
}
