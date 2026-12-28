using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FireCommand.Domain.Fire;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Oberflächen eines Brandraums. Die Zahlen gelten auch im Shader.</summary>
public enum RoomPattern
{
    Smooth,
    Wood,
    Fabric,
    Parquet,
    Tiles,
    Wallpaper,
    Carpet
}

/// <summary>Alles, was sich mit dem Brand einer Einheit ändert: Oberflächen, Flammen, Rauchschicht, Licht, Nässe und Glut.</summary>
public partial class RoomLook : Node3D
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private static readonly ShaderValue CharredValue = new("verkohlt");
    private static readonly ShaderValue BurningValue = new("brennt");
    private static readonly ShaderValue EmbersValue = new("glut");
    private static readonly ShaderValue SootValue = new("russ");
    private static readonly ShaderValue SootLineValue = new("russgrenze");
    private static readonly ShaderValue SmokeValue = new("rauch");
    private static readonly ShaderValue SmokeBaseValue = new("rauchgrenze");
    private static readonly ShaderValue WetValue = new("nass");
    private static readonly ShaderValue DensityValue = new("dichte");
    private static readonly ShaderValue SteamValue = new("dampf");
    private static readonly ShaderValue FlamesValue = new("flammen");
    private static readonly ShaderValue GlowValue = new("schein");

    private const float LayerTop = 2.45f;
    private const float SecondsToWet = 5;
    private const float SecondsToShowSmoke = 1.5f;

    private readonly Dictionary<(Color, RoomPattern, int), ShaderMaterial> _paints = new();
    private readonly List<(ShaderMaterial Material, int Seat, Dictionary<ShaderValue, float> Last)> _surfaces = new();
    private readonly List<(CpuParticles3D Particles, int Seat, float From)> _flames = new();
    private readonly List<(MeshInstance3D Node, ShaderMaterial Material, float Share, Dictionary<ShaderValue, float> Last)> _layers = new();
    private readonly List<(OmniLight3D Light, int Seat)> _lights = new();
    private readonly Label3D _label = ParticleFactory.CreateLabel(string.Empty, new Color(1f, 0.72f, 0.42f));
    private Vector3 _hearth;
    private float _sootLine = LayerTop;
    private float _soot;
    private float _wet;
    private float _base = LayerTop;
    private string _shownLabel;
    private bool _knowsHearth;

    public FireCell Cell { get; private init; }

    /// <summary>Lage jeder Brandstelle auf dem Geschoss, in der Reihenfolge von <see cref="FireCell.Seats"/>.</summary>
    public Vector3[] SeatPlaces { get; } = new Vector3[5];

    public Node3D Curtain { get; set; }

    /// <summary>Heile und geplatzte Scheiben.</summary>
    public List<(Node3D Whole, Node3D Broken)> Windows { get; } = new();

    /// <param name="cell">Brandraum, null für Räume, in denen es nie brennt.</param>
    public static RoomLook Create(FireCell cell) => new() { Name = $"Raum{cell?.Column}", Cell = cell };

    /// <param name="seat">Brandstelle, zu der das Material gehört, -1 für Boden und Wände.</param>
    public Material Paint(Color color, RoomPattern pattern = RoomPattern.Smooth, int seat = -1, float roughness = 0.8f)
    {
        if (_paints.TryGetValue((color, pattern, seat), out ShaderMaterial material))
            return material;

        material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shader/brandgut.gdshader") };
        material.SetShaderParameter("rauschen", GD.Load<Texture2D>("res://Assets/Stadt/rauschen.png"));
        material.SetShaderParameter("farbe", color);
        material.SetShaderParameter("muster", (int)pattern);
        material.SetShaderParameter("rauheit", roughness);
        _paints.Add((color, pattern, seat), material);
        _surfaces.Add((material, seat, new Dictionary<ShaderValue, float>()));
        return material;
    }

    /// <summary>Flammen auf einem Möbelstück.</summary>
    /// <param name="extents">Halbe Ausdehnung der brennenden Fläche.</param>
    /// <param name="from">Ab dieser Stärke der Brandstelle brennt es hier.</param>
    public void AddFlames(int seat, Vector3 place, Vector3 extents, float from = 0)
    {
        CpuParticles3D flames = ParticleFactory.CreateRoomFlames();
        flames.Position = place;
        flames.EmissionBoxExtents = extents;
        flames.Amount = Mathf.Clamp(Mathf.RoundToInt(14 + (extents.X + extents.Z) * 16), 14, 60);
        AddChild(flames);
        _flames.Add((flames, seat, from));
    }

    public void AddLight(int seat, Vector3 place)
    {
        var light = new OmniLight3D { Position = place, LightColor = new Color(1, 0.50f, 0.18f), OmniRange = 7.5f, OmniAttenuation = 1.1f, Visible = false };
        _lights.Add((light, seat));
        AddChild(light);
    }

    /// <summary>Rauchschicht aus übereinanderliegenden Lagen für ein Zimmer.</summary>
    public void AddSmokeLayer(Vector3 middle, Vector2 size)
    {
        const int count = 6;
        for (int i = 0; i < count; i++)
        {
            var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shader/rauchschicht.gdshader"), RenderPriority = i };
            material.SetShaderParameter("rauschen", GD.Load<Texture2D>("res://Assets/Stadt/rauschen.png"));
            material.SetShaderParameter("lage", (float)i);
            var node = new MeshInstance3D
            {
                Mesh = new PlaneMesh { Size = size }, Position = middle, MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false
            };
            AddChild(node);
            _layers.Add((node, material, (i + 0.5f) / count, new Dictionary<ShaderValue, float>()));
        }
    }

    /// <summary>Setzt die Beschriftung und den Brandherd, sobald alle Möbel stehen.</summary>
    public void Complete(Vector3 labelPlace)
    {
        _hearth = SeatPlaces[0];
        foreach (ShaderMaterial material in _paints.Values)
            material.SetShaderParameter("herd", _hearth);
        _label.Position = labelPlace;
        AddChild(_label);
    }

    public void Show(float seconds, float delta)
    {
        bool burning = Cell.State == FireCellState.Burning;
        var smoke = (float)Cell.Smoke;
        float filling = Mathf.Clamp((float)(FireCell.RoomHeight - Cell.SmokeBase) / 2.3f, 0, 1);
        _base = Mathf.Lerp(_base, (float)Cell.SmokeBase, 1 - Mathf.Exp(-delta / SecondsToShowSmoke));
        // Der Ruß bleibt, wo der Rauch am tiefsten stand.
        if (Cell.Fuel < 1)
            _sootLine = Mathf.Min(_sootLine, _base);
        _soot = Mathf.Max(_soot, Mathf.Clamp((float)(1 - Cell.Fuel) * 5 + Mathf.Max(0, smoke - 0.4f) * 0.5f, 0, 1));
        float wettest = (float)Cell.Seats.Max(seat => seat.Wetness);
        _wet = Mathf.MoveToward(_wet, Mathf.Max(_wet * 0.98f, wettest), delta / SecondsToWet);
        ShowSurfaces(filling);
        ShowFlames(burning);
        ShowSmoke(filling, seconds);
        ShowLights(burning, seconds);
        foreach ((Node3D whole, Node3D broken) in Windows)
        {
            whole.Visible = !Cell.HasBrokenWindows;
            broken.Visible = Cell.HasBrokenWindows;
        }

        if (Curtain != null)
            Curtain.Visible = Cell.HasSmokeCurtain;
        ShowLabel(burning);
    }

    private void ShowSurfaces(float filling)
    {
        var embers = (float)Cell.Embers;
        foreach ((ShaderMaterial material, int index, Dictionary<ShaderValue, float> last) in _surfaces)
        {
            FireSeat seat = index < 0 ? null : Cell.Seats[index];
            // Boden und Wände verkohlen erst, wenn der ganze Raum lange gebrannt hat.
            float charred = seat != null ? (float)seat.Char : Mathf.Clamp((float)(0.75 - Cell.Fuel) * 1.4f, 0, 0.8f);
            CharredValue.Set(material, last, charred);
            BurningValue.Set(material, last, seat != null ? (float)seat.Burn : 0);
            EmbersValue.Set(material, last, seat != null ? embers * Mathf.Min(1, charred * 1.5f) : 0);
            SootValue.Set(material, last, _soot);
            SootLineValue.Set(material, last, _sootLine);
            SmokeValue.Set(material, last, filling);
            SmokeBaseValue.Set(material, last, _base);
            WetValue.Set(material, last, index < 0 ? _wet * 0.75f : (float)seat.Wetness);
        }
    }

    private void ShowFlames(bool burning)
    {
        foreach ((CpuParticles3D flames, int index, float from) in _flames)
        {
            var burn = (float)Cell.Seats[index].Burn;
            flames.Emitting = burning && burn > from;
            flames.ScaleAmountMin = 0.45f + burn * 0.45f;
            flames.ScaleAmountMax = 0.80f + burn * 0.85f;
        }
    }

    private void ShowSmoke(float filling, float seconds)
    {
        if (!_knowsHearth)
        {
            // Erst im Szenenbaum steht fest, wo der Raum in der Welt liegt.
            _knowsHearth = true;
            Vector3 world = ToGlobal(_hearth);
            foreach ((MeshInstance3D _, ShaderMaterial layer, float _, Dictionary<ShaderValue, float> _) in _layers)
                layer.SetShaderParameter("herd", new Vector2(world.X, world.Z));
        }

        // Heiße Rauchgase brennen unter der Decke mit, beim Durchzünden schlagartig.
        float flames = Cell.IsFlashing ? 1 : Cell.State != FireCellState.Burning ? 0 : Mathf.Clamp(((float)Cell.Temperature - 480) / 450, 0, 0.75f);
        float glow = (float)Cell.Intensity * (0.8f + 0.2f * Mathf.Sin(seconds * 13));
        // Von oben gesehen liegt der Rauch über allem. Er bleibt so licht, dass Trupp und Feuer zu erkennen sind.
        float density = Mathf.Clamp(filling * 1.3f, 0, 1) * 0.17f + (float)Cell.Steam * 0.05f;
        foreach ((MeshInstance3D node, ShaderMaterial material, float share, Dictionary<ShaderValue, float> last) in _layers)
        {
            node.Visible = filling > 0.04f || Cell.Steam > 0.03;
            node.Position = node.Position with { Y = Mathf.Lerp(_base, LayerTop, share) };
            DensityValue.Set(material, last, density);
            SteamValue.Set(material, last, (float)Cell.Steam);
            FlamesValue.Set(material, last, share > 0.3f ? flames : 0);
            GlowValue.Set(material, last, glow);
        }
    }

    private void ShowLights(bool burning, float seconds)
    {
        foreach ((OmniLight3D light, int index) in _lights)
        {
            var burn = (float)Cell.Seats[index].Burn;
            float flicker = 0.85f + 0.15f * Mathf.Sin(seconds * 17 + index * 2 + Cell.Column) * Mathf.Sin(seconds * 7.3f + index);
            bool glows = Cell.Embers > 0 && index == 0;
            light.Visible = (burning && burn > 0) || glows;
            light.LightEnergy = burning ? (0.8f + burn * 2.6f + (Cell.IsFlashing ? 3 : 0)) * flicker : (float)Cell.Embers * 0.5f;
        }
    }

    private void ShowLabel(bool burning)
    {
        _label.Visible = burning || Cell.Temperature > 120;
        if (!_label.Visible)
            return;

        string state = Cell.IsFlashing ? "\nRauchgase zünden durch"
            : Cell.HasFlashedOver ? "\nRaum hat durchgezündet"
            : burning && Cell.IsStarvedOfAir ? "\nDem Feuer fehlt Luft" : string.Empty;
        string text = string.Create(German, $"{Cell.Temperature:0} °C unter der Decke\nRauch ab {Cell.SmokeBase:0.0} m, Sicht {Cell.Sight:0} m{state}");
        if (text != _shownLabel)
            _label.Text = _shownLabel = text;
    }
}
