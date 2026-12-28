using System;
using System.Linq;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Straßenbahn am Fluss: Rasengleis, Fahrleitung und Haltestellen.</summary>
public sealed partial class Landscape
{
    private const float RailTop = 0.085f;

    private void AddTramway(MapArea area)
    {
        double east = Outer.East;
        double[] streets = _layout.Grounds.Where(ground => ground.Kind == GroundKind.River).SelectMany(_layout.BridgesOver)
            .Where(x => x > area.West && x < area.East).OrderBy(x => x).ToArray();
        double half = _layout.BridgeWidth / 2 + 0.1;
        double west = area.West;
        foreach (double street in streets.Append(east + half))
        {
            // Zwischen den Straßen liegt das Gleis im Rasen, eingefasst von Bordsteinen.
            double end = street - half;
            Floor(CityMaterials.PitchLight, west, end, area.South, area.North, 0.036f);
            foreach (double edge in new[] { area.South, area.North })
                Box(CityMaterials.Curb, (west + end) / 2, edge, 0.04f, end - west, 0.2, 0.1f);
            west = street + half;
        }

        foreach (double track in Tram.TracksOf(area))
        {
            foreach (double rail in new[] { -0.72, 0.72 })
            {
                Box(CityMaterials.Curb, (area.West + east) / 2, track + rail, RailTop - 0.045f, east - area.West, 0.34, 0.07f);
                Box(CityMaterials.Rail, (area.West + east) / 2, track + rail, RailTop - 0.03f, east - area.West, 0.08, 0.07f);
            }

            Box(CityMaterials.Dark, (area.West + east) / 2, track, 5.7f, east - area.West, 0.035, 0.035f);

            // Prellbock am Gleisende
            Box(CityMaterials.Red, area.West + 0.4, track, 0.9f, 0.3, 2.2, 0.35f);
            foreach (double side in new[] { -0.8, 0.8 })
                Box(CityMaterials.Anthracite, area.West + 0.4, track + side, 0.45f, 0.5, 0.2, 0.9f);
        }

        // Mittelmasten mit Auslegern über beide Gleise
        double spread = Tram.TracksOf(area)[1] - Tram.TracksOf(area)[0];
        for (double x = area.West + 6; x < area.East + 100; x += 32)
        {
            if (streets.Any(street => Math.Abs(street - x) < half + 1))
                continue;
            Box(CityMaterials.Anthracite, x, area.Center.Z, 3.1f, 0.2, 0.2, 6.2f);
            Box(CityMaterials.Anthracite, x, area.Center.Z, 6.0f, 0.1, spread + 0.6, 0.1f);
            _solids.Add(new MapArea(new MapPoint(x, area.Center.Z), 0.25, 0.25));
        }

        foreach ((double x, string name) in Tram.Stops)
        {
            AddTramStop(x, area.South - 1.1, 1, name);
            AddTramStop(x, area.North + 1.3, -1, name);
        }
    }

    /// <param name="towardsTrack">Richtung zum Gleis, 1 nach Norden.</param>
    private void AddTramStop(double x, double z, int towardsTrack, string name)
    {
        const double length = 30;
        double depth = towardsTrack > 0 ? 1.8 : 2.4;
        Box(CityMaterials.Slabs, x, z, 0.05f, length, depth, 0.1f);
        Box(CityMaterials.White, x, z + towardsTrack * (depth / 2 - 0.35), 0.056f, length, 0.3, 0.1f);
        _plan.Reserve(new MapArea(new MapPoint(x, z), length, depth));
        Vector3 along = Vector3.Right;
        AddStopSign(At(x - length / 2 + 1, z, 0), along);
        if (towardsTrack > 0)
            return;

        // Auf der Stadtseite ist Platz für zwei Wartehäuschen.
        foreach (double shelter in new[] { -6.0, 6 })
        {
            AddShelter(At(x + shelter, z + 0.3, 0.1f), along, Vector3.Back, 5.4f);
            _solids.Add(new MapArea(new MapPoint(x + shelter, z + 0.3), 5.4, 1.5));
        }

        _signs.AddChild(new MeshInstance3D
        {
            Mesh = new TextMesh { Text = name, FontSize = 64, PixelSize = 0.0085f, Depth = 0.03f },
            MaterialOverride = CityMaterials.White, Position = At(x, z - 0.2, 2.95f)
        });
        Box(CityMaterials.PoliceBlue, x, z - 0.1, 2.95f, name.Length * 0.4 + 0.6, 0.08, 0.7f);
        foreach (double post in new[] { -1.8, 1.8 })
            Box(CityMaterials.Metal, x + post, z - 0.06, 1.5f, 0.08, 0.08, 3);
    }
}
