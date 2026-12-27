using System;
using System.Globalization;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Gemeinsames Aussehen von Tafeln, Knöpfen und Geldbeträgen.</summary>
public static class UiStyle
{
    public static readonly Color Good = new(0.45f, 0.90f, 0.50f);
    public static readonly Color Warning = new(1f, 0.78f, 0.30f);
    public static readonly Color Bad = new(1f, 0.45f, 0.38f);
    public static readonly Color Muted = new(0.68f, 0.72f, 0.78f);

    private static readonly NumberFormatInfo German = new() { NumberGroupSeparator = ".", NegativeSign = "-" };

    public static string Euro(int amount) => amount.ToString("#,0", German) + " €";

    public static PanelContainer CreatePanel()
    {
        var box = new StyleBoxFlat { BgColor = new Color(0.05f, 0.06f, 0.08f, 0.82f) };
        box.SetContentMarginAll(12);
        box.SetCornerRadiusAll(4);
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", box);
        return panel;
    }

    public static Label AddLabel(Container parent, string text, int size = 16, Color? color = null)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", size);
        if (color is { } value)
            label.AddThemeColorOverride("font_color", value);
        parent.AddChild(label);
        return label;
    }

    public static void Style(Button button) => SetColors(button, new Color(0.24f, 0.29f, 0.36f, 0.95f));

    /// <summary>Hebt den wichtigsten Knopf einer Ansicht hervor.</summary>
    public static void Highlight(Button button) => SetColors(button, new Color(0.70f, 0.13f, 0.10f));

    private static void SetColors(Button button, Color color)
    {
        button.AddThemeStyleboxOverride("normal", CreateButtonBox(color));
        button.AddThemeStyleboxOverride("hover", CreateButtonBox(color.Lightened(0.15f)));
        button.AddThemeStyleboxOverride("pressed", CreateButtonBox(color.Darkened(0.35f)));
        button.AddThemeStyleboxOverride("disabled", CreateButtonBox(new Color(0.14f, 0.16f, 0.19f, 0.9f)));
    }

    private static StyleBoxFlat CreateButtonBox(Color color)
    {
        var box = new StyleBoxFlat { BgColor = color, ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 3, ContentMarginBottom = 3 };
        box.SetCornerRadiusAll(4);
        return box;
    }

    /// <summary>Knopf ohne Tastaturfokus, sonst würde die Leertaste den zuletzt geklickten auslösen.</summary>
    public static Button AddButton(Container parent, string text, Action onPressed)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        Style(button);
        button.Pressed += onPressed;
        parent.AddChild(button);
        return button;
    }
}
