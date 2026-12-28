using System.Collections.Generic;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Zeigt, wo das Feuer durch das Dach gebrannt ist. Die Löcher wachsen über ausgebrannten Räumen im obersten Geschoss.</summary>
public sealed class RoofHoles
{
    /// <summary>So viele Löcher kennt der Shader.</summary>
    private const int Most = 12;
    private const float ShareOfFuelLeft = 0.55f;
    private const float SmallestChange = 0.03f;

    private readonly Incident _incident;
    private readonly ShaderMaterial _material;
    private readonly List<FireCell> _cells = new();
    private readonly float[] _shown;

    public RoofHoles(Incident incident, Node3D shell)
    {
        _incident = incident;
        foreach (FireCell cell in incident.Fire.Cells)
        {
            if (cell.Floor == incident.Fire.Floors - 1 && _cells.Count < Most)
                _cells.Add(cell);
        }

        _shown = new float[_cells.Count];
        if (shell.FindChild(BuildingBuilder.Roof, false, false) is not MeshInstance3D roof)
            return;

        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shader/dachloch.gdshader") };
        _material.SetShaderParameter("rauschen", GD.Load<Texture2D>("res://Assets/Stadt/rauschen.png"));
        roof.MaterialOverlay = _material;
    }

    public void Show()
    {
        if (_material == null)
            return;

        bool changed = false;
        for (int i = 0; i < _cells.Count; i++)
        {
            float state = StateOf(_cells[i]);
            changed |= Mathf.Abs(state - _shown[i]) > SmallestChange;
        }

        if (!changed)
            return;

        var holes = new Vector4[_cells.Count];
        float largest = Mathf.Min((float)_incident.Area.Width / _incident.Fire.Columns, (float)_incident.Area.Depth) * 0.42f;
        for (int i = 0; i < _cells.Count; i++)
        {
            _shown[i] = StateOf(_cells[i]);
            Vector3 place = new MapPoint(_incident.SouthSideOf(_cells[i]).X, _incident.Area.Center.Z).ToWorld();
            holes[i] = new Vector4(place.X, place.Z, largest * OpeningOf(_cells[i]), GlowOf(_cells[i]));
        }

        _material.SetShaderParameter("loch", holes);
        _material.SetShaderParameter("anzahl", holes.Length);
    }

    private static float StateOf(FireCell cell) => OpeningOf(cell) + GlowOf(cell) * 0.5f;

    /// <summary>0, solange das Dach dicht ist, 1 bei vollständig ausgebranntem Raum.</summary>
    private static float OpeningOf(FireCell cell) => Mathf.Clamp((ShareOfFuelLeft - (float)cell.Fuel) / ShareOfFuelLeft, 0, 1);

    private static float GlowOf(FireCell cell) => cell.State == FireCellState.Burning ? 0.4f + 0.6f * (float)cell.Intensity : (float)cell.Embers * 0.25f;
}
