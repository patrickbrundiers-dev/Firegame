using Godot;

namespace FireCommand.Game.Settings;

/// <summary>Überträgt die Einstellungen auf Fenster, Bildqualität und Tonkanäle.</summary>
public static class DisplaySettings
{
    public static void ApplyWindow(GameSettings settings)
    {
        if (DisplayServer.GetName() == "headless")
            return;

        DisplayServer.WindowMode wanted = settings.Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
        bool isFullscreen = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        // Ein maximiertes Fenster bleibt maximiert.
        if (settings.Fullscreen != isFullscreen)
            DisplayServer.WindowSetMode(wanted);
        DisplayServer.WindowSetVsyncMode(settings.VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
    }

    /// <summary>
    /// „Hoch“ ist für eigene Grafikkarten gedacht. „Mittel“ und „Niedrig“ müssen auf Grafik im Prozessor flüssig laufen,
    /// der vor allem Speicherbandbreite fehlt: weniger Bildpunkte, keine Mehrfachabtastung und einfache Schattenränder.
    /// </summary>
    /// <param name="screenHeight">Höhe des Fensters in Bildpunkten.</param>
    public static void ApplyQuality(Viewport viewport, GraphicsQuality quality, int screenHeight)
    {
        bool isHigh = quality == GraphicsQuality.High;
        viewport.Msaa3D = isHigh ? Viewport.Msaa.Msaa4X : Viewport.Msaa.Disabled;
        if (RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility")
        {
            viewport.ScreenSpaceAA = quality switch
            {
                GraphicsQuality.High => Viewport.ScreenSpaceAAEnum.Disabled,
                GraphicsQuality.Medium => Viewport.ScreenSpaceAAEnum.Smaa,
                _ => Viewport.ScreenSpaceAAEnum.Fxaa
            };
        }

        viewport.Scaling3DScale = ScaleFor(quality, screenHeight);
        viewport.MeshLodThreshold = quality switch
        {
            GraphicsQuality.High => 1,
            GraphicsQuality.Medium => 2,
            _ => 3
        };
        RenderingServer.DirectionalShadowAtlasSetSize(isHigh ? 4096 : 2048, false);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(isHigh ? RenderingServer.ShadowQuality.SoftLow : RenderingServer.ShadowQuality.SoftVeryLow);
    }

    /// <summary>Anteil der Fensterauflösung, in dem die Stadt gezeichnet wird. Anzeigen und Schrift bleiben scharf.</summary>
    public static float ScaleFor(GraphicsQuality quality, int screenHeight) => quality switch
    {
        GraphicsQuality.High => 1,
        GraphicsQuality.Medium => Mathf.Min(1, MediumLines / Mathf.Max(1, screenHeight)),
        _ => Mathf.Min(0.75f, LowLines / Mathf.Max(1, screenHeight))
    };

    private const float MediumLines = 1080;
    private const float LowLines = 810;
}
