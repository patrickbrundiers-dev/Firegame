using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Fire;
using FireCommand.Domain.World;
using FireCommand.Domain.World.Homes;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Ein Geschoss im Schnitt: Boden, halbhohe Wände mit dunkler Schnittkante, Möbel, Treppe und Feuer in den Räumen.</summary>
public partial class InteriorFloor : Node3D
{
    private const float WallHeight = 1.15f;
    private const float LowWall = 0.35f;
    private const float FarWall = 2.5f;
    private const float WallWidth = 0.16f;
    private const float Cap = 0.03f;

    private static readonly Color Concrete = new(0.42f, 0.43f, 0.43f);
    private static readonly Color Plaster = new(0.80f, 0.78f, 0.73f);

    private readonly InteriorPlan _plan;
    private readonly int _floor;
    private readonly Building _building;
    private readonly List<RoomLook> _rooms = new();
    private readonly List<(Vector3 Normal, Node3D High, Node3D Low)> _outer = new();
    private double _seconds;

    private bool IsShop => _building.Kind == BuildingKind.Commercial;

    private InteriorFloor(InteriorPlan plan, int floor, Building building)
    {
        _plan = plan;
        _floor = floor;
        _building = building;
    }

    // Godot braucht für den Editor einen Konstruktor ohne Angaben.
    private InteriorFloor() { }

    public static InteriorFloor Create(InteriorPlan plan, int floor, BuildingFire fire, Building building)
    {
        var node = new InteriorFloor(plan, floor, building) { Name = $"Geschoss{floor}", Position = Vector3.Up * plan.HeightOf(floor) };
        for (int column = 0; column < plan.Columns; column++)
            node.AddUnit(fire.CellAt(floor, column));
        if (!plan.IsHall)
            node.AddStairs();
        return node;
    }

    /// <param name="toCamera">Richtung zur Kamera. Wände auf dieser Seite sind niedrig, damit man hineinsieht.</param>
    public void Show(Vector3 toCamera, float delta)
    {
        _seconds += delta;
        Vector3 flat = (toCamera with { Y = 0 }).Normalized();
        foreach ((Vector3 normal, Node3D high, Node3D low) in _outer)
        {
            high.Visible = normal.Dot(flat) < 0.25f;
            low.Visible = !high.Visible;
        }

        foreach (RoomLook room in _rooms)
            room.Show((float)_seconds, delta);
    }

    /// <summary>Platz einer Brandstelle, bezogen auf die Mitte des Gebäudes.</summary>
    public Vector3 SeatOf(FireCell cell, FireSeat seat) => Position + _rooms[cell.Column].SeatPlaces[seat?.Index ?? 0];

    private void AddUnit(FireCell cell)
    {
        RoomLook room = RoomLook.Create(cell);
        AddChild(room);
        _rooms.Add(room);
        var surfaces = new SurfaceBuilder();
        if (_plan.IsHall)
            AddHall(surfaces, room);
        else
            AddFlat(surfaces, room);
        room.AddChild(surfaces.Build($"Einheit{cell.Column}"));
        if (!_plan.IsHall)
            AddCurtain(room);
        float middle = (_plan.RoomOf(cell.Column, true).West + _plan.RoomOf(cell.Column, true).East) / 2;
        room.Complete(new Vector3(middle, -0.7f, _plan.Depth / 2 + 0.3f));
    }

    private void AddHall(SurfaceBuilder surfaces, RoomLook room)
    {
        (float west, float east) = _plan.RoomOf(room.Cell.Column, true);
        Material wall = room.Paint(Plaster, RoomPattern.Smooth, -1, 0.9f);
        var middle = new Vector3((west + east) / 2, 0.03f, 0);
        surfaces.Floor(room.Paint(Concrete, IsShop ? RoomPattern.Tiles : RoomPattern.Smooth, -1, 0.7f), middle, east - west, _plan.Depth);
        AddGoods(surfaces, room, west, east);
        room.AddSmokeLayer(middle, new Vector2(east - west, _plan.Depth));
        AddOuterWall(room, Vector3.Back, west, east, wall, WindowsOf(west, east), 0);
        AddOuterWall(room, Vector3.Forward, west, east, wall, WindowsOf(west, east), 0);
        foreach (Vector3 normal in new[] { Vector3.Left, Vector3.Right }.Where(normal => room.Cell.Column == (normal.X < 0 ? 0 : _plan.Columns - 1)))
            AddOuterWall(room, normal, -_plan.Depth / 2, _plan.Depth / 2, wall, WindowsOf(-_plan.Depth / 2, _plan.Depth / 2), 0);
    }

    private void AddFlat(SurfaceBuilder surfaces, RoomLook look)
    {
        FireCell cell = look.Cell;
        float depth = _plan.Depth / 2 - InteriorPlan.CorridorHalf;
        HomePlan home = HomePlan.Create(_building.Id, _floor, cell.Column, SideOf(cell, true), SideOf(cell, false), _building.Kind == BuildingKind.House && _floor > 0);
        foreach (bool south in new[] { true, false })
        {
            (float west, float east) = _plan.RoomOf(cell.Column, south);
            float away = south ? 1 : -1;
            float near = away * InteriorPlan.CorridorHalf;
            float far = away * _plan.Depth / 2;
            float door = _plan.DoorOf(cell.Column, south);
            bool doorIsWest = IsDoorWest(cell, south);
            float corner = doorIsWest ? west : east;
            float along = doorIsWest ? 1 : -1;
            float[] windows = WindowsOf(west, east);
            IReadOnlyList<HomeRoom> rooms = south ? home.FrontRooms : home.BackRooms;
            var furniture = new HomeFurniture(surfaces, look, home, corner, along, away, depth);
            furniture.AddDoor(door);
            foreach (HomeRoom room in rooms)
            {
                float start = corner + along * (float)room.From;
                float end = corner + along * (float)(room.From + room.Width);
                (float left, float right) = (Mathf.Min(start, end), Mathf.Max(start, end));
                var middle = new Vector3((left + right) / 2, 0.03f, (near + far) / 2);
                Material wall = WallOf(look, room);
                surfaces.Floor(FloorOf(look, room), middle, right - left, depth);
                if (room.From > 0)
                {
                    AddWall(surfaces, wall, new Vector3(start, 0, near), new Vector3(start, 0, near + away * (float)HomePlan.PassageFrom));
                    AddWall(surfaces, wall, new Vector3(start, 0, near + away * (float)HomePlan.PassageTo), new Vector3(start, 0, far));
                    AddWall(surfaces, wall, new Vector3(left, 0, near), new Vector3(right, 0, near));
                }
                else
                {
                    AddWall(surfaces, wall, new Vector3(left, 0, near), new Vector3(door - InteriorPlan.DoorWidth / 2, 0, near));
                    AddWall(surfaces, wall, new Vector3(door + InteriorPlan.DoorWidth / 2, 0, near), new Vector3(right, 0, near));
                }

                float[] own = windows.Where(x => x > left && x < right).ToArray();
                AddOuterWall(look, Vector3.Back * away, left, right, wall, own, home.Pictures);
                furniture.Furnish(room);
                furniture.AddWindows(own.Select(x => (double)Mathf.Abs(x - corner)), south && room.From == 0 ? 3 : -1);
                look.AddSmokeLayer(middle, new Vector2(right - left, depth));
            }

            foreach (float x in new[] { west, east }.Where(x => Mathf.Abs(x) < _plan.Width / 2 - 0.1f))
            {
                // Jede Trennwand gehört zu beiden Einheiten, gebaut wird sie nur einmal.
                if (x == west || Mathf.Abs(x) == InteriorPlan.StairHalf)
                    AddWall(surfaces, WallOf(look, doorIsWest == (x == west) ? rooms[0] : rooms[^1]), new Vector3(x, 0, near), new Vector3(x, 0, far));
            }

            if (south)
                furniture.AddHallway(door);
            furniture.AddLights();
        }

        (float hallWest, float hallEast) = _plan.RoomOf(cell.Column, false);
        surfaces.Floor(look.Paint(Concrete, RoomPattern.Tiles, -1, 0.5f), new Vector3((hallWest + hallEast) / 2, 0.025f, 0), hallEast - hallWest, InteriorPlan.CorridorHalf * 2);
        foreach (Vector3 normal in new[] { Vector3.Left, Vector3.Right }.Where(normal => cell.Column == (normal.X < 0 ? 0 : _plan.Columns - 1)))
        {
            foreach (bool south in new[] { true, false })
            {
                IReadOnlyList<HomeRoom> rooms = south ? home.FrontRooms : home.BackRooms;
                HomeRoom outer = IsDoorWest(cell, south) == normal.X < 0 ? rooms[0] : rooms[^1];
                (float from, float to) = south ? (0f, _plan.Depth / 2) : (-_plan.Depth / 2, 0f);
                AddOuterWall(look, normal, from, to, WallOf(look, outer), WindowsOf(from, to), 0);
            }
        }
    }

    private bool IsDoorWest(FireCell cell, bool south)
    {
        (float west, float east) = _plan.RoomOf(cell.Column, south);
        float door = _plan.DoorOf(cell.Column, south);
        return Mathf.Abs(door - west) < Mathf.Abs(east - door);
    }

    /// <summary>Maße einer Wohnungsseite für den Wohnungsplan, gemessen ab der Ecke neben der Tür.</summary>
    private HomeSide SideOf(FireCell cell, bool south)
    {
        (float west, float east) = _plan.RoomOf(cell.Column, south);
        float corner = IsDoorWest(cell, south) ? west : east;
        Vector3 casualty = _plan.CasualtyPlaceOf(cell);
        return new HomeSide(east - west, _plan.Depth / 2 - InteriorPlan.CorridorHalf, Mathf.Abs(_plan.DoorOf(cell.Column, south) - corner),
            WindowsOf(west, east).Select(x => (double)Mathf.Abs(x - corner)).ToArray(),
            south ? (Mathf.Abs(casualty.X - corner), casualty.Z - InteriorPlan.CorridorHalf) : null);
    }

    private static Material WallOf(RoomLook look, HomeRoom room) => look.Paint(HomeFurniture.ToColor(room.WallColor),
        room.Kind == HomeRoomKind.Bath ? RoomPattern.Tiles : room.HasStripes ? RoomPattern.Wallpaper : RoomPattern.Smooth, -1, room.Kind == HomeRoomKind.Bath ? 0.3f : 0.9f);

    private static Material FloorOf(RoomLook look, HomeRoom room)
    {
        (RoomPattern pattern, float roughness) = room.Floor switch
        {
            HomeFloor.Parquet => (RoomPattern.Parquet, 0.45f),
            HomeFloor.Tiles => (RoomPattern.Tiles, 0.3f),
            HomeFloor.Carpet => (RoomPattern.Fabric, 1f),
            _ => (RoomPattern.Wood, 0.55f)
        };
        return look.Paint(HomeFurniture.ToColor(room.FloorColor), pattern, -1, roughness);
    }

    /// <summary>Lage der Fenster zwischen zwei Wänden, gleichmäßig verteilt.</summary>
    private float[] WindowsOf(float west, float east)
    {
        float width = east - west;
        int count = Mathf.Max(1, Mathf.RoundToInt(width / (_plan.IsHall ? 5f : 4.2f)));
        return Enumerable.Range(0, count).Select(i => west + (i + 0.5f) * width / count).ToArray();
    }

    /// <summary>Rauchvorhang in der Tür zum Flur, unten bleibt Platz für Trupp und Schlauch.</summary>
    private void AddCurtain(RoomLook room)
    {
        var surfaces = new SurfaceBuilder();
        Vector3 door = new(_plan.DoorOf(room.Cell.Column, true), 0, InteriorPlan.CorridorHalf);
        surfaces.Box(room.Paint(new Color(0.52f, 0.54f, 0.55f), RoomPattern.Fabric), door + Vector3.Up * 1.25f, new Vector3(InteriorPlan.DoorWidth, 1.3f, 0.03f));
        surfaces.Box(CityMaterials.Metal, door + Vector3.Up * 1.92f, new Vector3(InteriorPlan.DoorWidth + 0.12f, 0.05f, 0.05f));
        room.Curtain = surfaces.Build("Rauchvorhang");
        room.AddChild(room.Curtain);
    }

    private static void AddWall(SurfaceBuilder surfaces, Material material, Vector3 from, Vector3 to)
    {
        Vector3 way = to - from;
        float length = way.Length() + WallWidth;
        if (length < 0.3f)
            return;
        Vector3 right = way.Normalized();
        Vector3 middle = (from + to) / 2;
        surfaces.Box(material, middle + Vector3.Up * WallHeight / 2, right, Vector3.Up, new Vector3(length, WallHeight, WallWidth));
        surfaces.Box(CityMaterials.Dark, middle + Vector3.Up * (WallHeight + Cap / 2), right, Vector3.Up, new Vector3(length, Cap, WallWidth + 0.02f));
    }

    /// <summary>Möbelausstellung oder Paletten im Lager, der Brandherd liegt in der Mitte.</summary>
    private void AddGoods(SurfaceBuilder surfaces, RoomLook room, float west, float east)
    {
        Color[] colors = { new(0.55f, 0.42f, 0.27f), new(0.30f, 0.38f, 0.45f), new(0.50f, 0.27f, 0.20f), new(0.62f, 0.60f, 0.55f) };
        float middle = (west + east) / 2;
        float width = east - west;
        int index = room.Cell.Column;
        // Reihe, Spalte und zugehörige Brandstelle. Die Brandstellen 0 und 1 liegen um den Herd, 3 vorn am Schaufenster.
        (float Z, float Side, int Seat)[] places =
        {
            (-0.12f, 0, 0), (-0.02f, -0.27f, 1), (-0.02f, 0.27f, 1), (-0.24f, -0.27f, 2), (-0.24f, 0.27f, 2),
            (0.26f, -0.30f, 3), (0.26f, 0.30f, 3), (-0.38f, -0.27f, 4), (-0.38f, 0, 4), (-0.38f, 0.27f, 4)
        };
        foreach ((float z, float side, int seat) in places)
        {
            index++;
            var place = new Vector3(middle + side * width, 0, z * _plan.Depth);
            Color color = colors[index % colors.Length];
            if (IsShop)
                AddShowroom(surfaces, room, place, color, seat);
            else
                AddPallets(surfaces, room, place, color, seat, index);
            if (room.SeatPlaces[seat] == Vector3.Zero)
                room.SeatPlaces[seat] = place + Vector3.Up * 0.6f;
            room.AddFlames(seat, place + Vector3.Up * (IsShop ? 0.5f : 1.0f), new Vector3(IsShop ? 0.9f : 1.1f, 0.15f, 0.4f), side > 0 ? 0.4f : 0);
        }

        room.AddLight(0, room.SeatPlaces[0] + Vector3.Up);
        room.AddLight(2, room.SeatPlaces[2] + Vector3.Up);
        room.AddLight(4, room.SeatPlaces[4] + Vector3.Up);
    }

    private static void AddShowroom(SurfaceBuilder surfaces, RoomLook room, Vector3 place, Color color, int seat)
    {
        Material cover = room.Paint(color, RoomPattern.Fabric, seat, 0.95f);
        Material cushion = room.Paint(color.Lightened(0.12f), RoomPattern.Fabric, seat, 0.95f);
        Material wood = room.Paint(new Color(0.40f, 0.27f, 0.16f), RoomPattern.Wood, seat, 0.5f);
        surfaces.Floor(room.Paint(color.Lerp(Plaster, 0.4f), RoomPattern.Carpet, seat, 1), place + new Vector3(0, 0.045f, 0.8f), 2.9f, 2.4f);
        surfaces.Box(cover, place + Vector3.Up * 0.22f, new Vector3(2.0f, 0.26f, 0.85f));
        surfaces.Box(cover, place + new Vector3(0, 0.55f, -0.36f), new Vector3(2.0f, 0.55f, 0.18f));
        foreach (float side in new[] { -1f, 1f })
        {
            surfaces.Box(cover, place + new Vector3(side * 0.92f, 0.36f, 0), new Vector3(0.17f, 0.50f, 0.87f));
            surfaces.Box(cushion, place + new Vector3(side * 0.41f, 0.41f, 0.06f), new Vector3(0.80f, 0.13f, 0.62f));
            surfaces.Box(cushion, place + new Vector3(side * 0.41f, 0.62f, -0.21f), Vector3.Right, new Vector3(0, 1, -0.2f).Normalized(), new Vector3(0.78f, 0.38f, 0.12f));
        }

        surfaces.Box(wood, place + new Vector3(0, 0.38f, 1.1f), new Vector3(0.95f, 0.05f, 0.55f));
        foreach (float side in new[] { -0.42f, 0.42f })
            surfaces.Box(wood, place + new Vector3(side, 0.18f, 1.1f), new Vector3(0.05f, 0.36f, 0.50f));
        // Preisschild
        surfaces.Box(room.Paint(new Color(0.85f, 0.75f, 0.20f), RoomPattern.Smooth, seat), place + new Vector3(0.2f, 0.47f, 1.1f), new Vector3(0.16f, 0.12f, 0.02f));
    }

    private static void AddPallets(SurfaceBuilder surfaces, RoomLook room, Vector3 place, Color color, int seat, int index)
    {
        Material wood = room.Paint(new Color(0.55f, 0.42f, 0.26f), RoomPattern.Wood, seat, 0.85f);
        Material box = room.Paint(new Color(0.58f, 0.44f, 0.28f).Lerp(color, 0.35f), RoomPattern.Smooth, seat, 0.95f);
        Material tape = room.Paint(new Color(0.72f, 0.62f, 0.42f), RoomPattern.Smooth, seat, 0.4f);
        for (int pallet = 0; pallet < 2; pallet++)
        {
            Vector3 origin = place + Vector3.Right * (pallet - 0.5f) * 1.45f;
            for (int slat = 0; slat < 3; slat++)
                surfaces.Box(wood, origin + new Vector3((slat - 1) * 0.54f, 0.05f, 0), new Vector3(0.12f, 0.10f, 1.2f));
            for (int slat = 0; slat < 6; slat++)
                surfaces.Box(wood, origin + new Vector3(0, 0.115f, (slat - 2.5f) * 0.215f), new Vector3(1.2f, 0.022f, 0.14f));
            int layers = 2 + (index + pallet) % 3;
            for (int layer = 0; layer < layers; layer++)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (layer == layers - 1 && (i + index) % 3 == 0)
                        continue;
                    Vector3 at = origin + new Vector3((i % 2 - 0.5f) * 0.58f, 0.13f + (layer + 0.5f) * 0.40f, (i / 2 - 0.5f) * 0.58f);
                    surfaces.Box(box, at, new Vector3(0.555f, 0.385f, 0.555f));
                    surfaces.Box(tape, at + Vector3.Up * 0.0005f, new Vector3(0.06f, 0.388f, 0.558f));
                }
            }
        }
    }

    /// <summary>Außenwand mit Fenstern, einmal hoch und einmal niedrig für die Seite zur Kamera.</summary>
    /// <param name="from">Anfang und Ende entlang der Wand, in Richtung +X oder +Z.</param>
    private void AddOuterWall(RoomLook room, Vector3 normal, float from, float to, Material material, float[] windows, int pictures)
    {
        bool isLong = normal.Z != 0;
        Vector3 origin = normal * ((isLong ? _plan.Depth : _plan.Width) / 2 - WallWidth / 2);
        Vector3 along = isLong ? Vector3.Right : Vector3.Back;
        Vector3 right = Vector3.Up.Cross(normal);
        float height = Mathf.Min(FarWall, _plan.FloorHeight - 0.2f);
        Node3D Build(float top)
        {
            var surfaces = new SurfaceBuilder();
            var glass = new SurfaceBuilder();
            var shards = new SurfaceBuilder();
            void Box(SurfaceBuilder into, Material paint, float start, float end, float bottom, float up, float thick)
            {
                if (end - start > 0.01f && up - bottom > 0.01f)
                    into.Box(paint, origin + along * (start + end) / 2 + Vector3.Up * (bottom + up) / 2, right, Vector3.Up, new Vector3(end - start, up - bottom, thick));
            }

            float edge = from;
            float sill = Mathf.Min(0.85f, top);
            float lintel = top - 0.3f;
            Material frame = room.Paint(new Color(0.88f, 0.88f, 0.86f), RoomPattern.Smooth, -1, 0.4f);
            foreach (float center in windows)
            {
                // Der Eingang bleibt frei, dort ist keine Wand und kein Fenster.
                if (_floor == 0 && normal.Z > 0 && Mathf.Abs(center) < 1.6f)
                    continue;
                float west = center - 0.8f;
                float east = center + 0.8f;
                Box(surfaces, material, edge, west, 0, top, WallWidth);
                Box(surfaces, material, west, east, 0, sill, WallWidth);
                edge = east;
                if (top <= sill)
                    continue;
                Box(surfaces, material, west, east, lintel, top, WallWidth);
                Box(surfaces, frame, west, west + 0.07f, sill, lintel, 0.08f);
                Box(surfaces, frame, east - 0.07f, east, sill, lintel, 0.08f);
                Box(surfaces, frame, center - 0.04f, center + 0.04f, sill, lintel, 0.08f);
                Box(surfaces, frame, west, east, sill, sill + 0.07f, 0.08f);
                Box(surfaces, frame, west, east, lintel - 0.07f, lintel, 0.08f);
                Box(glass, CityMaterials.Glass, west + 0.07f, east - 0.07f, sill + 0.07f, lintel - 0.07f, 0.02f);
                AddShards(shards, origin + along * center, along, right, sill + 0.07f, lintel - 0.07f);
            }

            Box(surfaces, material, edge, to, 0, top, WallWidth);
            if (top > sill)
                AddPictures(surfaces, room, origin - normal * (WallWidth / 2 + 0.02f), along, right, from, windows, pictures);
            Box(surfaces, CityMaterials.Dark, from, to, top, top + Cap, WallWidth + 0.02f);
            var node = new Node3D { Name = "Aussenwand" };
            node.AddChild(surfaces.Build("Wand"));
            if (top > sill)
            {
                Node3D whole = glass.Build("Scheiben");
                Node3D broken = shards.Build("Scherben");
                node.AddChild(whole);
                node.AddChild(broken);
                room.Windows.Add((whole, broken));
            }

            room.AddChild(node);
            return node;
        }

        _outer.Add((normal, Build(height), Build(LowWall)));
    }

    /// <summary>Bilder links neben den Fenstern, abwechselnd groß und klein.</summary>
    private static void AddPictures(SurfaceBuilder surfaces, RoomLook room, Vector3 origin, Vector3 along, Vector3 right, float from, float[] windows, int count)
    {
        float edge = from;
        for (int i = 0; i < windows.Length && i < count; i++)
        {
            float free = windows[i] - 1.25f - edge;
            float width = Mathf.Min(free - 0.2f, 0.38f + (i + count) % 3 * 0.16f);
            if (width > 0.25f)
            {
                Vector3 middle = origin + along * (edge + free / 2) + Vector3.Up * 1.55f;
                Color color = Color.FromHsv((room.Cell.Column * 0.37f + room.Cell.Floor * 0.23f + i * 0.31f + count * 0.11f) % 1, 0.35f, 0.55f);
                surfaces.Box(room.Paint(new Color(0.16f, 0.12f, 0.09f), RoomPattern.Smooth), middle, right, Vector3.Up, new Vector3(width, width * 0.75f, 0.03f));
                surfaces.Box(room.Paint(color, RoomPattern.Fabric), middle, right, Vector3.Up, new Vector3(width - 0.07f, width * 0.75f - 0.07f, 0.036f));
            }

            edge = windows[i] + 1.25f;
        }
    }

    /// <summary>Reste einer geplatzten Scheibe im Rahmen und Scherben am Boden.</summary>
    private static void AddShards(SurfaceBuilder surfaces, Vector3 middle, Vector3 along, Vector3 right, float bottom, float top)
    {
        for (int i = 0; i < 14; i++)
        {
            float x = -0.68f + i * 0.105f;
            float size = 0.10f + i * 7 % 5 * 0.045f;
            float y = i % 3 == 1 ? top - size / 2 : bottom + size / 2;
            surfaces.Box(CityMaterials.Glass, middle + along * x + Vector3.Up * y, right, Vector3.Up, new Vector3(0.07f, size, 0.012f));
        }
    }

    /// <summary>Zweiläufige Treppe: links hinauf, rechts von unten herauf. Über der Schnitthöhe fehlen die Stufen.</summary>
    private void AddStairs()
    {
        var surfaces = new SurfaceBuilder();
        const int steps = 9;
        float run = (_plan.HalfLanding - _plan.StairStart) / steps;
        float rise = _plan.FloorHeight / 2 / steps;
        float lane = InteriorPlan.StairHalf - 0.1f;
        void Flight(float x, bool up, float level)
        {
            for (int i = 0; i < steps; i++)
            {
                float y = up ? (i + 1) * rise : -i * rise;
                if (y > WallHeight + 0.25f)
                    break;
                surfaces.Box(CityMaterials.Curb, new Vector3(x, level + y - 0.06f, _plan.StairStart + (i + 0.5f) * run), new Vector3(lane, 0.12f, run + 0.02f));
            }
        }

        if (_floor + 1 < _plan.Floors)
            Flight(-lane / 2, up: true, 0);
        if (_floor > 0)
        {
            for (int below = 0; below < _floor; below++)
            {
                float level = -_plan.HeightOf(below);
                Flight(lane / 2, up: false, level);
                Flight(-lane / 2, up: true, level - _plan.FloorHeight);
                surfaces.Box(CityMaterials.Curb, new Vector3(0, level - _plan.FloorHeight / 2 - 0.06f, _plan.HalfLanding + 0.5f), new Vector3(lane * 2, 0.12f, 1.0f));
            }

            AddShaft(surfaces);
            surfaces.Box(CityMaterials.Metal, new Vector3(0, 0.9f, (_plan.StairStart + _plan.HalfLanding) / 2), new Vector3(0.05f, 0.05f, _plan.HalfLanding - _plan.StairStart));
        }
        else
        {
            surfaces.Floor(CityMaterials.Lot, new Vector3(0, 0.02f, (InteriorPlan.CorridorHalf + _plan.Depth / 2) / 2), InteriorPlan.StairHalf * 2, _plan.Depth / 2 - InteriorPlan.CorridorHalf);
        }

        // Außenwand vor dem Treppenhaus, im Erdgeschoss ist dort die Haustür.
        if (_floor > 0)
            surfaces.Box(CityMaterials.White, new Vector3(0, LowWall / 2, _plan.Depth / 2 - WallWidth / 2), new Vector3(InteriorPlan.StairHalf * 2, LowWall, WallWidth));
        AddChild(surfaces.Build("Treppe"));
    }

    /// <summary>Boden und Wände des Treppenhauses unter dem gezeigten Geschoss.</summary>
    private void AddShaft(SurfaceBuilder surfaces)
    {
        float deep = _plan.HeightOf(_floor);
        float north = InteriorPlan.CorridorHalf;
        float south = _plan.Depth / 2 - WallWidth;
        float middle = (north + south) / 2;
        const float half = InteriorPlan.StairHalf;
        surfaces.Floor(CityMaterials.Lot, new Vector3(0, 0.03f - deep, middle), half * 2, south - north);
        foreach (float side in new[] { -1f, 1f })
            surfaces.Box(CityMaterials.StationWall, new Vector3(side * (half + 0.05f), -deep / 2 - 0.02f, middle), new Vector3(0.1f, deep - 0.04f, south - north));
        surfaces.Box(CityMaterials.StationWall, new Vector3(0, -deep / 2 - 0.02f, north - 0.05f), new Vector3(half * 2, deep - 0.04f, 0.1f));
    }
}
