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
    public static readonly Color Accent = new(0.80f, 0.15f, 0.11f);

    public const int IconButtonSize = 42;

    public static readonly Color GeneralCommand = new(0.17f, 0.23f, 0.31f, 0.95f);
    public static readonly Color FireCommand = new(0.36f, 0.11f, 0.10f, 0.95f);
    public static readonly Color HelpCommand = new(0.42f, 0.35f, 0.24f, 0.95f);

    private static readonly Color PanelColor = new(0.055f, 0.070f, 0.095f, 0.88f);
    private static readonly Color ButtonColor = new(0.17f, 0.21f, 0.27f, 0.95f);
    private static readonly NumberFormatInfo German = new() { NumberGroupSeparator = ".", NegativeSign = "-" };

    public static string Euro(int amount) => amount.ToString("#,0", German) + " €";

    /// <param name="accented">Roter Balken am linken Rand für wichtige Tafeln.</param>
    public static PanelContainer CreatePanel(bool accented = false)
    {
        var box = new StyleBoxFlat { BgColor = PanelColor, BorderColor = accented ? Accent : new Color(1, 1, 1, 0.07f) };
        box.SetBorderWidthAll(accented ? 0 : 1);
        box.BorderWidthLeft = accented ? 4 : 1;
        box.SetContentMarginAll(12);
        box.SetCornerRadiusAll(6);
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

    public static void Style(Button button) => SetColors(button, ButtonColor);

    /// <summary>Hebt den wichtigsten Knopf einer Ansicht hervor.</summary>
    public static void Highlight(Button button) => SetColors(button, new Color(0.70f, 0.13f, 0.10f));

    private static void SetColors(Button button, Color color)
    {
        button.AddThemeStyleboxOverride("normal", CreateButtonBox(color));
        button.AddThemeStyleboxOverride("hover", CreateButtonBox(color.Lightened(0.15f)));
        StyleBoxFlat pressed = CreateButtonBox(new Color(0.12f, 0.30f, 0.20f, 0.95f));
        pressed.BorderColor = Good;
        pressed.BorderWidthLeft = 3;
        button.AddThemeStyleboxOverride("pressed", button.ToggleMode ? pressed : CreateButtonBox(color.Darkened(0.35f)));
        button.AddThemeStyleboxOverride("hover_pressed", button.ToggleMode ? pressed : CreateButtonBox(color.Darkened(0.35f)));
        button.AddThemeStyleboxOverride("disabled", CreateButtonBox(new Color(0.11f, 0.13f, 0.16f, 0.85f)));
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

    /// <summary>Kleiner Knopf nur mit Icon. Der Text erscheint erst, wenn die Maus darauf stehen bleibt.</summary>
    public static Button AddIconButton(Container parent, Texture2D icon, string text, Color color, Action onPressed)
    {
        Button button = AddButton(parent, string.Empty, onPressed);
        SetColors(button, color);
        button.Icon = icon;
        button.ExpandIcon = true;
        button.AddThemeColorOverride("icon_disabled_color", Colors.White);
        button.IconAlignment = HorizontalAlignment.Center;
        button.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
        button.CustomMinimumSize = new Vector2(IconButtonSize, IconButtonSize);
        button.TooltipText = text;
        button.AccessibilityName = text;
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            button.GetThemeStylebox(state).SetContentMarginAll(5);
        return button;
    }

    /// <summary>Kleiner dunkler Kasten für das Icon am Mauszeiger.</summary>
    public static StyleBox CreateHintBox()
    {
        var box = new StyleBoxFlat { BgColor = PanelColor };
        box.SetCornerRadiusAll(5);
        return box;
    }

    /// <summary>Gut lesbare Hinweise im Stil der Tafeln für alles unterhalb der Tafel.</summary>
    public static Theme CreateTooltipTheme()
    {
        var box = new StyleBoxFlat { BgColor = PanelColor with { A = 0.97f }, BorderColor = new Color(1, 1, 1, 0.25f) };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(4);
        box.ContentMarginLeft = box.ContentMarginRight = 10;
        box.ContentMarginTop = box.ContentMarginBottom = 5;
        var theme = new Theme();
        theme.SetStylebox("panel", "TooltipPanel", box);
        theme.SetFontSize("font_size", "TooltipLabel", 16);
        theme.SetColor("font_color", "TooltipLabel", Colors.White);
        return theme;
    }

    /// <summary>Großer Knopf für Menüs.</summary>
    public static Button AddMenuButton(Container parent, string text, Action onPressed)
    {
        Button button = AddButton(parent, text, onPressed);
        button.CustomMinimumSize = new Vector2(340, 46);
        button.AddThemeFontSizeOverride("font_size", 20);
        return button;
    }

    /// <summary>Tafel in der Bildmitte mit Überschrift, die mit ihrem Inhalt wächst.</summary>
    public static VBoxContainer AddDialog(Control parent, string title, out PanelContainer panel)
    {
        panel = CreatePanel();
        parent.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        panel.GrowHorizontal = Control.GrowDirection.Both;
        panel.GrowVertical = Control.GrowDirection.Both;
        var margin = new MarginContainer();
        foreach (string side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 12);
        panel.AddChild(margin);
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 10);
        margin.AddChild(list);
        if (title != null)
            AddLabel(list, title, 26).HorizontalAlignment = HorizontalAlignment.Center;
        return list;
    }

    public static void Clear(Node parent)
    {
        foreach (Node old in parent.GetChildren())
        {
            parent.RemoveChild(old);
            old.QueueFree();
        }
    }
}
