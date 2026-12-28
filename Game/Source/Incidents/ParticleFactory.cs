using System.Linq;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Erzeugt die Partikeleffekte des Einsatzes und Beschriftungen in der Welt.</summary>
public static class ParticleFactory
{
    private const float JetSeconds = 0.9f;
    private const float Gravity = 9.8f;

    private static readonly Texture2D FlameShape = GD.Load<Texture2D>("res://Assets/Effekte/flamme.png");

    /// <summary>Weiche Rauchwolke, auch für Rußspuren an der Wand.</summary>
    public static Texture2D Puff { get; } = GD.Load<Texture2D>("res://Assets/Effekte/rauch.png");

    public static CpuParticles3D CreateFlames()
    {
        CpuParticles3D particles = Create(30, 0.75f, 1.15f, FlameShape, glowing: false);
        particles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        particles.EmissionBoxExtents = new Vector3(0.5f, 0.25f, 0.12f);
        particles.Direction = Vector3.Up;
        particles.Spread = 12;
        particles.Gravity = Vector3.Up * 2.5f;
        particles.InitialVelocityMin = 1.0f;
        particles.InitialVelocityMax = 2.4f;
        particles.AngleMin = -14;
        particles.AngleMax = 14;
        particles.ScaleAmountCurve = Shape((0, 0.55f), (0.3f, 1), (1, 0.25f));
        particles.ColorRamp = Ramp((0, new Color(1.7f, 0.95f, 0.30f, 0)), (0.12f, new Color(1.8f, 0.80f, 0.16f, 0.9f)),
            (0.55f, new Color(1.4f, 0.32f, 0.03f, 0.75f)), (1, new Color(0.35f, 0.03f, 0, 0)));
        return particles;
    }

    /// <summary>Flammenzungen auf brennenden Möbeln. Jede Zunge wird im Shader berechnet.</summary>
    public static CpuParticles3D CreateRoomFlames()
    {
        CpuParticles3D particles = Create(30, 0.95f, 1, Puff, glowing: false);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shader/flamme.gdshader") };
        material.SetShaderParameter("rauschen", GD.Load<Texture2D>("res://Assets/Stadt/rauschen.png"));
        // Die Zunge steht auf ihrem Ursprung und wächst nach oben.
        particles.Mesh = new QuadMesh { Size = new Vector2(0.85f, 1.35f), CenterOffset = Vector3.Up * 0.45f, Material = material };
        particles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        particles.Direction = Vector3.Up;
        particles.Spread = 10;
        particles.Gravity = Vector3.Up * 0.6f;
        particles.InitialVelocityMin = 0.15f;
        particles.InitialVelocityMax = 0.55f;
        particles.AnimOffsetMin = 0;
        particles.AnimOffsetMax = 1;
        particles.ScaleAmountCurve = Shape((0, 0.5f), (0.35f, 1), (1, 0.7f));
        return particles;
    }

    /// <summary>Feiner Sprühkegel eines Hohlstrahlrohrs für kurze Stöße in den Rauch.</summary>
    public static CpuParticles3D CreateFog()
    {
        CpuParticles3D particles = Create(150, 0.5f, 0.42f, Puff, glowing: false);
        particles.Spread = 24;
        particles.Gravity = Vector3.Down * 2;
        particles.DampingMin = 6;
        particles.DampingMax = 9;
        particles.InitialVelocityMin = 6;
        particles.InitialVelocityMax = 9;
        particles.ScaleAmountCurve = Shape((0, 0.12f), (1, 1.6f));
        particles.ColorRamp = Ramp((0, new Color(0.92f, 0.97f, 1f, 0.55f)), (0.6f, new Color(0.92f, 0.96f, 1f, 0.28f)), (1, new Color(0.95f, 0.97f, 1f, 0)));
        return particles;
    }

    /// <summary>Wasserdampf, der von abgelöschten Möbeln aufquillt.</summary>
    public static CpuParticles3D CreateSteam()
    {
        CpuParticles3D particles = Create(34, 2.4f, 1.1f, Puff, glowing: false);
        particles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        particles.EmissionBoxExtents = new Vector3(0.5f, 0.15f, 0.4f);
        particles.Direction = Vector3.Up;
        particles.Spread = 40;
        particles.Gravity = Vector3.Up * 0.35f;
        particles.InitialVelocityMin = 0.5f;
        particles.InitialVelocityMax = 1.4f;
        particles.AngleMin = -180;
        particles.AngleMax = 180;
        particles.ScaleAmountCurve = Shape((0, 0.35f), (1, 1.9f));
        particles.ColorRamp = Ramp((0, new Color(0.86f, 0.88f, 0.90f, 0)), (0.12f, new Color(0.86f, 0.88f, 0.90f, 0.42f)), (1, new Color(0.80f, 0.82f, 0.84f, 0)));
        return particles;
    }

    public static CpuParticles3D CreateSparks()
    {
        CpuParticles3D particles = Create(9, 1.8f, 0.055f, Puff, glowing: true);
        particles.Direction = Vector3.Up;
        particles.Spread = 28;
        particles.Gravity = new Vector3(0.5f, 0.6f, 0);
        particles.InitialVelocityMin = 1.5f;
        particles.InitialVelocityMax = 3.5f;
        particles.ColorRamp = Ramp((0, new Color(1, 0.75f, 0.35f)), (0.7f, new Color(1, 0.35f, 0.05f)), (1, new Color(0.6f, 0.05f, 0, 0)));
        return particles;
    }

    /// <summary>Funkenregen vom Trennschleifer.</summary>
    public static CpuParticles3D CreateGrindingSparks()
    {
        CpuParticles3D particles = Create(70, 0.5f, 0.06f, Puff, glowing: true);
        particles.Direction = new Vector3(0.25f, 0.2f, 1);
        particles.Spread = 20;
        particles.Gravity = Vector3.Down * Gravity;
        particles.InitialVelocityMin = 2.5f;
        particles.InitialVelocityMax = 5.5f;
        particles.ColorRamp = Ramp((0, new Color(1, 0.92f, 0.65f)), (0.6f, new Color(1, 0.55f, 0.12f)), (1, new Color(0.7f, 0.12f, 0, 0)));
        return particles;
    }

    /// <summary>Stichflamme, die einmal aus einem gerade geöffneten Tor nach Süden schlägt.</summary>
    public static CpuParticles3D CreateFlash()
    {
        CpuParticles3D particles = CreateFlames();
        particles.Amount = 60;
        particles.Lifetime = 0.8f;
        particles.OneShot = true;
        particles.Explosiveness = 0.55f;
        particles.EmissionBoxExtents = new Vector3(0.9f, 0.6f, 0.2f);
        particles.Direction = new Vector3(0, 0.75f, 1);
        particles.Spread = 24;
        particles.InitialVelocityMin = 2.5f;
        particles.InitialVelocityMax = 5.5f;
        particles.ScaleAmountMin = 1.1f;
        particles.ScaleAmountMax = 2.3f;
        return particles;
    }

    public static CpuParticles3D CreateSmoke()
    {
        CpuParticles3D particles = Create(30, 7f, 1.9f, Puff, glowing: false);
        particles.Direction = Vector3.Up;
        particles.Spread = 13;
        particles.Gravity = DriftOf(Vector3.Zero);
        particles.InitialVelocityMin = 1.3f;
        particles.InitialVelocityMax = 2.3f;
        particles.AngleMin = -180;
        particles.AngleMax = 180;
        particles.AngularVelocityMin = -14;
        particles.AngularVelocityMax = 14;
        particles.ScaleAmountMin = 1;
        particles.ScaleAmountCurve = Shape((0, 0.35f), (0.3f, 0.9f), (1, 1.9f));
        particles.ColorRamp = Ramp((0, new Color(0.10f, 0.09f, 0.09f, 0)), (0.08f, new Color(0.10f, 0.09f, 0.09f, 0.72f)),
            (0.5f, new Color(0.20f, 0.19f, 0.19f, 0.48f)), (1, new Color(0.42f, 0.42f, 0.43f, 0)));
        return particles;
    }

    /// <summary>Beschleunigung des Rauchs. Bei Windstille zieht er träge nach Osten ab.</summary>
    /// <param name="wind">Meter je Sekunde.</param>
    public static Vector3 DriftOf(Vector3 wind) => new Vector3(0.32f, 0.22f, 0).Lerp(wind * 0.16f + Vector3.Up * 0.12f, Mathf.Min(1, wind.Length() / 2));

    /// <summary>Fallende Tropfen in einem Kasten um den Knoten, an dem sie hängen.</summary>
    public static CpuParticles3D CreateRain(float speed)
    {
        const float Seconds = 0.9f;
        CpuParticles3D particles = Create(900, Seconds, 1, Puff, glowing: false);
        particles.Mesh = CreateStreak(0.012f, 0.42f, fadesNearCamera: true);
        particles.LocalCoords = true;
        particles.ParticleFlagAlignY = true;
        particles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        particles.EmissionBoxExtents = new Vector3(20, 3, 20);
        particles.Position = Vector3.Up * speed * Seconds / 2;
        particles.Direction = Vector3.Down;
        particles.Spread = 1;
        particles.Gravity = Vector3.Zero;
        particles.InitialVelocityMin = speed * 0.9f;
        particles.InitialVelocityMax = speed * 1.1f;
        particles.ColorRamp = Ramp((0, new Color(0.75f, 0.82f, 0.92f, 0)), (0.15f, new Color(0.75f, 0.82f, 0.92f, 0.38f)), (1, new Color(0.75f, 0.82f, 0.92f, 0.38f)));
        particles.Emitting = false;
        return particles;
    }

    /// <summary>Wasserstrahl aus gestreckten Tropfen, die in Flugrichtung zeigen.</summary>
    public static CpuParticles3D CreateJet()
    {
        CpuParticles3D particles = Create(320, JetSeconds, 1, Puff, glowing: false);
        particles.Mesh = CreateStreak(0.07f, 0.75f);
        particles.ParticleFlagAlignY = true;
        particles.Spread = 0.9f;
        particles.Gravity = Vector3.Down * Gravity;
        particles.ScaleAmountCurve = Shape((0, 0.35f), (0.5f, 0.9f), (1, 1.7f));
        particles.ColorRamp = Ramp((0, new Color(0.90f, 0.96f, 1f, 0.85f)), (0.7f, new Color(0.85f, 0.93f, 1f, 0.55f)), (1, new Color(0.9f, 0.95f, 1f, 0.15f)));
        return particles;
    }

    /// <summary>Sprühnebel dort, wo der Strahl auftrifft.</summary>
    public static CpuParticles3D CreateSpray()
    {
        CpuParticles3D particles = Create(26, 1.1f, 0.9f, Puff, glowing: false);
        particles.Direction = Vector3.Up;
        particles.Spread = 80;
        particles.Gravity = Vector3.Down * 2.5f;
        particles.InitialVelocityMin = 0.8f;
        particles.InitialVelocityMax = 2.4f;
        particles.ScaleAmountCurve = Shape((0, 0.4f), (1, 1.6f));
        particles.ColorRamp = Ramp((0, new Color(0.92f, 0.96f, 1f, 0.40f)), (1, new Color(0.95f, 0.97f, 1f, 0)));
        return particles;
    }

    /// <summary>Stellt den Strahl so ein, dass er in einem Bogen genau das Ziel trifft.</summary>
    /// <param name="seconds">Flugzeit, kürzer für einen flachen Strahl im Raum.</param>
    public static void Aim(CpuParticles3D jet, Vector3 from, Vector3 target, float seconds = JetSeconds)
    {
        Vector3 velocity = (target - from) / seconds + Vector3.Up * (Gravity * seconds / 2);
        if (!Mathf.IsEqualApprox((float)jet.Lifetime, seconds))
            jet.Lifetime = seconds;
        jet.GlobalPosition = from;
        jet.Direction = velocity.Normalized();
        jet.InitialVelocityMin = velocity.Length() * 0.99f;
        jet.InitialVelocityMax = velocity.Length() * 1.01f;
    }

    /// <summary>Beschriftung, die immer zur Kamera zeigt und nie verdeckt wird.</summary>
    public static Label3D CreateLabel(string text, Color color) => new()
    {
        Text = text,
        Modulate = color,
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        NoDepthTest = true,
        FixedSize = true,
        PixelSize = 0.0007f,
        FontSize = 40,
        OutlineSize = 14
    };

    private static CpuParticles3D Create(int amount, float seconds, float size, Texture2D texture, bool glowing) => new()
    {
        Emitting = false,
        Amount = amount,
        Lifetime = seconds,
        LocalCoords = false,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        Mesh = new QuadMesh { Size = Vector2.One * size, Material = CreateMaterial(texture, glowing, BaseMaterial3D.BillboardModeEnum.Particles) }
    };

    private static StandardMaterial3D CreateMaterial(Texture2D texture, bool glowing, BaseMaterial3D.BillboardModeEnum billboard) => new()
    {
        AlbedoTexture = texture,
        VertexColorUseAsAlbedo = true,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = glowing ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        BillboardMode = billboard,
        BillboardKeepScale = true
    };

    /// <summary>Zwei gekreuzte Flächen, damit der Tropfen aus jeder Richtung sichtbar ist.</summary>
    /// <param name="width">Halbe Breite in Metern.</param>
    /// <param name="length">Halbe Länge in Metern.</param>
    /// <param name="fadesNearCamera">Dicht vor der Kamera wäre ein Tropfen sonst so breit wie ein Fahrzeug.</param>
    private static ArrayMesh CreateStreak(float width, float length, bool fadesNearCamera = false)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        foreach (Vector3 side in new[] { Vector3.Right * width, Vector3.Back * width })
        {
            Vector3 up = Vector3.Up * length;
            (Vector3 Place, Vector2 Uv)[] corners = { (-side - up, new(0, 1)), (side - up, new(1, 1)), (side + up, new(1, 0)), (-side + up, new(0, 0)) };
            foreach (int index in new[] { 0, 1, 2, 0, 2, 3 })
            {
                tool.SetUV(corners[index].Uv);
                tool.AddVertex(corners[index].Place);
            }
        }

        StandardMaterial3D material = CreateMaterial(Puff, glowing: false, BaseMaterial3D.BillboardModeEnum.Disabled);
        if (fadesNearCamera)
        {
            material.DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelAlpha;
            material.DistanceFadeMinDistance = 4;
            material.DistanceFadeMaxDistance = 12;
        }

        tool.SetMaterial(material);
        return tool.Commit();
    }

    private static Gradient Ramp(params (float Offset, Color Color)[] points) => new()
    {
        Offsets = points.Select(point => point.Offset).ToArray(),
        Colors = points.Select(point => point.Color).ToArray()
    };

    private static Curve Shape(params (float At, float Value)[] points)
    {
        var curve = new Curve { MaxValue = 2 };
        foreach ((float at, float value) in points)
            curve.AddPoint(new Vector2(at, value));
        return curve;
    }
}
