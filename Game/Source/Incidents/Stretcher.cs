using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Fahrtrage des Rettungsdienstes. Die Längsachse ist Z, das Kopfende liegt vorn bei +Z.</summary>
public static class Stretcher
{
    /// <summary>Höhe der Liegefläche.</summary>
    public const float Height = 0.78f;

    private const float Length = 1.95f;
    private const float Width = 0.58f;

    private static readonly Material Mattress = CityMaterials.Plain("trage-auflage", new Color(0.86f, 0.36f, 0.05f), 0.7f);
    private static readonly Material Rubber = CityMaterials.Plain("trage-rad", new Color(0.03f, 0.03f, 0.03f), 0.9f);

    public static Node3D Create()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Box(Mattress, new Vector3(0, Height - 0.05f, 0), new Vector3(Width - 0.08f, 0.10f, Length - 0.06f));
        surfaces.Box(CityMaterials.White, new Vector3(0, Height + 0.03f, Length / 2 - 0.22f), new Vector3(0.42f, 0.08f, 0.30f));
        foreach (float side in new[] { -1f, 1f })
        {
            surfaces.Box(CityMaterials.Metal, new Vector3(side * Width / 2, Height - 0.09f, 0), new Vector3(0.04f, 0.04f, Length + 0.36f));
            surfaces.Box(CityMaterials.Metal, new Vector3(side * Width / 2, Height + 0.09f, 0.1f), new Vector3(0.025f, 0.025f, 0.8f));
            foreach (float end in new[] { -1f, 1f })
            {
                surfaces.Box(CityMaterials.Metal, new Vector3(side * Width / 2, Height + 0.01f, 0.1f + end * 0.39f), new Vector3(0.025f, 0.18f, 0.025f));
                Vector3 slope = new Vector3(0, 1, -end * 0.55f).Normalized();
                surfaces.Box(CityMaterials.Metal, new Vector3(side * (Width / 2 - 0.05f), Height / 2 - 0.02f, end * 0.52f), Vector3.Right, slope, new Vector3(0.035f, 0.76f, 0.035f));
                surfaces.Box(Rubber, new Vector3(side * (Width / 2 - 0.05f), 0.09f, end * 0.74f), new Vector3(0.05f, 0.18f, 0.18f));
            }
        }

        return surfaces.Build("Trage");
    }
}
