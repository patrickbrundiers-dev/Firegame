using System;
using FireCommand.Domain.World;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Verkohlte Reste eines eingestürzten Dachs: offener Dachraum, Sparren, Träger und Schutt.</summary>
public static class RoofWreck
{
    private const int FallenBeams = 14;
    private const int RubblePieces = 60;

    /// <summary>Ursprung und Ausrichtung wie bei der Hülle des Gebäudes.</summary>
    public static Node3D Create(Building building)
    {
        var random = new Random(building.Id.Length * 31 + (int)building.Center.X);
        float Between(double low, double high) => (float)(low + (high - low) * random.NextDouble());
        var surfaces = new SurfaceBuilder();
        var width = (float)building.Width;
        var depth = (float)building.Depth;
        float walls = FacadePlan.WallHeightOf(building);
        float rise = (float)building.Height - walls;
        bool pitched = rise > 0.5f;
        float floor = walls - (pitched ? 0.35f : walls * 0.45f);

        surfaces.Floor(CityMaterials.Ash, new Vector3(0, floor, 0), width - 0.3f, depth - 0.3f);
        AddInnerWalls(surfaces, width, depth, floor, walls);

        // Ungleich hohe Mauerkrone
        for (float x = -width / 2 + 0.6f; x < width / 2; x += 1.2f)
        {
            foreach (float side in new[] { -1f, 1f })
                surfaces.Box(CityMaterials.Char, new Vector3(x, walls + 0.05f, side * (depth / 2 - 0.12f)), new Vector3(1.22f, Between(0.15, 0.5), 0.34f));
        }

        for (float z = -depth / 2 + 0.6f; z < depth / 2; z += 1.2f)
        {
            float gable = pitched ? Math.Max(0, 1 - Math.Abs(z) / (depth / 2)) * rise * 0.7f : 0;
            foreach (float side in new[] { -1f, 1f })
            {
                float height = 0.3f + gable * Between(0.5, 1);
                surfaces.Box(CityMaterials.Char, new Vector3(side * (width / 2 - 0.12f), walls + height / 2 - 0.1f, z), new Vector3(0.34f, height, 1.22f));
            }
        }

        if (pitched)
            AddRafters(surfaces, width, depth, walls, rise, random);

        for (int i = 0; i < FallenBeams; i++)
        {
            var from = new Vector3(Between(-width * 0.45, width * 0.45), floor + Between(0.1, 0.5), Between(-depth * 0.4, depth * 0.4));
            float angle = Between(0, Mathf.Tau);
            float length = Between(2.5, Math.Min(7, depth * 0.6));
            Vector3 to = from + new Vector3(Mathf.Cos(angle) * length, Between(0, 1.6), Mathf.Sin(angle) * length);
            to.X = Mathf.Clamp(to.X, -width / 2 + 0.4f, width / 2 - 0.4f);
            to.Z = Mathf.Clamp(to.Z, -depth / 2 + 0.4f, depth / 2 - 0.4f);
            AddBeam(surfaces, from, to, Between(0.14, 0.24));
        }

        for (int i = 0; i < RubblePieces; i++)
        {
            float size = Between(0.25, 1.1);
            Material material = i % 5 == 0 ? CityMaterials.Brick : i % 3 == 0 ? CityMaterials.Plinth : CityMaterials.Ash;
            var up = new Vector3(Between(-0.5, 0.5), 1, Between(-0.5, 0.5));
            Vector3 right = up.Cross(Vector3.Forward).Normalized();
            surfaces.Box(material, new Vector3(Between(-width * 0.46, width * 0.46), floor + size * 0.18f, Between(-depth * 0.44, depth * 0.44)),
                right, up.Normalized(), new Vector3(size, size * 0.4f, size * 0.7f));
        }

        MeshInstance3D wreck = surfaces.Build("Dachreste");
        return wreck;
    }

    private static void AddInnerWalls(SurfaceBuilder surfaces, float width, float depth, float floor, float walls)
    {
        float x = width / 2 - 0.29f;
        float z = depth / 2 - 0.29f;
        Vector3 up = Vector3.Up * (walls - floor);
        var corners = new[] { new Vector3(-x, floor, -z), new Vector3(x, floor, -z), new Vector3(x, floor, z), new Vector3(-x, floor, z) };
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = corners[i];
            Vector3 b = corners[(i + 1) % 4];
            surfaces.Quad(CityMaterials.Char, a, b, b + up, a + up);
        }
    }

    private static void AddRafters(SurfaceBuilder surfaces, float width, float depth, float walls, float rise, Random random)
    {
        for (float x = -width / 2 + 0.7f; x < width / 2; x += 0.95f)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                if (random.NextDouble() < 0.35)
                    continue;

                float reach = random.NextDouble() < 0.4 ? 1 : 0.35f + 0.5f * (float)random.NextDouble();
                var eave = new Vector3(x, walls + 0.1f, side * depth / 2);
                var ridge = new Vector3(x + 0.3f * ((float)random.NextDouble() - 0.5f), walls + rise * 0.92f, 0);
                AddBeam(surfaces, eave, eave.Lerp(ridge, reach), 0.16f);
            }
        }

        AddBeam(surfaces, new Vector3(-width / 2, walls + rise * 0.85f, 0), new Vector3(-width * 0.12f, walls + rise * 0.55f, 0.4f), 0.2f);
        AddBeam(surfaces, new Vector3(width / 2, walls + rise * 0.85f, 0), new Vector3(width * 0.22f, walls + rise * 0.75f, -0.2f), 0.2f);
    }

    private static void AddBeam(SurfaceBuilder surfaces, Vector3 from, Vector3 to, float thickness)
    {
        Vector3 along = (to - from).Normalized();
        Vector3 up = Mathf.Abs(along.Y) > 0.95f ? Vector3.Right : (Vector3.Up - along * along.Y).Normalized();
        surfaces.Box(CityMaterials.Char, (from + to) / 2, along, up, new Vector3(from.DistanceTo(to), thickness * 1.3f, thickness));
    }
}
