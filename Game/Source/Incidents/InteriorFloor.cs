using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Fire;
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

    private static readonly Color Wood = new(0.44f, 0.31f, 0.20f);
    private static readonly Color Concrete = new(0.42f, 0.43f, 0.43f);
    private static readonly Color Plaster = new(0.80f, 0.78f, 0.73f);
    private static readonly Color Soot = new(0.030f, 0.027f, 0.025f);

    private readonly InteriorPlan _plan;
    private readonly int _floor;
    private readonly bool _isShop;
    private readonly List<Room> _rooms = new();
    private readonly List<(Vector3 Normal, Node3D High, Node3D Low)> _outer = new();
    private double _seconds;

    private InteriorFloor(InteriorPlan plan, int floor, bool isShop)
    {
        _plan = plan;
        _floor = floor;
        _isShop = isShop;
    }

    // Godot braucht für den Editor einen Konstruktor ohne Angaben.
    private InteriorFloor() { }

    public static InteriorFloor Create(InteriorPlan plan, int floor, BuildingFire fire, bool isShop)
    {
        var node = new InteriorFloor(plan, floor, isShop) { Name = $"Geschoss{floor}", Position = Vector3.Up * plan.HeightOf(floor) };
        for (int column = 0; column < plan.Columns; column++)
            node.AddUnit(fire.CellAt(floor, column));
        node.AddOuterWalls();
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

        foreach (Room room in _rooms)
            room.Show((float)_seconds);
    }

    private void AddUnit(FireCell cell)
    {
        var room = new Room(cell);
        var surfaces = new SurfaceBuilder();
        Material floor = room.Paint(_plan.IsHall ? Concrete : Wood, 0.75f);
        Material wall = room.Paint(Plaster, 0.9f);
        float back = -_plan.Depth / 2;
        if (_plan.IsHall)
        {
            (float west, float east) = _plan.RoomOf(cell.Column, true);
            surfaces.Floor(floor, new Vector3((west + east) / 2, 0.03f, 0), east - west, _plan.Depth);
            AddGoods(surfaces, room, west, east);
        }
        else
        {
            foreach (bool south in new[] { true, false })
            {
                (float west, float east) = _plan.RoomOf(cell.Column, south);
                float near = south ? InteriorPlan.CorridorHalf : -InteriorPlan.CorridorHalf;
                float far = south ? _plan.Depth / 2 : back;
                surfaces.Floor(floor, new Vector3((west + east) / 2, 0.03f, (near + far) / 2), east - west, Mathf.Abs(far - near));
                float door = _plan.DoorOf(cell.Column, south);
                AddWall(surfaces, wall, new Vector3(west, 0, near), new Vector3(door - InteriorPlan.DoorWidth / 2, 0, near));
                AddWall(surfaces, wall, new Vector3(door + InteriorPlan.DoorWidth / 2, 0, near), new Vector3(east, 0, near));
                foreach (float x in new[] { west, east }.Where(x => Mathf.Abs(x) < _plan.Width / 2 - 0.1f))
                {
                    // Jede Trennwand gehört zu beiden Einheiten, gebaut wird sie nur einmal.
                    if (x == west || Mathf.Abs(x) == InteriorPlan.StairHalf)
                        AddWall(surfaces, wall, new Vector3(x, 0, near), new Vector3(x, 0, far));
                }

                if (south)
                    AddLivingRoom(surfaces, room, west, east, door);
                else
                    AddBackRoom(surfaces, room, west, east, door);
            }

            surfaces.Floor(room.Paint(Concrete, 0.6f), new Vector3((_plan.RoomOf(cell.Column, false).West + _plan.RoomOf(cell.Column, false).East) / 2, 0.025f, 0),
                _plan.Width / _plan.Columns, InteriorPlan.CorridorHalf * 2);
        }

        AddChild(surfaces.Build($"Einheit{cell.Column}"));
        if (!_plan.IsHall)
            AddCurtain(room);
        AddFire(room);
        _rooms.Add(room);
    }

    /// <summary>Rauchvorhang in der Tür zum Flur, unten bleibt Platz für Trupp und Schlauch.</summary>
    private void AddCurtain(Room room)
    {
        var surfaces = new SurfaceBuilder();
        Vector3 door = new(_plan.DoorOf(room.Cell.Column, true), 0, InteriorPlan.CorridorHalf);
        surfaces.Box(room.Fabric, door + Vector3.Up * 1.25f, new Vector3(InteriorPlan.DoorWidth, 1.3f, 0.03f));
        surfaces.Box(CityMaterials.Metal, door + Vector3.Up * 1.92f, new Vector3(InteriorPlan.DoorWidth + 0.12f, 0.05f, 0.05f));
        room.Curtain = surfaces.Build("Rauchvorhang");
        AddChild(room.Curtain);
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

    /// <summary>Sofa, Tisch, Teppich und Schrank. Das Sofa ist der Brandherd.</summary>
    private void AddLivingRoom(SurfaceBuilder surfaces, Room room, float west, float east, float door)
    {
        Vector3 seat = _plan.SeatOf(room.Cell) with { Y = 0 };
        float width = east - west;
        Color[] covers = { new(0.22f, 0.30f, 0.38f), new(0.45f, 0.22f, 0.17f), new(0.30f, 0.34f, 0.24f), new(0.48f, 0.42f, 0.33f) };
        Material cover = room.Paint(covers[(room.Cell.Column + _floor) % covers.Length], 0.95f);
        Material wood = room.Paint(new Color(0.30f, 0.19f, 0.11f), 0.6f);
        Material pale = room.Paint(new Color(0.72f, 0.70f, 0.66f), 0.7f);
        float sofa = Mathf.Min(2.2f, width * 0.5f);
        surfaces.Box(cover, seat + new Vector3(0, 0.24f, 0.75f), new Vector3(sofa, 0.42f, 0.85f));
        surfaces.Box(cover, seat + new Vector3(0, 0.55f, 1.12f), new Vector3(sofa, 0.62f, 0.20f));
        foreach (float side in new[] { -1f, 1f })
            surfaces.Box(cover, seat + new Vector3(side * (sofa / 2 - 0.1f), 0.36f, 0.75f), new Vector3(0.2f, 0.62f, 0.85f));
        surfaces.Floor(room.Paint(covers[(room.Cell.Column + _floor + 2) % covers.Length].Lightened(0.2f), 1), seat + new Vector3(0, 0.045f, -0.5f), sofa + 0.6f, 1.7f);
        surfaces.Box(wood, seat + new Vector3(0, 0.36f, -0.35f), new Vector3(1.0f, 0.06f, 0.6f));
        foreach (float x in new[] { -0.42f, 0.42f })
            surfaces.Box(wood, seat + new Vector3(x, 0.17f, -0.35f), new Vector3(0.06f, 0.34f, 0.5f));

        // Schrankwand gegenüber der Tür
        float far = door > (west + east) / 2 ? west : east;
        float inward = far == west ? 1 : -1;
        surfaces.Box(wood, new Vector3(far + inward * 0.32f, 0.5f, InteriorPlan.CorridorHalf + 1.7f), new Vector3(0.45f, 1.0f, 1.7f));
        surfaces.Box(pale, new Vector3(far + inward * 0.34f, 1.03f, InteriorPlan.CorridorHalf + 1.7f), new Vector3(0.35f, 0.05f, 1.2f));
    }

    /// <summary>Schlafzimmer oder Küche auf der Nordseite.</summary>
    private void AddBackRoom(SurfaceBuilder surfaces, Room room, float west, float east, float door)
    {
        float back = -_plan.Depth / 2;
        float middle = (west + east) / 2;
        Material wood = room.Paint(new Color(0.38f, 0.26f, 0.16f), 0.6f);
        Material white = room.Paint(new Color(0.82f, 0.82f, 0.80f), 0.5f);
        Material linen = room.Paint(new Color(0.60f, 0.66f, 0.72f), 0.95f);
        if ((room.Cell.Column + _floor) % 2 == 0)
        {
            surfaces.Box(wood, new Vector3(middle, 0.20f, back + 1.35f), new Vector3(1.8f, 0.30f, 2.1f));
            surfaces.Box(linen, new Vector3(middle, 0.42f, back + 1.55f), new Vector3(1.7f, 0.18f, 1.6f));
            foreach (float side in new[] { -0.45f, 0.45f })
                surfaces.Box(white, new Vector3(middle + side, 0.46f, back + 0.55f), new Vector3(0.7f, 0.14f, 0.45f));
            surfaces.Box(wood, new Vector3(middle, 0.55f, back + 0.28f), new Vector3(1.9f, 0.8f, 0.08f));
            return;
        }

        float run = Mathf.Min(3.4f, east - west - 0.6f);
        surfaces.Box(white, new Vector3(middle, 0.45f, back + 0.42f), new Vector3(run, 0.86f, 0.6f));
        surfaces.Box(wood, new Vector3(middle, 0.90f, back + 0.43f), new Vector3(run + 0.04f, 0.05f, 0.64f));
        surfaces.Box(CityMaterials.Dark, new Vector3(middle + run * 0.25f, 0.93f, back + 0.43f), new Vector3(0.58f, 0.02f, 0.5f));
        surfaces.Box(CityMaterials.Metal, new Vector3(middle - run * 0.2f, 0.93f, back + 0.43f), new Vector3(0.6f, 0.02f, 0.4f));
        Vector3 table = new(middle, 0, (back - InteriorPlan.CorridorHalf) / 2 + 0.3f);
        surfaces.Box(wood, table + Vector3.Up * 0.74f, new Vector3(1.3f, 0.05f, 0.8f));
        surfaces.Box(wood, table + Vector3.Up * 0.36f, new Vector3(0.12f, 0.70f, 0.12f));
        foreach (float side in new[] { -1f, 1f })
        {
            surfaces.Box(wood, table + new Vector3(side * 0.95f, 0.44f, 0), new Vector3(0.42f, 0.05f, 0.42f));
            surfaces.Box(wood, table + new Vector3(side * 1.14f, 0.68f, 0), new Vector3(0.05f, 0.5f, 0.42f));
            surfaces.Box(wood, table + new Vector3(side * 0.95f, 0.21f, 0), new Vector3(0.08f, 0.42f, 0.08f));
        }
    }

    /// <summary>Möbelausstellung oder Paletten im Lager, der Brandherd liegt in der Mitte.</summary>
    private void AddGoods(SurfaceBuilder surfaces, Room room, float west, float east)
    {
        Material wood = room.Paint(new Color(0.52f, 0.38f, 0.22f), 0.85f);
        Color[] colors = { new(0.55f, 0.42f, 0.27f), new(0.30f, 0.38f, 0.45f), new(0.50f, 0.27f, 0.20f), new(0.62f, 0.60f, 0.55f) };
        float middle = (west + east) / 2;
        int index = room.Cell.Column;
        foreach (float z in new[] { -0.38f, -0.24f, -0.12f, 0.02f })
        {
            foreach (float side in new[] { -0.26f, 0.26f })
            {
                index++;
                var place = new Vector3(middle + side * (east - west), 0, z * _plan.Depth);
                Material cover = room.Paint(colors[index % colors.Length], 0.9f);
                if (_isShop)
                {
                    surfaces.Box(cover, place + Vector3.Up * 0.25f, new Vector3(2.0f, 0.42f, 0.85f));
                    surfaces.Box(cover, place + new Vector3(0, 0.55f, -0.36f), new Vector3(2.0f, 0.62f, 0.18f));
                    surfaces.Box(wood, place + new Vector3(0, 0.36f, 1.1f), new Vector3(0.95f, 0.06f, 0.55f));
                    surfaces.Box(wood, place + new Vector3(0, 0.17f, 1.1f), new Vector3(0.5f, 0.34f, 0.3f));
                    continue;
                }

                for (int slat = 0; slat < 3; slat++)
                    surfaces.Box(wood, place + new Vector3((slat - 1) * 0.5f, 0.08f, 0), new Vector3(0.16f, 0.14f, 1.2f));
                float height = 0.7f + index % 3 * 0.35f;
                surfaces.Box(cover, place + Vector3.Up * (0.16f + height / 2), new Vector3(1.25f, height, 1.15f));
            }
        }
    }

    private void AddOuterWalls()
    {
        float halfWidth = _plan.Width / 2;
        float halfDepth = _plan.Depth / 2;
        float height = Mathf.Min(FarWall, _plan.FloorHeight - 0.2f);
        foreach (Vector3 normal in new[] { Vector3.Back, Vector3.Forward, Vector3.Right, Vector3.Left })
        {
            bool isLong = normal.Z != 0;
            float length = isLong ? _plan.Width : _plan.Depth;
            Vector3 origin = normal * ((isLong ? halfDepth : halfWidth) - WallWidth / 2);
            Vector3 right = Vector3.Up.Cross(normal);
            Node3D Build(float top)
            {
                var surfaces = new SurfaceBuilder();
                void Piece(float from, float to, float bottom, float up)
                {
                    if (to - from > 0.01f && up - bottom > 0.01f)
                        surfaces.Box(CityMaterials.White, origin + right * (from + to) / 2 + Vector3.Up * (bottom + up) / 2, right, Vector3.Up, new Vector3(to - from, up - bottom, WallWidth));
                }

                float edge = -length / 2;
                float sill = Mathf.Min(0.85f, top);
                float lintel = top - 0.3f;
                bool door = _floor == 0 && normal.Z > 0;
                int panes = Mathf.Max(1, Mathf.RoundToInt(length / (_plan.IsHall ? 5f : 3.6f)));
                for (int i = 0; i < panes; i++)
                {
                    float center = (i + 0.5f) * length / panes - length / 2;
                    // Der Eingang bleibt frei, dort ist keine Wand und kein Fenster.
                    if (door && Mathf.Abs(center) < 1.6f)
                        continue;
                    Piece(edge, center - 0.8f, 0, top);
                    Piece(center - 0.8f, center + 0.8f, 0, sill);
                    if (top > sill)
                    {
                        Piece(center - 0.8f, center + 0.8f, lintel, top);
                        surfaces.Box(CityMaterials.Glass, origin + right * center + Vector3.Up * (sill + lintel) / 2, right, Vector3.Up, new Vector3(1.6f, lintel - sill, 0.03f));
                    }

                    edge = center + 0.8f;
                }

                Piece(edge, length / 2, 0, top);
                surfaces.Box(CityMaterials.Dark, origin + Vector3.Up * (top + Cap / 2), right, Vector3.Up, new Vector3(length, Cap, WallWidth + 0.02f));
                Node3D node = surfaces.Build("Aussenwand");
                AddChild(node);
                return node;
            }

            _outer.Add((normal, Build(height), Build(LowWall)));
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
        void Flight(float x, bool up)
        {
            for (int i = 0; i < steps; i++)
            {
                float y = up ? (i + 1) * rise : -i * rise;
                if (y > WallHeight + 0.25f)
                    break;
                surfaces.Box(CityMaterials.Curb, new Vector3(x, y - 0.06f, _plan.StairStart + (i + 0.5f) * run), new Vector3(lane, 0.12f, run + 0.02f));
            }
        }

        if (_floor + 1 < _plan.Floors)
            Flight(-lane / 2, up: true);
        if (_floor > 0)
        {
            Flight(lane / 2, up: false);
            surfaces.Box(CityMaterials.Curb, new Vector3(0, -_plan.FloorHeight / 2 - 0.06f, _plan.HalfLanding + 0.5f), new Vector3(lane * 2, 0.12f, 1.0f));
            surfaces.Box(CityMaterials.Metal, new Vector3(0, 0.9f, (_plan.StairStart + _plan.HalfLanding) / 2), new Vector3(0.05f, 0.05f, _plan.HalfLanding - _plan.StairStart));
        }
        else
        {
            surfaces.Floor(CityMaterials.Lot, new Vector3(0, 0.02f, (InteriorPlan.CorridorHalf + _plan.Depth / 2) / 2), InteriorPlan.StairHalf * 2, _plan.Depth / 2 - InteriorPlan.CorridorHalf);
        }

        AddChild(surfaces.Build("Treppe"));
    }

    private void AddFire(Room room)
    {
        Vector3 seat = _plan.SeatOf(room.Cell) with { Y = 0 };
        (float west, float east) = _plan.RoomOf(room.Cell.Column, true);
        float width = east - west;
        float aside = _plan.IsHall ? 0.22f : 0.24f;
        // Mit der Hitze greifen die Flammen auf die ganze Einheit über.
        (Vector3 Place, float From)[] places = _plan.IsHall
            ? new[] { (seat, 0f), (seat + new Vector3(width * aside, 0, -1.5f), 0.4f), (seat + new Vector3(-width * aside, 0, -2.5f), 0.65f) }
            : new[]
            {
                (seat + new Vector3(0, 0, 0.6f), 0f), (seat + new Vector3(-width * aside, 0, 0.2f), 0.4f),
                (new Vector3((west + east) / 2, 0, -_plan.Depth * 0.32f), 0.7f)
            };
        foreach ((Vector3 place, float from) in places)
        {
            CpuParticles3D flames = ParticleFactory.CreateFlames();
            flames.Position = place + Vector3.Up * 0.55f;
            flames.EmissionBoxExtents = new Vector3(0.75f, 0.2f, 0.35f);
            AddChild(flames);
            room.Flames.Add((flames, from));
        }

        foreach (Vector3 place in new[] { seat, new Vector3((west + east) / 2, 0, _plan.IsHall ? -_plan.Depth * 0.3f : _plan.Depth * 0.22f) })
        {
            CpuParticles3D smoke = ParticleFactory.CreateSmoke();
            smoke.Position = place + Vector3.Up * 1.5f;
            smoke.Amount = 12;
            smoke.Lifetime = 3.5f;
            smoke.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
            smoke.EmissionBoxExtents = new Vector3(width * 0.35f, 0.1f, 1.2f);
            smoke.InitialVelocityMin = 0.2f;
            smoke.InitialVelocityMax = 0.6f;
            AddChild(smoke);
            room.Smoke.Add(smoke);
        }

        room.Light = new OmniLight3D { Position = seat + Vector3.Up * 1.4f, LightColor = new Color(1, 0.50f, 0.18f), OmniRange = 9, OmniAttenuation = 1.1f, Visible = false };
        AddChild(room.Light);

        var glow = new SurfaceBuilder();
        for (int i = 0; i < 90; i++)
        {
            // Verstreute glimmende Stücke um den Brandherd, der Goldene Winkel verteilt sie gleichmäßig.
            float angle = i * 2.4f;
            float distance = 0.1f + 0.13f * Mathf.Sqrt(i);
            float size = 0.025f + i % 5 * 0.012f;
            glow.Box(room.Glow, seat + new Vector3(Mathf.Cos(angle) * distance, 0.05f + (distance < 0.8f ? 0.41f : 0), 0.55f + Mathf.Sin(angle) * distance * 0.7f),
                Vector3.Right.Rotated(Vector3.Up, angle), Vector3.Up, new Vector3(size, 0.025f, size * 0.7f));
        }

        room.Embers = glow.Build("Glut");
        AddChild(room.Embers);
    }

    /// <summary>Alles, was sich mit dem Brand einer Einheit ändert.</summary>
    private sealed class Room
    {
        private readonly Dictionary<Color, StandardMaterial3D> _paints = new();

        public Room(FireCell cell) => Cell = cell;

        public FireCell Cell { get; }
        public List<(CpuParticles3D Particles, float From)> Flames { get; } = new();
        public List<CpuParticles3D> Smoke { get; } = new();
        public OmniLight3D Light { get; set; }
        public Node3D Embers { get; set; }
        public Node3D Curtain { get; set; }
        public StandardMaterial3D Fabric { get; } = new() { AlbedoColor = new Color(0.52f, 0.54f, 0.55f), Roughness = 0.8f };
        public StandardMaterial3D Glow { get; } = new() { AlbedoColor = new Color(0.05f, 0.02f, 0.01f), EmissionEnabled = true, Emission = new Color(1, 0.28f, 0.05f) };

        public Material Paint(Color color, float roughness)
        {
            if (!_paints.TryGetValue(color, out StandardMaterial3D material))
                _paints.Add(color, material = new StandardMaterial3D { AlbedoColor = color, Roughness = roughness });
            return material;
        }

        public void Show(float seconds)
        {
            var intensity = (float)Cell.Intensity;
            float burnt = Mathf.Clamp((float)((1 - Cell.Fuel) * 3 + Cell.Smoke * 0.15), 0, 0.93f);
            foreach ((Color color, StandardMaterial3D material) in _paints)
                material.AlbedoColor = color.Lerp(Soot, burnt);
            foreach ((CpuParticles3D flames, float from) in Flames)
            {
                flames.Emitting = Cell.State == FireCellState.Burning && intensity >= from;
                flames.ScaleAmountMin = 0.4f + intensity * 0.5f;
                flames.ScaleAmountMax = 0.7f + intensity * 1.0f;
            }

            foreach (CpuParticles3D smoke in Smoke)
            {
                smoke.Emitting = Cell.Smoke > 0.1 || Cell.Embers > 0;
                smoke.Color = new Color(1, 1, 1, Mathf.Clamp((float)Cell.Smoke * 0.55f, 0.12f, 0.55f));
                smoke.ScaleAmountMax = 1.0f + (float)Cell.Smoke;
            }

            float flicker = 0.85f + 0.15f * Mathf.Sin(seconds * 17 + Cell.Column) * Mathf.Sin(seconds * 7.3f);
            Light.Visible = Cell.State == FireCellState.Burning || Cell.Embers > 0;
            Light.LightEnergy = Cell.State == FireCellState.Burning ? (1 + intensity * 3.5f) * flicker : (float)Cell.Embers * 0.5f;
            if (Curtain != null)
                Curtain.Visible = Cell.HasSmokeCurtain;
            Embers.Visible = Cell.Embers > 0;
            Glow.EmissionEnergyMultiplier = (float)Cell.Embers * (1.6f + 0.6f * Mathf.Sin(seconds * 2.6f + Cell.Column));
        }
    }
}
