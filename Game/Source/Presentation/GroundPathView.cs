using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Zeichnet Linien auf den Boden, zum Beispiel Wege oder Schläuche.</summary>
public partial class GroundPathView : MeshInstance3D
{
    private const float MarkerRadius = 0.45f;
    private const float HeightAboveGround = 0.12f;

    private readonly ImmediateMesh _lines = new();
    private Func<IEnumerable<List<Vector3>>> _paths;
    private float _width;
    private bool _markEnd;

    /// <param name="paths">Liefert in jedem Bild die Punkte aller Linien.</param>
    /// <param name="markEnd">Zeichnet am letzten Punkt eine Raute.</param>
    public void Initialize(Func<IEnumerable<List<Vector3>>> paths, Color color, float width, bool markEnd)
    {
        _paths = paths;
        _width = width;
        _markEnd = markEnd;
        ProcessMode = ProcessModeEnum.Always;
        CastShadow = ShadowCastingSetting.Off;
        Mesh = _lines;
        MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = color,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
    }

    public override void _Process(double delta)
    {
        _lines.ClearSurfaces();
        List<List<Vector3>> paths = _paths().Where(path => path.Count > 1).ToList();
        if (paths.Count == 0)
            return;

        _lines.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        foreach (List<Vector3> path in paths)
        {
            for (int i = 1; i < path.Count; i++)
                AddLine(path[i - 1], path[i]);
            if (_markEnd)
                AddMarker(path[^1]);
        }

        _lines.SurfaceEnd();
    }

    private void AddLine(Vector3 from, Vector3 to)
    {
        Vector3 side = (to - from).Cross(Vector3.Up).Normalized() * (_width / 2);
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
