using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using Godot;

namespace FireCommand.Game.City;

/// <summary>
/// Lampen aller Ampeln der Stadt. Je Farbe und Phase genügt ein Netz, geschaltet wird nur die Sichtbarkeit.
/// Einsatzfahrzeuge fahren mit Sonderrechten und achten nicht darauf, die Autos der Anwohner schon.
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
    private readonly HashSet<string> _junctions = new();
    private readonly Dictionary<string, SurfaceBuilder[]> _stationLamps = new();
    private readonly Dictionary<string, MeshInstance3D[]> _stationMeshes = new();
    private double _time;

    /// <summary>Merkt sich, dass an diesem Knoten der Straßen eine Ampel steht.</summary>
    public void AddJunction(string nodeId) => _junctions.Add(nodeId);

    /// <summary>Hat ein Auto mit dieser Fahrtrichtung Grün? Ohne Ampel immer.</summary>
    /// <param name="heading">Richtung in Grad, 90 ist Osten.</param>
    public bool MayEnter(string nodeId, double heading)
    {
        bool isFirstPhase = Mathf.Abs(Mathf.Sin(Mathf.DegToRad(heading))) > 0.7;
        return !_junctions.Contains(nodeId) || (_time + (isFirstPhase ? 0 : HalfCycle)) % (HalfCycle * 2) < GreenTime;
    }

    /// <param name="color">0 rot, 1 gelb, 2 grün.</param>
    public void AddLamp(Vector3 center, Vector3 right, Vector3 outward, int color, bool isFirstPhase) =>
        AddLamp(_lamps[color + (isFirstPhase ? 0 : 3)], center, outward, color);

    /// <summary>Lampe der Ampel vor einer Feuerwache.</summary>
    /// <param name="color">0 rot, 1 gelb.</param>
    public void AddStationLamp(string stationId, Vector3 center, Vector3 outward, int color)
    {
        if (!_stationLamps.TryGetValue(stationId, out SurfaceBuilder[] lamps))
            _stationLamps.Add(stationId, lamps = new[] { new SurfaceBuilder(), new SurfaceBuilder() });
        AddLamp(lamps[color], center, outward, color);
    }

    public void ShowStation(string stationId, StationSignalPhase phase)
    {
        if (!_stationMeshes.TryGetValue(stationId, out MeshInstance3D[] meshes))
            return;
        meshes[0].Visible = phase == StationSignalPhase.Red;
        meshes[1].Visible = phase == StationSignalPhase.Yellow;
    }

    private static void AddLamp(SurfaceBuilder lamps, Vector3 center, Vector3 outward, int color) =>
        lamps.Lathe(MaterialOf(color), center, outward, 10, false,
            new Vector2(0.105f, 0), new Vector2(0.105f, 0.03f), new Vector2(0.01f, 0.05f));

    public override void _Ready()
    {
        Name = "Ampeln";
        for (int i = 0; i < _meshes.Length; i++)
        {
            _meshes[i] = Build(_lamps[i], "Lampen" + i);
        }

        foreach ((string station, SurfaceBuilder[] lamps) in _stationLamps)
        {
            _stationMeshes.Add(station, lamps.Select((lamp, color) => Build(lamp, $"Wachampel{color}-{station}".ValidateNodeName())).ToArray());
            ShowStation(station, StationSignalPhase.Dark);
        }

        Show(0);
    }

    public override void _Process(double delta) => Show(_time = (_time + delta) % (HalfCycle * 2));

    private MeshInstance3D Build(SurfaceBuilder lamps, string name)
    {
        MeshInstance3D mesh = lamps.Build(name);
        mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        AddChild(mesh);
        return mesh;
    }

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
