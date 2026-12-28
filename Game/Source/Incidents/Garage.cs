using FireCommand.Domain.Fire;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>
/// Eine Garage aus einer Reihe mit Schwingtor. Der Nullpunkt liegt am Boden in der Mitte, das Tor zeigt nach +Z.
/// </summary>
public partial class Garage : Node3D
{
    public const float Height = 2.75f;

    private const float Width = 3.2f;
    private const float Depth = 6;
    private const float Wall = 0.14f;
    private const float Front = Depth / 2 - 0.12f;

    /// <summary>Rand des Tors, der nach dem Schnitt stehen bleibt.</summary>
    private const float Rim = 0.24f;
    private const float RibSpacing = 0.17f;

    /// <summary>Breite und Höhe der Toröffnung.</summary>
    public static readonly Vector2 Opening = new(2.6f, 2.15f);

    private static readonly Material Cardboard = CityMaterials.Plain("karton", new Color(0.52f, 0.38f, 0.22f), 0.9f);
    private static readonly Material CutEdge = CityMaterials.Plain("schnittkante", new Color(0.85f, 0.86f, 0.88f), 0.25f, 0.9f);
    private static readonly Color[] Paints = { new(0.30f, 0.33f, 0.36f), new(0.24f, 0.32f, 0.27f), new(0.62f, 0.62f, 0.59f), new(0.36f, 0.24f, 0.17f) };

    private Node3D _closed;
    private Node3D _cut;
    private bool? _isLocked;

    /// <summary>Was in der Garage steht und verrußt, samt Wänden.</summary>
    public Node3D Inside { get; private set; }

    /// <param name="column">Platz in der Reihe, von Westen gezählt.</param>
    public static Garage Create(int column, int count)
    {
        Material paint = CityMaterials.Plain($"garagentor{column % Paints.Length}", Paints[column % Paints.Length], 0.5f, 0.3f);
        var garage = new Garage { Name = "Garage", Inside = CreateInside(column), _closed = CreateClosedGate(paint), _cut = CreateCutGate(paint) };
        garage.AddChild(CreateShell(column == 0, column == count - 1));
        garage.AddChild(garage._closed);
        garage.AddChild(garage._cut);
        return garage;
    }

    public void Show(FireCell cell)
    {
        if (cell.HasLockedGate == _isLocked)
            return;

        _isLocked = cell.HasLockedGate;
        _closed.Visible = cell.HasLockedGate;
        _cut.Visible = !cell.HasLockedGate;
    }

    private static MeshInstance3D CreateShell(bool isFirst, bool isLast)
    {
        var body = new SurfaceBuilder();
        const float top = Height - 0.16f;
        foreach (float side in new[] { -1f, 1f })
        {
            // Zwischen zwei Garagen steht nur eine Wand, jede zeichnet davon ihre Hälfte.
            bool isEnd = side < 0 ? isFirst : isLast;
            float x = side * (Width / 2 - Wall / 4);
            body.Box(isEnd ? CityMaterials.GarageWall : CityMaterials.GarageInside, new Vector3(x, top / 2, 0), new Vector3(Wall / 2, top, Depth));
            float post = (Width - Opening.X) / 2;
            body.Box(CityMaterials.GarageWall, new Vector3(side * (Width - post) / 2, top / 2, Front), new Vector3(post, top, 0.24f));
        }

        body.Box(CityMaterials.GarageWall, new Vector3(0, top / 2, -Depth / 2 + Wall / 2), new Vector3(Width, top, Wall));
        body.Box(CityMaterials.GarageWall, new Vector3(0, (top + Opening.Y) / 2, Front), new Vector3(Opening.X, top - Opening.Y, 0.24f));
        body.Box(CityMaterials.RoofFelt, new Vector3(0, Height - 0.09f, 0), new Vector3(Width, 0.14f, Depth));
        body.Box(CityMaterials.Zinc, new Vector3(0, Height - 0.07f, Depth / 2 + 0.04f), new Vector3(Width, 0.18f, 0.08f));
        body.Box(CityMaterials.Lot, new Vector3(0, 0.03f, 0), new Vector3(Width, 0.06f, Depth));
        return body.Build("Rohbau");
    }

    private static Node3D CreateClosedGate(Material paint)
    {
        var body = new SurfaceBuilder();
        AddSheet(body, paint, Vector3.Zero, Opening.X, Opening.Y);
        body.Box(CityMaterials.Metal, new Vector3(0, 0.95f, 0.06f), new Vector3(0.16f, 0.05f, 0.05f));
        MeshInstance3D gate = body.Build("Tor");
        gate.Position = new Vector3(0, 0, Front + 0.02f);
        return gate;
    }

    /// <summary>Der Rand hängt noch im Rahmen, das ausgeschnittene Blech liegt davor.</summary>
    private static Node3D CreateCutGate(Material paint)
    {
        var body = new SurfaceBuilder();
        float inner = Opening.X - 2 * Rim;
        foreach (float side in new[] { -1f, 1f })
        {
            AddSheet(body, paint, new Vector3(side * (Opening.X - Rim) / 2, 0, 0), Rim, Opening.Y);
            body.Box(CutEdge, new Vector3(side * inner / 2, (Opening.Y - Rim) / 2, 0), new Vector3(0.018f, Opening.Y - Rim, 0.05f));
        }

        AddSheet(body, paint, new Vector3(0, Opening.Y - Rim, 0), inner, Rim);
        body.Box(CutEdge, new Vector3(0, Opening.Y - Rim, 0), new Vector3(inner, 0.018f, 0.05f));
        MeshInstance3D rest = body.Build("Torrest");
        rest.Position = new Vector3(0, 0, Front + 0.02f);

        var piece = new SurfaceBuilder();
        AddSheet(piece, paint, Vector3.Zero, inner, Opening.Y - Rim);
        MeshInstance3D sheet = piece.Build("Torblech");
        sheet.Transform = new Transform3D(new Basis(Vector3.Up, 0.25f) * new Basis(Vector3.Right, Mathf.Pi / 2), new Vector3(0.5f, 0.13f, Depth / 2 + 0.3f));
        var gate = new Node3D { Visible = false };
        gate.AddChild(rest);
        gate.AddChild(sheet);
        return gate;
    }

    /// <summary>Stahlblech mit senkrechten Sicken, unten in der Mitte verankert.</summary>
    private static void AddSheet(SurfaceBuilder body, Material paint, Vector3 foot, float width, float height)
    {
        body.Box(paint, foot + Vector3.Up * height / 2, new Vector3(width, height, 0.03f));
        for (float x = -width / 2 + RibSpacing / 2; x < width / 2; x += RibSpacing)
            body.Box(paint, foot + new Vector3(x, height / 2, 0.02f), new Vector3(0.06f, height, 0.025f));
    }

    private static Node3D CreateInside(int column)
    {
        var inside = new Node3D { Name = "Inhalt" };
        var walls = new SurfaceBuilder();
        walls.Box(CityMaterials.GarageInside, new Vector3(0, 1.28f, -Depth / 2 + Wall + 0.01f), new Vector3(Width - Wall, 2.5f, 0.02f));
        foreach (float side in new[] { -1f, 1f })
            walls.Box(CityMaterials.GarageInside, new Vector3(side * (Width / 2 - Wall / 2 - 0.01f), 1.28f, -0.1f), new Vector3(0.02f, 2.5f, Depth - 0.5f));

        // Regal mit Kartons an der Rückwand
        foreach (float y in new[] { 0.5f, 1.1f, 1.7f })
        {
            walls.Box(CityMaterials.Timbering, new Vector3(0, y, -Depth / 2 + 0.4f), new Vector3(2.6f, 0.04f, 0.45f));
            for (int i = 0; i < 4; i++)
            {
                if ((i + column + (int)(y * 10)) % 3 != 0)
                    walls.Box(Cardboard, new Vector3(-0.95f + i * 0.63f, y + 0.17f, -Depth / 2 + 0.4f), new Vector3(0.45f, 0.3f, 0.34f));
            }
        }

        inside.AddChild(walls.Build("Innenwand"));
        if (column % 2 == 0)
        {
            CarModel car = CarModel.Create(CarModel.Paint(column == 0 ? new Color(0.45f, 0.08f, 0.07f) : new Color(0.62f, 0.64f, 0.66f)), column);
            car.Position = new Vector3(0, 0.06f, 0.25f);
            inside.AddChild(car);
            return inside;
        }

        // Diese Garage dient als Abstellraum.
        var things = new SurfaceBuilder();
        things.Box(CityMaterials.Timbering, new Vector3(-0.75f, 0.48f, 0.3f), new Vector3(0.8f, 0.84f, 1.7f));
        things.Box(CityMaterials.Metal, new Vector3(-0.75f, 0.92f, 0.3f), new Vector3(0.86f, 0.04f, 1.76f));
        for (int i = 0; i < 5; i++)
            things.Box(Cardboard, new Vector3(0.75f + i % 2 * 0.1f, 0.3f + i / 2 * 0.46f, -0.9f + i % 2 * 0.75f), new Vector3(0.6f, 0.44f, 0.62f));
        inside.AddChild(things.Build("Geruempel"));
        return inside;
    }
}
