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

    public static void ApplyQuality(Viewport viewport, GraphicsQuality quality)
    {
        viewport.Msaa3D = quality switch
        {
            GraphicsQuality.High => Viewport.Msaa.Msaa4X,
            GraphicsQuality.Medium => Viewport.Msaa.Msaa2X,
            _ => Viewport.Msaa.Disabled
        };
        if (RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility")
            viewport.ScreenSpaceAA = quality == GraphicsQuality.Low ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
        viewport.Scaling3DScale = quality == GraphicsQuality.Low ? 0.75f : 1;
        RenderingServer.DirectionalShadowAtlasSetSize(quality == GraphicsQuality.Low ? 2048 : 4096, false);
    }
}
