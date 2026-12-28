using System;
using FireCommand.Domain.Incidents;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Spuren eines Verkehrsunfalls auf der Fahrbahn: Glaskrümel, abgerissene Teile, ausgelaufenes Kühlwasser und Bremsspuren.</summary>
public static class CrashScene
{
    private const float GroundTop = 0.075f;
    private const float TrackWidth = 0.19f;
    private const float HalfAxle = 0.74f;

    private static readonly Material Coolant = CityMaterials.Plain("kuehlwasser", new Color(0.10f, 0.17f, 0.15f), 0.05f, 0.1f);
    private static readonly Material EngineOil = CityMaterials.Plain("motoroel", new Color(0.02f, 0.02f, 0.022f), 0.08f, 0.2f);
    private static readonly Material LampRed = CityMaterials.Plain("ruecklichtscherbe", new Color(0.45f, 0.02f, 0.02f), 0.15f);
    private static readonly Material LampWhite = CityMaterials.Plain("scheinwerferscherbe", new Color(0.75f, 0.79f, 0.80f), 0.1f, 0.3f);
    private static readonly Material Skid = new StandardMaterial3D
    {
        AlbedoColor = new Color(0.015f, 0.015f, 0.016f, 0.62f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.95f
    };

    /// <summary>Glaskrümel auf dem Boden, für eine Fläche mit Texturkoordinaten von 0 bis 1.</summary>
    public static readonly ShaderMaterial Shards = new() { Shader = GD.Load<Shader>("res://Assets/Shader/splitter.gdshader") };

    /// <summary>Lage und Drehung eines Unfallwagens, bezogen auf die Mitte des Einsatzorts, und die getroffene Seite.</summary>
    public static (Vector3 Place, float Angle, CrashSide Side) CarOf(IncidentKind kind, int column) => (kind, column) switch
    {
        // Der erste Wagen ist dem zweiten in die Fahrerseite gefahren.
        (IncidentKind.TrafficAccident, 0) => (new Vector3(-1.45f, 0, 0.25f), -Mathf.Pi / 2 + 0.16f, CrashSide.Front),
        (IncidentKind.TrafficAccident, _) => (new Vector3(1.0f, 0, -0.1f), 0.24f, CrashSide.Left),
        // Beide fahren nach Westen, das hintere Auto ist aufgefahren.
        (_, 0) => (new Vector3(-1.85f, 0, -0.1f), Mathf.Pi / 2 - 0.05f, CrashSide.Rear),
        _ => (new Vector3(1.75f, 0, 0.25f), Mathf.Pi / 2 + 0.09f, CrashSide.Front)
    };

    /// <summary>null, wenn der Einsatz kein Verkehrsunfall ist.</summary>
    public static Node3D CreateFor(Incident incident)
    {
        IncidentKind kind = incident.Scenario.Kind;
        var random = new Random(incident.Site.Id.Length * 31 + incident.Site.Id[^1]);
        var surfaces = new SurfaceBuilder();
        switch (kind)
        {
            case IncidentKind.TrafficAccident:
                AddShards(surfaces, new Vector3(0.1f, 0, 0.3f), 3.1f);
                AddShards(surfaces, new Vector3(1.7f, 0, 1.4f), 1.5f);
                AddParts(surfaces, new Vector3(0, 0, 0.8f), 2.6f, random);
                AddBumper(surfaces, new Vector3(-0.5f, GroundTop, 2.0f), 0.5f);
                SiteProps.AddBlot(surfaces, Coolant, new Vector3(-0.1f, GroundTop + 0.002f, 1.15f), 1.0f, 0.55f, 4);
                SiteProps.AddBlot(surfaces, EngineOil, new Vector3(-0.7f, GroundTop + 0.003f, 0.4f), 0.8f, 0.6f, 2);
                AddTracks(surfaces, CarOf(kind, 0), 7.5f, 0.10f);
                AddDrift(surfaces, CarOf(kind, 1), 1.5f);
                break;
            case IncidentKind.RearEndCollision:
                AddShards(surfaces, new Vector3(0, 0, 0.1f), 2.4f);
                AddParts(surfaces, new Vector3(0.1f, 0, 0.7f), 1.9f, random);
                AddBumper(surfaces, new Vector3(-0.3f, GroundTop, 1.75f), 1.25f);
                SiteProps.AddBlot(surfaces, Coolant, new Vector3(0.5f, GroundTop + 0.002f, 0.9f), 0.9f, 0.55f, 5);
                AddTracks(surfaces, CarOf(kind, 1), 7.5f, -0.03f);
                break;
            case IncidentKind.BusAccident:
                const float front = -SiteModels.BusLength / 2;
                AddShards(surfaces, new Vector3(front - 0.3f, 0, 1.2f), 2.6f);
                AddShards(surfaces, new Vector3(front + 3.4f, 0, 1.9f), 1.7f);
                AddParts(surfaces, new Vector3(front - 0.2f, 0, 1.4f), 1.9f, random);
                SiteProps.AddBlot(surfaces, Coolant, new Vector3(front + 0.7f, GroundTop + 0.002f, 1.5f), 1.2f, 0.6f, 3);
                AddTracks(surfaces, (new Vector3(2.8f, 0, 0), Mathf.Pi / 2, CrashSide.Front), 7.5f, 0.05f);
                break;
            default:
                return null;
        }

        return surfaces.Build("Unfallspuren");
    }

    /// <summary>Krümel von Sicherheitsglas. Eine Fläche genügt, das Material setzt die Scherben hinein.</summary>
    private static void AddShards(SurfaceBuilder surfaces, Vector3 center, float radius)
    {
        Vector3 at = center + Vector3.Up * (GroundTop + 0.006f);
        var x = new Vector3(radius, 0, 0);
        var z = new Vector3(0, 0, radius);
        surfaces.Quad(Shards, at - x + z, at + x + z, at + x - z, at - x - z, unitUv: true);
    }

    /// <summary>Abgerissene Kunststoffteile, Lampenscherben und eine Radkappe.</summary>
    private static void AddParts(SurfaceBuilder surfaces, Vector3 center, float radius, Random random)
    {
        float Next(double from, double to) => (float)(from + random.NextDouble() * (to - from));
        for (int i = 0; i < 26; i++)
        {
            float distance = radius * Mathf.Sqrt(Next(0.05, 1));
            Vector3 place = center + new Vector3(Next(-1, 1), 0, Next(-0.55, 1)).Normalized() * distance + Vector3.Up * (GroundTop + 0.02f);
            Material material = (i % 6) switch { 0 => LampWhite, 1 => LampRed, 2 => CityMaterials.Metal, _ => CityMaterials.Dark };
            float size = i % 6 < 2 ? Next(0.04, 0.10) : Next(0.06, 0.26);
            Vector3 right = Vector3.Right.Rotated(Vector3.Up, Next(0, Mathf.Tau));
            Vector3 up = Vector3.Up.Rotated(right, Next(-0.5, 0.5));
            surfaces.Box(material, place, right, up, new Vector3(size, 0.02f, size * Next(0.3, 0.7)));
        }

        Vector3 cap = center + new Vector3(radius * 0.8f, GroundTop, radius * 0.5f);
        surfaces.Lathe(CityMaterials.Metal, cap, new Vector3(0.08f, 1, 0.05f), 20, false, new Vector2(0.20f, 0), new Vector2(0.17f, 0.03f), new Vector2(0.06f, 0.045f), new Vector2(0.005f, 0.045f));
    }

    /// <summary>Abgerissene Stoßstange, in der Mitte geknickt.</summary>
    private static void AddBumper(SurfaceBuilder surfaces, Vector3 place, float angle)
    {
        Vector3 along = Vector3.Right.Rotated(Vector3.Up, angle);
        Vector3 bent = along.Rotated(Vector3.Up, 0.55f);
        Vector3 up = Vector3.Up.Rotated(along, 0.7f);
        surfaces.Box(CityMaterials.Dark, place + along * 0.38f + Vector3.Up * 0.08f, along, up, new Vector3(0.78f, 0.22f, 0.035f));
        surfaces.Box(CityMaterials.Dark, place - bent * 0.34f + Vector3.Up * 0.08f, bent, Vector3.Up.Rotated(bent, 0.7f), new Vector3(0.70f, 0.20f, 0.035f));
        surfaces.Box(CityMaterials.Metal, place + along * 0.3f + new Vector3(0, 0.05f, 0.22f), along, up, new Vector3(0.62f, 0.05f, 0.05f));
    }

    /// <summary>Bremsspuren hinter dem Fahrzeug, leicht gebogen und zum Anfang hin schmaler.</summary>
    private static void AddTracks(SurfaceBuilder surfaces, (Vector3 Place, float Angle, CrashSide Side) car, float length, float bend)
    {
        const int parts = 9;
        Vector3 back = Vector3.Back.Rotated(Vector3.Up, car.Angle);
        Vector3 side = Vector3.Right.Rotated(Vector3.Up, car.Angle);
        foreach (float wheel in new[] { -HalfAxle, HalfAxle })
        {
            Vector3 At(int i, float across)
            {
                float along = i * length / parts;
                float width = TrackWidth * Mathf.Min(1, (parts - i) / 3f + 0.25f);
                return car.Place + back * (1.1f + along) + side * (wheel + bend * along * along / length * 1.5f + across * width / 2) + Vector3.Up * (GroundTop + 0.004f);
            }

            for (int i = 0; i < parts; i++)
                surfaces.Quad(Skid, At(i, -1), At(i, 1), At(i + 1, 1), At(i + 1, -1));
        }
    }

    /// <summary>Radierspuren eines quer weggeschobenen Fahrzeugs.</summary>
    private static void AddDrift(SurfaceBuilder surfaces, (Vector3 Place, float Angle, CrashSide Side) car, float length)
    {
        Vector3 back = Vector3.Back.Rotated(Vector3.Up, car.Angle);
        Vector3 side = Vector3.Right.Rotated(Vector3.Up, car.Angle);
        foreach (float axle in new[] { -1.5f, 1.5f })
        {
            Vector3 from = car.Place + back * axle - side * (HalfAxle - 0.2f) + Vector3.Up * (GroundTop + 0.005f);
            Vector3 way = -side * length + back * 0.35f;
            surfaces.Quad(Skid, from + back * 0.13f, from - back * 0.13f, from + way - back * 0.05f, from + way + back * 0.05f);
        }
    }
}
