using System;
using FireCommand.Game.Presentation;
using FireCommand.Game.Settings;
using Godot;

namespace FireCommand.Game.Menu;

/// <summary>Regler und Schalter der Einstellungen. Jede Änderung wirkt sofort.</summary>
public partial class SettingsPanel : Control
{
    private static readonly string[] QualityNames = { "Niedrig", "Mittel", "Hoch" };

    private GameSettings _settings;

    public static SettingsPanel Create(GameSettings settings, Action onClose)
    {
        var panel = new SettingsPanel { Name = "Einstellungen", _settings = settings, ProcessMode = ProcessModeEnum.Always };
        panel.SetAnchorsPreset(LayoutPreset.FullRect);
        VBoxContainer list = UiStyle.AddDialog(panel, "Einstellungen", out _);
        var table = new GridContainer { Columns = 2 };
        table.AddThemeConstantOverride("h_separation", 32);
        table.AddThemeConstantOverride("v_separation", 8);
        list.AddChild(table);

        panel.AddVolume(table, "Gesamtlautstärke", settings.MasterVolume, value => settings.MasterVolume = value);
        panel.AddVolume(table, "Fahrzeuge, Feuer und Wasser", settings.EffectsVolume, value => settings.EffectsVolume = value);
        panel.AddVolume(table, "Martinhorn", settings.SirenVolume, value => settings.SirenVolume = value);
        panel.AddVolume(table, "Umgebung", settings.AmbienceVolume, value => settings.AmbienceVolume = value);
        panel.AddVolume(table, "Meldungen", settings.InterfaceVolume, value => settings.InterfaceVolume = value);
        panel.AddQuality(table);
        panel.AddSwitch(table, "Vollbild", settings.Fullscreen, value => settings.Fullscreen = value);
        panel.AddSwitch(table, "Bildrate an den Monitor anpassen", settings.VSync, value => settings.VSync = value);
        panel.AddSwitch(table, "Bildrate anzeigen", settings.ShowFrameRate, value => settings.ShowFrameRate = value);
        panel.AddSwitch(table, "Karte am Bildrand verschieben", settings.EdgeScrolling, value => settings.EdgeScrolling = value);
        panel.AddSwitch(table, "Häuser und Wachen innen zeigen", settings.ShowInterior, value => settings.ShowInterior = value);
        panel.AddSwitch(table, "Hinweise zum nächsten Schritt", settings.ShowHints, value => settings.ShowHints = value);
        UiStyle.AddMenuButton(list, "Fertig", onClose).SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        return panel;
    }

    private void AddVolume(Container table, string text, float value, Action<float> change)
    {
        UiStyle.AddLabel(table, text, 18);
        var slider = new HSlider
        {
            Name = "Regler_" + text.Replace(' ', '_').Replace(",", string.Empty),
            MinValue = 0, MaxValue = 1, Step = 0.05, Value = value,
            CustomMinimumSize = new Vector2(280, 28), FocusMode = FocusModeEnum.None
        };
        slider.ValueChanged += changed =>
        {
            change((float)changed);
            _settings.Apply();
        };
        table.AddChild(slider);
    }

    private void AddQuality(Container table)
    {
        UiStyle.AddLabel(table, "Grafik", 18);
        var choice = new OptionButton { Name = "Grafik", FocusMode = FocusModeEnum.None };
        foreach (string name in QualityNames)
            choice.AddItem(name);
        choice.Selected = (int)_settings.Quality;
        choice.ItemSelected += index =>
        {
            _settings.Quality = (GraphicsQuality)index;
            _settings.Apply();
        };
        UiStyle.Style(choice);
        table.AddChild(choice);
    }

    private void AddSwitch(Container table, string text, bool value, Action<bool> change)
    {
        UiStyle.AddLabel(table, text, 18);
        var box = new Button
        {
            Name = "Schalter_" + text.Replace(' ', '_'), Text = value ? "An" : "Aus",
            ToggleMode = true, ButtonPressed = value, FocusMode = FocusModeEnum.None
        };
        UiStyle.Style(box);
        box.Toggled += changed =>
        {
            box.Text = changed ? "An" : "Aus";
            change(changed);
            _settings.Apply();
        };
        table.AddChild(box);
    }
}
