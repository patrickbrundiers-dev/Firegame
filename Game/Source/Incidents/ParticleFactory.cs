using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Erzeugt die Effekte des Einsatzes ohne externe Grafikdateien.</summary>
public static class ParticleFactory
{
    private const float JetSeconds = 0.9f;
    private const float Gravity = 9.8f;

    private static readonly Texture2D SoftDot = CreateSoftDot();

    public static CpuParticles3D CreateFlames()
    {
        CpuParticles3D particles = Create(26, 0.8f, 0.9f);
        particles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        particles.EmissionBoxExtents = new Vector3(0.5f, 0.3f, 0.2f);
        particles.Direction = Vector3.Up;
        particles.Spread = 15;
        particles.Gravity = Vector3.Up * 2;
        particles.InitialVelocityMin = 1.2f;
        particles.InitialVelocityMax = 2.8f;
        particles.ColorRamp = Ramp(new Color(1f, 0.62f, 0.10f, 0.95f), new Color(0.85f, 0.12f, 0.02f, 0));
        return particles;
    }

    public static CpuParticles3D CreateSmoke()
    {
        CpuParticles3D particles = Create(14, 4f, 1.6f);
        particles.Direction = Vector3.Up;
        particles.Spread = 14;
        particles.Gravity = new Vector3(0.35f, 0.3f, 0);
        particles.InitialVelocityMin = 1.5f;
        particles.InitialVelocityMax = 2.6f;
        particles.ScaleAmountMin = 1;
        particles.ColorRamp = Ramp(new Color(0.09f, 0.09f, 0.10f, 0.55f), new Color(0.25f, 0.25f, 0.27f, 0));
        return particles;
    }

    public static CpuParticles3D CreateJet()
    {
        CpuParticles3D particles = Create(160, JetSeconds, 0.35f);
        particles.Spread = 1.2f;
        particles.Gravity = Vector3.Down * Gravity;
        particles.ColorRamp = Ramp(new Color(0.75f, 0.88f, 1f, 0.95f), new Color(0.85f, 0.93f, 1f, 0.6f));
        return particles;
    }

    /// <summary>Stellt den Strahl so ein, dass er in einem Bogen genau das Ziel trifft.</summary>
    public static void Aim(CpuParticles3D jet, Vector3 from, Vector3 target)
    {
        Vector3 velocity = (target - from) / JetSeconds + Vector3.Up * (Gravity * JetSeconds / 2);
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

    private static CpuParticles3D Create(int amount, float seconds, float size) => new()
    {
        Emitting = false,
        Amount = amount,
        Lifetime = seconds,
        LocalCoords = false,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        Mesh = new QuadMesh
        {
            Size = Vector2.One * size,
            Material = new StandardMaterial3D
            {
                AlbedoTexture = SoftDot,
                VertexColorUseAsAlbedo = true,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                BillboardKeepScale = true
            }
        }
    };

    private static Gradient Ramp(Color start, Color end) => new()
    {
        Offsets = new[] { 0f, 1f },
        Colors = new[] { start, end }
    };

    private static Texture2D CreateSoftDot() => new GradientTexture2D
    {
        Width = 64,
        Height = 64,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1f, 0.5f),
        Gradient = Ramp(Colors.White, new Color(1, 1, 1, 0))
    };
}
