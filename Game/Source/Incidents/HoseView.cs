using System.Collections.Generic;
using System.Linq;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Ein Schlauch, der gerade zu sehen sein soll.</summary>
/// <param name="Key">Bleibt für denselben Schlauch gleich.</param>
/// <param name="HasWater">Ohne Wasser liegt der Schlauch flach.</param>
public sealed record HoseLine(string Key, List<Vector3> Points, bool IsMain, bool HasWater);

/// <summary>Zeichnet Schläuche mit Gewebe und Kupplungen. Ein Netz entsteht nur neu, wenn sich der Schlauch bewegt hat.</summary>
public partial class HoseView : Node3D
{
    /// <summary>B-Schlauch mit 75 mm und C-Schlauch mit 52 mm Durchmesser, wie der Verteiler um ein Fünftel vergrößert.</summary>
    public const float MainRadius = 0.045f;
    public const float AttackRadius = 0.031f;

    /// <summary>So lang ist ein einzelner Schlauch, danach folgt die nächste Kupplung.</summary>
    private const float SectionLength = 20;
    private const float SmallestMove = 0.03f;

    private readonly Dictionary<string, (HoseLine Line, MeshInstance3D Node)> _hoses = new();

    public static float RadiusOf(bool isMain) => isMain ? MainRadius : AttackRadius;

    public void Show(IEnumerable<HoseLine> lines)
    {
        var shown = new HashSet<string>();
        foreach (HoseLine line in lines.Where(line => line.Points.Count > 1))
        {
            shown.Add(line.Key);
            if (_hoses.TryGetValue(line.Key, out (HoseLine Line, MeshInstance3D Node) known))
            {
                if (!IsSame(known.Line, line))
                {
                    known.Node.Mesh = MeshOf(line);
                    _hoses[line.Key] = (line, known.Node);
                }

                continue;
            }

            var node = new MeshInstance3D { Mesh = MeshOf(line) };
            AddChild(node);
            _hoses.Add(line.Key, (line, node));
        }

        foreach (string key in _hoses.Keys.Where(key => !shown.Contains(key)).ToList())
        {
            _hoses[key].Node.QueueFree();
            _hoses.Remove(key);
        }
    }

    private static bool IsSame(HoseLine a, HoseLine b) =>
        a.HasWater == b.HasWater && a.Points.Count == b.Points.Count
        && a.Points.Zip(b.Points).All(pair => pair.First.DistanceSquaredTo(pair.Second) < SmallestMove * SmallestMove);

    private static ArrayMesh MeshOf(HoseLine line)
    {
        var surfaces = new SurfaceBuilder();
        float radius = RadiusOf(line.IsMain);
        surfaces.Hose(CityMaterials.HoseFabric(line.IsMain), line.Points, line.HasWater ? radius : radius * 1.45f, line.HasWater ? radius : radius * 0.3f);
        HoseCoupling.Add(surfaces, line.Points[0], line.Points[1] - line.Points[0], radius);
        HoseCoupling.Add(surfaces, line.Points[^1], line.Points[^2] - line.Points[^1], radius);

        float next = SectionLength;
        float length = 0;
        for (int i = 1; i + 1 < line.Points.Count; i++)
        {
            length += line.Points[i].DistanceTo(line.Points[i - 1]);
            if (length < next)
                continue;

            Vector3 way = line.Points[i + 1] - line.Points[i];
            HoseCoupling.Add(surfaces, line.Points[i], way, radius);
            HoseCoupling.Add(surfaces, line.Points[i], -way, radius);
            next += SectionLength;
        }

        return surfaces.BuildMesh();
    }
}
