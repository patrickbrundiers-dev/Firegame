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
    private const int HoseSides = 5;

    private readonly ImmediateMesh _lines = new();
    private Func<IEnumerable<List<Vector3>>> _paths;
    private float _width;
    private bool _markEnd;
    private bool _rounded;

    /// <param name="paths">Liefert in jedem Bild die Punkte aller Linien.</param>
    /// <param name="markEnd">Zeichnet am letzten Punkt eine Raute.</param>
    /// <param name="rounded">Zeichnet statt einer flachen Linie einen plastischen Schlauch, der Licht und Schatten zeigt.</param>
    public void Initialize(Func<IEnumerable<List<Vector3>>> paths, Color color, float width, bool markEnd, bool rounded = false)
    {
        _rounded = rounded;
        _paths = paths;
        _width = width;
        _markEnd = markEnd;
        ProcessMode = ProcessModeEnum.Always;
        CastShadow = ShadowCastingSetting.Off;
        Mesh = _lines;
        MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = color,
            ShadingMode = rounded ? BaseMaterial3D.ShadingModeEnum.PerPixel : BaseMaterial3D.ShadingModeEnum.Unshaded,
            Roughness = 0.8f,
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
        if (!_rounded)
        {
            AddQuad(from - side, from + side, to + side, to - side);
            return;
        }

        // Halber Schlauchquerschnitt, die Unterseite liegt auf dem Boden.
        for (int i = 0; i < HoseSides; i++)
        {
            Vector3 a = Around(side, i);
            Vector3 b = Around(side, i + 1);
            foreach ((Vector3 end, Vector3 offset) in new[] { (from, a), (from, b), (to, b), (from, a), (to, b), (to, a) })
            {
                _lines.SurfaceSetNormal(offset.Normalized());
                _lines.SurfaceAddVertex(end + offset);
            }
        }
    }

    private static Vector3 Around(Vector3 side, int step)
    {
        float angle = Mathf.Pi * step / HoseSides;
        return side * Mathf.Cos(angle) + Vector3.Up * (side.Length() * 1.6f * Mathf.Sin(angle));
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
