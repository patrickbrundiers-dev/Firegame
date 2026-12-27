using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Bewegliche Sektionaltore einer Feuerwache. Halle und Öffnungen gehören zur Hülle des Gebäudes.</summary>
public partial class StationGates : Node3D
{
    public const float Width = 4.4f;
    public const float Height = 4.3f;

    /// <summary>Abstand der Tormitten von der Gebäudemitte. Die äußeren liegen in der Flucht der Stellplätze.</summary>
    public static readonly float[] Places = { -6f, 0f, 6f };

    private const int PanelCount = 5;
    private const float PanelHeight = Height / PanelCount;
    private const float SecondsToOpen = 3.5f;
    private const float BehindWall = 0.18f;
    private const float HallLight = 2.2f;

    private readonly List<(Node3D[] Panels, float Place)> _gates = new();
    private readonly OmniLight3D _light = new() { OmniRange = 17, LightColor = new Color(1f, 0.93f, 0.82f), Position = new Vector3(-5, 4.6f, 0) };
    private readonly bool[] _shouldOpen = new bool[2];
    private readonly float[] _opening = new float[2];

    /// <summary>Öffnet oder schließt das Tor vor einem Stellplatz.</summary>
    /// <param name="bay">Nummer des Stellplatzes, 0 im Norden.</param>
    public void SetOpen(int bay, bool open) => _shouldOpen[bay] = open;

    public bool IsMoving => Enumerable.Range(0, _opening.Length).Any(bay => _opening[bay] != (_shouldOpen[bay] ? 1 : 0));

    /// <summary>Anteil, zu dem das Tor offen ist.</summary>
    public float OpeningOf(int bay) => _opening[bay];

    /// <summary>Die Tore zeigen wie an jeder Wache nach Osten.</summary>
    public static StationGates Create(Building station)
    {
        var gates = new StationGates { Name = "Tore", Position = station.Center.ToWorld() + Vector3.Right * (float)station.Width / 2 };
        Mesh plain = BuildPanel(withWindows: false);
        Mesh glazed = BuildPanel(withWindows: true);
        foreach (float place in Places)
        {
            var panels = new Node3D[PanelCount];
            for (int row = 0; row < PanelCount; row++)
                gates.AddChild(panels[row] = new MeshInstance3D { Mesh = row is 2 or 3 ? glazed : plain });
            gates._gates.Add((panels, place));
        }

        gates.AddChild(gates._light);
        gates.Move(0);
        return gates;
    }

    public void Move(double delta)
    {
        for (int bay = 0; bay < _opening.Length; bay++)
            _opening[bay] = Mathf.MoveToward(_opening[bay], _shouldOpen[bay] ? 1 : 0, (float)delta / SecondsToOpen);
        foreach ((Node3D[] panels, float place) in _gates)
        {
            // Das mittlere Tor hat keinen Stellplatz und bleibt zu.
            float lifted = place == 0 ? 0 : Mathf.SmoothStep(0, 1, _opening[place < 0 ? 0 : 1]) * Height;
            for (int row = 0; row < PanelCount; row++)
            {
                // Oben laufen die Sektionen unter die Decke.
                float along = (row + 0.5f) * PanelHeight + lifted;
                bool overhead = along > Height;
                panels[row].Position = overhead
                    ? new Vector3(-BehindWall - (along - Height), Height + 0.12f, place)
                    : new Vector3(-BehindWall, along, place);
                panels[row].Rotation = new Vector3(0, 0, overhead ? Mathf.Pi / 2 : 0);
            }
        }

        float widest = _opening.Max();
        _light.Visible = widest > 0;
        _light.LightEnergy = HallLight * widest;
    }

    private static Mesh BuildPanel(bool withWindows)
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Box(CityMaterials.White, Vector3.Zero, new Vector3(0.08f, PanelHeight - 0.03f, Width));
        surfaces.Box(CityMaterials.Metal, new Vector3(0.045f, -PanelHeight / 2 + 0.03f, 0), new Vector3(0.03f, 0.05f, Width));
        for (int pane = 0; withWindows && pane < 4; pane++)
        {
            float z = (pane - 1.5f) * Width / 4;
            Vector3 right = Vector3.Forward * (Width / 8 - 0.08f);
            Vector3 up = Vector3.Up * (PanelHeight / 2 - 0.09f);
            var center = new Vector3(0.045f, 0, z);
            surfaces.Quad(CityMaterials.Glass, center - right - up, center + right - up, center + right + up, center - right + up,
                unitUv: true, new Color(0.17f + pane * 0.21f, 1, 0));
        }

        MeshInstance3D section = surfaces.Build("Sektion");
        Mesh mesh = section.Mesh;
        section.Free();
        return mesh;
    }
}
