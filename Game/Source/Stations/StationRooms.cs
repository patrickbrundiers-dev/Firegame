using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;
using FireCommand.Domain.World.Homes;
using FireCommand.Game.City;
using FireCommand.Game.Incidents;
using Godot;

namespace FireCommand.Game.Stations;

/// <summary>
/// Räume einer Wache im Schnitt. Die Plätze passen zu <see cref="StationQuarters"/>. Alle Angaben gelten in Metern ab der
/// Gebäudemitte, x nach Osten und z nach Norden wie auf der Karte.
/// </summary>
public sealed class StationRooms
{
    /// <summary>Höhe des Schnitts durch Hülle und Wände.</summary>
    public const float CutHeight = 1.2f;

    private const float Thick = 0.16f;
    private const float DoorWidth = 1.3f;

    private const int South = 0;
    private const int East = 1;
    private const int North = 2;
    private const int West = 3;

    private static readonly Color Plaster = new(0.80f, 0.79f, 0.75f);
    private static readonly Color Steel = new(0.55f, 0.57f, 0.59f);
    private static readonly Color Black = new(0.07f, 0.07f, 0.08f);
    private static readonly Color Grey = new(0.42f, 0.43f, 0.44f);

    private readonly SurfaceBuilder _surfaces = new();
    private readonly RoomLook _look = RoomLook.Create(null);
    private readonly List<HomePiece> _pieces = new();
    private readonly Building _building;

    private StationRooms(Building building) => _building = building;

    public static Node3D Build(Building building)
    {
        var rooms = new StationRooms(building);
        switch (building.Kind)
        {
            case BuildingKind.FireStation:
                rooms.AddFireStation();
                break;
            case BuildingKind.VehicleHall:
                rooms.AddRescueHall();
                break;
            default:
                rooms.AddPoliceStation();
                break;
        }

        return rooms.Complete();
    }

    private Node3D Complete()
    {
        // Der Wohnungsplan liefert Holz- und Stofftöne, damit auch die Wachen verschieden eingerichtet sind.
        HomePlan colors = HomePlan.Create(_building.Id, 0, 0, new HomeSide(6, 5, 3, new[] { 3.0 }), new HomeSide(6, 5, 3, new[] { 3.0 }));
        var furniture = new HomeFurniture(_surfaces, _look, colors, 0, 1, 1, 0);
        furniture.Furnish(new HomeRoom(HomeRoomKind.Living, 0, 0, HomeFloor.Plain, default, default, false, _pieces));
        _look.AddChild(_surfaces.Build("Raeume"));
        _look.Name = "Innenraeume";
        return _look;
    }

    private void AddFireStation()
    {
        const float corridor = (float)StationQuarters.CorridorHalf;
        float back = (float)(_building.Width / 2 - StationQuarters.HallDepth);
        float west = -(float)_building.Width / 2 + 0.2f;
        float north = (float)_building.Depth / 2 - 0.2f;
        const float tower = 5.35f;
        float rear = west + tower;
        const float dorm = -12.5f;

        Floor(Paint(new Color(0.60f, 0.60f, 0.58f), RoomPattern.Tiles, 0.4f), west, -corridor, back, corridor);
        Floor(Paint(new Color(0.44f, 0.30f, 0.18f), RoomPattern.Parquet, 0.45f), -5, corridor, back, north);
        Floor(Paint(new Color(0.66f, 0.63f, 0.56f), RoomPattern.Tiles, 0.3f), rear, corridor, -5, north);
        Floor(Paint(new Color(0.62f, 0.68f, 0.70f), RoomPattern.Tiles, 0.3f), west, corridor, rear, north - tower);
        Floor(Paint(Grey, RoomPattern.Smooth, 0.9f), west, north - tower, rear, north);
        Floor(Paint(new Color(0.20f, 0.23f, 0.26f), RoomPattern.Fabric, 1), -5, -north, back, -corridor);
        Floor(Paint(new Color(0.34f, 0.37f, 0.41f), RoomPattern.Fabric, 1), dorm, -north, -5, -corridor);
        Floor(Paint(new Color(0.48f, 0.36f, 0.24f), RoomPattern.Wood, 0.55f), west, -north, dorm, -corridor);

        Outline(west, -north, (float)_building.Width / 2 - 0.2f, north, openEast: true);
        WallNorth(back, -north, north, 0);
        WallEast(corridor, west, back, 0, -9.5f, -17);
        WallEast(-corridor, west, back, 0, -8.7f, -16);
        WallNorth(-5, corridor, north);
        WallNorth(rear, corridor, north);
        WallNorth(-5, -north, -corridor);
        WallNorth(dorm, -north, -corridor);

        AddLounge(back, north);
        AddKitchen(north);
        AddGym(back, north);
        AddOffice(north);
        for (int i = 0; i < 3; i++)
        {
            float x = -18.4f + i * 2.2f;
            Piece(HomePieceKind.SingleBed, x, -north + 1.05f, 1.0f, 2.05f, South, i, new HomeColor(0.60, 0.42, 0.34));
            Piece(HomePieceKind.Nightstand, x - 0.78f, -north + 0.3f, 0.42f, 0.38f, South, i, new HomeColor(0.08, 0.40, 0.42));
        }

        Piece(HomePieceKind.Wardrobe, west + 0.35f, -4, 2.2f, 0.6f, West, 1, new HomeColor(0.08, 0.38, 0.45));
        // Schlauchturm: gerollte Schläuche auf Regalen
        for (int i = 0; i < 12; i++)
        {
            float x = rear - 0.7f - i % 6 * 0.62f;
            _surfaces.Lathe(CityMaterials.HoseFabric(i % 5 < 2), World(x, north - 0.35f, 0.32f + i / 6 * 0.55f), Vector3.Right, 18, true, new Vector2(0.24f, -0.05f), new Vector2(0.24f, 0.05f), new Vector2(0, 0.05f));
        }

        Box(Paint(Steel, RoomPattern.Smooth, 0.4f), rear - 2.25f, north - 0.35f, 0.04f, 4.0f, 0.03f, 0.55f);
        Box(Paint(Steel, RoomPattern.Smooth, 0.4f), rear - 2.25f, north - 0.35f, 0.58f, 4.0f, 0.03f, 0.55f);
        // Waschraum
        Piece(HomePieceKind.Shower, west + 0.5f, 5.8f, 0.9f, 0.9f, West, 0, new HomeColor(0.55, 0.05, 0.8));
        Piece(HomePieceKind.Toilet, west + 0.35f, 4.2f, 0.4f, 0.65f, West, 0, new HomeColor(0.55, 0.02, 0.85));
        Piece(HomePieceKind.Basin, rear - 0.35f, 4.4f, 0.9f, 0.5f, East, 1, new HomeColor(0.55, 0.02, 0.85));
        Piece(HomePieceKind.WashingMachine, rear - 0.4f, 3.2f, 0.62f, 0.62f, East, 0, new HomeColor(0, 0, 0.85));
    }

    private void AddLounge(float back, float north)
    {
        Piece(HomePieceKind.Rug, -0.6f, 6.5f, 3.4f, 3.0f, North, 0, new HomeColor(0.60, 0.35, 0.40));
        Piece(HomePieceKind.Sofa, 1.45f, 6.5f, 3.7f, 0.95f, East, 0, new HomeColor(0.98, 0.62, 0.36));
        Piece(HomePieceKind.CoffeeTable, -0.75f, 6.5f, 1.2f, 0.65f, East, 1, new HomeColor(0.08, 0.45, 0.40));
        Piece(HomePieceKind.Television, -4.6f, 6.5f, 1.9f, 0.45f, West, 0, new HomeColor(0.08, 0.35, 0.30));
        Piece(HomePieceKind.Plant, -4.5f, north - 0.5f, 0.6f, 0.6f, North, 1, new HomeColor(0.3, 0.4, 0.4));
        Piece(HomePieceKind.Sideboard, back - 0.4f, 9.9f, 1.6f, 0.45f, East, 0, new HomeColor(0.08, 0.40, 0.42));
        Piece(HomePieceKind.Shelves, -2.2f, north - 0.25f, 2.0f, 0.35f, North, 2, new HomeColor(0.08, 0.40, 0.42));
        // Tischkicker
        Material wood = Paint(new Color(0.30f, 0.17f, 0.10f), RoomPattern.Wood, 0.5f);
        Box(wood, -3.4f, 3.2f, 0.62f, 1.45f, 0.30f, 0.80f);
        Box(Paint(new Color(0.12f, 0.36f, 0.16f)), -3.4f, 3.2f, 0.90f, 1.25f, 0.025f, 0.62f);
        foreach (float x in new[] { -0.62f, 0.62f })
        {
            foreach (float z in new[] { -0.32f, 0.32f })
                Box(wood, -3.4f + x, 3.2f + z, 0, 0.09f, 0.62f, 0.09f);
        }

        for (int i = 0; i < 8; i++)
        {
            float x = -3.4f + (i - 3.5f) * 0.155f;
            Box(Paint(Steel, RoomPattern.Smooth, 0.3f), x, 3.2f, 0.96f, 0.02f, 0.02f, 1.35f);
            for (int player = -1; player <= 1; player++)
                Box(Paint(i % 2 == 0 ? new Color(0.70f, 0.10f, 0.08f) : new Color(0.12f, 0.22f, 0.55f)), x, 3.2f + player * 0.19f, 0.905f, 0.035f, 0.10f, 0.05f);
        }
    }

    private void AddKitchen(float north)
    {
        Piece(HomePieceKind.KitchenRun, -10.8f, north - 0.32f, 4.0f, 0.62f, North, 1, new HomeColor(0.99, 0.65, 0.42));
        Piece(HomePieceKind.Fridge, -8.2f, north - 0.36f, 0.7f, 0.68f, North, 0, new HomeColor(0, 0, 0.8));
        Piece(HomePieceKind.Plant, -5.6f, north - 0.6f, 0.6f, 0.6f, North, 0, new HomeColor(0.3, 0.4, 0.4));
        Table(-9.5f, 6.5f, 3.6f, 1.0f);
        foreach (float x in new[] { -10.6f, -9.5f, -8.4f })
        {
            Chair(x, 5.55f, South);
            Chair(x, 7.45f, North);
            Lathe(Paint(new Color(0.85f, 0.84f, 0.80f), RoomPattern.Smooth, 0.25f), x, 6.2f, 0.76f, 0.12f, 0.02f);
            Lathe(Paint(new Color(0.85f, 0.84f, 0.80f), RoomPattern.Smooth, 0.25f), x, 6.8f, 0.76f, 0.12f, 0.02f);
        }

        Lathe(Paint(Steel, RoomPattern.Smooth, 0.3f), -9.0f, 6.5f, 0.76f, 0.13f, 0.14f);
    }

    private void AddGym(float back, float north)
    {
        foreach (float x in new[] { 3.0f, 1.2f })
        {
            Box(Paint(Steel, RoomPattern.Smooth, 0.4f), x, -8.6f, 0, 0.82f, 0.05f, 1.9f);
            Box(Paint(Black, RoomPattern.Smooth, 0.9f), x, -8.6f, 0.05f, 0.52f, 0.015f, 1.7f);
            foreach (float side in new[] { -0.38f, 0.38f })
            {
                Box(Paint(Grey, RoomPattern.Smooth, 0.4f), x + side, -9.45f, 0.1f, 0.06f, 1.15f, 0.08f);
                Box(Paint(Grey, RoomPattern.Smooth, 0.4f), x + side, -9.05f, 0.95f, 0.05f, 0.05f, 0.8f);
            }

            Box(Paint(Black, RoomPattern.Smooth, 0.3f), x, -9.5f, 1.12f, 0.82f, 0.34f, 0.08f);
        }

        // Hantelbank, Ablage und Matte
        Box(Paint(Black, RoomPattern.Fabric, 0.8f), -2.8f, -9.0f, 0.42f, 0.32f, 0.09f, 1.3f);
        Box(Paint(Grey, RoomPattern.Smooth, 0.4f), -2.8f, -9.0f, 0, 0.08f, 0.42f, 1.1f);
        foreach (float side in new[] { -0.55f, 0.55f })
            Box(Paint(Grey, RoomPattern.Smooth, 0.4f), -2.8f + side, -9.6f, 0, 0.07f, 1.1f, 0.07f);
        Box(Paint(Steel, RoomPattern.Smooth, 0.25f), -2.8f, -9.6f, 1.08f, 2.0f, 0.035f, 0.035f);
        foreach (float side in new[] { -0.82f, 0.82f })
            _surfaces.Lathe(Paint(Black, RoomPattern.Smooth, 0.6f), World(-2.8f + side, -9.6f, 1.10f), Vector3.Right, 20, true, new Vector2(0.22f, -0.05f), new Vector2(0.22f, 0.05f), new Vector2(0, 0.05f));
        for (int i = 0; i < 5; i++)
            Box(Paint(Black, RoomPattern.Smooth, 0.6f), -4.6f, -4.0f - i * 0.45f, 0.62f, 0.32f, 0.14f, 0.16f);
        Box(Paint(Grey, RoomPattern.Smooth, 0.4f), -4.6f, -4.9f, 0, 0.36f, 0.6f, 2.4f);
        Box(Paint(new Color(0.12f, 0.30f, 0.46f), RoomPattern.Fabric, 0.9f), back - 1.6f, -3.0f, 0.03f, 1.9f, 0.04f, 0.8f);
        Piece(HomePieceKind.Trainer, -0.8f, -north + 1.2f, 0.6f, 1.2f, South, 1, new HomeColor(0.98, 0.6, 0.4));
    }

    private void AddOffice(float north)
    {
        foreach (float x in new[] { -7.4f, -10.4f })
            Desk(x, -9.95f, South);
        Piece(HomePieceKind.Shelves, -5.3f, -6.0f, 2.2f, 0.35f, East, 1, new HomeColor(0.08, 0.35, 0.45));
        Piece(HomePieceKind.Plant, -12.0f, -north + 0.5f, 0.6f, 0.6f, South, 2, new HomeColor(0.3, 0.4, 0.4));
        Piece(HomePieceKind.Sideboard, -12.1f, -5.0f, 1.8f, 0.45f, West, 1, new HomeColor(0.08, 0.30, 0.55));
    }

    private void AddRescueHall()
    {
        float half = (float)_building.Width / 2 - 0.2f;
        float north = (float)_building.Depth / 2 - 0.2f;
        Outline(-half, -north, half, north, openWest: true);
        Piece(HomePieceKind.Rug, 0.5f, 6.3f, 3.6f, 2.6f, East, 0, new HomeColor(0.50, 0.30, 0.38));
        Piece(HomePieceKind.Sofa, 1.95f, 6.3f, 3.6f, 0.95f, East, 1, new HomeColor(0.50, 0.55, 0.34));
        Piece(HomePieceKind.CoffeeTable, -0.35f, 6.3f, 1.1f, 0.6f, East, 1, new HomeColor(0.08, 0.40, 0.45));
        Piece(HomePieceKind.Plant, 2.0f, 8.6f, 0.6f, 0.6f, North, 1, new HomeColor(0.3, 0.4, 0.4));
        Table(0.5f, -5.2f, 1.0f, 2.2f);
        foreach (float z in new[] { -4.6f, -5.8f })
        {
            Chair(1.45f, z, East);
            Chair(-0.45f, z, West);
        }

        Lathe(Paint(new Color(0.14f, 0.38f, 0.42f), RoomPattern.Smooth, 0.3f), 0.5f, -5.2f, 0.76f, 0.09f, 0.16f);
        Piece(HomePieceKind.KitchenRun, -4.75f, -6.4f, 2.4f, 0.62f, West, 1, new HomeColor(0.50, 0.40, 0.42));
        Piece(HomePieceKind.Fridge, -4.75f, -8.2f, 0.7f, 0.68f, West, 0, new HomeColor(0, 0, 0.8));
    }

    private void AddPoliceStation()
    {
        float half = (float)_building.Width / 2 - 0.2f;
        float north = (float)_building.Depth / 2 - 0.2f;
        Floor(Paint(new Color(0.58f, 0.59f, 0.60f), RoomPattern.Tiles, 0.35f), -4, -north, 4, north);
        Floor(Paint(new Color(0.42f, 0.30f, 0.20f), RoomPattern.Parquet, 0.45f), -half, -north, -4, north);
        Floor(Paint(new Color(0.30f, 0.34f, 0.40f), RoomPattern.Fabric, 1), 4, -north, half, north);
        Outline(-half, -north, half, north);
        WallNorth(-4, -north, north, 0);
        WallNorth(4, -north, north, 0);
        for (int i = 0; i < 6; i++)
        {
            float x = (i - 2.5f) * 1.2f;
            Box(Paint(new Color(0.06f, 0.14f, 0.32f), RoomPattern.Smooth, 0.45f), x, -north + 0.35f, 0, 1.12f, 2.1f, 0.6f);
            Box(CityMaterials.Metal, x + 0.4f, -north + 0.67f, 1.0f, 0.05f, 0.25f, 0.04f);
        }

        // Anmeldung im Vorraum
        Box(Paint(new Color(0.40f, 0.27f, 0.16f), RoomPattern.Wood, 0.5f), 2.6f, 3.2f, 0, 0.6f, 1.05f, 3.0f);
        Box(Paint(new Color(0.75f, 0.75f, 0.73f), RoomPattern.Smooth, 0.3f), 2.6f, 3.2f, 1.05f, 0.75f, 0.05f, 3.1f);
        Piece(HomePieceKind.Plant, -3.3f, north - 0.6f, 0.6f, 0.6f, North, 1, new HomeColor(0.3, 0.4, 0.4));

        Piece(HomePieceKind.Rug, -7.2f, -3.7f, 2.4f, 2.6f, East, 1, new HomeColor(0.60, 0.40, 0.35));
        Piece(HomePieceKind.Sofa, -4.65f, -3.7f, 2.5f, 0.95f, East, 0, new HomeColor(0.60, 0.50, 0.30));
        Piece(HomePieceKind.CoffeeTable, -7.6f, -3.7f, 1.1f, 0.6f, East, 1, new HomeColor(0.08, 0.40, 0.45));
        Piece(HomePieceKind.Television, -half + 0.35f, -3.9f, 1.7f, 0.45f, West, 0, new HomeColor(0.08, 0.35, 0.30));
        Table(-8.8f, 3.3f, 2.6f, 1.0f);
        foreach (float x in new[] { -9.4f, -8.2f })
        {
            Chair(x, 2.35f, South);
            Chair(x, 4.25f, North);
        }

        Piece(HomePieceKind.KitchenRun, -half + 0.32f, 0.3f, 2.6f, 0.62f, West, 1, new HomeColor(0.60, 0.25, 0.55));
        Piece(HomePieceKind.Fridge, -half + 0.36f, 2.1f, 0.7f, 0.68f, West, 0, new HomeColor(0, 0, 0.8));

        Desk(6.6f, -4.35f, South);
        Desk(10.0f, -4.35f, South);
        Desk(6.6f, 4.35f, North);
        Piece(HomePieceKind.Shelves, 10.4f, north - 0.25f, 2.4f, 0.35f, North, 1, new HomeColor(0.08, 0.30, 0.40));
        // Lagekarte
        Box(Paint(new Color(0.60f, 0.68f, 0.52f)), half - 0.06f, 0.6f, 0.75f, 0.04f, 1.1f, 2.0f);
        Box(Paint(Grey), half - 0.04f, 0.6f, 0.68f, 0.03f, 1.24f, 2.14f);
        foreach (float z in new[] { 0.1f, 0.7f, 1.2f })
            Box(Paint(new Color(0.85f, 0.85f, 0.80f)), half - 0.085f, z, 0.76f, 0.01f, 1.08f, 0.05f);
    }

    private Material Paint(Color color, RoomPattern pattern = RoomPattern.Smooth, float roughness = 0.7f) => _look.Paint(color, pattern, -1, roughness);

    private static Vector3 World(float x, float z, float height) => new(x, height, -z);

    private void Box(Material material, float x, float z, float bottom, float width, float height, float depth) =>
        _surfaces.Box(material, World(x, z, bottom + height / 2), new Vector3(width, height, depth));

    private void Lathe(Material material, float x, float z, float bottom, float radius, float height) =>
        _surfaces.Lathe(material, World(x, z, bottom), Vector3.Up, 16, true, new Vector2(radius, 0), new Vector2(radius, height), new Vector2(0, height));

    private void Floor(Material material, float west, float south, float east, float north) =>
        _surfaces.Floor(material, World((west + east) / 2, (south + north) / 2, 0.035f), east - west, north - south);

    /// <param name="back">Himmelsrichtung der Rückseite.</param>
    private void Piece(HomePieceKind kind, float x, float z, float width, float depth, int back, int variant, HomeColor color) =>
        _pieces.Add(new HomePiece(kind, x, -z - InteriorPlan.CorridorHalf, width, depth, back, variant, -1, color));

    /// <summary>Außenwände von innen mit dunkler Schnittkante. Vor den Toren bleibt der Schnitt der Hülle.</summary>
    private void Outline(float west, float south, float east, float north, bool openEast = false, bool openWest = false)
    {
        WallEast(south, west, east);
        WallEast(north, west, east);
        if (!openWest)
            WallNorth(west, south, north);
        if (!openEast)
            WallNorth(east, south, north);
    }

    /// <summary>Wand von Westen nach Osten.</summary>
    private void WallEast(float z, float west, float east, params float[] doors) =>
        Wall(west, east, doors, (from, to) => (World((from + to) / 2, z, 0), new Vector3(to - from, 1, Thick)));

    /// <summary>Wand von Süden nach Norden.</summary>
    private void WallNorth(float x, float south, float north, params float[] doors) =>
        Wall(south, north, doors, (from, to) => (World(x, (from + to) / 2, 0), new Vector3(Thick, 1, to - from)));

    private void Wall(float start, float end, float[] doors, System.Func<float, float, (Vector3 Middle, Vector3 Size)> place)
    {
        Material plaster = Paint(Plaster, RoomPattern.Smooth, 0.9f);
        float from = start - Thick / 2;
        foreach (float door in doors.OrderBy(door => door).Append(end + (Thick + DoorWidth) / 2))
        {
            (Vector3 middle, Vector3 size) = place(from, door - DoorWidth / 2);
            _surfaces.Box(plaster, middle + Vector3.Up * CutHeight / 2, size with { Y = CutHeight });
            _surfaces.Box(CityMaterials.Dark, middle + Vector3.Up * (CutHeight + 0.015f), size with { Y = 0.03f });
            from = door + DoorWidth / 2;
        }
    }

    private void Table(float x, float z, float width, float depth)
    {
        Material wood = Paint(new Color(0.42f, 0.28f, 0.17f), RoomPattern.Wood, 0.45f);
        Box(wood, x, z, 0.71f, width, 0.05f, depth);
        foreach (float a in new[] { -1f, 1f })
        {
            foreach (float b in new[] { -1f, 1f })
                Box(wood, x + a * (width / 2 - 0.1f), z + b * (depth / 2 - 0.1f), 0, 0.07f, 0.71f, 0.07f);
        }
    }

    private void Chair(float x, float z, int back)
    {
        Material frame = Paint(Grey, RoomPattern.Smooth, 0.4f);
        Material seat = Paint(new Color(0.45f, 0.10f, 0.08f).Lerp(new Color(0.10f, 0.20f, 0.35f), _building.Kind == BuildingKind.FireStation ? 0 : 1), RoomPattern.Fabric, 0.9f);
        (float dx, float dz) = back switch { South => (0f, -1f), East => (1f, 0f), North => (0f, 1f), _ => (-1f, 0f) };
        Box(seat, x, z, 0.42f, 0.42f, 0.05f, 0.42f);
        Box(seat, x + dx * 0.20f, z + dz * 0.20f, 0.58f, dx != 0 ? 0.04f : 0.42f, 0.32f, dz != 0 ? 0.04f : 0.42f);
        foreach (float a in new[] { -0.18f, 0.18f })
        {
            foreach (float b in new[] { -0.18f, 0.18f })
                Box(frame, x + a, z + b, 0, 0.03f, dx * a > 0 || dz * b > 0 ? 0.62f : 0.42f, 0.03f);
        }
    }

    /// <summary>Schreibtisch mit Bildschirm. Der Stuhl steht auf der freien Seite.</summary>
    /// <param name="back">Himmelsrichtung der Rückseite, dort steht der Bildschirm.</param>
    private void Desk(float x, float z, int back)
    {
        float far = back == North ? 1 : -1;
        Table(x, z, 1.7f, 0.8f);
        Material dark = Paint(Black, RoomPattern.Smooth, 0.3f);
        Box(dark, x, z + far * 0.22f, 0.88f, 0.62f, 0.36f, 0.03f);
        Box(dark, x, z + far * 0.24f, 0.76f, 0.06f, 0.16f, 0.06f);
        Box(Paint(new Color(0.30f, 0.48f, 0.62f), RoomPattern.Smooth, 0.2f), x, z + far * 0.20f, 0.90f, 0.57f, 0.31f, 0.012f);
        Box(dark, x, z - far * 0.12f, 0.76f, 0.44f, 0.02f, 0.15f);
        Box(Paint(new Color(0.82f, 0.81f, 0.77f), RoomPattern.Smooth, 0.9f), x - 0.55f, z, 0.76f, 0.24f, 0.02f, 0.32f);
        Chair(x, z - far * 0.72f, back == North ? South : North);
    }
}
