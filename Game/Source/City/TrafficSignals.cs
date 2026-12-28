using System.Linq;
using Godot;

namespace FireCommand.Game.City;

/// <summary>
/// Lampen aller Ampeln der Stadt. Je Farbe und Phase genügt ein Netz, geschaltet wird nur die Sichtbarkeit.
/// Einsatzfahrzeuge fahren mit Sonderrechten und achten nicht darauf.
/// </summary>
public sealed partial class TrafficSignals : Node3D
{
    private const double GreenTime = 16;
    private const double YellowTime = 3;
    private const double ClearTime = 2;
    private const double HalfCycle = GreenTime + YellowTime + ClearTime;

    private static readonly Color[] Colors =
    {
        new(0.95f, 0.10f, 0.06f), new(0.98f, 0.62f, 0.05f), new(0.10f, 0.85f, 0.38f)
    };

    private readonly SurfaceBuilder[] _lamps = Enumerable.Range(0, 6).Select(_ => new SurfaceBuilder()).ToArray();
    private readonly MeshInstance3D[] _meshes = new MeshInstance3D[6];
    private double _time;

    /// <param name="color">0 rot, 1 gelb, 2 grün.</param>
    public void AddLamp(Vector3 center, Vector3 right, Vector3 outward, int color, bool isFirstPhase) =>
        _lamps[color + (isFirstPhase ? 0 : 3)].Lathe(MaterialOf(color), center, outward, 10, false,
            new Vector2(0.105f, 0), new Vector2(0.105f, 0.03f), new Vector2(0.01f, 0.05f));

    public override void _Ready()
    {
        Name = "Ampeln";
        for (int i = 0; i < _meshes.Length; i++)
        {
            _meshes[i] = _lamps[i].Build("Lampen" + i);
            _meshes[i].CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            AddChild(_meshes[i]);
        }

        Show(0);
    }

    public override void _Process(double delta) => Show(_time = (_time + delta) % (HalfCycle * 2));

    private void Show(double time)
    {
        for (int phase = 0; phase < 2; phase++)
        {
            double own = (time + phase * HalfCycle) % (HalfCycle * 2);
            bool isGreen = own < GreenTime;
            bool isYellow = !isGreen && own < GreenTime + YellowTime;
            // Vor Grün leuchten Rot und Gelb gemeinsam.
            bool isAboutToStart = own > HalfCycle * 2 - 1.5;
            _meshes[phase * 3].Visible = !isGreen && !isYellow;
            _meshes[phase * 3 + 1].Visible = isYellow || isAboutToStart;
            _meshes[phase * 3 + 2].Visible = isGreen;
        }
    }

    private static Material MaterialOf(int color) => new StandardMaterial3D
    {
        AlbedoColor = Colors[color], EmissionEnabled = true, Emission = Colors[color], EmissionEnergyMultiplier = 2.4f
    };
}
