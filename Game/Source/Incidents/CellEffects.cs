using System.Collections.Generic;
using FireCommand.Domain.Fire;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Fenster, Flammen und Rauch einer Einheit des Einsatzes.</summary>
public partial class CellEffects : Node3D
{
    private const double VisibleSmoke = 0.25;
    private const float WindowSpacing = 4.5f;

    /// <summary>Abstand zur Wand, damit Mauer und Dachüberstand die Effekte nicht abschneiden.</summary>
    private const float EffectDistance = 0.9f;

    private static readonly Color Glass = new(0.10f, 0.14f, 0.18f);
    private static readonly Color Soot = new(0.02f, 0.02f, 0.02f);
    private static readonly Color Glow = new(1f, 0.42f, 0.08f);

    private readonly StandardMaterial3D _window = new() { AlbedoColor = Glass, Roughness = 0.3f, EmissionEnabled = true, Emission = Glow };
    private readonly List<CpuParticles3D> _flames = new();
    private readonly List<CpuParticles3D> _smoke = new();

    /// <param name="facades">Außenwände der Wohnung, Blickrichtung ist jeweils -Z.</param>
    public static CellEffects Create(IEnumerable<Transform3D> facades)
    {
        var effects = new CellEffects();
        foreach (Transform3D facade in facades)
        {
            foreach (float side in new[] { -0.5f, 0.5f })
                effects.AddWindow(facade.TranslatedLocal(new Vector3(side * WindowSpacing, 0, 0)));
        }

        return effects;
    }

    /// <summary>Flammen und Rauch ohne Fenster, etwa für ein Auto.</summary>
    public static CellEffects CreateOpen(params Vector3[] places)
    {
        var effects = new CellEffects();
        foreach (Vector3 place in places)
            effects.AddFire(place);
        return effects;
    }

    public void Show(FireCell cell)
    {
        var intensity = (float)cell.Intensity;
        bool burning = cell.State == FireCellState.Burning;
        bool sooty = cell.State is FireCellState.Extinguished or FireCellState.BurntOut;
        _window.AlbedoColor = sooty ? Soot : Glass;
        _window.EmissionEnergyMultiplier = burning ? 0.5f + intensity * 2.5f : 0;

        foreach (CpuParticles3D flames in _flames)
        {
            flames.Emitting = burning;
            flames.ScaleAmountMin = 0.5f + intensity * 0.7f;
            flames.ScaleAmountMax = 0.9f + intensity * 1.4f;
        }

        foreach (CpuParticles3D smoke in _smoke)
        {
            smoke.Emitting = cell.Smoke > VisibleSmoke;
            smoke.ScaleAmountMax = 1.5f + (float)cell.Smoke * 2.5f;
        }
    }

    private void AddWindow(Transform3D place)
    {
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(1.8f, 1.7f, 0.12f) },
            Transform = place,
            MaterialOverride = _window
        });

        AddFire(place.Origin - place.Basis.Z * EffectDistance);
    }

    private void AddFire(Vector3 place)
    {
        CpuParticles3D flames = ParticleFactory.CreateFlames();
        flames.Position = place + Vector3.Down * 0.3f;
        _flames.Add(flames);
        AddChild(flames);

        CpuParticles3D smoke = ParticleFactory.CreateSmoke();
        smoke.Position = place + Vector3.Up * 0.7f;
        _smoke.Add(smoke);
        AddChild(smoke);
    }
}
