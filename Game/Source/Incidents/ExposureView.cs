using System;
using System.Linq;
using FireCommand.Domain.Fire;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Feuer, Rauch und Ruß an einem Haus, Baum oder Auto neben dem Brandobjekt.</summary>
public partial class ExposureView : Node3D
{
    private const float FoliageBurnsAway = 0.35f;
    private const float HeightOfHouseFire = 2.6f;
    private const float HeightOfTreeFire = 2.8f;
    private const float HeightOfCarFire = 0.9f;

    /// <summary>Ab dieser Wärme dampft und qualmt es sichtbar.</summary>
    private const double HeatToSmoke = 0.5;

    private readonly Exposure _exposure;
    private readonly ScatteredThing _thing;
    private readonly Node3D _city;
    private readonly CellEffects _effects;
    private Node3D _model;
    private Node3D _foliage;
    private ShaderMaterial _soot;

    /// <param name="thing">Baum oder Auto aus der Stadt, null bei Häusern.</param>
    /// <param name="fire">Mitte des Brandobjekts. Auf dieser Seite fängt es an.</param>
    public ExposureView(Exposure exposure, ScatteredThing thing, Node3D city, MapPoint fire)
    {
        _exposure = exposure;
        _thing = thing;
        _city = city;
        MapArea area = exposure.Area;
        // Beim Haus brennt die Wand, die dem Feuer am nächsten ist.
        MapPoint near = exposure.Kind == ExposureKind.House
            ? new MapPoint(Math.Clamp(fire.X, area.West, area.East), Math.Clamp(fire.Z, area.South, area.North))
            : area.Center;
        float height = exposure.Kind switch
        {
            ExposureKind.House => HeightOfHouseFire,
            ExposureKind.Tree => HeightOfTreeFire,
            _ => HeightOfCarFire
        };
        Target = near.ToWorld(height);
        _effects = CellEffects.CreateOpen(Target, Target + Vector3.Up * height * 0.6f);
        AddChild(_effects);
    }

    /// <summary>Wohin ein Trupp sein Strahlrohr richtet.</summary>
    public Vector3 Target { get; }

    public override void _Process(double delta)
    {
        var intensity = (float)_exposure.Intensity;
        bool smoulders = _exposure.State == ExposureState.Safe && _exposure.Heat > HeatToSmoke;
        _effects.ShowFire(_exposure.IsBurning, intensity, true, intensity, smoulders);
        if (_exposure.State == ExposureState.Safe)
            return;

        _model ??= TakeModel();
        if (_model == null)
            return;

        var burnt = (float)(1 - _exposure.Fuel);
        SootOverlay.SetStrength(_soot, Mathf.Min(1, 0.15f + burnt * 1.4f));
        if (_foliage != null)
            _foliage.Visible = burnt < FoliageBurnsAway;
    }

    private Node3D TakeModel()
    {
        Node3D model = _thing?.TakeOut();
        if (model != null)
            AddChild(model);
        else
            model = _city.FindChildren("*", nameof(StaticBody3D), true, false).OfType<Node3D>()
                .FirstOrDefault(node => node.HasMeta("id") && node.GetMeta("id").AsString() == _exposure.Id);
        if (model == null)
            return null;

        _foliage = model.FindChild(ScatteredThing.Foliage, true, false) as Node3D;
        _soot = SootOverlay.Cover(model);
        return model;
    }
}
