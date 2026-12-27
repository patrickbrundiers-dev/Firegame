using System.Collections.Generic;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Sammelt Flächen nach Material und macht daraus ein einziges Netz. UV liegt in Metern vor.</summary>
public sealed class SurfaceBuilder
{
    private readonly Dictionary<Material, Surface> _surfaces = new();

    /// <summary>Viereck, von außen gesehen ab links unten gegen den Uhrzeigersinn.</summary>
    public void Quad(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool unitUv = false, Color? color = null)
    {
        Vector3 right = b - a;
        Vector3 up = d - a;
        Vector3 normal = right.Cross(up).Normalized();
        Vector3 axisU = right.Normalized();
        Vector3 axisV = normal.Cross(axisU);
        Vector2 Uv(Vector3 p) => new(p.Dot(axisU), p.Dot(axisV));
        Surface surface = SurfaceOf(material);
        int first = surface.Vertices.Count;
        surface.Vertices.AddRange(new[] { a, b, c, d });
        surface.Uvs.AddRange(unitUv ? new[] { Vector2.Zero, Vector2.Right, Vector2.One, Vector2.Down } : new[] { Uv(a), Uv(b), Uv(c), Uv(d) });
        for (int i = 0; i < 4; i++)
        {
            surface.Normals.Add(normal);
            surface.Colors.Add(color ?? Colors.White);
        }

        surface.Indices.AddRange(new[] { first, first + 3, first + 2, first, first + 2, first + 1 });
    }

    public void Box(Material material, Vector3 center, Vector3 size) => Box(material, center, Vector3.Right, Vector3.Up, size);

    /// <param name="right">Richtung der Breite, waagerecht.</param>
    /// <param name="up">Richtung der Höhe.</param>
    /// <param name="size">Breite, Höhe, Tiefe.</param>
    public void Box(Material material, Vector3 center, Vector3 right, Vector3 up, Vector3 size)
    {
        Vector3 x = right * size.X / 2;
        Vector3 y = up * size.Y / 2;
        Vector3 z = right.Cross(up) * size.Z / 2;
        Quad(material, center - x - y + z, center + x - y + z, center + x + y + z, center - x + y + z);
        Quad(material, center + x - y - z, center - x - y - z, center - x + y - z, center + x + y - z);
        Quad(material, center + x - y + z, center + x - y - z, center + x + y - z, center + x + y + z);
        Quad(material, center - x - y - z, center - x - y + z, center - x + y + z, center - x + y - z);
        Quad(material, center - x + y + z, center + x + y + z, center + x + y - z, center - x + y - z);
        Quad(material, center - x - y - z, center + x - y - z, center + x - y + z, center - x - y + z);
    }

    /// <summary>Drehkörper um eine Achse, zum Beispiel ein Rohr oder eine Kupplung.</summary>
    /// <param name="profile">Radius und Lage entlang der Achse, in Achsrichtung geordnet.</param>
    /// <param name="smooth">Glatte statt kantiger Übergänge zwischen den Abschnitten des Profils.</param>
    public void Lathe(Material material, Vector3 origin, Vector3 axis, int sides, bool smooth, params Vector2[] profile)
    {
        axis = axis.Normalized();
        Vector3 across = axis.Cross(Mathf.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        Vector3 third = axis.Cross(across);
        Vector2 SlopeOf(int part)
        {
            Vector2 way = profile[part + 1] - profile[part];
            return new Vector2(way.Y, -way.X).Normalized();
        }

        for (int part = 0; part + 1 < profile.Length; part++)
        {
            Vector2 own = SlopeOf(part);
            Vector2 before = smooth && part > 0 ? (own + SlopeOf(part - 1)).Normalized() : own;
            Vector2 after = smooth && part + 2 < profile.Length ? (own + SlopeOf(part + 1)).Normalized() : own;
            Grid(material, 2, sides, (row, side) =>
            {
                float angle = Mathf.Tau * side / sides;
                Vector3 outward = across * Mathf.Cos(angle) + third * Mathf.Sin(angle);
                Vector2 point = profile[part + row];
                Vector2 normal = row == 0 ? before : after;
                return (origin + outward * point.X + axis * point.Y, outward * normal.X + axis * normal.Y, new Vector2(angle * point.X, point.Y));
            });
        }
    }

    /// <summary>Ring mit rundem Querschnitt, zum Beispiel der Kranz eines Handrads.</summary>
    public void Ring(Material material, Vector3 center, Vector3 axis, float radius, float thickness)
    {
        const int around = 8;
        var profile = new Vector2[around + 1];
        for (int i = 0; i <= around; i++)
        {
            float angle = Mathf.Tau * i / around - Mathf.Pi / 2;
            profile[i] = new Vector2(radius + Mathf.Cos(angle) * thickness, Mathf.Sin(angle) * thickness);
        }

        Lathe(material, center, axis, 20, true, profile);
    }

    /// <summary>Schlauch entlang einer Linie. UV: einmal um den Schlauch, Meter entlang der Linie.</summary>
    /// <param name="halfWidth">Halbe Breite, größer als die halbe Höhe, solange der Schlauch leer ist.</param>
    public void Hose(Material material, IReadOnlyList<Vector3> points, float halfWidth, float halfHeight)
    {
        const int sides = 10;
        var lengths = new float[points.Count];
        var frames = new (Vector3 Side, Vector3 Up)[points.Count];
        Vector3 side = Vector3.Right;
        for (int i = 0; i < points.Count; i++)
        {
            if (i > 0)
                lengths[i] = lengths[i - 1] + points[i].DistanceTo(points[i - 1]);
            Vector3 way = (points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]).Normalized();
            Vector3 across = way.Cross(Vector3.Up);
            if (across.LengthSquared() > 0.02f)
                side = across.Normalized();
            frames[i] = (side, side.Cross(way).Normalized());
        }

        Grid(material, points.Count, sides, (row, step) =>
        {
            float angle = Mathf.Tau * step / sides;
            (Vector3 right, Vector3 up) = frames[row];
            Vector3 normal = (right * Mathf.Cos(angle) * halfHeight + up * Mathf.Sin(angle) * halfWidth).Normalized();
            return (points[row] + right * Mathf.Cos(angle) * halfWidth + up * Mathf.Sin(angle) * halfHeight, normal, new Vector2((float)step / sides, lengths[row]));
        });
    }

    /// <summary>Gitter aus Reihen mit je einem Punkt mehr als Seiten, damit die Textur an der Naht stimmt.</summary>
    private void Grid(Material material, int rows, int sides, System.Func<int, int, (Vector3 Point, Vector3 Normal, Vector2 Uv)> at)
    {
        Surface surface = SurfaceOf(material);
        int first = surface.Vertices.Count;
        for (int row = 0; row < rows; row++)
        {
            for (int side = 0; side <= sides; side++)
            {
                (Vector3 point, Vector3 normal, Vector2 uv) = at(row, side);
                surface.Vertices.Add(point);
                surface.Normals.Add(normal);
                surface.Uvs.Add(uv);
                surface.Colors.Add(Colors.White);
            }
        }

        for (int row = 0; row + 1 < rows; row++)
        {
            for (int side = 0; side < sides; side++)
            {
                int a = first + row * (sides + 1) + side;
                int b = a + sides + 1;
                // Vorderseiten laufen von außen gesehen im Uhrzeigersinn.
                bool facesOut = (surface.Vertices[b + 1] - surface.Vertices[a]).Cross(surface.Vertices[b] - surface.Vertices[a + 1])
                    .Dot(surface.Normals[a] + surface.Normals[b + 1]) > 0;
                surface.Indices.AddRange(facesOut ? new[] { a, b, b + 1, a, b + 1, a + 1 } : new[] { a, b + 1, b, a, a + 1, b + 1 });
            }
        }
    }

    /// <summary>Waagerechte Fläche, von oben sichtbar.</summary>
    public void Floor(Material material, Vector3 center, float width, float depth)
    {
        var x = new Vector3(width / 2, 0, 0);
        var z = new Vector3(0, 0, depth / 2);
        Quad(material, center - x + z, center + x + z, center + x - z, center - x - z);
    }

    public MeshInstance3D Build(string name) => new() { Name = name, Mesh = BuildMesh() };

    public ArrayMesh BuildMesh()
    {
        var mesh = new ArrayMesh();
        foreach ((Material material, Surface surface) in _surfaces)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = surface.Vertices.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = surface.Normals.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = surface.Uvs.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = surface.Colors.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = surface.Indices.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
        }

        return mesh;
    }

    private Surface SurfaceOf(Material material)
    {
        if (!_surfaces.TryGetValue(material, out Surface surface))
            _surfaces.Add(material, surface = new Surface());
        return surface;
    }

    private sealed class Surface
    {
        public readonly List<Vector3> Vertices = new();
        public readonly List<Vector3> Normals = new();
        public readonly List<Vector2> Uvs = new();
        public readonly List<Color> Colors = new();
        public readonly List<int> Indices = new();
    }
}
