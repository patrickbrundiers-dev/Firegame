using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World.Homes;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Baut die Möbel eines Zimmers nach dem Wohnungsplan und legt fest, wo die Brandstellen brennen.</summary>
public sealed class HomeFurniture
{
    private const float Wall = 0.08f;

    private static readonly Color Iron = new(0.10f, 0.10f, 0.11f);
    private static readonly Color Paper = new(0.82f, 0.80f, 0.74f);
    private static readonly Color Linen = new(0.80f, 0.79f, 0.76f);
    private static readonly Color Leaf = new(0.16f, 0.30f, 0.11f);
    private static readonly Color[] Bright = { new(0.75f, 0.18f, 0.14f), new(0.16f, 0.36f, 0.66f), new(0.88f, 0.68f, 0.14f), new(0.22f, 0.52f, 0.26f), new(0.72f, 0.36f, 0.62f) };
    private static readonly Color[] Books = { new(0.42f, 0.13f, 0.11f), new(0.14f, 0.24f, 0.36f), new(0.63f, 0.55f, 0.38f), new(0.18f, 0.30f, 0.20f), new(0.70f, 0.69f, 0.65f) };

    private readonly SurfaceBuilder _surfaces;
    private readonly RoomLook _look;
    private readonly HomePlan _plan;
    private readonly float _corner;
    private readonly float _along;
    private readonly float _away;
    private readonly float _depth;
    private readonly Dictionary<int, int> _burning = new();

    // Aktuelles Möbelstück
    private HomePiece _piece;
    private Vector3 _origin;
    private Vector3 _right;
    private Vector3 _back;
    private float _w;
    private float _d;

    /// <param name="corner">Lage der Wand neben der Wohnungstür.</param>
    /// <param name="along">+1 oder -1, Richtung vom Treppenhaus weg.</param>
    /// <param name="away">+1 für die Südseite, -1 für die Nordseite.</param>
    /// <param name="depth">Abstand von der Flurwand zum Fenster.</param>
    public HomeFurniture(SurfaceBuilder surfaces, RoomLook look, HomePlan plan, float corner, float along, float away, float depth) =>
        (_surfaces, _look, _plan, _corner, _along, _away, _depth) = (surfaces, look, plan, corner, along, away, depth);

    public static Color ToColor(HomeColor color) => Color.FromHsv((float)color.Hue, (float)color.Saturation, (float)color.Value);

    private Color Main => ToColor(_piece.Color);

    private Vector3 At(double u, double v, double height = 0) => new(_corner + _along * (float)u, (float)height, _away * (InteriorPlan.CorridorHalf + (float)v));

    public void Furnish(HomeRoom room)
    {
        foreach (HomePiece piece in room.Pieces)
        {
            _piece = piece;
            _origin = At(room.From + piece.U, piece.V);
            _back = piece.Back switch { 0 => new Vector3(0, 0, _away), 1 => new Vector3(_along, 0, 0), 2 => new Vector3(0, 0, -_away), _ => new Vector3(-_along, 0, 0) };
            _right = Vector3.Up.Cross(_back);
            (_w, _d) = ((float)piece.Width, (float)piece.Depth);
            Build();
            if (piece.Seat >= 0)
                Burn();
        }
    }

    private void Burn()
    {
        bool isFirst = !_burning.TryGetValue(_piece.Seat, out int order);
        _burning[_piece.Seat] = order + 1;
        float top = HeightOf(_piece.Kind);
        if (isFirst || (order == 1 && _piece.Kind == HomePieceKind.CoffeeTable))
            _look.SeatPlaces[_piece.Seat] = _origin + Vector3.Up * Mathf.Min(0.7f, top);
        // Weitere Möbel derselben Brandstelle brennen erst, wenn sie stärker wird.
        float from = _piece.IsFlat ? 0.45f : Mathf.Min(0.75f, order * 0.3f);
        var half = new Vector3((float)_piece.HalfU, 0, (float)_piece.HalfV);
        _look.AddFlames(_piece.Seat, _origin + Vector3.Up * top, new Vector3(half.X * 0.75f, top > 0.8f ? 0.3f : 0.07f, half.Z * 0.75f), from);
    }

    private static float HeightOf(HomePieceKind kind) => kind switch
    {
        HomePieceKind.Rug => 0.08f,
        HomePieceKind.CoffeeTable => 0.42f,
        HomePieceKind.Shelves or HomePieceKind.Wardrobe => 0.85f,
        HomePieceKind.KitchenRun or HomePieceKind.BunkBed => 0.90f,
        HomePieceKind.Desk or HomePieceKind.DiningTable or HomePieceKind.RoundTable => 0.75f,
        _ => 0.50f
    };

    private void Build()
    {
        switch (_piece.Kind)
        {
            case HomePieceKind.Rug: AddRug(); break;
            case HomePieceKind.Sofa: AddSofa(isCorner: false); break;
            case HomePieceKind.CornerSofa: AddSofa(isCorner: true); break;
            case HomePieceKind.CoffeeTable: AddCoffeeTable(); break;
            case HomePieceKind.Shelves: AddShelves(); break;
            case HomePieceKind.Armchair: AddArmchair(); break;
            case HomePieceKind.Television: AddTelevision(); break;
            case HomePieceKind.DiningTable: AddDiningTable(); break;
            case HomePieceKind.RoundTable: AddRoundTable(); break;
            case HomePieceKind.FloorLamp: AddFloorLamp(); break;
            case HomePieceKind.Plant: AddPlant(); break;
            case HomePieceKind.Sideboard: AddSideboard(); break;
            case HomePieceKind.Piano: AddPiano(); break;
            case HomePieceKind.Aquarium: AddAquarium(); break;
            case HomePieceKind.Desk: AddDesk(); break;
            case HomePieceKind.DoubleBed: AddBed(2); break;
            case HomePieceKind.SingleBed: AddBed(1); break;
            case HomePieceKind.BunkBed: AddBunkBed(); break;
            case HomePieceKind.Nightstand: AddNightstand(); break;
            case HomePieceKind.Wardrobe: AddWardrobe(); break;
            case HomePieceKind.KitchenRun: AddKitchenRun(); break;
            case HomePieceKind.Fridge: AddFridge(); break;
            case HomePieceKind.Tub: AddTub(); break;
            case HomePieceKind.Shower: AddShower(); break;
            case HomePieceKind.Toilet: AddToilet(); break;
            case HomePieceKind.Basin: AddBasin(); break;
            case HomePieceKind.WashingMachine: AddWashingMachine(); break;
            case HomePieceKind.LaundryRack: AddLaundryRack(); break;
            case HomePieceKind.Boxes: AddBoxes(); break;
            case HomePieceKind.Toys: AddToys(); break;
            case HomePieceKind.Guitar: AddGuitar(); break;
            case HomePieceKind.Bicycle: AddBicycle(); break;
            case HomePieceKind.PetBasket: AddPetBasket(); break;
            case HomePieceKind.CatTree: AddCatTree(); break;
            case HomePieceKind.Trainer: AddTrainer(); break;
        }
    }

    /// <summary>Punkt am Möbelstück: x nach rechts, z nach hinten, gemessen ab seiner Mitte.</summary>
    private Vector3 P(float x, float height, float z) => _origin + _right * x + Vector3.Up * height + _back * z;

    /// <summary>Quader, dessen Unterkante angegeben ist.</summary>
    private void Box(Material material, float x, float z, float bottom, float width, float height, float depth) =>
        _surfaces.Box(material, P(x, bottom + height / 2, z), _right, Vector3.Up, new Vector3(width, height, depth));

    /// <summary>Geneigter Quader um seine Mitte.</summary>
    private void Lean(Material material, Vector3 middle, float side, float back, Vector3 size)
    {
        Vector3 up = (Vector3.Up + _right * side + _back * back).Normalized();
        Vector3 right = (_right - up * _right.Dot(up)).Normalized();
        _surfaces.Box(material, middle, right, up, size);
    }

    private void Turned(Material material, Vector3 foot, int sides, params Vector2[] profile) => _surfaces.Lathe(material, foot, Vector3.Up, sides, true, profile);

    private Material Wood(Color? color = null) => _look.Paint(color ?? Main, RoomPattern.Wood, _piece.Seat, 0.55f);

    private Material Cloth(Color color) => _look.Paint(color, RoomPattern.Fabric, _piece.Seat, 0.95f);

    private Material Smooth(Color color, float roughness = 0.45f) => _look.Paint(color, RoomPattern.Smooth, _piece.Seat, roughness);

    private Material Fixed(Color color, float roughness = 0.35f) => _look.Paint(color, RoomPattern.Smooth, -1, roughness);

    private void Legs(Material material, float width, float depth, float height, float thick)
    {
        foreach (float x in new[] { -1f, 1f })
        {
            foreach (float z in new[] { -1f, 1f })
                Box(material, x * (width / 2 - thick), z * (depth / 2 - thick), 0, thick, height, thick);
        }
    }

    private void AddRug()
    {
        Color second = Main.Lerp(new Color(0.72f, 0.66f, 0.54f), 0.55f);
        RoomPattern pattern = _piece.Variant % 2 == 0 ? RoomPattern.Carpet : RoomPattern.Fabric;
        Material rug = _look.Paint(second, pattern, _piece.Seat, 1);
        if (_piece.Variant == 3)
        {
            _surfaces.Lathe(rug, _origin + Vector3.Up * 0.03f, Vector3.Up, 28, true, new Vector2(_d / 2, 0), new Vector2(_d / 2, 0.018f), new Vector2(0, 0.018f));
            return;
        }

        (float x, float z) = ((float)_piece.HalfU * 2, (float)_piece.HalfV * 2);
        _surfaces.Floor(Cloth(Main.Darkened(0.3f)), _origin + Vector3.Up * 0.040f, x, z);
        _surfaces.Floor(rug, _origin + Vector3.Up * 0.046f, x - 0.16f, z - 0.16f);
    }

    private void AddSofa(bool isCorner)
    {
        Material cover = Cloth(Main);
        Material cushion = Cloth(Main.Lightened(0.12f));
        Box(cover, 0, 0, 0.10f, _w, 0.24f, _d - 0.04f);
        Box(cover, 0, _d / 2 - 0.12f, 0.30f, _w, 0.50f, 0.20f);
        bool slim = _piece.Variant % 2 == 1;
        float arm = slim ? 0.10f : 0.18f;
        foreach (float side in new[] { -1f, 1f })
        {
            Box(cover, side * (_w / 2 - arm / 2), 0, 0.12f, arm, slim ? 0.42f : 0.50f, _d - 0.02f);
            Box(Wood(ToColor(_plan.Wood)), side * (_w / 2 - 0.12f), -_d / 2 + 0.08f, 0, 0.05f, 0.10f, 0.05f);
        }

        int seats = _w > 1.9f ? 3 : 2;
        float part = (_w - arm * 2 - 0.04f) / seats;
        for (int i = 0; i < seats; i++)
        {
            float x = (i - (seats - 1) / 2f) * part;
            Box(cushion, x, -0.08f, 0.34f, part - 0.03f, 0.14f, 0.62f);
            Lean(cushion, P(x, 0.66f, 0.21f), 0, 0.22f, new Vector3(part - 0.05f, 0.40f, 0.13f));
        }

        if (isCorner)
        {
            // Das lange Teil liegt innerhalb der Tiefe des Sofas auf einem Hocker davor.
            float side = _piece.Variant < 3 ? -1 : 1;
            Box(cover, side * (_w / 2 - part / 2 - arm), -_d / 2 + 0.16f, 0.12f, part, 0.34f, 0.30f);
        }

        for (int i = 0; i <= _piece.Variant % 3; i++)
            Lean(Cloth(Bright[(_piece.Variant + i) % Bright.Length].Lerp(Main, 0.35f)), P((i - 0.8f) * _w * 0.28f, 0.62f, 0.05f), 0.25f - i * 0.2f, 0.35f, new Vector3(0.38f, 0.36f, 0.12f));
        if (_piece.Variant == 4)
            Box(Cloth(Linen), _w * 0.22f, -0.05f, 0.485f, 0.55f, 0.025f, 0.66f);
    }

    private void AddCoffeeTable()
    {
        if (_piece.Variant == 2)
        {
            Turned(Wood(), P(0, 0, 0), 20, new Vector2(0.16f, 0), new Vector2(0.05f, 0.05f), new Vector2(0.05f, 0.36f), new Vector2(_d / 2, 0.38f), new Vector2(_d / 2, 0.42f), new Vector2(0, 0.42f));
        }
        else
        {
            Box(Wood(), 0, 0, 0.37f, _w, 0.05f, _d);
            if (_piece.Variant == 1)
                Box(Wood(), 0, 0, 0.14f, _w - 0.12f, 0.025f, _d - 0.10f);
            Legs(Wood(), _w, _d, 0.37f, 0.05f);
        }

        Box(Smooth(Books[4]), -_d * 0.25f, 0.04f, 0.42f, 0.20f, 0.015f, 0.27f);
        Box(Smooth(Books[_piece.Variant]), -_d * 0.20f, -0.03f, 0.435f, 0.19f, 0.012f, 0.26f);
        AddCup(_d * 0.22f, 0.10f, 0.42f);
        Turned(Smooth(Bright[(_piece.Variant + 2) % 5], 0.4f), P(_d * 0.24f, 0.42f, -0.10f), 12, new Vector2(0.05f, 0), new Vector2(0.11f, 0.06f), new Vector2(0.10f, 0.06f), new Vector2(0, 0.02f));
    }

    private void AddCup(float x, float z, float height) =>
        Turned(Smooth(Paper, 0.3f), P(x, height, z), 10, new Vector2(0.028f, 0), new Vector2(0.040f, 0.09f), new Vector2(0.034f, 0.09f), new Vector2(0, 0.02f));

    /// <summary>Regal mit Büchern, Kisten und Lücken, an der Schnittkante abgeschnitten.</summary>
    private void AddShelves()
    {
        const float height = 1.12f;
        Material wood = Wood();
        bool isClosedBelow = _piece.Variant % 3 == 0;
        Box(wood, 0, _d / 2 - 0.02f, 0, _w, height, 0.03f);
        int columns = Mathf.Max(1, Mathf.RoundToInt(_w / 0.75f));
        float part = (_w - 0.04f) / columns;
        for (int i = 0; i <= columns; i++)
            Box(wood, -_w / 2 + 0.02f + i * part, 0, 0, 0.035f, height, _d);
        foreach (float board in new[] { 0.06f, 0.42f, 0.78f, 1.10f })
            Box(wood, 0, 0, board, _w, 0.03f, _d);
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                float start = -_w / 2 + 0.05f + column * part;
                float bottom = 0.09f + row * 0.36f;
                int seed = _piece.Variant * 5 + row * 7 + column * 11;
                if (row == 0 && isClosedBelow)
                    Box(wood, start + part / 2 - 0.03f, -_d / 2 + 0.01f, 0.09f, part - 0.05f, 0.33f, 0.02f);
                else if (seed % 4 == 0)
                    Box(Smooth(Bright[seed % 5].Lerp(Main, 0.3f), 0.8f), start + part / 2 - 0.03f, 0, bottom, Mathf.Min(0.36f, part - 0.1f), 0.24f, 0.26f);
                else
                    AddBooks(start, start + part - 0.07f, bottom, seed);
            }
        }
    }

    private void AddBooks(float from, float to, float bottom, int seed)
    {
        float x = from;
        for (int i = 0; x < to - 0.04f; i++)
        {
            int next = (i * 7 + seed * 3) % 11;
            float width = 0.028f + next % 4 * 0.010f;
            if (next != 3)
                Box(_look.Paint(Books[next % Books.Length], RoomPattern.Smooth, _piece.Seat, 0.9f), x + width / 2, -0.02f, bottom, width - 0.004f, 0.20f + next % 5 * 0.018f, 0.22f);
            x += next == 3 ? 0.13f : width;
        }
    }

    private void AddArmchair()
    {
        Material cover = Cloth(Main);
        bool isWooden = _piece.Variant % 3 == 2;
        float w = _w - 0.04f;
        Box(cover, 0, -0.04f, isWooden ? 0.30f : 0.12f, w - 0.22f, isWooden ? 0.12f : 0.30f, _d - 0.16f);
        Lean(cover, P(0, 0.64f, _d / 2 - 0.14f), 0, 0.15f, new Vector3(w - 0.18f, 0.60f, 0.14f));
        foreach (float side in new[] { -1f, 1f })
        {
            if (isWooden)
            {
                Material wood = Wood(ToColor(_plan.Wood));
                Box(wood, side * (w / 2 - 0.03f), -0.03f, 0.52f, 0.06f, 0.035f, _d - 0.12f);
                Box(wood, side * (w / 2 - 0.03f), -_d / 2 + 0.10f, 0, 0.05f, 0.52f, 0.05f);
                Box(wood, side * (w / 2 - 0.03f), _d / 2 - 0.14f, 0, 0.05f, 0.70f, 0.05f);
            }
            else
            {
                Box(cover, side * (w / 2 - 0.07f), 0, 0.10f, 0.14f, 0.46f, _d - 0.06f);
            }
        }
    }

    private void AddTelevision()
    {
        Material black = Fixed(Iron, 0.25f);
        Box(Wood(), 0, 0, 0.08f, _w, 0.36f, _d - 0.04f);
        Box(Wood(Main.Darkened(0.25f)), 0, 0, 0.44f, _w + 0.02f, 0.03f, _d);
        for (int i = 0; i < 2; i++)
            Box(black, (i - 0.5f) * _w * 0.5f, -_d / 2 + 0.015f, 0.25f, 0.16f, 0.015f, 0.012f);
        float screen = Mathf.Min(_w * 0.78f, 1.25f);
        Box(black, 0, 0.05f, 0.47f, 0.40f, 0.02f, 0.22f);
        Box(black, 0, 0.07f, 0.52f, screen, screen * 0.54f, 0.045f);
        if (_piece.Variant % 2 == 0)
        {
            foreach (float side in new[] { -1f, 1f })
                Box(black, side * (_w / 2 - 0.10f), 0.03f, 0.47f, 0.14f, 0.28f, 0.18f);
        }
        else
        {
            Box(black, -_w / 2 + 0.22f, 0, 0.47f, 0.30f, 0.06f, 0.20f);
        }
    }

    private void AddDiningTable()
    {
        float w = _w - (_d >= 2 ? 0.9f : 0.5f);
        const float d = 0.80f;
        Box(Wood(), 0, 0, 0.71f, w, 0.045f, d);
        Legs(Wood(), w, d, 0.71f, 0.07f);
        int perSide = _piece.Variant >= 4 && w > 1.1f ? 2 : 1;
        for (int i = 0; i < perSide; i++)
        {
            float x = perSide == 1 ? 0 : (i - 0.5f) * w * 0.5f;
            AddChair(x, d / 2 + 0.14f, 0, 1);
            AddChair(x + (i == 0 ? 0.08f : 0), -d / 2 - 0.14f, 0, -1);
        }

        if (_piece.Variant is 3 or 6 && _d >= 2)
            AddChair(w / 2 + 0.14f, 0, 1, 0);
        SetTable(0.755f);
    }

    private void AddRoundTable()
    {
        float radius = (Mathf.Min(_w, _d) - 0.9f) / 2 + 0.05f;
        radius = Mathf.Max(0.40f, radius);
        Turned(Wood(), P(0, 0, 0), 24, new Vector2(0.24f, 0), new Vector2(0.06f, 0.06f), new Vector2(0.05f, 0.68f), new Vector2(radius, 0.71f), new Vector2(radius, 0.75f), new Vector2(0, 0.75f));
        int chairs = Mathf.Clamp(_piece.Variant, 2, 4);
        for (int i = 0; i < chairs; i++)
        {
            (float x, float z) = (i % 4) switch { 0 => (0f, 1f), 1 => (0f, -1f), 2 => (1f, 0f), _ => (-1f, 0f) };
            AddChair(x * (radius + 0.10f), z * (radius + 0.10f), x, z);
        }

        SetTable(0.755f);
    }

    private void SetTable(float height)
    {
        switch (_piece.Variant % 3)
        {
            case 0:
                Turned(Smooth(Bright[_piece.Variant % 5], 0.25f), P(0, height, 0), 12, new Vector2(0.05f, 0), new Vector2(0.08f, 0.10f), new Vector2(0.03f, 0.20f), new Vector2(0.045f, 0.24f));
                break;
            case 1:
                Turned(Smooth(Paper, 0.3f), P(-0.15f, height, 0.18f), 16, new Vector2(0.08f, 0), new Vector2(0.13f, 0.015f), new Vector2(0, 0.012f));
                AddCup(0.12f, 0.16f, height);
                AddCup(-0.05f, -0.20f, height);
                break;
            default:
                Box(Smooth(Paper, 0.9f), 0.05f, 0.05f, height, 0.30f, 0.006f, 0.42f);
                AddCup(-0.22f, 0.05f, height);
                break;
        }
    }

    /// <param name="backX">Richtung der Lehne, zusammen mit <paramref name="backZ"/>.</param>
    private void AddChair(float x, float z, float backX, float backZ)
    {
        Material wood = Wood(ToColor(_plan.Wood));
        Box(_piece.Variant % 2 == 0 ? Cloth(ToColor(_plan.Curtain)) : wood, x, z, 0.43f, 0.40f, 0.04f, 0.40f);
        foreach (float a in new[] { -1f, 1f })
        {
            foreach (float b in new[] { -1f, 1f })
            {
                bool isBack = backX * a > 0 || backZ * b > 0;
                Box(wood, x + a * 0.17f, z + b * 0.17f, 0, 0.035f, isBack ? 0.90f : 0.43f, 0.035f);
            }
        }

        foreach (float height in new[] { 0.58f, 0.76f })
            Box(wood, x + backX * 0.17f, z + backZ * 0.17f, height, backX != 0 ? 0.02f : 0.34f, 0.10f, backX != 0 ? 0.34f : 0.02f);
    }

    private void AddFloorLamp()
    {
        Material iron = Fixed(Iron, 0.4f);
        _surfaces.Lathe(iron, P(0, 0, 0), Vector3.Up, 12, false, new Vector2(0.15f, 0.03f), new Vector2(0.15f, 0.05f), new Vector2(0.015f, 0.06f), new Vector2(0.015f, 1.45f));
        if (_piece.Variant % 2 == 0)
            _surfaces.Lathe(Cloth(Main.Lightened(0.5f)), P(0, 1.30f, 0), Vector3.Up, 16, false, new Vector2(0.23f, 0), new Vector2(0.15f, 0.30f));
        else
            Turned(Smooth(Main.Lightened(0.6f), 0.3f), P(0, 1.38f, 0), 14, new Vector2(0.05f, 0), new Vector2(0.15f, 0.10f), new Vector2(0.15f, 0.18f), new Vector2(0, 0.28f));
    }

    private void AddPlant()
    {
        float size = 0.8f + _piece.Variant * 0.07f;
        Turned(Smooth(Main.Lerp(new Color(0.55f, 0.29f, 0.19f), 0.5f), 0.7f), P(0, 0, 0), 14,
            new Vector2(0.12f * size, 0.02f), new Vector2(0.17f * size, 0.30f), new Vector2(0.14f * size, 0.30f), new Vector2(0, 0.27f));
        Material leaf = Cloth(Leaf.Lightened(_piece.Variant * 0.03f));
        int leaves = 9 + _piece.Variant * 2;
        for (int i = 0; i < leaves; i++)
        {
            float angle = i * 2.4f;
            float spread = _piece.Variant % 2 == 0 ? 0.7f : 0.35f;
            Vector3 up = new Vector3(Mathf.Cos(angle) * spread, 1.1f - i % 3 * 0.25f, Mathf.Sin(angle) * spread).Normalized();
            Vector3 across = up.Cross(Vector3.Up);
            if (across.LengthSquared() < 0.001f)
                continue;
            _surfaces.Box(leaf, P(0, 0.32f, 0) + up * 0.30f * size, across.Normalized(), up, new Vector3(0.09f, 0.55f * size, 0.008f));
        }
    }

    private void AddSideboard()
    {
        Box(Wood(), 0, 0, 0.10f, _w, 0.66f, _d - 0.04f);
        Box(Wood(Main.Darkened(0.2f)), 0, 0, 0.76f, _w + 0.02f, 0.025f, _d);
        Legs(Fixed(Iron), _w - 0.1f, _d - 0.08f, 0.10f, 0.04f);
        int doors = Mathf.Max(2, Mathf.RoundToInt(_w / 0.5f));
        for (int i = 1; i < doors; i++)
            Box(Fixed(Iron), -_w / 2 + i * _w / doors, -_d / 2 + 0.018f, 0.12f, 0.012f, 0.62f, 0.006f);
        Box(Smooth(Bright[_piece.Variant % 5].Darkened(0.2f)), -_w * 0.3f, 0.06f, 0.785f, 0.20f, 0.26f, 0.02f);
        Turned(Smooth(Main.Lightened(0.4f), 0.3f), P(_w * 0.25f, 0.785f, 0), 12, new Vector2(0.05f, 0), new Vector2(0.08f, 0.12f), new Vector2(0.03f, 0.24f), new Vector2(0.05f, 0.28f));
    }

    private void AddPiano()
    {
        Material body = Smooth(_piece.Variant % 2 == 0 ? new Color(0.05f, 0.05f, 0.055f) : new Color(0.26f, 0.13f, 0.07f), 0.15f);
        float back = _d / 2;
        Box(body, 0, back - 0.19f, 0, _w - 0.04f, 1.12f, 0.34f);
        Box(body, 0, back - 0.48f, 0.60f, _w - 0.06f, 0.10f, 0.28f);
        Box(Fixed(Paper, 0.2f), 0, back - 0.51f, 0.70f, _w - 0.24f, 0.012f, 0.15f);
        for (int i = 0; i < 24; i++)
        {
            if (i % 7 is not (2 or 6))
                Box(Fixed(Iron, 0.2f), -(_w - 0.32f) / 2 + i * (_w - 0.32f) / 23, back - 0.47f, 0.712f, 0.018f, 0.012f, 0.09f);
        }

        Box(Cloth(Iron), 0, -back + 0.20f, 0.42f, 0.62f, 0.07f, 0.32f);
        foreach (float side in new[] { -0.26f, 0.26f })
            Box(body, side, -back + 0.20f, 0, 0.05f, 0.42f, 0.28f);
    }

    private void AddAquarium()
    {
        Box(Wood(ToColor(_plan.Wood)), 0, 0, 0, _w, 0.62f, _d);
        Box(Smooth(new Color(0.10f, 0.34f, 0.42f), 0.08f), 0, 0, 0.63f, _w - 0.06f, 0.40f, _d - 0.06f);
        Box(Fixed(Iron), 0, 0, 1.03f, _w - 0.04f, 0.05f, _d - 0.04f);
        for (int i = 0; i < 5; i++)
            Box(Smooth(Bright[i]), (i - 2) * _w * 0.16f, -_d / 2 + 0.025f, 0.70f + i * 3 % 5 * 0.06f, 0.07f, 0.035f, 0.01f);
    }

    private void AddDesk()
    {
        const float top = 0.62f;
        float middle = _d / 2 - top / 2;
        Box(Wood(), 0, middle, 0.70f, _w, 0.035f, top);
        foreach (float side in new[] { -1f, 1f })
            Box(Wood(), side * (_w / 2 - 0.02f), middle, 0, 0.035f, 0.70f, top - 0.06f);
        Box(Wood(Main.Lightened(0.1f)), _w / 2 - 0.24f, middle, 0.12f, 0.38f, 0.56f, top - 0.10f);
        Material black = Fixed(Iron, 0.25f);
        if (_piece.Variant % 3 != 2)
        {
            Box(black, -0.10f, middle + 0.14f, 0.735f, 0.20f, 0.02f, 0.16f);
            Box(black, -0.10f, middle + 0.16f, 0.80f, 0.54f, 0.32f, 0.03f);
            Box(black, -0.10f, middle - 0.10f, 0.735f, 0.42f, 0.02f, 0.14f);
        }
        else
        {
            Box(Smooth(Paper, 0.9f), -0.10f, middle - 0.05f, 0.735f, 0.42f, 0.01f, 0.30f);
            Box(Smooth(Books[_piece.Variant % 5]), 0.25f, middle + 0.10f, 0.735f, 0.16f, 0.12f, 0.22f);
        }

        // Drehstuhl
        float z = -_d / 2 + 0.27f;
        Turned(black, P(-0.05f, 0, z), 10, new Vector2(0.24f, 0.02f), new Vector2(0.24f, 0.05f), new Vector2(0.03f, 0.08f), new Vector2(0.03f, 0.42f));
        Box(Cloth(ToColor(_plan.Curtain)), -0.05f, z, 0.42f, 0.44f, 0.08f, 0.42f);
        Box(Cloth(ToColor(_plan.Curtain)), -0.05f, z - 0.20f, 0.56f, 0.42f, 0.46f, 0.06f);
    }

    private void AddBed(int pillows)
    {
        bool isLong = pillows == 1;
        // Einzelbetten stehen längs an der Wand, Doppelbetten mit dem Kopf.
        (float w, float d) = (_w, _d);
        Material wood = Wood(ToColor(_plan.Wood));
        Material sheet = Cloth(Linen);
        Material blanket = Cloth(Main);
        Box(wood, 0, 0, 0.08f, w, 0.22f, d);
        Box(sheet, 0, 0, 0.30f, w - 0.08f, 0.18f, d - 0.08f);
        if (isLong)
        {
            Box(blanket, w * 0.14f, 0, 0.42f, w * 0.68f, 0.12f, d);
            Box(sheet, -w / 2 + 0.28f, 0, 0.46f, 0.40f, 0.12f, d - 0.25f);
            Box(wood, -w / 2 + 0.03f, 0, 0, 0.06f, 0.86f, d);
            Box(wood, w / 2 - 0.03f, 0, 0, 0.06f, 0.52f, d);
        }
        else
        {
            Box(blanket, _piece.Variant % 2 * 0.06f, -d * 0.18f, 0.42f, w, 0.12f, d * 0.62f);
            foreach (float side in new[] { -1f, 1f })
                Box(sheet, side * w * 0.24f, d / 2 - 0.38f, 0.46f, w * 0.40f, 0.13f, 0.42f);
            Box(_piece.Variant % 3 == 0 ? Cloth(Main.Darkened(0.2f)) : wood, 0, d / 2 - 0.04f, 0, w + 0.06f, 0.98f, 0.08f);
        }
    }

    private void AddBunkBed()
    {
        Material wood = Wood(ToColor(_plan.Wood));
        foreach (float x in new[] { -1f, 1f })
        {
            foreach (float z in new[] { -1f, 1f })
                Box(wood, x * (_w / 2 - 0.04f), z * (_d / 2 - 0.04f), 0, 0.07f, 1.55f, 0.07f);
        }

        foreach (float height in new[] { 0.25f, 1.05f })
        {
            Box(wood, 0, 0, height, _w, 0.10f, _d - 0.06f);
            Box(Cloth(Linen), 0, 0, height + 0.10f, _w - 0.14f, 0.12f, _d - 0.14f);
            Box(Cloth(height > 1 ? Main : Bright[_piece.Variant % 5]), _w * 0.12f, 0, height + 0.20f, _w * 0.62f, 0.07f, _d - 0.10f);
        }

        for (int i = 0; i < 4; i++)
            Box(wood, _w / 2 - 0.28f, -_d / 2 + 0.01f, 0.25f + i * 0.27f, 0.34f, 0.04f, 0.03f);
    }

    private void AddNightstand()
    {
        Box(Wood(), 0, 0, 0.04f, _w, 0.42f, _d);
        Box(Fixed(Iron), 0, -_d / 2 - 0.005f, 0.30f, 0.12f, 0.015f, 0.012f);
        if (_piece.Variant == 0)
            Box(Smooth(Books[1]), 0, 0, 0.46f, 0.14f, 0.05f, 0.20f);
        _surfaces.Lathe(Cloth(new Color(0.82f, 0.74f, 0.58f)), P(0, 0.56f, 0.05f), Vector3.Up, 12, false, new Vector2(0.12f, 0), new Vector2(0.07f, 0.18f));
        Box(Fixed(Iron), 0, 0.05f, 0.46f, 0.03f, 0.10f, 0.03f);
    }

    private void AddWardrobe()
    {
        Box(Wood(), 0, 0, 0, _w, 1.13f, _d);
        int doors = Mathf.Max(2, Mathf.RoundToInt(_w / 0.55f));
        for (int i = 0; i < doors; i++)
        {
            float x = -_w / 2 + (i + 0.5f) * _w / doors;
            if (_piece.Variant % 3 == 1 && i == doors / 2)
                Box(Fixed(new Color(0.60f, 0.66f, 0.70f), 0.05f), x, -_d / 2 - 0.006f, 0.08f, _w / doors - 0.05f, 1.04f, 0.012f);
            Box(Fixed(Iron), x + _w / doors / 2 - 0.05f, -_d / 2 - 0.012f, 0.55f, 0.02f, 0.22f, 0.02f);
            Box(Wood(Main.Darkened(0.35f)), x + _w / doors / 2, -_d / 2 - 0.002f, 0.03f, 0.010f, 1.09f, 0.006f);
        }
    }

    private void AddKitchenRun()
    {
        Material front = Smooth(Main, 0.4f);
        Material top = _piece.Variant % 2 == 0 ? Wood(ToColor(_plan.Wood)) : Smooth(new Color(0.22f, 0.22f, 0.23f), 0.25f);
        Material iron = Fixed(Iron, 0.3f);
        Box(iron, 0, 0.03f, 0, _w, 0.10f, _d - 0.10f);
        int units = Mathf.Max(2, Mathf.RoundToInt(_w / 0.6f));
        for (int i = 0; i < units; i++)
        {
            float x = ((i + 0.5f) / units - 0.5f) * _w;
            Box(front, x, 0, 0.10f, _w / units - 0.012f, 0.76f, _d - 0.04f);
            Box(iron, x, -_d / 2 + 0.01f, 0.76f, 0.16f, 0.015f, 0.02f);
        }

        Box(top, 0, -0.01f, 0.86f, _w + 0.03f, 0.04f, _d);
        float stove = (_piece.Variant < 3 ? 1 : -1) * _w * 0.25f;
        Box(iron, stove, 0, 0.90f, 0.58f, 0.008f, 0.50f);
        foreach (float x in new[] { -0.14f, 0.14f })
        {
            foreach (float z in new[] { -0.12f, 0.12f })
                _surfaces.Lathe(Fixed(new Color(0.24f, 0.24f, 0.25f), 0.3f), P(stove + x, 0.908f, z), Vector3.Up, 14, false, new Vector2(0.085f, 0), new Vector2(0.085f, 0.006f), new Vector2(0, 0.006f));
        }

        for (int i = 0; i <= _piece.Variant % 2; i++)
            _surfaces.Lathe(CityMaterials.Metal, P(stove - 0.14f + i * 0.28f, 0.915f, 0.12f - i * 0.24f), Vector3.Up, 16, false, new Vector2(0.10f, 0), new Vector2(0.10f, 0.13f - i * 0.06f), new Vector2(0.09f, 0.13f - i * 0.06f), new Vector2(0.09f, 0.02f), new Vector2(0, 0.02f));
        Box(CityMaterials.Metal, -stove, 0, 0.90f, 0.62f, 0.008f, 0.44f);
        Box(iron, -stove - 0.08f, 0, 0.905f, 0.36f, 0.006f, 0.34f);
        _surfaces.Lathe(CityMaterials.Metal, P(-stove, 0.90f, 0.20f), Vector3.Up, 8, false, new Vector2(0.015f, 0), new Vector2(0.015f, 0.24f));
        Box(Smooth(Bright[_piece.Variant % 5], 0.3f), 0.05f, 0.12f, 0.90f, 0.22f, 0.20f, 0.18f);
    }

    private void AddFridge()
    {
        Material front = Fixed(_piece.Variant % 2 == 0 ? new Color(0.86f, 0.86f, 0.84f) : new Color(0.52f, 0.54f, 0.56f), 0.25f);
        Box(front, 0, 0, 0.02f, _w - 0.02f, 1.12f, _d - 0.02f);
        Box(Fixed(Iron), 0, -_d / 2, 0.44f, _w - 0.03f, 0.012f, 0.01f);
        Box(CityMaterials.Metal, -_w / 2 + 0.08f, -_d / 2 - 0.02f, 0.55f, 0.02f, 0.40f, 0.03f);
    }

    private void AddTub()
    {
        Material ceramic = Fixed(Main, 0.15f);
        Box(ceramic, 0, 0, 0, _w, 0.12f, _d);
        foreach (float side in new[] { -1f, 1f })
        {
            Box(ceramic, side * (_w / 2 - 0.05f), 0, 0.10f, 0.10f, 0.46f, _d);
            Box(ceramic, 0, side * (_d / 2 - 0.04f), 0.10f, _w, 0.46f, 0.08f);
        }

        _surfaces.Floor(Fixed(new Color(0.60f, 0.72f, 0.76f), 0.05f), _origin + Vector3.Up * (0.14f + _piece.Variant * 0.04f), (float)_piece.HalfU * 2 - 0.2f, (float)_piece.HalfV * 2 - 0.16f);
        _surfaces.Lathe(CityMaterials.Metal, P(_w / 2 - 0.05f, 0.56f, 0), Vector3.Up, 8, false, new Vector2(0.02f, 0), new Vector2(0.02f, 0.14f));
    }

    private void AddShower()
    {
        Box(Fixed(Main, 0.15f), 0, 0, 0, _w, 0.08f, _d);
        Box(CityMaterials.ClearGlass, 0, -_d / 2 + 0.02f, 0.08f, _w, 1.05f, 0.015f);
        Box(CityMaterials.ClearGlass, -_w / 2 + 0.02f, 0, 0.08f, 0.015f, 1.05f, _d);
        Box(CityMaterials.Metal, -_w / 2 + 0.02f, -_d / 2 + 0.02f, 0.08f, 0.04f, 1.06f, 0.04f);
        Box(CityMaterials.Metal, 0.1f, _d / 2 - 0.03f, 0.08f, 0.03f, 1.05f, 0.03f);
    }

    private void AddToilet()
    {
        Material ceramic = Fixed(Main, 0.15f);
        Turned(ceramic, P(0, 0, -0.10f), 16, new Vector2(0.13f, 0.02f), new Vector2(0.12f, 0.18f), new Vector2(0.20f, 0.38f), new Vector2(0.20f, 0.42f), new Vector2(0, 0.43f));
        Box(ceramic, 0, _d / 2 - 0.10f, 0.40f, 0.40f, 0.40f, 0.18f);
    }

    private void AddBasin()
    {
        if (_w > 0.75f)
            Box(Wood(ToColor(_plan.Wood)), 0, 0, 0.12f, _w, 0.62f, _d - 0.06f);
        Turned(Fixed(Main, 0.15f), P(0, 0, 0), 16, new Vector2(0.07f, 0.02f), new Vector2(0.06f, 0.62f), new Vector2(0.23f, 0.82f), new Vector2(0.20f, 0.82f), new Vector2(0, 0.72f));
        _surfaces.Lathe(CityMaterials.Metal, P(0, 0.80f, 0.17f), Vector3.Up, 8, false, new Vector2(0.015f, 0), new Vector2(0.015f, 0.16f));
    }

    private void AddWashingMachine()
    {
        Box(Fixed(new Color(0.86f, 0.87f, 0.87f), 0.25f), 0, 0, 0.02f, _w - 0.02f, 0.84f, _d - 0.02f);
        Box(Fixed(Iron, 0.1f), 0, -_d / 2 + 0.002f, 0.28f, 0.34f, 0.34f, 0.02f);
        Box(CityMaterials.Metal, 0, -_d / 2, 0.76f, 0.44f, 0.05f, 0.012f);
        if (_piece.Variant % 2 == 0)
            Box(Cloth(Bright[_piece.Variant % 5]), 0.02f, 0, 0.86f, 0.42f, 0.16f, 0.34f);
    }

    private void AddLaundryRack()
    {
        foreach (float side in new[] { -1f, 1f })
        {
            Lean(CityMaterials.Metal, P(side * (_w / 2 - 0.04f), 0.45f, 0.12f), 0, 0.4f, new Vector3(0.02f, 0.92f, 0.02f));
            Lean(CityMaterials.Metal, P(side * (_w / 2 - 0.04f), 0.45f, -0.12f), 0, -0.4f, new Vector3(0.02f, 0.92f, 0.02f));
        }

        for (int i = 0; i < 6; i++)
        {
            float z = (i - 2.5f) * _d / 6;
            Box(CityMaterials.Metal, 0, z, 0.88f, _w - 0.06f, 0.012f, 0.012f);
            if ((i + _piece.Variant) % 3 != 0)
                Box(Cloth(i % 2 == 0 ? Linen : Bright[(i + _piece.Variant) % 5]), (i % 3 - 1) * _w * 0.22f, z, 0.48f, 0.34f, 0.41f, 0.015f);
        }
    }

    private void AddBoxes()
    {
        Material box = Smooth(new Color(0.56f, 0.42f, 0.26f), 0.95f);
        for (int i = 0; i < 2 + _piece.Variant % 3; i++)
        {
            float size = 0.34f + (i + _piece.Variant) % 3 * 0.05f;
            float x = Mathf.Clamp((i % 2 - 0.5f) * _w * 0.55f, -_w / 2 + size / 2, _w / 2 - size / 2);
            Box(box, x, (i % 3 - 1) * 0.03f, i < 2 ? 0 : 0.40f, size, 0.32f, size);
        }
    }

    private void AddToys()
    {
        for (int i = 0; i < 9; i++)
        {
            float x = ((i * 37 + _piece.Variant * 13) % 100 / 100f - 0.5f) * (_w - 0.15f);
            float z = ((i * 61 + _piece.Variant * 29) % 100 / 100f - 0.5f) * (_d - 0.15f);
            Material paint = Smooth(Bright[(i + _piece.Variant) % 5], 0.4f);
            if (i % 4 == 0)
                Turned(paint, P(x, 0, z), 12, new Vector2(0.03f, 0), new Vector2(0.08f, 0.05f), new Vector2(0.08f, 0.10f), new Vector2(0, 0.16f));
            else
                Box(paint, x, z, 0, 0.07f + i % 3 * 0.05f, 0.07f, 0.07f);
        }
    }

    private void AddGuitar()
    {
        Vector3 body = P(0, 0.36f, 0);
        Lean(Wood(new Color(0.55f, 0.32f, 0.13f)), body, 0, 0.18f, new Vector3(0.34f, 0.42f, 0.09f));
        Lean(Wood(Main.Darkened(0.4f)), body + (Vector3.Up + _back * 0.18f).Normalized() * 0.50f, 0, 0.18f, new Vector3(0.05f, 0.62f, 0.03f));
        Lean(Fixed(Iron), body - _back * 0.05f, 0, 0.18f, new Vector3(0.10f, 0.10f, 0.012f));
        Box(Fixed(Iron), 0, 0.05f, 0, 0.30f, 0.03f, 0.24f);
    }

    private void AddBicycle()
    {
        Material frame = Smooth(Main.Lightened(0.15f), 0.3f);
        Material tyre = Smooth(Iron, 0.8f);
        const float radius = 0.33f;
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 hub = P(side * (_w / 2 - radius - 0.02f), radius, 0);
            for (int i = 0; i < 16; i++)
            {
                float angle = Mathf.Tau * i / 16;
                Vector3 outward = _right * Mathf.Cos(angle) + Vector3.Up * Mathf.Sin(angle);
                _surfaces.Box(tyre, hub + outward * radius, outward, outward.Cross(_back).Normalized(), new Vector3(0.03f, 0.14f, 0.04f));
            }
        }

        Lean(frame, P(-0.10f, 0.58f, 0), 0.35f, 0, new Vector3(0.04f, 0.56f, 0.04f));
        Lean(frame, P(0.42f, 0.62f, 0), -0.30f, 0, new Vector3(0.04f, 0.62f, 0.04f));
        Box(frame, 0.16f, 0, 0.78f, 0.52f, 0.04f, 0.04f);
        Box(frame, -0.30f, 0, 0.32f, 0.46f, 0.035f, 0.035f);
        Box(tyre, -0.02f, 0, 0.88f, 0.26f, 0.05f, 0.13f);
        Box(tyre, 0.32f, 0, 0.96f, 0.04f, 0.03f, 0.46f);
    }

    private void AddPetBasket()
    {
        Turned(Cloth(Main), P(0, 0, 0), 18, new Vector2(_d / 2, 0.02f), new Vector2(_d / 2, 0.18f), new Vector2(_d / 2 - 0.08f, 0.18f), new Vector2(_d / 2 - 0.10f, 0.08f), new Vector2(0, 0.08f));
        Turned(Smooth(Bright[_piece.Variant % 5], 0.3f), P(_w / 2 - 0.06f, 0, -_d / 2 + 0.08f), 12, new Vector2(0.07f, 0), new Vector2(0.06f, 0.05f), new Vector2(0, 0.02f));
    }

    private void AddCatTree()
    {
        Material plush = Cloth(Main.Lightened(0.15f));
        Material sisal = Cloth(new Color(0.66f, 0.55f, 0.36f));
        Box(plush, 0, 0, 0, _w, 0.05f, _d);
        _surfaces.Lathe(sisal, P(-0.10f, 0.05f, 0.08f), Vector3.Up, 10, false, new Vector2(0.045f, 0), new Vector2(0.045f, 1.0f));
        _surfaces.Lathe(sisal, P(0.12f, 0.05f, -0.10f), Vector3.Up, 10, false, new Vector2(0.045f, 0), new Vector2(0.045f, 0.55f));
        Box(plush, 0.10f, -0.08f, 0.60f, 0.30f, 0.05f, 0.30f);
        Box(plush, -0.06f, 0.05f, 1.05f, 0.36f, 0.06f, 0.36f);
    }

    /// <summary>Heimtrainer</summary>
    private void AddTrainer()
    {
        Material iron = Fixed(Iron, 0.4f);
        Material paint = Smooth(Main, 0.3f);
        Box(iron, 0, -_d / 2 + 0.08f, 0, _w - 0.05f, 0.06f, 0.08f);
        Box(iron, 0, _d / 2 - 0.08f, 0, _w - 0.05f, 0.06f, 0.08f);
        Box(paint, 0, 0, 0.04f, 0.09f, 0.10f, _d - 0.15f);
        Turned(paint, P(0, 0.12f, 0.24f), 16, new Vector2(0.05f, 0), new Vector2(0.20f, 0.10f), new Vector2(0.20f, 0.24f), new Vector2(0, 0.34f));
        Box(paint, 0, -0.24f, 0.12f, 0.06f, 0.66f, 0.06f);
        Box(iron, 0, -0.26f, 0.78f, 0.24f, 0.07f, 0.26f);
        Box(paint, 0, 0.34f, 0.30f, 0.06f, 0.72f, 0.06f);
        Box(iron, 0, 0.32f, 1.00f, 0.48f, 0.04f, 0.05f);
    }

    /// <summary>Heizkörper und Vorhänge an den Fenstern eines Zimmers.</summary>
    /// <param name="windows">Mitte der Fenster ab der Ecke neben der Wohnungstür.</param>
    /// <param name="seat">Brandstelle der Vorhänge, -1 für keine.</param>
    public void AddWindows(IEnumerable<double> windows, int seat)
    {
        Material white = _look.Paint(new Color(0.84f, 0.84f, 0.82f), RoomPattern.Smooth, -1, 0.35f);
        Material curtain = _look.Paint(ToColor(_plan.Curtain), RoomPattern.Fabric, seat, 0.95f);
        foreach (double window in windows)
        {
            for (int i = 0; i < 9; i++)
                _surfaces.Box(white, At(window + (i - 4) * 0.11, _depth - 0.19, 0.42f), new Vector3(0.085f, 0.56f, 0.08f));
            if (_plan.CurtainStyle == 2)
            {
                _surfaces.Box(curtain, At(window, _depth - Wall - 0.06, 1.02f), new Vector3(1.5f, 0.24f, 0.02f));
                continue;
            }

            float height = _plan.CurtainStyle == 0 ? 1.12f : 0.72f;
            foreach (int side in new[] { -1, 1 })
            {
                for (int fold = 0; fold < 5; fold++)
                    _surfaces.Box(curtain, At(window + side * (0.72 + fold * 0.075), _depth - (fold % 2 == 0 ? 0.13 : 0.18), 1.16f - height / 2), new Vector3(0.085f, height, 0.05f));
                if (seat >= 0)
                    _look.AddFlames(seat, At(window + side * 0.85, _depth - 0.25, 0.8f), new Vector3(0.16f, 0.40f, 0.05f), side < 0 ? 0.35f : 0.5f);
            }
        }
    }

    public void AddLights()
    {
        foreach (int seat in _burning.Keys.Where(seat => seat % 2 == 0))
            _look.AddLight(seat, _look.SeatPlaces[seat] + Vector3.Up * 0.95f);
    }

    /// <summary>Garderobe und Schuhe im Flur neben der Tür.</summary>
    public void AddHallway(float door)
    {
        float u = Mathf.Abs(door - _corner) + 1.35f;
        _surfaces.Box(_look.Paint(ToColor(_plan.Wood), RoomPattern.Wood, -1, 0.55f), At(u, -0.24, 0.23f), new Vector3(0.9f, 0.46f, 0.28f));
        for (int i = 0; i < _plan.Shoes; i++)
        {
            foreach (float side in new[] { -0.05f, 0.05f })
                _surfaces.Box(_look.Paint(i % 2 == 0 ? Books[i % 5] : Bright[i % 5], RoomPattern.Smooth, -1, 0.8f), At(u - 0.30 + i % 3 * 0.29 + side, i < 3 ? -0.24 : -0.55, i < 3 ? 0.50f : 0.04f), new Vector3(0.085f, 0.075f, 0.23f));
        }

        _surfaces.Floor(_look.Paint(ToColor(_plan.Curtain).Darkened(0.4f), RoomPattern.Fabric, -1, 1), new Vector3(door, 0.04f, _away * (InteriorPlan.CorridorHalf - 0.45f)), 0.75f, 0.45f);
    }

    /// <summary>Offene Zimmertür, an der Schnittkante abgeschnitten.</summary>
    public void AddDoor(float door)
    {
        Material leaf = _look.Paint(ToColor(_plan.Door), RoomPattern.Wood, -1, 0.55f);
        float middle = Mathf.Abs(door - _corner);
        float hinge = middle - InteriorPlan.DoorWidth / 2 + 0.03f;
        _surfaces.Box(leaf, At(hinge, 0.52, 0.585f), new Vector3(0.045f, 1.13f, 0.94f));
        _surfaces.Box(CityMaterials.Metal, At(hinge + 0.05f, 0.90, 1.03f), new Vector3(0.05f, 0.025f, 0.12f));
        foreach (float side in new[] { -1f, 1f })
            _surfaces.Box(leaf, At(middle + side * InteriorPlan.DoorWidth / 2, 0, 0.585f), new Vector3(0.07f, 1.17f, 0.24f));
    }
}
