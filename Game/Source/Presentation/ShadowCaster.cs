using System;
using System.Collections.Generic;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>
/// Vereinfachte Netze, die nur Schatten werfen. Ein Fahrzeug besteht aus Dutzenden Materialien und würde sonst für jede
/// Schattenstufe ebenso oft gezeichnet. Für den Umriss genügt ein einziges, gröberes Netz.
/// </summary>
public static class ShadowCaster
{
    /// <summary>So weit darf der Umriss vom Modell abweichen, in Metern.</summary>
    private const float Tolerance = 0.3f;

    private const string NodeName = "Schattenwurf";

    private static readonly Dictionary<Mesh, ArrayMesh> Cache = new();

    /// <summary>Manche Bauteile bestehen aus einzelnen Flächen ohne Rückseite.</summary>
    private static readonly StandardMaterial3D BothSides = new() { CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    /// <summary>Lässt den Schatten von <paramref name="model"/> durch ein einfaches Netz werfen. Das Teil folgt dem Modell und verschwindet mit ihm.</summary>
    /// <param name="lowest">Flächen, die ganz unter dieser Höhe liegen, werfen keinen Schatten.</param>
    public static void Simplify(MeshInstance3D model, float lowest = float.MinValue)
    {
        if (Of(model.Mesh, lowest) is not { } shadow)
            return;

        model.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        model.AddChild(new MeshInstance3D { Name = NodeName, Mesh = shadow, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly });
    }

    /// <summary>Das Modell wirft seinen Schatten wieder selbst, etwa nachdem es verformt wurde.</summary>
    public static void Restore(MeshInstance3D model)
    {
        if (model.GetNodeOrNull(NodeName) is not { } shadow)
            return;

        model.RemoveChild(shadow);
        shadow.QueueFree();
        model.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
    }

    /// <returns>Alle undurchsichtigen Flächen als ein Netz, null, wenn sich das nicht lohnt.</returns>
    public static ArrayMesh Of(Mesh mesh, float lowest = float.MinValue)
    {
        if (mesh is not ArrayMesh source || source.GetSurfaceCount() < 2)
            return null;
        if (!Cache.TryGetValue(mesh, out ArrayMesh shadow))
            Cache.Add(mesh, shadow = HasCutouts(source) ? null : Merge(source, lowest));
        return shadow;
    }

    /// <summary>Laub und Gitter bekommen ihren Umriss erst durch die Textur und müssen ihren Schatten selbst werfen.</summary>
    private static bool HasCutouts(ArrayMesh source)
    {
        for (int i = 0; i < source.GetSurfaceCount(); i++)
        {
            if (source.SurfaceGetMaterial(i) is BaseMaterial3D
                { Transparency: BaseMaterial3D.TransparencyEnum.AlphaScissor or BaseMaterial3D.TransparencyEnum.AlphaHash or BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass })
                return true;
        }

        return false;
    }

    private static ArrayMesh Merge(ArrayMesh source, float lowest)
    {
        var points = new List<Vector3>();
        var faces = new List<int>();
        for (int i = 0; i < source.GetSurfaceCount(); i++)
        {
            if (source.SurfaceGetMaterial(i) is BaseMaterial3D { Transparency: not BaseMaterial3D.TransparencyEnum.Disabled })
                continue;

            Vector3[] vertices = source.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            int first = points.Count;
            points.AddRange(vertices);
            int[] indices = FacesOf(source, i, vertices.Length);
            for (int at = 0; at < indices.Length; at += 3)
            {
                if (vertices[indices[at]].Y < lowest && vertices[indices[at + 1]].Y < lowest && vertices[indices[at + 2]].Y < lowest)
                    continue;
                for (int corner = 0; corner < 3; corner++)
                    faces.Add(first + indices[at + corner]);
            }
        }

        if (faces.Count == 0)
            return null;

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = faces.ToArray();
        var merged = new ArrayMesh();
        merged.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        merged.SurfaceSetMaterial(0, BothSides);
        return merged;
    }

    /// <summary>Gröbste Stufe, die Godot beim Import berechnet hat und die noch genau genug ist.</summary>
    private static int[] FacesOf(ArrayMesh source, int surface, int pointCount)
    {
        byte[] coarse = null;
        if (RenderingServer.MeshGetSurface(source.GetRid(), surface).TryGetValue("lods", out Variant levels))
        {
            foreach (Godot.Collections.Dictionary level in levels.AsGodotArray<Godot.Collections.Dictionary>())
            {
                if (level["edge_length"].AsSingle() <= Tolerance)
                    coarse = level["index_data"].AsByteArray();
            }
        }

        if (coarse == null)
        {
            int[] all = source.SurfaceGetArrays(surface)[(int)Mesh.ArrayType.Index].AsInt32Array();
            if (all.Length > 0)
                return all;
            all = new int[pointCount];
            for (int i = 0; i < pointCount; i++)
                all[i] = i;
            return all;
        }

        // Bis 65536 Punkte speichert Godot die Nummern mit zwei Byte.
        int size = pointCount <= 65536 ? 2 : 4;
        var indices = new int[coarse.Length / size];
        for (int i = 0; i < indices.Length; i++)
            indices[i] = size == 2 ? BitConverter.ToUInt16(coarse, i * 2) : BitConverter.ToInt32(coarse, i * 4);
        return indices;
    }
}
