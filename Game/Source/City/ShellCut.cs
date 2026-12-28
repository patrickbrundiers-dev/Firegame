using System.Collections.Generic;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Schneidet eine Gebäudehülle waagerecht ab. Alles unter dem Schnitt behält Form und Material.</summary>
public static class ShellCut
{
    /// <param name="height">Höhe des Schnitts in der Welt.</param>
    /// <returns>Netz in Weltkoordinaten.</returns>
    public static MeshInstance3D Below(Node3D shell, float height)
    {
        var mesh = new ArrayMesh();
        foreach (MeshInstance3D part in PartsOf(shell))
        {
            for (int i = 0; i < part.Mesh.GetSurfaceCount(); i++)
                AddSurface(mesh, part, i, height);
        }

        return new MeshInstance3D { Name = "Schnitt", Mesh = mesh, TopLevel = true };
    }

    /// <summary>Teilt ein einzelnes Netz waagerecht und liefert eine der beiden Hälften in dessen eigenen Koordinaten.</summary>
    public static ArrayMesh Part(Mesh whole, IReadOnlyList<Material> materials, float height, bool above)
    {
        var mesh = new ArrayMesh();
        for (int i = 0; i < whole.GetSurfaceCount(); i++)
            AddSurface(mesh, whole.SurfaceGetArrays(i), materials[i], Transform3D.Identity, height, above);
        return mesh;
    }

    private static IEnumerable<MeshInstance3D> PartsOf(Node node)
    {
        if (node is Node3D { Visible: false } hidden && hidden.GetParent() is MeshInstance3D)
            yield break;
        if (node is GeometryInstance3D { CastShadow: GeometryInstance3D.ShadowCastingSetting.ShadowsOnly })
            yield break;
        if (node is MeshInstance3D { Mesh: not null } mesh)
            yield return mesh;
        foreach (Node child in node.GetChildren())
        {
            foreach (MeshInstance3D part in PartsOf(child))
                yield return part;
        }
    }

    private static void AddSurface(ArrayMesh target, MeshInstance3D part, int index, float height)
    {
        AddSurface(target, part.Mesh.SurfaceGetArrays(index), part.GetActiveMaterial(index), part.GlobalTransform, height, above: false);
    }

    private static void AddSurface(ArrayMesh target, Godot.Collections.Array arrays, Material material, Transform3D place, float height, bool above)
    {
        Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Vector3[] normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        Vector2[] uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        Vector2[] marks = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
        Color[] colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        float[] tangents = arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
        int[] indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        int count = indices.Length > 0 ? indices.Length : points.Length;

        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        bool any = false;
        var corners = new Corner[3];
        var kept = new List<Corner>(4);
        for (int i = 0; i + 2 < count; i += 3)
        {
            for (int k = 0; k < 3; k++)
            {
                int v = indices.Length > 0 ? indices[i + k] : i + k;
                corners[k] = new Corner(
                    place * points[v],
                    normals.Length > 0 ? (place.Basis * normals[v]).Normalized() : Vector3.Up,
                    uvs.Length > 0 ? uvs[v] : Vector2.Zero,
                    marks.Length > 0 ? marks[v] : Vector2.Zero,
                    colors.Length > 0 ? colors[v] : Colors.White,
                    tangents.Length > 0 ? new Plane(place.Basis * new Vector3(tangents[v * 4], tangents[v * 4 + 1], tangents[v * 4 + 2]), tangents[v * 4 + 3]) : new Plane(1, 0, 0, 1));
            }

            kept.Clear();
            for (int k = 0; k < 3; k++)
            {
                Corner a = corners[k];
                Corner b = corners[(k + 1) % 3];
                if (a.Point.Y > height == above)
                    kept.Add(a);
                if (a.Point.Y > height != b.Point.Y > height)
                    kept.Add(a.Towards(b, (height - a.Point.Y) / (b.Point.Y - a.Point.Y)));
            }

            for (int k = 1; k + 1 < kept.Count; k++)
            {
                any = true;
                foreach (Corner corner in new[] { kept[0], kept[k], kept[k + 1] })
                {
                    tool.SetNormal(corner.Normal);
                    tool.SetUV(corner.Uv);
                    if (marks.Length > 0)
                        tool.SetUV2(corner.Mark);
                    tool.SetColor(corner.Color);
                    tool.SetTangent(corner.Tangent);
                    tool.AddVertex(corner.Point);
                }
            }
        }

        if (!any)
            return;
        tool.Commit(target);
        target.SurfaceSetMaterial(target.GetSurfaceCount() - 1, material);
    }

    private readonly record struct Corner(Vector3 Point, Vector3 Normal, Vector2 Uv, Vector2 Mark, Color Color, Plane Tangent)
    {
        public Corner Towards(Corner other, float share) => new(
            Point.Lerp(other.Point, share), Normal.Lerp(other.Normal, share).Normalized(), Uv.Lerp(other.Uv, share), Mark.Lerp(other.Mark, share), Color.Lerp(other.Color, share), Tangent);
    }
}
