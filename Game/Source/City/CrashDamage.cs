using System.Collections.Generic;
using System.Linq;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Seite, an der ein Fahrzeug getroffen wurde.</summary>
public enum CrashSide
{
    Front,
    Left,
    Rear
}

/// <summary>Ein Aufprall in den Maßen des Modells.</summary>
/// <param name="Point">Mitte des Aufpralls.</param>
/// <param name="Push">So weit wird das Blech in der Mitte eingedrückt.</param>
/// <param name="Reach">Halbachsen des Bereichs, der sich verformt.</param>
public readonly record struct Impact(Vector3 Point, Vector3 Push, Vector3 Reach)
{
    /// <summary>1 in der Mitte des Aufpralls, 0 außerhalb des verformten Bereichs.</summary>
    public float WeightAt(Vector3 point)
    {
        float share = Mathf.Clamp(1 - ((point - Point) / Reach).Length(), 0, 1);
        return share * share * (3 - 2 * share);
    }

    /// <summary>Reicht der verformte Bereich bis an die Strecke zwischen zwei Punkten?</summary>
    public bool Touches(Vector3 a, Vector3 b)
    {
        Vector3 from = (a - Point) / Reach;
        Vector3 way = (b - Point) / Reach - from;
        float share = Mathf.Clamp(-from.Dot(way) / Mathf.Max(way.LengthSquared(), 1e-6f), 0, 1);
        return (from + way * share).LengthSquared() < 1;
    }
}

/// <summary>
/// Verformt ein Fahrzeugmodell nach einem Aufprall: Das Blech wird eingedrückt und wirft Falten, Leuchten brechen heraus, Räder stehen schief.
/// </summary>
public static class CrashDamage
{
    private const float LongestEdge = 0.15f;
    private const float CreaseDepth = 0.055f;
    private const float HoodLift = 0.17f;
    private const float BeltLine = 0.6f;
    private const float WeightOfBrokenLamp = 0.5f;
    private const float WheelTurn = 0.55f;

    /// <summary>Teile, die beim Aufprall splittern und herausfallen.</summary>
    private static readonly string[] Lamps = { "Scheinwerferglas", "Scheinwerfer", "Ruecklicht" };

    private static readonly string[] Wheels = { "Gummi", "Felge" };

    private static readonly Shader CrackedGlass = GD.Load<Shader>("res://Assets/Shader/glasbruch.gdshader");

    /// <summary>Kratzer und blankes Blech rund um den Aufprall, als zweiter Durchgang über dem Lack.</summary>
    public static readonly ShaderMaterial Scratches = new() { ResourceName = "Kratzer", Shader = GD.Load<Shader>("res://Assets/Shader/kratzer.gdshader") };

    /// <summary>Gesplitterte Scheibe.</summary>
    /// <param name="cracks">Höchstens drei Stellen, von denen Risse ausgehen, mit ihrer Reichweite in Metern als viertem Wert.</param>
    public static ShaderMaterial CreateCrackedGlass(params Vector4[] cracks)
    {
        var glass = new ShaderMaterial { ResourceName = "Glasbruch", Shader = CrackedGlass };
        glass.SetShaderParameter("treffer", cracks);
        glass.SetShaderParameter("anzahl", cracks.Length);
        return glass;
    }

    /// <summary>Liefert eine verformte Kopie. Die zweite Texturkoordinate trägt, wie stark eine Stelle getroffen ist.</summary>
    /// <param name="materials">Ein Material je Oberfläche.</param>
    public static ArrayMesh Apply(Mesh whole, IReadOnlyList<Material> materials, params Impact[] impacts)
    {
        var result = new ArrayMesh();
        for (int i = 0; i < whole.GetSurfaceCount(); i++)
        {
            string name = whole.SurfaceGetMaterial(i)?.ResourceName ?? "";
            var surface = new Surface(whole.SurfaceGetArrays(i));
            if (Wheels.Contains(name))
                surface.MoveWheels(impacts);
            else
                surface.Dent(impacts, dropsBroken: Lamps.Contains(name));
            if (surface.AddTo(result))
                result.SurfaceSetMaterial(result.GetSurfaceCount() - 1, materials[i]);
        }

        return result;
    }

    /// <summary>Lässt alle Dreiecke weg, die ganz im Zylinder eines Rads liegen. Das geht mit jedem Modell, egal wie seine Teile heißen.</summary>
    public static ArrayMesh WithoutWheel(Mesh whole, IReadOnlyList<Material> materials, Vector3 hub)
    {
        const float radius = 0.40f;
        const float halfWidth = 0.32f;
        bool IsWheel(Vector3 point) => Mathf.Abs(point.X - hub.X) < halfWidth && new Vector2(point.Y - hub.Y, point.Z - hub.Z).Length() < radius;

        var result = new ArrayMesh();
        for (int i = 0; i < whole.GetSurfaceCount(); i++)
        {
            Godot.Collections.Array arrays = whole.SurfaceGetArrays(i);
            Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            Variant order = arrays[(int)Mesh.ArrayType.Index];
            int[] indices = order.VariantType == Variant.Type.Nil ? Enumerable.Range(0, points.Length).ToArray() : order.AsInt32Array();
            int[] kept = indices.Chunk(3).Where(corners => !corners.All(corner => IsWheel(points[corner]))).SelectMany(corners => corners).ToArray();
            if (kept.Length == 0)
                continue;
            arrays[(int)Mesh.ArrayType.Index] = kept;
            result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            result.SurfaceSetMaterial(result.GetSurfaceCount() - 1, materials[i]);
        }

        return result;
    }

    private static float WeightAt(Impact[] impacts, Vector3 point) => impacts.Max(impact => impact.WeightAt(point));

    private static Vector3 Displaced(Impact[] impacts, Vector3 point)
    {
        Vector3 moved = point;
        foreach (Impact impact in impacts)
        {
            float weight = impact.WeightAt(point);
            if (weight <= 0)
                continue;
            float crease = CreaseAt(point);
            moved += impact.Push * weight * (0.88f + 0.24f * crease);
            // Das Blech weicht in Falten aus, am stärksten quer zum Stoß.
            Vector3 across = new Vector3(1, 1, 1) - impact.Push.Normalized().Abs() * 0.4f;
            moved += new Vector3(CreaseAt(point + new Vector3(3.1f, 0, 0)), CreaseAt(point + new Vector3(0, 0, 5.7f)), crease) * across * CreaseDepth * weight;
            // Hauben und Deckel stellen sich zum Dach hin auf.
            float lift = Mathf.SmoothStep(BeltLine, BeltLine + 0.25f, point.Y) * Mathf.SmoothStep(1.25f, 1.0f, point.Y);
            if (Mathf.Abs(impact.Push.Z) > Mathf.Abs(impact.Push.X))
                moved += Vector3.Up * lift * HoodLift * weight * (1 - weight) * 4;
        }

        return new Vector3(moved.X, Mathf.Max(moved.Y, 0.02f), moved.Z);
    }

    /// <summary>Scharfe Grate und Täler zwischen -1 und 1.</summary>
    private static float CreaseAt(Vector3 point) =>
        (Fold(point.X * 1.9f + point.Y * 2.6f + point.Z * 1.1f) + Fold(point.X * -2.7f + point.Y * 1.3f + point.Z * 2.2f + 0.37f)
            + 0.6f * Fold(point.X * 4.1f - point.Y * 3.3f + point.Z * 4.6f + 0.71f)) / 2.6f;

    private static float Fold(float at) => Mathf.Abs(at - Mathf.Floor(at) - 0.5f) * 4 - 1;

    /// <summary>Eine Oberfläche als lose Dreiecke, damit sich jede Falte einzeln abzeichnet.</summary>
    private sealed class Surface
    {
        private readonly List<Vertex> _corners = new();
        private List<Vertex> _dented;

        public Surface(Godot.Collections.Array arrays)
        {
            Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            Vector3[] normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            Vector2[] uvs = arrays[(int)Mesh.ArrayType.TexUV].VariantType == Variant.Type.Nil ? new Vector2[points.Length] : arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            Variant order = arrays[(int)Mesh.ArrayType.Index];
            IEnumerable<int> indices = order.VariantType == Variant.Type.Nil ? Enumerable.Range(0, points.Length) : order.AsInt32Array();
            _corners.AddRange(indices.Select(i => new Vertex(points[i], normals[i], uvs[i], 0)));
        }

        public void Dent(Impact[] impacts, bool dropsBroken)
        {
            _dented = new List<Vertex>(_corners.Count);
            for (int i = 0; i < _corners.Count; i += 3)
                Divide(impacts, _corners[i], _corners[i + 1], _corners[i + 2], dropsBroken);
        }

        /// <summary>Räder bleiben rund, sie werden nur mitgeschoben und verdreht.</summary>
        public void MoveWheels(Impact[] impacts)
        {
            _dented = _corners.Select(corner =>
            {
                Vector3 hub = HubOf(corner.Point);
                float weight = WeightAt(impacts, hub);
                Vector3 push = impacts.Aggregate(Vector3.Zero, (sum, impact) => sum + impact.Push * impact.WeightAt(hub));
                var turn = new Basis(Vector3.Up, -Mathf.Sign(hub.X) * weight * WheelTurn) * new Basis(Vector3.Back, Mathf.Sign(hub.X) * weight * WheelTurn * 0.5f);
                return new Vertex(turn * (corner.Point - hub) + hub + push, turn * corner.Normal, corner.Uv, 0);
            }).ToList();
        }

        public bool AddTo(ArrayMesh mesh)
        {
            if (_dented.Count == 0)
                return false;

            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _dented.Select(corner => corner.Point).ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _dented.Select(corner => corner.Normal).ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _dented.Select(corner => corner.Uv).ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = _dented.Select(corner => new Vector2(corner.Weight, 0)).ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return true;
        }

        /// <summary>
        /// Teilt lange Kanten im Bereich des Aufpralls. Ob eine Kante geteilt wird, hängt nur an ihren Enden, damit zwischen Nachbarn kein Spalt entsteht.
        /// </summary>
        private void Divide(Impact[] impacts, Vertex a, Vertex b, Vertex c, bool dropsBroken)
        {
            bool ab = IsLong(impacts, a, b);
            bool bc = IsLong(impacts, b, c);
            bool ca = IsLong(impacts, c, a);
            if (ab && bc && ca)
            {
                (Vertex x, Vertex y, Vertex z) = (Middle(a, b), Middle(b, c), Middle(c, a));
                Divide(impacts, a, x, z, dropsBroken);
                Divide(impacts, x, b, y, dropsBroken);
                Divide(impacts, z, y, c, dropsBroken);
                Divide(impacts, x, y, z, dropsBroken);
            }
            else if (ab && !(bc && LengthOf(b, c) > LengthOf(a, b)) && !(ca && LengthOf(c, a) > LengthOf(a, b)))
            {
                Vertex x = Middle(a, b);
                Divide(impacts, a, x, c, dropsBroken);
                Divide(impacts, x, b, c, dropsBroken);
            }
            else if (bc && !(ca && LengthOf(c, a) > LengthOf(b, c)))
            {
                Vertex x = Middle(b, c);
                Divide(impacts, a, b, x, dropsBroken);
                Divide(impacts, a, x, c, dropsBroken);
            }
            else if (ca)
            {
                Vertex x = Middle(c, a);
                Divide(impacts, a, b, x, dropsBroken);
                Divide(impacts, x, b, c, dropsBroken);
            }
            else
            {
                Add(impacts, a, b, c, dropsBroken);
            }
        }

        private void Add(Impact[] impacts, Vertex a, Vertex b, Vertex c, bool dropsBroken)
        {
            float weight = WeightAt(impacts, (a.Point + b.Point + c.Point) / 3);
            if (dropsBroken && weight > WeightOfBrokenLamp)
                return;

            (Vector3 p, Vector3 q, Vector3 r) = (Displaced(impacts, a.Point), Displaced(impacts, b.Point), Displaced(impacts, c.Point));
            // Vorderseiten laufen im Uhrzeigersinn.
            Vector3 face = (r - p).Cross(q - p).Normalized();
            float crumpled = Mathf.Min(1, weight * 2.5f);
            _dented.Add(Bent(impacts, a, p, face, crumpled));
            _dented.Add(Bent(impacts, b, q, face, crumpled));
            _dented.Add(Bent(impacts, c, r, face, crumpled));
        }

        private static Vertex Bent(Impact[] impacts, Vertex corner, Vector3 point, Vector3 face, float crumpled)
        {
            Vector3 normal = face.LengthSquared() < 0.5f || face.Dot(corner.Normal) < -0.5f ? corner.Normal : corner.Normal.Lerp(face, crumpled).Normalized();
            return new Vertex(point, normal, corner.Uv, WeightAt(impacts, corner.Point));
        }

        private static bool IsLong(Impact[] impacts, Vertex a, Vertex b) =>
            LengthOf(a, b) > LongestEdge && impacts.Any(impact => impact.Touches(a.Point, b.Point));

        private static float LengthOf(Vertex a, Vertex b) => a.Point.DistanceTo(b.Point);

        private static Vertex Middle(Vertex a, Vertex b) => new((a.Point + b.Point) / 2, (a.Normal + b.Normal).Normalized(), (a.Uv + b.Uv) / 2, 0);

        private static Vector3 HubOf(Vector3 point) => new(Mathf.Sign(point.X) * 0.8f, 0.32f, Mathf.Sign(point.Z) * 1.4f);
    }

    private readonly record struct Vertex(Vector3 Point, Vector3 Normal, Vector2 Uv, float Weight);
}
