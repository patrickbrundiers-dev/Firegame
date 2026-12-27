using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>
/// Verteiler B-CBC: ein Eingang bei -Z, in der Mitte ein großer und an den Seiten je ein kleinerer Abgang bei +Z,
/// jeder mit eigenem Handrad. Aufbau wie beim Vorbild, zur Lesbarkeit um ein Fünftel vergrößert.
/// </summary>
public static class Manifold
{
    private const float Scale = 1.2f;
    private const float AxisHeight = 0.135f;
    private const float InletLength = 0.27f;
    private const float OutletLength = 0.24f;
    private const float LargePipe = 0.042f;
    private const float SmallPipe = 0.032f;

    private static readonly Vector3 Axis = Vector3.Up * AxisHeight;

    /// <summary>Richtungen der Abgänge: von vorn gesehen rechts, Mitte, links.</summary>
    private static readonly Vector3[] Directions =
    {
        new Vector3(-0.80f, 0, 0.60f), Vector3.Back, new Vector3(0.80f, 0, 0.60f)
    };

    /// <summary>Anschluss für die Leitung vom Fahrzeug.</summary>
    public static HosePort Inlet => new(Axis + Vector3.Forward * InletLength, Vector3.Forward);

    /// <summary>Anschluss für eine Leitung zum Strahlrohr.</summary>
    public static HosePort Outlet(int index) => new(Axis + Directions[index] * OutletLength, Directions[index]);

    public static Node3D Create()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Lathe(CityMaterials.Red, Axis, Vector3.Back, 20, true,
            new(LargePipe, -InletLength + 0.05f), new(LargePipe, -0.13f), new(0.060f, -0.09f), new(0.074f, -0.03f), new(0.074f, 0.03f), new(0.056f, 0.075f), new(0.001f, 0.09f));
        HoseCoupling.Add(surfaces, Axis + Vector3.Forward * InletLength, Vector3.Back, LargePipe);

        foreach (Vector3 direction in Directions)
        {
            float pipe = direction == Vector3.Back ? LargePipe : SmallPipe;
            surfaces.Lathe(CityMaterials.Red, Axis, direction, 16, true, new(pipe * 1.25f, 0.02f), new(pipe * 1.1f, 0.12f), new(pipe, 0.15f), new(pipe, OutletLength - 0.05f));
            HoseCoupling.Add(surfaces, Axis + direction * OutletLength, -direction, pipe);
            AddValve(surfaces, Axis + direction * 0.125f, pipe);
        }

        foreach (Vector3 foot in new[] { new Vector3(-0.10f, 0, 0.10f), new Vector3(0.10f, 0, 0.10f), new Vector3(0, 0, -0.16f) })
        {
            Vector3 top = new Vector3(foot.X * 0.5f, AxisHeight - 0.02f, foot.Z * 0.8f);
            surfaces.Lathe(CityMaterials.Red, foot, top - foot, 8, true, new(0.001f, 0), new(0.017f, 0.002f), new(0.011f, 0.02f), new(0.013f, top.DistanceTo(foot)));
        }

        Node3D manifold = surfaces.Build("Verteiler");
        manifold.Visible = false;
        return manifold;
    }

    public static Transform3D PlaceAt(Vector3 position, float heading) =>
        new(new Basis(Vector3.Up, heading).Scaled(Vector3.One * Scale), position);

    /// <summary>Ventil mit Haube, Spindel und Handrad auf einem Abgang.</summary>
    private static void AddValve(SurfaceBuilder surfaces, Vector3 seat, float pipe)
    {
        surfaces.Lathe(CityMaterials.Red, seat, Vector3.Up, 16, true, new(pipe * 1.12f, 0), new(pipe * 1.12f, 0.05f), new(pipe * 0.95f, 0.062f));
        surfaces.Lathe(CityMaterials.Metal, seat, Vector3.Up, 6, false, new(0.030f, 0.060f), new(0.030f, 0.078f), new(0.016f, 0.082f), new(0.016f, 0.095f), new(0.001f, 0.096f));
        surfaces.Lathe(CityMaterials.Metal, seat, Vector3.Up, 8, true, new(0.007f, 0.09f), new(0.007f, 0.138f), new(0.001f, 0.14f));
        Vector3 wheel = seat + Vector3.Up * 0.125f;
        surfaces.Ring(CityMaterials.Dark, wheel, Vector3.Up, 0.043f, 0.0075f);
        surfaces.Lathe(CityMaterials.Dark, wheel, Vector3.Up, 10, true, new(0.001f, -0.010f), new(0.014f, -0.009f), new(0.014f, 0.007f), new(0.001f, 0.009f));
        for (int i = 0; i < 4; i++)
        {
            Vector3 spoke = Vector3.Right.Rotated(Vector3.Up, Mathf.Pi / 2 * i + 0.4f);
            surfaces.Lathe(CityMaterials.Dark, wheel, spoke, 6, true, new(0.0055f, 0.008f), new(0.0045f, 0.042f));
        }
    }
}
