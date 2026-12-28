using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Anschluss für einen Schlauch: Lage und Richtung, in die der Schlauch abgeht.</summary>
public readonly record struct HosePort(Vector3 Position, Vector3 Direction)
{
    public HosePort In(Transform3D place) => new(place * Position, (place.Basis * Direction).Normalized());
}

/// <summary>Halbe Schlauchkupplung aus Leichtmetall mit Knaggen und Griffrippen.</summary>
public static class HoseCoupling
{
    /// <param name="face">Mitte der Dichtfläche.</param>
    /// <param name="axis">Von der Dichtfläche zum eigenen Rohr oder Schlauch.</param>
    /// <param name="pipe">Radius des Rohrs oder Schlauchs.</param>
    public static void Add(SurfaceBuilder surfaces, Vector3 face, Vector3 axis, float pipe)
    {
        axis = axis.Normalized();
        float rim = pipe * 1.55f;
        surfaces.Lathe(CityMaterials.Metal, face, axis, 20, false,
            new(0.001f, 0), new(rim * 0.94f, 0), new(rim, 0.004f), new(rim, 0.022f), new(rim * 0.86f, 0.027f), new(rim * 0.82f, 0.042f), new(pipe * 1.12f, 0.048f), new(pipe * 1.08f, 0.075f), new(pipe * 0.9f, 0.078f));
        Vector3 across = axis.Cross(Mathf.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        for (int i = 0; i < 6; i++)
        {
            Vector3 outward = across.Rotated(axis, Mathf.Tau * i / 6);
            bool isLug = i % 3 == 0;
            surfaces.Box(CityMaterials.Metal, face + axis * (isLug ? 0.012f : 0.032f) + outward * rim * (isLug ? 1.0f : 0.9f), axis.Cross(outward), outward,
                new Vector3(rim * (isLug ? 0.5f : 0.22f), rim * 0.22f, isLug ? 0.022f : 0.018f));
        }
    }
}
