using System;
using FireCommand.Game.Incidents;
using Godot;

namespace FireCommand.Game.Vehicles;

/// <summary>Kleine Wasseranzeige über einem Löschfahrzeug: Balken mit dem Füllstand und darunter die Liter.</summary>
public partial class WaterGauge : Node3D
{
    private const int Pixels = 100;
    private const int Rows = 12;
    private const double Low = 0.25;

    private static readonly Color Full = new(0.25f, 0.62f, 1);
    private static readonly Color Warning = new(1, 0.42f, 0.18f);
    private static readonly Color Back = new(0.05f, 0.06f, 0.08f, 0.85f);

    private readonly Label3D _label = ParticleFactory.CreateLabel(string.Empty, Colors.White);
    private readonly Sprite3D _bar = new()
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FixedSize = true, PixelSize = 0.0011f, Offset = new Vector2(0, 34),
        TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest, Shaded = false
    };

    private int _shown = -1;

    public static WaterGauge Create(float height)
    {
        var gauge = new WaterGauge { Name = "Wasseranzeige", Position = Vector3.Up * (height + 1.1f), Visible = false };
        gauge.AddChild(gauge._label);
        gauge.AddChild(gauge._bar);
        return gauge;
    }

    public void Show(double liters, double capacity)
    {
        double share = liters / capacity;
        int filled = (int)Math.Ceiling(share * Pixels);
        _label.Text = liters < 1 ? "Tank leer" : $"{Math.Round(liters / 10) * 10:0} l";
        _label.Modulate = share < Low ? Warning : Colors.White;
        if (filled == _shown)
            return;

        _shown = filled;
        Image image = Image.CreateEmpty(Pixels + 4, Rows, false, Image.Format.Rgba8);
        image.Fill(Back);
        if (filled > 0)
            image.FillRect(new Rect2I(2, 2, filled, Rows - 4), share < Low ? Warning : Full);
        _bar.Texture = ImageTexture.CreateFromImage(image);
    }
}
