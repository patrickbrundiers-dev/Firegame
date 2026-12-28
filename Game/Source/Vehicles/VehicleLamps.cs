using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Vehicles;

/// <summary>
/// Bremslichter und Blinker. Sie liegen als leuchtende Haut auf den Leuchten des Modells. Hat ein Modell keine
/// eigenen, sitzen kleine Leuchten an den Ecken.
/// </summary>
public partial class VehicleLamps : Node3D
{
    private const double BlinkPeriod = 0.7;
    private const float Lift = 0.008f;
    private const float LampWidth = 0.16f;

    /// <summary>So weit darf die Wand hinter dem äußersten Anbauteil liegen, etwa hinter den Haspeln.</summary>
    private const float DeepestWall = 1.4f;

    private static readonly Material Braking = Glow(new Color(1, 0, 0), 2.6f);
    private static readonly Material Tail = Glow(new Color(0.7f, 0, 0), 0.9f);
    private static readonly Material Amber = Glow(new Color(1, 0.45f, 0.03f), 6);
    private static readonly Dictionary<Mesh, LampMeshes> Cache = new();

    private MeshInstance3D _rear;
    private MeshInstance3D _left;
    private MeshInstance3D _right;
    private double _time;

    /// <param name="body">Aufbau, dessen Leuchten gesucht werden. Er blickt nach -Z.</param>
    public static VehicleLamps CreateFor(MeshInstance3D body)
    {
        if (!Cache.TryGetValue(body.Mesh, out LampMeshes meshes))
            Cache.Add(body.Mesh, meshes = LampMeshes.Of(body.Mesh));
        var lamps = new VehicleLamps { Name = "Leuchten", Position = body.Position };
        lamps.AddChild(lamps._rear = Lamp(meshes.Rear, Tail));
        lamps.AddChild(lamps._left = Lamp(meshes.Left, Amber));
        lamps.AddChild(lamps._right = Lamp(meshes.Right, Amber));
        return lamps;
    }

    /// <param name="isDark">Schlusslichter brennen.</param>
    public void Show(VehicleMotion motion, bool isDark, double delta) => Show(motion.IsBraking, motion.Signal, isDark, delta);

    /// <param name="signal">-1 blinkt links, 1 rechts, 0 gar nicht.</param>
    public void Show(bool isBraking, int signal, bool isDark, double delta)
    {
        _time = signal == 0 ? 0 : _time + delta;
        bool isLit = signal != 0 && _time % BlinkPeriod < BlinkPeriod / 2;
        _left.Visible = isLit && signal < 0;
        _right.Visible = isLit && signal > 0;
        _rear.Visible = isBraking || isDark;
        _rear.MaterialOverride = isBraking ? Braking : Tail;
    }

    private static MeshInstance3D Lamp(Mesh mesh, Material material) => new()
    {
        Mesh = mesh, MaterialOverride = material, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
    };

    private static StandardMaterial3D Glow(Color color, float energy) => new()
    {
        AlbedoColor = color, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = energy
    };

    private sealed record LampMeshes(Mesh Rear, Mesh Left, Mesh Right)
    {
        public static LampMeshes Of(Mesh body)
        {
            TriangleMesh hull = body.GenerateTriangleMesh();
            Vector3 Corner(float side, bool front) => CornerOf(hull, body.GetAabb(), side, front);
            return new LampMeshes(
                Skin(body, "Ruecklicht", 0) ?? Boxes(Corner(-1, false), Corner(1, false)),
                Skin(body, "Blinker", -1) ?? Boxes(Corner(-1, false), Corner(-1, true)),
                Skin(body, "Blinker", 1) ?? Boxes(Corner(1, false), Corner(1, true)));
        }

        /// <summary>
        /// Äußerste Stelle, an der die Wand des Aufbaus eine Leuchte trägt. Gesucht wird von außen nach innen, denn Spiegel,
        /// Haspeln und Griffe machen das Modell breiter und länger als den Aufbau.
        /// </summary>
        private static Vector3 CornerOf(TriangleMesh hull, Aabb size, float side, bool front)
        {
            float end = front ? size.Position.Z : size.End.Z;
            float outward = front ? -1 : 1;
            float height = size.Position.Y + (front ? Mathf.Clamp(size.Size.Y * 0.33f, 0.55f, 0.9f) : Mathf.Clamp(size.Size.Y * 0.42f, 0.7f, 1.05f));
            for (float x = size.Size.X / 2; x > size.Size.X / 4; x -= 0.03f)
            {
                // Die Leuchte sitzt ganz auf der Wand, also muss auch ihr äußerer Rand noch aufliegen.
                if (WallAt(x) is { } outer && WallAt(x - LampWidth) is { } inner && Mathf.Abs(outer - inner) < 0.25f)
                    return new Vector3(side * (x - LampWidth / 2), height, front ? Mathf.Min(outer, inner) : Mathf.Max(outer, inner));
            }

            return new Vector3(side * (size.Size.X / 2 - 0.2f), height, end);

            float? WallAt(float x)
            {
                Godot.Collections.Dictionary hit = hull.IntersectRay(new Vector3(side * x, height, end + outward), new Vector3(0, 0, -outward));
                float? depth = hit.Count > 0 ? hit["position"].AsVector3().Z : null;
                return depth is { } z && Mathf.Abs(z - end) < DeepestWall ? depth : null;
            }
        }

        private static Mesh Boxes(params Vector3[] places)
        {
            var surfaces = new SurfaceBuilder();
            foreach (Vector3 place in places)
                surfaces.Box(Amber, place, new Vector3(LampWidth, 0.1f, 0.05f));
            return surfaces.Build("Leuchte").Mesh;
        }

        /// <param name="side">-1 nur links, 1 nur rechts, 0 beide Seiten.</param>
        private static ArrayMesh Skin(Mesh body, string material, int side)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            for (int surface = 0; surface < body.GetSurfaceCount(); surface++)
            {
                if (body.SurfaceGetMaterial(surface)?.ResourceName != material)
                    continue;

                Godot.Collections.Array arrays = body.SurfaceGetArrays(surface);
                Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                Vector3[] outward = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                int[] order = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                if (order.Length == 0)
                    order = Enumerable.Range(0, points.Length).ToArray();
                for (int i = 0; i + 2 < order.Length; i += 3)
                {
                    if (side != 0 && Mathf.Sign(points[order[i]].X + points[order[i + 1]].X + points[order[i + 2]].X) != side)
                        continue;
                    for (int corner = 0; corner < 3; corner++)
                    {
                        vertices.Add(points[order[i + corner]] + outward[order[i + corner]] * Lift);
                        normals.Add(outward[order[i + corner]]);
                    }
                }
            }

            if (vertices.Count == 0)
                return null;
            var built = new Godot.Collections.Array();
            built.Resize((int)Mesh.ArrayType.Max);
            built[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
            built[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, built);
            return mesh;
        }
    }
}
