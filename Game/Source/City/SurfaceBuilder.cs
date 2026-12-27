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

    /// <summary>Waagerechte Fläche, von oben sichtbar.</summary>
    public void Floor(Material material, Vector3 center, float width, float depth)
    {
        var x = new Vector3(width / 2, 0, 0);
        var z = new Vector3(0, 0, depth / 2);
        Quad(material, center - x + z, center + x + z, center + x - z, center - x - z);
    }

    public MeshInstance3D Build(string name)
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

        return new MeshInstance3D { Name = name, Mesh = mesh };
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
