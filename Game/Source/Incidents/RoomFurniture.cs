using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>
/// Richtet die Zimmer einer Einheit ein und legt fest, wo die Brandstellen liegen. Maße in Metern ab der Ecke neben der
/// Tür: u entlang der Flurwand vom Treppenhaus weg, v von der Flurwand zum Fenster.
/// </summary>
public sealed class RoomFurniture
{
    private static readonly Color[] Covers = { new(0.22f, 0.30f, 0.38f), new(0.45f, 0.22f, 0.17f), new(0.30f, 0.34f, 0.24f), new(0.48f, 0.42f, 0.33f) };
    private static readonly Color[] Books = { new(0.42f, 0.13f, 0.11f), new(0.14f, 0.24f, 0.36f), new(0.63f, 0.55f, 0.38f), new(0.18f, 0.30f, 0.20f), new(0.70f, 0.69f, 0.65f) };
    private static readonly Color Oak = new(0.42f, 0.28f, 0.17f);
    private static readonly Color Walnut = new(0.27f, 0.17f, 0.10f);
    private static readonly Color Pale = new(0.74f, 0.72f, 0.68f);
    private static readonly Color Iron = new(0.10f, 0.10f, 0.11f);

    private readonly SurfaceBuilder _surfaces;
    private readonly RoomLook _room;
    private readonly float _corner;
    private readonly float _along;
    private readonly float _away;
    private readonly float _width;
    private readonly float _depth;
    private readonly Color _cover;

    /// <param name="corner">Lage der Wand neben der Tür.</param>
    /// <param name="along">+1 oder -1, Richtung vom Treppenhaus weg.</param>
    /// <param name="away">+1 für die Südseite, -1 für die Nordseite.</param>
    public RoomFurniture(SurfaceBuilder surfaces, RoomLook room, float corner, float along, float away, float width, float depth, int variant)
    {
        (_surfaces, _room, _corner, _along, _away, _width, _depth) = (surfaces, room, corner, along, away, width, depth);
        _cover = Covers[variant % Covers.Length];
    }

    private Vector3 At(float u, float v, float height = 0) => new(_corner + _along * u, height, _away * (InteriorPlan.CorridorHalf + v));

    /// <summary>Quader, dessen Lage am Boden angegeben ist.</summary>
    private void Block(Material material, float u, float v, float bottom, float du, float height, float dv) =>
        _surfaces.Box(material, At(u, v, bottom + height / 2), new Vector3(du, height, dv));

    private Material Wood(Color color, int seat) => _room.Paint(color, RoomPattern.Wood, seat, 0.55f);

    private Material Cloth(Color color, int seat) => _room.Paint(color, RoomPattern.Fabric, seat, 0.95f);

    /// <summary>Wohnzimmer: Sofa als Brandherd, Teppich mit Tisch, Schrankwand, Sessel am Vorhang.</summary>
    /// <param name="seat">Platz des Brandherds.</param>
    public void AddLivingRoom(Vector3 seat, float[] windows)
    {
        float u = Mathf.Abs(seat.X - _corner);
        float v = Mathf.Abs(seat.Z) - InteriorPlan.CorridorHalf;
        float sofa = Mathf.Min(2.3f, _width * 0.42f);
        AddSofa(u, v + 0.62f, sofa);
        AddCoffeeTable(u, v - 0.65f, sofa);
        AddShelves(_width - 0.32f, Mathf.Min(1.9f, _depth * 0.35f));
        AddArmchair(Mathf.Min(u + sofa / 2 + 1.0f, _width - 0.75f), v + 0.15f, windows);
        if (_width > 4.5f)
            AddTelevision(u);
        if (_width > 7)
            AddDining(1.55f, _depth - 1.35f);
        AddLampAndPlant(u - sofa / 2 - 0.45f, v + 0.95f);
        AddRadiators(windows);

        _room.AddLight(0, At(u, v, 1.5f));
        _room.AddLight(2, At(_width - 1.1f, 1.9f, 1.4f));
    }

    private void AddSofa(float u, float v, float width)
    {
        Material cover = Cloth(_cover, 0);
        Material cushion = Cloth(_cover.Lightened(0.13f), 0);
        Material pillow = Cloth(new Color(0.68f, 0.50f, 0.22f), 0);
        Block(cover, u, v, 0.10f, width, 0.24f, 0.86f);
        Block(cover, u, v + 0.36f, 0.30f, width, 0.52f, 0.20f);
        foreach (float side in new[] { -1f, 1f })
        {
            Block(cover, u + side * (width / 2 - 0.09f), v, 0.12f, 0.18f, 0.50f, 0.88f);
            Block(Wood(Walnut, 0), u + side * (width / 2 - 0.12f), v - 0.36f, 0, 0.06f, 0.10f, 0.06f);
        }

        int seats = width > 1.9f ? 3 : 2;
        float part = (width - 0.40f) / seats;
        for (int i = 0; i < seats; i++)
        {
            float place = u + (i - (seats - 1) / 2f) * part;
            Block(cushion, place, v - 0.07f, 0.34f, part - 0.03f, 0.14f, 0.62f);
            Vector3 up = new Vector3(0, 1, _away * 0.22f).Normalized();
            _surfaces.Box(cushion, At(place, v + 0.22f, 0.66f), Vector3.Right, up, new Vector3(part - 0.05f, 0.40f, 0.13f));
        }

        Vector3 lean = new Vector3(0.25f, 1, _away * 0.35f).Normalized();
        _surfaces.Box(pillow, At(u - width / 2 + 0.42f, v + 0.05f, 0.62f), new Vector3(lean.Y, -lean.X, 0).Normalized(), lean, new Vector3(0.38f, 0.36f, 0.12f));

        _room.SeatPlaces[0] = At(u, v, 0.45f);
        _room.AddFlames(0, At(u, v + 0.05f, 0.48f), new Vector3(width * 0.28f, 0.08f, 0.30f));
        _room.AddFlames(0, At(u - width * 0.33f, v + 0.12f, 0.55f), new Vector3(width * 0.15f, 0.12f, 0.28f), 0.45f);
        _room.AddFlames(0, At(u + width * 0.33f, v + 0.12f, 0.55f), new Vector3(width * 0.15f, 0.12f, 0.28f), 0.7f);
    }

    private void AddCoffeeTable(float u, float v, float sofa)
    {
        Material wood = Wood(Oak, 1);
        _surfaces.Floor(_room.Paint(_cover.Lerp(new Color(0.62f, 0.52f, 0.38f), 0.6f), RoomPattern.Carpet, 1, 1), At(u, v, 0.045f), sofa + 1.0f, 2.1f);
        _surfaces.Floor(_room.Paint(_cover.Darkened(0.35f), RoomPattern.Fabric, 1, 1), At(u, v, 0.040f), sofa + 1.16f, 2.26f);
        Block(wood, u, v, 0.38f, 1.10f, 0.05f, 0.62f);
        Block(wood, u, v, 0.15f, 0.96f, 0.025f, 0.50f);
        foreach (float x in new[] { -0.48f, 0.48f })
        {
            foreach (float z in new[] { -0.25f, 0.25f })
                Block(wood, u + x, v + z, 0, 0.05f, 0.38f, 0.05f);
        }

        // Zeitschriften, Tasse und Schale
        Block(_room.Paint(Books[4], RoomPattern.Smooth, 1), u - 0.25f, v + 0.05f, 0.43f, 0.22f, 0.015f, 0.30f);
        Block(_room.Paint(Books[0], RoomPattern.Smooth, 1), u - 0.21f, v - 0.02f, 0.445f, 0.21f, 0.012f, 0.29f);
        _surfaces.Lathe(_room.Paint(Pale, RoomPattern.Smooth, 1, 0.3f), At(u + 0.12f, v + 0.12f, 0.43f), Vector3.Up, 10, true, new Vector2(0.028f, 0), new Vector2(0.040f, 0.09f), new Vector2(0.034f, 0.09f), new Vector2(0.0f, 0.02f));
        _surfaces.Lathe(_room.Paint(Covers[1], RoomPattern.Smooth, 1, 0.4f), At(u + 0.32f, v - 0.08f, 0.43f), Vector3.Up, 14, true, new Vector2(0.05f, 0), new Vector2(0.15f, 0.07f), new Vector2(0.14f, 0.07f), new Vector2(0, 0.02f));

        _room.SeatPlaces[1] = At(u, v, 0.35f);
        _room.AddFlames(1, At(u, v, 0.42f), new Vector3(0.45f, 0.05f, 0.25f));
        _room.AddFlames(1, At(u, v, 0.08f), new Vector3(sofa * 0.45f, 0.03f, 0.85f), 0.45f);
    }

    /// <summary>Regalwand mit Büchern, an der Schnittkante abgeschnitten.</summary>
    private void AddShelves(float u, float v)
    {
        Material wood = Wood(Walnut, 2);
        const float length = 2.4f;
        const float height = 1.12f;
        Block(wood, u + 0.15f, v, 0, 0.03f, height, length);
        foreach (float side in new[] { -0.5f, -0.17f, 0.17f, 0.5f })
            Block(wood, u, v + side * (length - 0.04f), 0, 0.34f, height, 0.035f);
        foreach (float board in new[] { 0.06f, 0.42f, 0.78f, 1.10f })
            Block(wood, u, v, board, 0.34f, 0.03f, length);
        for (int row = 0; row < 3; row++)
        {
            float z = -length / 2 + 0.06f;
            for (int i = 0; z < length / 2 - 0.10f; i++)
            {
                // Breite, Höhe und Farbe wechseln, ohne sich sichtbar zu wiederholen.
                int seed = (i * 7 + row * 13 + _room.Cell.Column * 5) % 11;
                float width = 0.028f + seed % 4 * 0.010f;
                if (seed != 3 && Mathf.Abs(Mathf.Abs(z) - length * 0.17f) > 0.05f)
                    Block(_room.Paint(Books[seed % Books.Length], RoomPattern.Smooth, 2, 0.9f), u - 0.03f, v + z, 0.09f + row * 0.36f, 0.22f, 0.20f + seed % 5 * 0.018f, width - 0.004f);
                z += seed == 3 ? 0.14f : width;
            }
        }

        _room.SeatPlaces[2] = At(u, v, 0.7f);
        _room.AddFlames(2, At(u - 0.08f, v - length * 0.22f, 0.65f), new Vector3(0.16f, 0.40f, length * 0.24f));
        _room.AddFlames(2, At(u - 0.08f, v + length * 0.25f, 0.65f), new Vector3(0.16f, 0.40f, length * 0.24f), 0.5f);
    }

    private void AddArmchair(float u, float v, float[] windows)
    {
        Material cover = Cloth(_cover.Lerp(new Color(0.55f, 0.50f, 0.42f), 0.5f), 3);
        Vector3 right = new Vector3(_along * 0.80f, 0, _away * -0.60f).Normalized();
        if (right.X < 0)
            right = -right;
        Vector3 back = right.Cross(Vector3.Up) * -_away;
        if (back.Z * _away < 0)
            back = -back;
        Vector3 middle = At(u, v);
        void Part(float x, float y, float z, Vector3 size) => _surfaces.Box(cover, middle + right * x + Vector3.Up * y + back * z, right, Vector3.Up, size);
        Part(0, 0.27f, 0, new Vector3(0.62f, 0.26f, 0.66f));
        Part(0, 0.62f, 0.32f, new Vector3(0.80f, 0.62f, 0.16f));
        Part(-0.36f, 0.35f, 0, new Vector3(0.13f, 0.48f, 0.72f));
        Part(0.36f, 0.35f, 0, new Vector3(0.13f, 0.48f, 0.72f));

        // Vorhänge neben den Fenstern, wie die Wände auf Schnitthöhe
        Material curtain = Cloth(new Color(0.62f, 0.55f, 0.44f), 3);
        foreach (float window in windows)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                for (int fold = 0; fold < 5; fold++)
                {
                    float x = window + side * (0.72f + fold * 0.075f);
                    _surfaces.Box(curtain, new Vector3(x, 0.60f, At(0, _depth - (fold % 2 == 0 ? 0.20f : 0.26f)).Z), new Vector3(0.085f, 1.12f, 0.05f));
                }
            }
        }

        _room.SeatPlaces[3] = At(u, v, 0.5f);
        _room.AddFlames(3, At(u, v, 0.50f), new Vector3(0.28f, 0.12f, 0.28f));
        foreach (float window in windows)
        {
            _room.AddFlames(3, new Vector3(window - 0.85f, 0.7f, At(0, _depth - 0.25f).Z), new Vector3(0.16f, 0.45f, 0.05f), 0.35f);
            _room.AddFlames(3, new Vector3(window + 0.85f, 0.7f, At(0, _depth - 0.25f).Z), new Vector3(0.16f, 0.45f, 0.05f), 0.5f);
        }
    }

    private void AddTelevision(float u)
    {
        Material white = _room.Paint(Pale, RoomPattern.Smooth, -1, 0.5f);
        Material black = _room.Paint(Iron, RoomPattern.Smooth, -1, 0.25f);
        Block(white, u, 0.34f, 0.08f, 1.8f, 0.36f, 0.40f);
        Block(Wood(Oak, 2), u, 0.34f, 0.44f, 1.84f, 0.03f, 0.44f);
        foreach (float x in new[] { -0.3f, 0.3f })
            Block(black, u + x, 0.545f, 0.10f, 0.012f, 0.32f, 0.01f);
        Block(black, u, 0.34f, 0.47f, 0.42f, 0.02f, 0.22f);
        Block(black, u, 0.32f, 0.52f, 1.25f, 0.60f, 0.045f);
        Block(black, u + 0.72f, 0.36f, 0.47f, 0.16f, 0.30f, 0.20f);
        Block(black, u - 0.72f, 0.36f, 0.47f, 0.16f, 0.30f, 0.20f);
    }

    private void AddDining(float u, float v)
    {
        Material wood = Wood(Oak, -1);
        Block(wood, u, v, 0.71f, 1.5f, 0.045f, 0.85f);
        foreach (float x in new[] { -0.68f, 0.68f })
        {
            foreach (float z in new[] { -0.36f, 0.36f })
                Block(wood, u + x, v + z, 0, 0.07f, 0.71f, 0.07f);
        }

        foreach (float x in new[] { -0.38f, 0.38f })
        {
            AddChair(u + x, v - 0.62f, -1);
            AddChair(u + x, v + 0.62f, 1);
        }

        _surfaces.Lathe(_room.Paint(Covers[0], RoomPattern.Smooth, -1, 0.25f), At(u, v, 0.755f), Vector3.Up, 12, true,
            new Vector2(0.05f, 0), new Vector2(0.09f, 0.10f), new Vector2(0.04f, 0.20f), new Vector2(0.055f, 0.24f));
    }

    private void AddChair(float u, float v, float back)
    {
        Material wood = Wood(Walnut, -1);
        Block(wood, u, v, 0.43f, 0.42f, 0.035f, 0.42f);
        foreach (float x in new[] { -0.18f, 0.18f })
        {
            Block(wood, u + x, v - back * 0.18f, 0, 0.035f, 0.43f, 0.035f);
            Block(wood, u + x, v + back * 0.18f, 0, 0.035f, 0.92f, 0.035f);
        }

        Block(wood, u, v + back * 0.18f, 0.74f, 0.34f, 0.12f, 0.02f);
        Block(wood, u, v + back * 0.18f, 0.58f, 0.34f, 0.06f, 0.02f);
    }

    private void AddLampAndPlant(float u, float v)
    {
        Material iron = _room.Paint(Iron, RoomPattern.Smooth, -1, 0.4f);
        _surfaces.Lathe(iron, At(u, v), Vector3.Up, 12, false, new Vector2(0.15f, 0.03f), new Vector2(0.15f, 0.05f), new Vector2(0.015f, 0.06f), new Vector2(0.015f, 1.45f));
        _surfaces.Lathe(Cloth(new Color(0.82f, 0.76f, 0.62f), 0), At(u, v, 1.30f), Vector3.Up, 16, false, new Vector2(0.23f, 0), new Vector2(0.15f, 0.30f));

        float pot = Mathf.Max(0.35f, u - 1.1f);
        _surfaces.Lathe(_room.Paint(new Color(0.55f, 0.29f, 0.19f), RoomPattern.Smooth, -1, 0.7f), At(pot, _depth - 0.42f), Vector3.Up, 14, false,
            new Vector2(0.12f, 0.03f), new Vector2(0.18f, 0.32f), new Vector2(0.15f, 0.32f), new Vector2(0, 0.29f));
        Material leaf = _room.Paint(new Color(0.16f, 0.30f, 0.11f), RoomPattern.Fabric, 3, 0.7f);
        for (int i = 0; i < 14; i++)
        {
            float angle = i * 2.4f;
            Vector3 up = new Vector3(Mathf.Cos(angle) * 0.7f, 1.1f - i % 3 * 0.25f, Mathf.Sin(angle) * 0.7f).Normalized();
            _surfaces.Box(leaf, At(pot, _depth - 0.42f, 0.34f) + up * 0.32f, up.Cross(Vector3.Up).Normalized(), up, new Vector3(0.10f, 0.58f, 0.008f));
        }
    }

    private void AddRadiators(float[] windows)
    {
        Material white = _room.Paint(new Color(0.84f, 0.84f, 0.82f), RoomPattern.Smooth, -1, 0.35f);
        foreach (float window in windows)
        {
            for (int i = 0; i < 9; i++)
                _surfaces.Box(white, new Vector3(window + (i - 4) * 0.11f, 0.42f, At(0, _depth - 0.24f).Z), new Vector3(0.085f, 0.56f, 0.10f));
        }
    }

    /// <summary>Schlafzimmer oder Küche und daneben ein Bad hinter einer eigenen Wand.</summary>
    public void AddBackRooms(bool isBedroom, float bathWidth)
    {
        float main = _width - bathWidth;
        if (isBedroom)
            AddBedroom(main);
        else
            AddKitchen(main);
        if (bathWidth > 0)
            AddBathroom(main, bathWidth);
        _room.AddLight(4, At(main * 0.5f, _depth * 0.6f, 1.4f));
    }

    private void AddBedroom(float width)
    {
        Material wood = Wood(Oak, 4);
        Material sheet = Cloth(new Color(0.80f, 0.79f, 0.76f), 4);
        Material blanket = Cloth(_cover.Lightened(0.25f), 4);
        float u = width * 0.58f;
        float v = _depth - 1.20f;
        Block(wood, u, v, 0.08f, 1.86f, 0.24f, 2.08f);
        Block(sheet, u, v, 0.30f, 1.76f, 0.20f, 1.98f);
        Block(blanket, u, v - 0.38f, 0.42f, 1.84f, 0.13f, 1.28f);
        foreach (float side in new[] { -0.44f, 0.44f })
            Block(sheet, u + side, v + 0.70f, 0.48f, 0.70f, 0.13f, 0.42f);
        Block(wood, u, v + 1.06f, 0, 1.94f, 0.98f, 0.07f);
        foreach (float side in new[] { -1.22f, 1.22f })
        {
            Block(wood, u + side, v + 0.78f, 0, 0.42f, 0.44f, 0.40f);
            _surfaces.Lathe(Cloth(new Color(0.82f, 0.74f, 0.58f), 4), At(u + side, v + 0.78f, 0.56f), Vector3.Up, 12, false, new Vector2(0.12f, 0), new Vector2(0.07f, 0.18f));
        }

        _surfaces.Floor(_room.Paint(_cover.Darkened(0.1f), RoomPattern.Carpet, 4, 1), At(u, v - 1.45f, 0.045f), 2.0f, 0.9f);
        Block(wood, width - 0.34f, 1.25f, 0, 0.58f, 1.12f, 2.0f);
        foreach (float side in new[] { -0.5f, 0, 0.5f })
            Block(_room.Paint(Iron, RoomPattern.Smooth, -1, 0.4f), width - 0.64f, 1.25f + side, 0.55f, 0.02f, 0.22f, 0.02f);

        _room.SeatPlaces[4] = At(u, v, 0.5f);
        _room.AddFlames(4, At(u, v - 0.2f, 0.52f), new Vector3(0.75f, 0.06f, 0.80f));
        _room.AddFlames(4, At(width - 0.34f, 1.25f, 0.9f), new Vector3(0.25f, 0.25f, 0.85f), 0.5f);
    }

    private void AddKitchen(float width)
    {
        Material front = _room.Paint(new Color(0.80f, 0.79f, 0.75f), RoomPattern.Smooth, 4, 0.4f);
        Material top = Wood(Walnut, 4);
        Material iron = _room.Paint(Iron, RoomPattern.Smooth, -1, 0.3f);
        float run = Mathf.Min(3.6f, width - 0.4f);
        float u = width - run / 2 - 0.1f;
        float v = _depth - 0.42f;
        Block(iron, u, v + 0.03f, 0, run, 0.10f, 0.52f);
        int units = Mathf.Max(2, Mathf.RoundToInt(run / 0.6f));
        for (int i = 0; i < units; i++)
        {
            float place = u + ((i + 0.5f) / units - 0.5f) * run;
            Block(front, place, v, 0.10f, run / units - 0.012f, 0.76f, 0.58f);
            Block(iron, place, v - 0.305f, 0.76f, 0.16f, 0.015f, 0.02f);
        }

        Block(top, u, v - 0.01f, 0.86f, run + 0.03f, 0.04f, 0.62f);
        Block(iron, u + run * 0.25f, v, 0.90f, 0.58f, 0.008f, 0.50f);
        foreach (float x in new[] { -0.14f, 0.14f })
        {
            foreach (float z in new[] { -0.12f, 0.12f })
                _surfaces.Lathe(_room.Paint(new Color(0.24f, 0.24f, 0.25f), RoomPattern.Smooth, -1, 0.3f), At(u + run * 0.25f + x, v + z, 0.908f), Vector3.Up, 14, false, new Vector2(0.085f, 0), new Vector2(0.085f, 0.006f), new Vector2(0, 0.006f));
        }

        // Topf, Spüle mit Hahn
        _surfaces.Lathe(CityMaterials.Metal, At(u + run * 0.25f - 0.14f, v + 0.12f, 0.915f), Vector3.Up, 16, false, new Vector2(0.10f, 0), new Vector2(0.10f, 0.13f), new Vector2(0.09f, 0.13f), new Vector2(0.09f, 0.02f), new Vector2(0, 0.02f));
        Block(CityMaterials.Metal, u - run * 0.22f, v, 0.90f, 0.62f, 0.008f, 0.44f);
        Block(iron, u - run * 0.22f - 0.08f, v, 0.905f, 0.36f, 0.006f, 0.34f);
        _surfaces.Lathe(CityMaterials.Metal, At(u - run * 0.22f, v + 0.20f, 0.90f), Vector3.Up, 8, false, new Vector2(0.015f, 0), new Vector2(0.015f, 0.24f));
        Block(front, u - run / 2 - 0.34f, v, 0, 0.60f, 1.12f, 0.62f);

        AddTableForTwo(Mathf.Max(1.3f, width * 0.40f), _depth * 0.42f);
        _room.SeatPlaces[4] = At(u, v, 0.8f);
        _room.AddFlames(4, At(u + run * 0.2f, v, 0.88f), new Vector3(run * 0.28f, 0.08f, 0.24f));
        _room.AddFlames(4, At(u - run * 0.3f, v, 0.80f), new Vector3(run * 0.20f, 0.10f, 0.24f), 0.5f);
    }

    private void AddTableForTwo(float u, float v)
    {
        Material wood = Wood(Oak, 4);
        Block(wood, u, v, 0.71f, 1.0f, 0.04f, 0.75f);
        foreach (float x in new[] { -0.44f, 0.44f })
        {
            foreach (float z in new[] { -0.32f, 0.32f })
                Block(wood, u + x, v + z, 0, 0.06f, 0.71f, 0.06f);
        }

        AddChair(u, v - 0.55f, -1);
        AddChair(u, v + 0.55f, 1);
        _room.AddFlames(4, At(u, v, 0.72f), new Vector3(0.4f, 0.05f, 0.3f), 0.8f);
    }

    private void AddBathroom(float from, float width)
    {
        Material ceramic = _room.Paint(new Color(0.88f, 0.89f, 0.89f), RoomPattern.Smooth, -1, 0.15f);
        float u = from + width / 2;
        float tub = _depth - 0.50f;
        float length = Mathf.Min(1.7f, width - 0.25f);
        Block(ceramic, u, tub, 0, length, 0.12f, 0.75f);
        foreach (float side in new[] { -1f, 1f })
        {
            Block(ceramic, u + side * (length / 2 - 0.05f), tub, 0.10f, 0.10f, 0.46f, 0.75f);
            Block(ceramic, u, tub + side * 0.335f, 0.10f, length, 0.46f, 0.08f);
        }

        // WC mit Spülkasten und Waschbecken an der Flurwand
        _surfaces.Lathe(ceramic, At(u + width * 0.22f, 0.62f), Vector3.Up, 16, true, new Vector2(0.13f, 0.02f), new Vector2(0.12f, 0.18f), new Vector2(0.20f, 0.38f), new Vector2(0.20f, 0.42f), new Vector2(0.0f, 0.43f));
        Block(ceramic, u + width * 0.22f, 0.25f, 0.40f, 0.40f, 0.40f, 0.18f);
        _surfaces.Lathe(ceramic, At(u - width * 0.22f, 0.42f), Vector3.Up, 16, true, new Vector2(0.07f, 0.02f), new Vector2(0.06f, 0.62f), new Vector2(0.24f, 0.82f), new Vector2(0.21f, 0.82f), new Vector2(0, 0.72f));
        _surfaces.Floor(Cloth(new Color(0.40f, 0.52f, 0.55f), -1), At(u, tub - 0.75f, 0.05f), 0.8f, 0.5f);
    }

    /// <summary>Garderobe und Schuhe im Flur neben der Tür.</summary>
    public void AddHallway(float door)
    {
        float u = Mathf.Abs(door - _corner) + 1.35f;
        Block(Wood(Oak, -1), u, -0.24f, 0, 0.9f, 0.46f, 0.28f);
        for (int i = 0; i < 3; i++)
        {
            foreach (float side in new[] { -0.05f, 0.05f })
                Block(_room.Paint(Books[i], RoomPattern.Smooth, -1, 0.8f), u - 0.28f + i * 0.27f + side, -0.24f, 0.46f, 0.085f, 0.075f, 0.23f);
        }

        _surfaces.Floor(_room.Paint(new Color(0.30f, 0.27f, 0.23f), RoomPattern.Fabric, -1, 1), new Vector3(door, 0.04f, _away * (InteriorPlan.CorridorHalf - 0.45f)), 0.75f, 0.45f);
    }

    /// <summary>Offene Zimmertür, an der Schnittkante abgeschnitten.</summary>
    public void AddDoor(float door)
    {
        Material leaf = Wood(new Color(0.60f, 0.52f, 0.42f), -1);
        float hinge = Mathf.Abs(door - _corner) - InteriorPlan.DoorWidth / 2 + 0.03f;
        Block(leaf, hinge, 0.52f, 0.02f, 0.045f, 1.13f, 0.94f);
        Block(CityMaterials.Metal, hinge + 0.05f, 0.90f, 1.02f, 0.05f, 0.025f, 0.12f);
        foreach (float side in new[] { -1f, 1f })
            Block(leaf, Mathf.Abs(door - _corner) + side * InteriorPlan.DoorWidth / 2, 0, 0, 0.07f, 1.17f, 0.24f);
    }
}
