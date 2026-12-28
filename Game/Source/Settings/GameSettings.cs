using System;
using Godot;

namespace FireCommand.Game.Settings;

public enum GraphicsQuality
{
    Low,
    Medium,
    High
}

/// <summary>Einstellungen des Spielers. Liegen getrennt von den Spielständen und gelten sofort.</summary>
public sealed class GameSettings
{
    private const string Section = "spiel";

    /// <summary>Steigt, wenn die Grafikstufen neu zugeschnitten werden. Dann gilt einmalig wieder der Vorschlag für den Rechner.</summary>
    private const int QualityVersion = 2;

    /// <summary>Lautstärken von 0 bis 1.</summary>
    public float MasterVolume { get; set; } = 0.8f;
    public float EffectsVolume { get; set; } = 0.8f;
    public float SirenVolume { get; set; } = 0.5f;
    public float AmbienceVolume { get; set; } = 0.6f;
    public float InterfaceVolume { get; set; } = 0.7f;

    public GraphicsQuality Quality { get; set; } = GraphicsQuality.High;
    public bool Fullscreen { get; set; }
    public bool VSync { get; set; } = true;
    public bool ShowFrameRate { get; set; }

    /// <summary>Verschiebt die Karte, wenn die Maus den Bildrand berührt.</summary>
    public bool EdgeScrolling { get; set; } = true;

    /// <summary>Zeigt im Einsatz einen Vorschlag für den nächsten Schritt.</summary>
    public bool ShowHints { get; set; } = true;

    /// <summary>Häuser im Schnitt zeigen, solange ein Trupp darin arbeitet.</summary>
    public bool ShowInterior { get; set; } = true;

    public event Action Changed;

    /// <summary>Meldet geänderte Werte an alle, die sie verwenden.</summary>
    public void Apply() => Changed?.Invoke();

    /// <summary>Liest die Einstellungen. Fehlende oder unbrauchbare Werte bleiben auf dem Standard.</summary>
    public static GameSettings Load(string path)
    {
        var settings = new GameSettings { Quality = SuggestQuality() };
        var file = new ConfigFile();
        if (file.Load(path) != Error.Ok)
            return settings;

        settings.MasterVolume = ReadVolume(file, "gesamt", settings.MasterVolume);
        settings.EffectsVolume = ReadVolume(file, "effekte", settings.EffectsVolume);
        settings.SirenVolume = ReadVolume(file, "martinhorn", settings.SirenVolume);
        settings.AmbienceVolume = ReadVolume(file, "umgebung", settings.AmbienceVolume);
        settings.InterfaceVolume = ReadVolume(file, "meldungen", settings.InterfaceVolume);
        if (Enum.TryParse(Read(file, "grafik", settings.Quality.ToString()), out GraphicsQuality quality) && Enum.IsDefined(quality))
            settings.Quality = quality;
        // Ältere Fassungen haben „Hoch“ auch auf Rechnern gespeichert, deren Grafik im Prozessor steckt.
        if (Read(file, "grafikstand", 1) < QualityVersion && settings.Quality > SuggestQuality())
            settings.Quality = SuggestQuality();
        settings.Fullscreen = Read(file, "vollbild", settings.Fullscreen);
        settings.VSync = Read(file, "vsync", settings.VSync);
        settings.ShowFrameRate = Read(file, "bildrate", settings.ShowFrameRate);
        settings.EdgeScrolling = Read(file, "randscrollen", settings.EdgeScrolling);
        settings.ShowHints = Read(file, "hinweise", settings.ShowHints);
        settings.ShowInterior = Read(file, "innenansicht", settings.ShowInterior);
        return settings;
    }

    /// <returns>false, wenn sich die Datei nicht schreiben lässt.</returns>
    public bool Save(string path)
    {
        var file = new ConfigFile();
        file.SetValue(Section, "gesamt", MasterVolume);
        file.SetValue(Section, "effekte", EffectsVolume);
        file.SetValue(Section, "martinhorn", SirenVolume);
        file.SetValue(Section, "umgebung", AmbienceVolume);
        file.SetValue(Section, "meldungen", InterfaceVolume);
        file.SetValue(Section, "grafik", Quality.ToString());
        file.SetValue(Section, "grafikstand", QualityVersion);
        file.SetValue(Section, "vollbild", Fullscreen);
        file.SetValue(Section, "vsync", VSync);
        file.SetValue(Section, "bildrate", ShowFrameRate);
        file.SetValue(Section, "randscrollen", EdgeScrolling);
        file.SetValue(Section, "hinweise", ShowHints);
        file.SetValue(Section, "innenansicht", ShowInterior);
        return file.Save(path) == Error.Ok;
    }

    /// <summary>Beim ersten Start volle Qualität nur mit eigener Grafikkarte.</summary>
    private static GraphicsQuality SuggestQuality() =>
        RenderingServer.GetVideoAdapterType() == RenderingDevice.DeviceType.IntegratedGpu ? GraphicsQuality.Medium : GraphicsQuality.High;

    private static float ReadVolume(ConfigFile file, string key, float standard)
    {
        float value = Read(file, key, standard);
        return float.IsFinite(value) ? Mathf.Clamp(value, 0, 1) : standard;
    }

    private static T Read<[MustBeVariant] T>(ConfigFile file, string key, T standard)
    {
        Variant value = file.GetValue(Section, key, Variant.From(standard));
        return value.VariantType == Variant.From(standard).VariantType ? value.As<T>() : standard;
    }
}
