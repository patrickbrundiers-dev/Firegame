using System;
using FireCommand.Domain.World;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Baut ein Stadtgebiet aus einfachen Körpern samt Kollision für Mausklicks und Navigation.</summary>
public static class GreyboxCityBuilder
{
    private const float RoadHeight = 0.04f;
    private const float DashLength = 3f;
    private const float DashSpacing = 8f;

    private static readonly Color Ground = new(0.24f, 0.33f, 0.22f);
    private static readonly Color Road = new(0.13f, 0.13f, 0.14f);
    private static readonly Color Driveway = new(0.30f, 0.30f, 0.30f);
    private static readonly Color Marking = new(0.75f, 0.75f, 0.70f);
    private static readonly Color HydrantRed = new(0.75f, 0.08f, 0.06f);
    private static readonly Color RoofTile = new(0.33f, 0.13f, 0.09f);

    public static Node3D Build(CityLayout layout)
    {
        var root = new Node3D { Name = "Stadtgebiet" };

        AddSolid(root, "Boden", layout.Area.Center.ToWorld(-0.5f),
            new Vector3((float)layout.Area.Width, 1, (float)layout.Area.Depth), Ground);

        foreach (RoadSegment segment in layout.Roads.Segments)
            AddRoad(root, layout, segment);

        foreach (Building building in layout.Buildings)
            AddBuilding(root, building);

        foreach (Hydrant hydrant in layout.Hydrants)
            AddSolid(root, hydrant.Id, hydrant.Position.ToWorld(0.5f), new Vector3(0.4f, 1, 0.4f), HydrantRed);

        return root;
    }

    /// <summary>Höhe der Außenwände ohne Dach.</summary>
    public static float WallHeightOf(Building building)
    {
        var height = (float)building.Height;
        bool pitched = building.Kind is BuildingKind.House or BuildingKind.ApartmentBlock;
        return pitched ? height - Math.Min(3f, height * 0.35f) : height;
    }

    private static void AddRoad(Node3D root, CityLayout layout, RoadSegment segment)
    {
        Vector3 from = layout.Roads.PositionOf(segment.FromId).ToWorld();
        Vector3 to = layout.Roads.PositionOf(segment.ToId).ToWorld();
        Vector3 center = (from + to) / 2;
        var width = (float)(segment.IsDriveway ? layout.DrivewayWidth : layout.RoadWidth);
        float length = from.DistanceTo(to);
        bool alongX = Math.Abs(to.X - from.X) > Math.Abs(to.Z - from.Z);

        // Querstraßen liegen minimal höher, damit sich Flächen an Kreuzungen nicht flackernd überlagern.
        float top = alongX ? RoadHeight + 0.01f : RoadHeight;
        Vector3 size = alongX
            ? new Vector3(length + width, top, width)
            : new Vector3(width, top, length + width);
        AddMesh(root, new BoxMesh { Size = size }, center + Vector3.Up * (top / 2), segment.IsDriveway ? Driveway : Road);
        if (segment.IsDriveway)
            return;

        Vector3 direction = (to - from).Normalized();
        Vector3 dash = alongX ? new Vector3(DashLength, 0.02f, 0.15f) : new Vector3(0.15f, 0.02f, DashLength);
        for (float at = width; at <= length - width; at += DashSpacing)
            AddMesh(root, new BoxMesh { Size = dash }, from + direction * at + Vector3.Up * (top + 0.01f), Marking);
    }

    private static void AddBuilding(Node3D root, Building building)
    {
        var width = (float)building.Width;
        var depth = (float)building.Depth;
        var height = (float)building.Height;
        float walls = WallHeightOf(building);
        float roof = height - walls;

        StaticBody3D body = AddSolid(root, building.Id, building.Center.ToWorld(walls / 2),
            new Vector3(width, walls, depth), ColorOf(building.Kind));
        if (roof <= 0)
            return;

        var prism = new PrismMesh { Size = new Vector3(depth + 0.8f, roof, width + 0.8f) };
        MeshInstance3D roofMesh = AddMesh(body, prism, Vector3.Up * (walls / 2 + roof / 2), RoofTile);
        roofMesh.RotationDegrees = new Vector3(0, 90, 0);
    }

    private static StaticBody3D AddSolid(Node3D parent, string name, Vector3 center, Vector3 size, Color color)
    {
        // Punkte sind in Godot-Knotennamen nicht erlaubt, die ID bleibt deshalb zusätzlich als Metadatum erhalten.
        var body = new StaticBody3D { Name = name.Replace('.', '_'), Position = center };
        body.SetMeta("id", name);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        AddMesh(body, new BoxMesh { Size = size }, Vector3.Zero, color);
        parent.AddChild(body);
        return body;
    }

    private static MeshInstance3D AddMesh(Node3D parent, Mesh mesh, Vector3 position, Color color)
    {
        var instance = new MeshInstance3D
        {
            Mesh = mesh,
            Position = position,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.9f }
        };
        parent.AddChild(instance);
        return instance;
    }

    private static Color ColorOf(BuildingKind kind) => kind switch
    {
        BuildingKind.FireStation => new Color(0.60f, 0.09f, 0.07f),
        BuildingKind.ApartmentBlock => new Color(0.62f, 0.52f, 0.36f),
        BuildingKind.Industrial => new Color(0.48f, 0.50f, 0.52f),
        BuildingKind.Commercial => new Color(0.30f, 0.37f, 0.45f),
        _ => new Color(0.60f, 0.57f, 0.50f)
    };
}
