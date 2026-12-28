using System;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Licht am Himmel zu einer Uhrzeit bei klarem Wetter. Zwischen den Stützstellen wird gemischt.</summary>
public readonly record struct SkyState(
    double Hour, float Pitch, float Yaw, Color Sun, float SunEnergy, Color Top, Color Horizon, Color Ambient, float AmbientEnergy, float Night)
{
    private static readonly Color MoonLight = new(0.74f, 0.82f, 1f);
    private static readonly Color NightTop = new(0.010f, 0.016f, 0.040f);
    private static readonly Color NightHorizon = new(0.045f, 0.060f, 0.105f);
    private static readonly Color NightAmbient = new(0.44f, 0.50f, 0.66f);

    // Die Zeile für 17 Uhr ist der frühe Abend, mit dem jedes Spiel beginnt.
    private static readonly SkyState[] Course =
    {
        new(0, -50, 34, MoonLight, 0.20f, NightTop, NightHorizon, NightAmbient, 0.50f, 1),
        new(5, -50, 34, MoonLight, 0.20f, NightTop, NightHorizon, NightAmbient, 0.50f, 1),
        new(5.7, -30, 34, MoonLight, 0, new(0.06f, 0.09f, 0.18f), new(0.32f, 0.25f, 0.26f), new(0.40f, 0.48f, 0.75f), 0.72f, 0.75f),
        new(5.75, -7, 88, new(1, 0.50f, 0.30f), 0, new(0.06f, 0.09f, 0.18f), new(0.34f, 0.26f, 0.26f), new(0.40f, 0.48f, 0.75f), 0.72f, 0.70f),
        new(6.4, -10, 84, new(1, 0.62f, 0.40f), 0.75f, new(0.17f, 0.26f, 0.44f), new(0.76f, 0.58f, 0.48f), new(0.52f, 0.60f, 0.84f), 0.72f, 0.12f),
        new(7.5, -18, 74, new(1, 0.80f, 0.60f), 1.15f, new(0.20f, 0.33f, 0.54f), new(0.74f, 0.68f, 0.62f), new(0.55f, 0.66f, 0.90f), 0.75f, 0),
        new(10, -40, 42, new(1, 0.93f, 0.83f), 1.40f, new(0.18f, 0.35f, 0.62f), new(0.66f, 0.72f, 0.78f), new(0.60f, 0.70f, 0.90f), 0.80f, 0),
        new(13, -56, 0, new(1, 0.97f, 0.91f), 1.45f, new(0.17f, 0.35f, 0.64f), new(0.64f, 0.72f, 0.80f), new(0.62f, 0.72f, 0.90f), 0.82f, 0),
        new(17, -32, -52, new(1, 0.84f, 0.65f), 1.35f, new(0.20f, 0.32f, 0.52f), new(0.72f, 0.66f, 0.60f), new(0.55f, 0.66f, 0.90f), 0.75f, 0),
        new(19.2, -14, -76, new(1, 0.66f, 0.42f), 1.05f, new(0.17f, 0.25f, 0.44f), new(0.80f, 0.56f, 0.44f), new(0.52f, 0.58f, 0.84f), 0.70f, 0.10f),
        new(20.4, -6, -86, new(1, 0.46f, 0.28f), 0.35f, new(0.08f, 0.12f, 0.25f), new(0.52f, 0.33f, 0.30f), new(0.42f, 0.48f, 0.78f), 0.70f, 0.60f),
        new(20.8, -5, -88, new(1, 0.42f, 0.26f), 0, new(0.05f, 0.08f, 0.17f), new(0.28f, 0.21f, 0.24f), new(0.36f, 0.45f, 0.75f), 0.72f, 0.85f),
        new(20.85, -36, 34, MoonLight, 0, new(0.05f, 0.08f, 0.17f), new(0.26f, 0.20f, 0.24f), new(0.36f, 0.45f, 0.75f), 0.72f, 0.88f),
        new(21.6, -46, 34, MoonLight, 0.20f, NightTop, NightHorizon, NightAmbient, 0.50f, 1),
        new(24, -50, 34, MoonLight, 0.20f, NightTop, NightHorizon, NightAmbient, 0.50f, 1)
    };

    public static SkyState At(double hour)
    {
        int next = Math.Max(1, Array.FindIndex(Course, state => state.Hour >= hour));
        SkyState from = Course[next - 1];
        SkyState to = Course[next];
        var share = (float)((hour - from.Hour) / (to.Hour - from.Hour));
        return new SkyState(
            hour, Mathf.Lerp(from.Pitch, to.Pitch, share), Mathf.Lerp(from.Yaw, to.Yaw, share), from.Sun.Lerp(to.Sun, share),
            Mathf.Lerp(from.SunEnergy, to.SunEnergy, share), from.Top.Lerp(to.Top, share), from.Horizon.Lerp(to.Horizon, share),
            from.Ambient.Lerp(to.Ambient, share), Mathf.Lerp(from.AmbientEnergy, to.AmbientEnergy, share), Mathf.Lerp(from.Night, to.Night, share));
    }

    /// <summary>Anteil der Fenster, hinter denen Licht brennt: abends viele, tief in der Nacht nur wenige.</summary>
    public static float OccupiedWindows(double hour, float night) =>
        Mathf.Lerp(0.20f, hour is > 12 and < 23 ? 0.55f : hour is >= 5 and <= 12 ? 0.40f : 0.13f, night);
}
