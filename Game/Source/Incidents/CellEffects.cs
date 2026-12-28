using System.Collections.Generic;
using FireCommand.Domain.Fire;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Brennende Fenster, Flammen, Rauch und Feuerschein einer Einheit des Einsatzes.</summary>
public partial class CellEffects : Node3D
{
    private const double VisibleSmoke = 0.25;
    private const float PaneDistance = 0.045f;
    private const float FlameDistance = 0.35f;
    private const float SmokeDistance = 0.9f;
    private const float LightDistance = 1.8f;

    private readonly ShaderMaterial _window = new() { Shader = GD.Load<Shader>("res://Assets/Shader/brandraum.gdshader") };
    private readonly StandardMaterial3D _soot = new()
    {
        AlbedoTexture = ParticleFactory.Puff,
        AlbedoColor = new Color(0.02f, 0.02f, 0.02f, 0),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        Roughness = 1
    };

    private static readonly ShaderValue FireValue = new("brand");
    private static readonly ShaderValue SootValue = new("russ");
    private readonly List<Node3D> _marks = new();
    private readonly List<Node3D> _charredFrames = new();
    private readonly List<CpuParticles3D> _flames = new();
    private readonly List<CpuParticles3D> _smoke = new();
    private readonly List<CpuParticles3D> _sparks = new();
    private readonly List<OmniLight3D> _lights = new();
    private readonly Dictionary<ShaderValue, float> _last = new();
    private double _seconds;
    private bool _isEnclosed;

    /// <param name="facades">Außenwände der Wohnung, Blickrichtung ist jeweils -Z.</param>
    public static CellEffects Create(IEnumerable<Transform3D> facades, FacadePlan plan)
    {
        var effects = new CellEffects { _isEnclosed = true };
        effects._window.SetShaderParameter("rauschen", GD.Load<Texture2D>("res://Assets/Stadt/rauschen.png"));
        foreach (Transform3D facade in facades)
        {
            foreach (float side in new[] { -0.5f, 0.5f })
                effects.AddWindow(facade.TranslatedLocal(new Vector3(side * plan.Spacing, 0, 0)), plan.WindowSize);
            effects.AddLight(facade.Origin - facade.Basis.Z * LightDistance);
        }

        return effects;
    }

    /// <summary>Flammen und Rauch ohne Fenster, etwa für ein Auto.</summary>
    public static CellEffects CreateOpen(params Vector3[] places)
    {
        var effects = new CellEffects();
        foreach (Vector3 place in places)
            effects.AddFire(place, place + Vector3.Up * 0.8f);
        effects.AddLight(places[0] + Vector3.Up * 1.2f);
        return effects;
    }

    public override void _Process(double delta) => _seconds += delta;

    /// <summary>Beschleunigung des Rauchs durch den Wind.</summary>
    public Vector3 Drift { get; set; } = ParticleFactory.DriftOf(Vector3.Zero);

    public void Show(FireCell cell)
    {
        var intensity = (float)cell.Intensity;
        bool burning = cell.State == FireCellState.Burning;
        // Geplatzte Scheiben und Ruß bleiben auch nach dem Löschen.
        bool sooty = !burning && cell.Damage != DamageLevel.None;
        FireValue.Set(_window, _last, burning ? 0.2f + intensity * 0.8f : (float)cell.Embers * 0.10f);
        SootValue.Set(_window, _last, sooty ? 0.95f : 0);
        float burnt = (float)(1 - cell.Fuel);
        float marks = Mathf.Min(0.92f, burnt * 4);
        _soot.AlbedoColor = new Color(0.02f, 0.02f, 0.02f, marks);
        foreach (Node3D mark in _marks)
            mark.Scale = new Vector3(1 + burnt * 0.7f, 0.7f + burnt * 1.1f, 1);
        foreach (Node3D frame in _charredFrames)
            frame.Visible = cell.Damage >= DamageLevel.Burnt;

        // Hinter heilen Scheiben ist das Feuer nur zu sehen, erst durch geplatzte schlagen Flammen heraus.
        ShowFire(burning, intensity, !_isEnclosed || cell.HasBrokenWindows, (float)cell.Smoke, cell.Embers > 0);
    }

    /// <param name="isOpen">Schlagen die Flammen sichtbar heraus?</param>
    /// <param name="smoulders">Es raucht auch ohne Flammen noch.</param>
    public void ShowFire(bool burning, float intensity, bool isOpen, float density, bool smoulders)
    {
        foreach (CpuParticles3D flames in _flames)
        {
            flames.Emitting = burning && isOpen;
            flames.ScaleAmountMin = 0.45f + intensity * 0.6f;
            flames.ScaleAmountMax = 0.8f + intensity * 1.2f;
        }

        foreach (CpuParticles3D sparks in _sparks)
            sparks.Emitting = burning && isOpen && intensity > 0.4f;

        foreach (CpuParticles3D smoke in _smoke)
        {
            smoke.Gravity = Drift;
            // Über Glutnestern steigt auch ohne Flammen noch dünner Rauch auf.
            smoke.Emitting = density > VisibleSmoke || smoulders;
            smoke.ScaleAmountMax = (isOpen ? 1.3f : 0.7f) + density * (isOpen ? 1.9f : 1.0f);
        }

        float flicker = 0.85f + 0.15f * Mathf.Sin((float)_seconds * 17) * Mathf.Sin((float)_seconds * 7.3f);
        foreach (OmniLight3D light in _lights)
        {
            light.Visible = burning;
            light.LightEnergy = (1.2f + intensity * 4.5f) * flicker * (isOpen ? 1 : 0.45f);
        }
    }

    private void AddWindow(Transform3D place, Vector2 size)
    {
        // Das Viereck blickt nach +Z, die Außenseite der Wand liegt bei -Z.
        Transform3D outward = place.RotatedLocal(Vector3.Up, Mathf.Pi);
        AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = size - Vector2.One * 0.06f },
            Transform = outward.TranslatedLocal(new Vector3(0, 0, PaneDistance)),
            MaterialOverride = _window,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        // Die Fahne wächst von der Fensterkante nach oben, deshalb liegt ihr Ursprung unten.
        var mark = new Node3D { Transform = outward.TranslatedLocal(new Vector3(0, size.Y / 2 - 0.6f, 0.10f)) };
        AddChild(mark);
        _marks.Add(mark);
        mark.AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(size.X * 1.7f, 2.6f) },
            Position = Vector3.Up * 1.3f,
            MaterialOverride = _soot,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        MeshInstance3D frame = CreateCharredFrame(size);
        frame.Transform = outward;
        frame.Visible = false;
        _charredFrames.Add(frame);
        AddChild(frame);

        Vector3 top = place.Origin + Vector3.Up * size.Y * 0.3f;
        AddFire(place.Origin + Vector3.Down * 0.25f - place.Basis.Z * FlameDistance, top - place.Basis.Z * SmokeDistance);
    }

    /// <summary>Verkohlte Leibung mit schiefen Resten der Sprossen.</summary>
    private static MeshInstance3D CreateCharredFrame(Vector2 size)
    {
        var surfaces = new SurfaceBuilder();
        foreach (float side in new[] { -1f, 1f })
        {
            surfaces.Box(CityMaterials.Char, new Vector3(side * size.X / 2, 0, 0.05f), new Vector3(0.12f, size.Y + 0.12f, 0.12f));
            surfaces.Box(CityMaterials.Char, new Vector3(0, side * size.Y / 2, 0.05f), new Vector3(size.X + 0.12f, 0.12f, 0.12f));
        }

        Vector3 tilted = new Vector3(0.25f, 1, 0).Normalized();
        surfaces.Box(CityMaterials.Char, new Vector3(0.08f, -size.Y * 0.18f, 0.07f), tilted.Cross(Vector3.Back), tilted, new Vector3(0.07f, size.Y * 0.62f, 0.06f));
        return surfaces.Build("Rahmen");
    }

    private void AddFire(Vector3 flamePlace, Vector3 smokePlace)
    {
        CpuParticles3D flames = ParticleFactory.CreateFlames();
        flames.Position = flamePlace;
        _flames.Add(flames);
        AddChild(flames);

        CpuParticles3D sparks = ParticleFactory.CreateSparks();
        sparks.Position = flamePlace;
        _sparks.Add(sparks);
        AddChild(sparks);

        CpuParticles3D smoke = ParticleFactory.CreateSmoke();
        smoke.Position = smokePlace;
        _smoke.Add(smoke);
        AddChild(smoke);
    }

    private void AddLight(Vector3 place)
    {
        var light = new OmniLight3D { Position = place, LightColor = new Color(1, 0.48f, 0.16f), OmniRange = 13, OmniAttenuation = 1.2f, Visible = false };
        _lights.Add(light);
        AddChild(light);
    }
}
