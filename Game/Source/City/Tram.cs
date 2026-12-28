using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;
using FireCommand.Game.Incidents;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>
/// Straßenbahn, die am Fluss zwischen zwei Haltestellen pendelt. Steht jemand oder etwas auf dem Gleis, wartet sie davor.
/// </summary>
public sealed partial class Tram : Node3D
{
    private const double Length = 27;
    internal const float HalfLength = (float)Length / 2;
    private const double Width = 2.4;
    private const double Speed = 9;
    private const double Acceleration = 1.1;
    private const double StopTime = 14;
    private const double LookAhead = 11;

    /// <summary>Beide Haltestellen liegen zwischen zwei Brücken, die Bahn kreuzt also keine Straße.</summary>
    public static readonly (double X, string Name)[] Stops = { (98, "Marktplatz"), (212, "Altstadt Ost") };

    private readonly double _track;
    private readonly Func<IEnumerable<MapPoint>> _obstacles;
    private double _x;
    private double _speed;
    private double _waiting;
    private double _sinceLook;
    private bool _isBlocked;
    private int _target;

    private Tram(double track, int firstStop, Func<IEnumerable<MapPoint>> obstacles)
    {
        _track = track;
        _obstacles = obstacles;
        _x = Stops[firstStop].X;
        _target = 1 - firstStop;
        _waiting = StopTime / 2;
    }

    /// <summary>Mitte beider Gleise von Süd nach Nord.</summary>
    public static double[] TracksOf(MapArea area) => new[] { area.Center.Z - 1.75, area.Center.Z + 1.75 };

    /// <param name="obstacles">Lage aller Personen und Fahrzeuge der Stadt.</param>
    public static IEnumerable<Tram> CreateAll(CityLayout layout, Func<IEnumerable<MapPoint>> obstacles)
    {
        GroundArea ground = layout.Grounds.FirstOrDefault(area => area.Kind == GroundKind.Tramway);
        return ground == null ? Array.Empty<Tram>() : TracksOf(ground.Area).Select((track, i) => new Tram(track, i, obstacles) { Name = "Strassenbahn" + i });
    }

    public override void _Ready()
    {
        AddChild(BuildModel());
        Position = new MapPoint(_x, _track).ToWorld();
    }

    public override void _Process(double delta)
    {
        if (_waiting > 0)
        {
            _waiting -= delta;
            return;
        }

        double goal = Stops[_target].X;
        int direction = Math.Sign(goal - _x);
        if ((_sinceLook += delta) > 0.25)
        {
            _sinceLook = 0;
            _isBlocked = _obstacles().Any(point => IsAhead(point, direction));
        }

        double left = Math.Abs(goal - _x);
        double allowed = _isBlocked ? 0 : Math.Min(Speed, Math.Sqrt(2 * Acceleration * left) + 0.05);
        _speed = allowed < _speed ? Math.Max(allowed, _speed - Acceleration * (_isBlocked ? 4 : 1.5) * delta) : Math.Min(allowed, _speed + Acceleration * delta);
        double step = _speed * delta;
        if (step >= left)
        {
            _x = goal;
            _speed = 0;
            _waiting = StopTime;
            _target = 1 - _target;
        }
        else
        {
            _x += direction * step;
        }

        Position = new MapPoint(_x, _track).ToWorld();
    }

    private bool IsAhead(MapPoint point, int direction)
    {
        double along = (point.X - _x) * direction;
        double reach = Length / 2 + LookAhead + _speed * _speed / (2 * Acceleration * 4);
        return Math.Abs(point.Z - _track) < Width / 2 + 1.8 && along > -Length / 2 && along < reach;
    }

    /// <summary>Niederflurwagen aus drei Teilen, dessen Enden schräg zulaufen.</summary>
    internal static MeshInstance3D BuildModel()
    {
        var surfaces = new SurfaceBuilder();
        void Part(Material material, double x, double y, double z, double sizeX, double sizeY, double sizeZ) =>
            surfaces.Box(material, new Vector3((float)x, (float)y, (float)z), new Vector3((float)sizeX, (float)sizeY, (float)sizeZ));

        const double section = Length / 3;
        for (int i = -1; i <= 1; i++)
        {
            double x = i * section;
            double length = section - (i == 0 ? 0.7 : 1.4);
            double center = x - i * 0.35;
            Part(CityMaterials.White, center, 0.85, 0, length, 1.1, Width);
            Part(CityMaterials.TrainRed, center, 0.5, 0, length + 0.02, 0.35, Width + 0.03);
            Part(CityMaterials.Dark, center, 1.95, 0, length, 1.15, Width - 0.04);
            Part(CityMaterials.White, center, 2.75, 0, length, 0.5, Width);
            Part(CityMaterials.Metal, center, 3.15, 0, length * 0.7, 0.35, Width * 0.7);
            foreach (double door in new[] { -length * 0.22, length * 0.22 })
            {
                foreach (double side in new[] { -1.0, 1 })
                {
                    Part(CityMaterials.TrainRed, center + door, 1.45, side * (Width / 2 + 0.01), 1.4, 2.1, 0.04);
                    Part(CityMaterials.Dark, center + door, 1.75, side * (Width / 2 + 0.03), 1.15, 1.3, 0.03);
                }
            }

            if (i == 0)
                continue;

            // Kopf mit schräger Frontscheibe
            double nose = x + i * (section / 2 - 0.7);
            float tip = (float)(nose + i * 0.72);
            float foot = (float)(nose - i * 0.35);
            const float half = (float)Width / 2 - 0.12f;
            Part(CityMaterials.White, nose + i * 0.18, 0.85, 0, 1.05, 1.1, Width - 0.2);
            Part(CityMaterials.TrainRed, nose + i * 0.2, 0.5, 0, 1.05, 0.35, Width - 0.16);
            var a = new Vector3(tip, 1.4f, i * half);
            var b = new Vector3(tip, 1.4f, -i * half);
            var c = new Vector3(foot + i * 0.35f, 2.95f, -i * half);
            var d = new Vector3(foot + i * 0.35f, 2.95f, i * half);
            surfaces.Quad(SiteModels.Pane, a, b, c, d);
            // Dachkante über der Scheibe und die Säulen an ihren Seiten
            Part(CityMaterials.White, foot + i * 0.16, 2.9, 0, 0.6, 0.22, Width - 0.16);
            foreach (float side in new[] { -half, half })
            {
                var from = new Vector3(tip, 1.35f, side);
                var to = new Vector3(foot + i * 0.35f, 2.95f, side);
                Vector3 way = (to - from).Normalized();
                surfaces.Box(CityMaterials.White, (from + to) / 2, way, way.Cross(Vector3.Back), new Vector3(from.DistanceTo(to), 0.09f, 0.09f));
            }

            foreach (float side in new[] { -1f, 1f })
            {
                var low = new Vector3(tip, 1.4f, side * half);
                var back = new Vector3(foot, 1.4f, side * half);
                var top = new Vector3(foot, 2.95f, side * half);
                var front = new Vector3(foot + i * 0.35f, 2.95f, side * half);
                if (side * i > 0)
                    surfaces.Quad(SiteModels.Pane, back, low, front, top);
                else
                    surfaces.Quad(SiteModels.Pane, low, back, top, front);
                Part(CityMaterials.Lamp, tip + i * 0.01, 1.05, side * 0.8, 0.04, 0.16, 0.3);
            }
        }

        foreach (double joint in new[] { -section / 2, section / 2 })
            Part(CityMaterials.Anthracite, joint, 1.75, 0, 0.9, 2.5, Width - 0.25);

        // Stromabnehmer
        foreach (float lean in new[] { -1f, 1f })
            surfaces.Box(CityMaterials.Anthracite, new Vector3(lean * 0.05f, 4.4f, 0), new Vector3(1, 0, 0), Vector3.Up, new Vector3(0.06f, 2.3f, 0.06f));
        Part(CityMaterials.Anthracite, 0, 5.6, 0, 0.3, 0.06, 1.6);
        return surfaces.Build("Wagen");
    }
}
