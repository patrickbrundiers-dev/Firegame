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
            Aabb size = body.GetAabb();
            float width = size.Size.X / 2 - 0.12f;
            float height = size.Position.Y + Mathf.Min(1, size.Size.Y * 0.55f);
            Vector3 Corner(float side, bool front) => new(side * Mathf.Min(width, 1.1f), height, front ? size.Position.Z + 0.12f : size.End.Z - 0.02f);
            return new LampMeshes(
                Skin(body, "Ruecklicht", 0) ?? Boxes(Corner(-1, false), Corner(1, false)),
                Skin(body, "Blinker", -1) ?? Boxes(Corner(-1, false), Corner(-1, true)),
                Skin(body, "Blinker", 1) ?? Boxes(Corner(1, false), Corner(1, true)));
        }

        private static Mesh Boxes(params Vector3[] places)
        {
            var surfaces = new SurfaceBuilder();
            foreach (Vector3 place in places)
                surfaces.Box(Amber, place, new Vector3(0.18f, 0.12f, 0.06f));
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
