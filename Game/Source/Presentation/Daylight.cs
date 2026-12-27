using FireCommand.Game.Settings;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Früher Abend: tiefe, warme Sonne und kühler Himmel, damit Feuer und Blaulicht gut zu sehen sind.</summary>
public partial class Daylight : Node3D
{
    private DirectionalLight3D _sun;
    private Godot.Environment _environment;

    public GraphicsQuality Quality { get; private set; } = GraphicsQuality.High;

    /// <summary>Passt Schatten und Bildeffekte an die Leistung des Rechners an.</summary>
    public void SetQuality(GraphicsQuality quality)
    {
        Quality = quality;
        if (_sun == null)
            return;

        _sun.DirectionalShadowMode = quality == GraphicsQuality.High
            ? DirectionalLight3D.ShadowMode.Parallel4Splits
            : DirectionalLight3D.ShadowMode.Parallel2Splits;
        _sun.DirectionalShadowMaxDistance = quality switch
        {
            GraphicsQuality.High => 260,
            GraphicsQuality.Medium => 190,
            _ => 120
        };
        _environment.SsaoEnabled = quality == GraphicsQuality.High;
        _environment.GlowEnabled = quality != GraphicsQuality.Low;
    }

    public override void _Ready()
    {
        _sun = new DirectionalLight3D
        {
            Name = "Sonne",
            RotationDegrees = new Vector3(-32, -52, 0),
            LightColor = new Color(1, 0.84f, 0.65f),
            LightEnergy = 1.35f,
            LightAngularDistance = 0.6f,
            ShadowEnabled = true,
            ShadowBlur = 1.2f,
            DirectionalShadowBlendSplits = true
        };
        AddChild(_sun);

        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.20f, 0.32f, 0.52f),
            SkyHorizonColor = new Color(0.72f, 0.66f, 0.60f),
            GroundBottomColor = new Color(0.16f, 0.17f, 0.14f),
            GroundHorizonColor = new Color(0.52f, 0.50f, 0.46f),
            SunAngleMax = 20
        };
        _environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky, RadianceSize = Sky.RadianceSizeEnum.Size128 },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.6f,
            AmbientLightColor = new Color(0.55f, 0.66f, 0.90f),
            AmbientLightEnergy = 0.75f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = 1.05f,
            TonemapWhite = 6,
            SsaoRadius = 1.4f,
            SsaoIntensity = 1.8f,
            GlowIntensity = 0.55f,
            GlowHdrThreshold = 1.1f,
            FogEnabled = true,
            FogLightColor = new Color(0.66f, 0.66f, 0.68f),
            FogDensity = 0.0008f,
            AdjustmentEnabled = true,
            AdjustmentContrast = 1.04f,
            AdjustmentSaturation = 1.05f
        };
        AddChild(new WorldEnvironment { Environment = _environment });
        SetQuality(Quality);
    }
}
