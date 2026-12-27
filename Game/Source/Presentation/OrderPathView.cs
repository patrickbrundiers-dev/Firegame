using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Selection;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Zeichnet Weg und Zielpunkt der ausgewählten Einsatzkräfte auf den Boden.</summary>
public partial class OrderPathView : MeshInstance3D
{
    private const float LineWidth = 0.18f;
    private const float MarkerRadius = 0.45f;
    private const float HeightAboveGround = 0.12f;

    private readonly ImmediateMesh _lines = new();
    private IReadOnlyCollection<FirefighterNode> _units;
    private UnitSelection _selection;

    public void Initialize(IReadOnlyCollection<FirefighterNode> units, UnitSelection selection)
    {
        _units = units;
        _selection = selection;
        ProcessMode = ProcessModeEnum.Always;
        CastShadow = ShadowCastingSetting.Off;
        Mesh = _lines;
        MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.75f, 0.1f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
    }

    public override void _Process(double delta)
    {
        _lines.ClearSurfaces();
        List<List<Vector3>> paths = _units
            .Where(unit => _selection.Contains(unit.Unit.Id))
            .Select(unit => unit.RemainingPath.Prepend(unit.GlobalPosition).ToList())
            .Where(path => path.Count > 1)
            .ToList();
        if (paths.Count == 0)
            return;

        _lines.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        foreach (List<Vector3> path in paths)
        {
            for (int i = 1; i < path.Count; i++)
                AddLine(path[i - 1], path[i]);
            AddMarker(path[^1]);
        }

        _lines.SurfaceEnd();
    }

    private void AddLine(Vector3 from, Vector3 to)
    {
        Vector3 side = (to - from).Cross(Vector3.Up).Normalized() * (LineWidth / 2);
        AddQuad(from - side, from + side, to + side, to - side);
    }

    private void AddMarker(Vector3 center)
    {
        AddQuad(center + Vector3.Left * MarkerRadius, center + Vector3.Forward * MarkerRadius,
            center + Vector3.Right * MarkerRadius, center + Vector3.Back * MarkerRadius);
    }

    private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        foreach (Vector3 corner in new[] { a, b, c, a, c, d })
            _lines.SurfaceAddVertex(corner + Vector3.Up * HeightAboveGround);
    }
}
