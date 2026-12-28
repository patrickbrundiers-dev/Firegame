using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Fahrbarer Überdrucklüfter: Korb mit Flügelrad, Motor, Rahmen und zwei Räder. Er bläst nach +Z.</summary>
public partial class Blower : Node3D
{
    private const float AxisHeight = 0.52f;
    private const float Radius = 0.34f;
    private const float TurnsPerSecond = 7;

    private readonly Node3D _wheel = new() { Name = "Fluegelrad", Position = Vector3.Up * AxisHeight };

    public bool IsRunning { get; set; }

    public static Blower Create()
    {
        var blower = new Blower { Name = "Luefter", Visible = false };
        var body = new SurfaceBuilder();
        Vector3 axis = Vector3.Up * AxisHeight;
        foreach (float z in new[] { -0.12f, 0.12f })
        {
            body.Ring(CityMaterials.Red, axis + Vector3.Back * z, Vector3.Back, Radius + 0.03f, 0.018f);
            for (int ring = 1; ring < 5; ring++)
                body.Ring(CityMaterials.Metal, axis + Vector3.Back * z * 1.1f, Vector3.Back, Radius * ring / 5, 0.004f);
            for (int spoke = 0; spoke < 8; spoke++)
                body.Lathe(CityMaterials.Metal, axis + Vector3.Back * z * 1.1f, Vector3.Right.Rotated(Vector3.Back, Mathf.Tau * spoke / 8), 5, true, new(0.004f, 0), new(0.004f, Radius + 0.03f));
        }

        body.Lathe(CityMaterials.Red, axis, Vector3.Back, 28, true, new(Radius + 0.03f, -0.12f), new(Radius + 0.045f, 0), new(Radius + 0.03f, 0.12f));
        // Motor und Tank hinter dem Flügelrad
        body.Box(CityMaterials.Dark, axis + new Vector3(0, -0.05f, -0.30f), new Vector3(0.26f, 0.28f, 0.24f));
        body.Box(CityMaterials.Red, axis + new Vector3(0, 0.14f, -0.30f), new Vector3(0.24f, 0.10f, 0.22f));
        body.Box(CityMaterials.Metal, axis + new Vector3(0.17f, -0.02f, -0.30f), new Vector3(0.08f, 0.12f, 0.14f));
        foreach (float side in new[] { -1f, 1f })
        {
            body.Lathe(CityMaterials.Dark, new Vector3(side * 0.30f, 0.11f, -0.22f), Vector3.Right, 18, false, new(0.001f, -0.03f), new(0.11f, -0.03f), new(0.11f, 0.03f), new(0.001f, 0.03f));
            Tube(body, new Vector3(side * 0.22f, 0.11f, -0.22f), new Vector3(side * 0.22f, 0.05f, 0.24f));
            Tube(body, new Vector3(side * 0.22f, 0.11f, -0.22f), new Vector3(side * 0.24f, 0.95f, -0.44f));
            Tube(body, new Vector3(side * 0.22f, 0.10f, -0.05f), new Vector3(side * 0.30f, AxisHeight - 0.18f, 0));
        }

        Tube(body, new Vector3(-0.24f, 0.95f, -0.44f), new Vector3(0.24f, 0.95f, -0.44f));
        Tube(body, new Vector3(-0.22f, 0.05f, 0.24f), new Vector3(0.22f, 0.05f, 0.24f));
        blower.AddChild(body.Build("Gestell"));

        var blades = new SurfaceBuilder();
        blades.Lathe(CityMaterials.Dark, Vector3.Zero, Vector3.Back, 12, true, new(0.001f, -0.06f), new(0.06f, -0.05f), new(0.06f, 0.03f), new(0.001f, 0.07f));
        for (int i = 0; i < 7; i++)
        {
            Vector3 outward = Vector3.Right.Rotated(Vector3.Back, Mathf.Tau * i / 7);
            Vector3 pitched = outward.Cross(Vector3.Back).Rotated(outward, 0.6f);
            blades.Box(CityMaterials.Anthracite, outward * Radius * 0.55f, outward, pitched, new Vector3(Radius * 0.8f, 0.12f, 0.008f));
        }

        blower._wheel.AddChild(blades.Build("Fluegel"));
        blower.AddChild(blower._wheel);
        return blower;
    }

    public override void _Process(double delta)
    {
        if (IsRunning)
            _wheel.RotateZ((float)delta * TurnsPerSecond * Mathf.Tau);
    }

    private static void Tube(SurfaceBuilder surfaces, Vector3 from, Vector3 to) =>
        surfaces.Lathe(CityMaterials.Metal, from, to - from, 8, true, new(0.014f, 0), new(0.014f, from.DistanceTo(to)));
}
