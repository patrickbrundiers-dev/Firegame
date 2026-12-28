using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Vehicles;

/// <summary>Leitkegel hinter dem letzten Fahrzeug eines Einsatzes. Die Besatzung stellt sie nacheinander auf.</summary>
public partial class ConeRow : Node3D
{
    private const double SecondsUntilFirst = 6;
    private const double SecondsPerCone = 1.2;

    /// <summary>Kommt ein Fahrzeug so nah, räumt jemand den Kegel aus dem Weg.</summary>
    private const double ClearDistance = 3.2;

    private static readonly Material Orange = CityMaterials.Plain("leitkegel", new Color(0.85f, 0.22f, 0.03f), 0.6f);
    private static readonly Lazy<ArrayMesh> ConeMesh = new(CreateMesh);

    private readonly List<MeshInstance3D> _cones = new();
    private readonly CityLayout _layout;
    private IReadOnlyList<MapPoint> _places = Array.Empty<MapPoint>();
    private (string Id, MapPoint Place)[] _standing = Array.Empty<(string, MapPoint)>();
    private double _seconds;

    // Godot verlangt einen Konstruktor ohne Parameter.
    public ConeRow()
    {
    }

    public ConeRow(CityLayout layout)
    {
        Name = "Leitkegel";
        _layout = layout;
        for (int i = 0; i < WarningCones.Count; i++)
        {
            var cone = new MeshInstance3D { Mesh = ConeMesh.Value, Visible = false };
            _cones.Add(cone);
            AddChild(cone);
        }
    }

    public int VisibleCount => _cones.Count(cone => cone.Visible);

    /// <param name="standing">Fahrzeuge, die gerade am Einsatzort stehen.</param>
    /// <param name="moving">Alle fahrenden Fahrzeuge.</param>
    public void Show(IReadOnlyList<Vehicle> standing, IEnumerable<MapPoint> moving, MapPoint site, RoadTraffic traffic, double delta)
    {
        (string, MapPoint)[] now = standing.Select(vehicle => (vehicle.Id, traffic.PoseOf(vehicle.Id).Position)).ToArray();
        if (!now.SequenceEqual(_standing))
        {
            _standing = now;
            IReadOnlyList<MapPoint> places = WarningCones.For(standing.Select(vehicle => (traffic.PoseOf(vehicle.Id), vehicle.Type)), site, _layout);
            // Bleibt das letzte Fahrzeug stehen, bleiben auch die Kegel.
            if (!places.SequenceEqual(_places))
            {
                _places = places;
                _seconds = 0;
            }
        }

        _seconds += delta;
        List<MapPoint> near = _places.Count == 0 ? new List<MapPoint>() : moving.Where(place => place.DistanceTo(_places[0]) < 40).ToList();
        for (int i = 0; i < _cones.Count; i++)
        {
            _cones[i].Visible = i < _places.Count && _seconds > SecondsUntilFirst + i * SecondsPerCone && near.All(place => place.DistanceTo(_places[i]) > ClearDistance);
            if (_cones[i].Visible)
                _cones[i].Position = _places[i].ToWorld();
        }
    }

    /// <summary>Kegel mit 75 cm Höhe und zwei hellen Ringen.</summary>
    private static ArrayMesh CreateMesh()
    {
        var surfaces = new SurfaceBuilder();
        surfaces.Box(CityMaterials.Dark, Vector3.Up * 0.03f, new Vector3(0.42f, 0.05f, 0.42f));
        foreach ((Material material, float from, float to) in new[]
            { (Orange, 0.05f, 0.24f), (CityMaterials.White, 0.24f, 0.38f), (Orange, 0.38f, 0.48f), (CityMaterials.White, 0.48f, 0.58f), (Orange, 0.58f, 0.75f) })
            surfaces.Lathe(material, Vector3.Zero, Vector3.Up, 14, false, new Vector2(RadiusAt(from), from), new Vector2(RadiusAt(to), to));
        return surfaces.BuildMesh();
    }

    private static float RadiusAt(float height) => Mathf.Lerp(0.17f, 0.03f, height / 0.75f);
}
