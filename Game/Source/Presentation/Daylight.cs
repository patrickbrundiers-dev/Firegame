using System;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Settings;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>
/// Licht der Stadt nach Uhrzeit und Wetter. Ohne Angabe ist früher Abend: tiefe, warme Sonne und kühler Himmel,
/// damit Feuer und Blaulicht gut zu sehen sind.
/// </summary>
public partial class Daylight : Node3D
{
    private DirectionalLight3D _sun;
    private Godot.Environment _environment;
    private ProceduralSkyMaterial _sky;
    private (int Hour, int Clouds, int Rain) _shown = (-1, 0, 0);

    /// <summary>Schritte je Stunde. Jede Änderung am Himmel lässt Godot die Spiegelungen neu berechnen.</summary>
    private const int StepsPerHour = 40;
    private const int StepsOfWeather = 50;

    private const float SunSize = 0.6f;

    /// <summary>Tiefe des sichtbaren Bodens im Verhältnis zum Kameraabstand, folgt aus Neigung und Blickwinkel der Kamera.</summary>
    private const float VisibleDepth = 2.1f;
    private double _viewDistance = 160;

    private static readonly StringName Wetness = "naesse";
    private static readonly Color Overcast = new(0.50f, 0.53f, 0.57f);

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
        // Weiche Halbschatten und Übergänge zwischen den Stufen kosten in jedem Bildpunkt mehrere Zugriffe.
        _sun.LightAngularDistance = quality == GraphicsQuality.High ? SunSize : 0;
        _sun.DirectionalShadowBlendSplits = quality == GraphicsQuality.High;
        FitShadows(_viewDistance);
        _environment.SsaoEnabled = quality == GraphicsQuality.High;
        _environment.GlowEnabled = quality != GraphicsQuality.Low;
    }

    /// <summary>Schatten reichen gerade bis zum oberen Bildrand. Nah am Geschehen werden sie dadurch schärfer und billiger.</summary>
    /// <param name="viewDistance">Abstand der Kamera vom Blickpunkt.</param>
    public void FitShadows(double viewDistance)
    {
        _viewDistance = viewDistance;
        float farthest = Quality switch
        {
            GraphicsQuality.High => 260,
            GraphicsQuality.Medium => 190,
            _ => 120
        };
        _sun.DirectionalShadowMaxDistance = Mathf.Min(farthest, (float)viewDistance * VisibleDepth);
    }

    /// <summary>0 heller Tag, 1 Nacht.</summary>
    public float Night { get; private set; }

    /// <returns>Hat sich das Licht seit dem letzten Aufruf verändert?</returns>
    public bool Show(double hour, Weather weather)
    {
        var step = ((int)(hour * StepsPerHour), (int)(weather.Clouds * StepsOfWeather), (int)(weather.Rain * StepsOfWeather));
        if (step == _shown)
            return false;

        _shown = step;
        SkyState state = SkyState.At(hour);
        var clouds = (float)weather.Clouds;
        // Dichte Wolken schlucken die Sonne, der Rest kommt gleichmäßig vom ganzen Himmel.
        float brightness = 1 - state.Night;
        Color gray = Overcast * Mathf.Lerp(0.10f, 1, brightness);
        _sun.RotationDegrees = new Vector3(state.Pitch, state.Yaw, 0);
        _sun.LightColor = state.Sun.Lerp(new Color(0.86f, 0.90f, 0.96f), clouds * 0.7f);
        _sun.LightEnergy = state.SunEnergy * (1 - Mathf.Lerp(0.3f, 0.82f, brightness) * clouds);
        _sky.SkyTopColor = state.Top.Lerp(gray * 0.8f, clouds * 0.9f);
        _sky.SkyHorizonColor = state.Horizon.Lerp(gray, clouds * 0.9f);
        _sky.GroundBottomColor = new Color(0.16f, 0.17f, 0.14f) * Mathf.Lerp(0.12f, 1, brightness);
        _sky.GroundHorizonColor = state.Horizon.Lerp(gray, clouds * 0.9f) * new Color(0.72f, 0.76f, 0.77f);
        _environment.AmbientLightColor = state.Ambient.Lerp(new Color(0.62f, 0.68f, 0.78f), clouds * 0.6f * brightness);
        _environment.AmbientLightEnergy = state.AmbientEnergy * (1 + 0.25f * clouds * brightness);
        _environment.AmbientLightSkyContribution = Mathf.Lerp(0.6f, 0.25f, state.Night);
        _environment.FogLightColor = new Color(0.66f, 0.66f, 0.68f) * Mathf.Lerp(0.07f, 1 - 0.15f * clouds, brightness);
        _environment.FogDensity = 0.0008f + 0.0022f * (float)weather.Rain;
        RenderingServer.GlobalShaderParameterSet(Wetness, Mathf.Min(1, (float)weather.Rain * 1.5f));
        Night = Math.Min(1, state.Night + 0.25f * clouds * brightness);
        CityMaterials.ShowLights(Night, SkyState.OccupiedWindows(hour, Night));
        return true;
    }

    public override void _Ready()
    {
        _sun = new DirectionalLight3D
        {
            Name = "Sonne",
            RotationDegrees = new Vector3(-32, -52, 0),
            LightColor = new Color(1, 0.84f, 0.65f),
            LightEnergy = 1.35f,
            LightAngularDistance = SunSize,
            ShadowEnabled = true,
            ShadowBlur = 1.2f,
            DirectionalShadowBlendSplits = true
        };
        AddChild(_sun);

        _sky = new ProceduralSkyMaterial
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
            Sky = new Sky { SkyMaterial = _sky, ProcessMode = Sky.ProcessModeEnum.Incremental, RadianceSize = Sky.RadianceSizeEnum.Size128 },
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
