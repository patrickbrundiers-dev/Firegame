using System.Linq;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>
/// Baut die Stadt aus ihrer Beschreibung. Einfache Quader dienen Mausklicks und Navigation,
/// die sichtbaren Modelle haben darauf keinen Einfluss.
/// </summary>
public static class CityBuilder
{
    /// <summary>Wiese außerhalb der Karte, damit die Kamera nie ins Leere blickt.</summary>
    private const float Surroundings = 420;

    private static readonly Color[] CarColors = { new(0.55f, 0.57f, 0.60f), new(0.10f, 0.18f, 0.32f), new(0.75f, 0.74f, 0.71f), new(0.08f, 0.08f, 0.09f), new(0.35f, 0.07f, 0.06f) };

    public static Node3D Build(CityLayout layout)
    {
        var root = new Node3D { Name = "Stadtgebiet" };
        var plan = new GroundPlan(layout);
        AddCollider(root, "Boden", layout.Area.Center.ToWorld(-0.5f), new Vector3((float)layout.Area.Width, 1, (float)layout.Area.Depth));
        root.AddChild(new MeshInstance3D
        {
            Name = "Wiese",
            Mesh = new PlaneMesh { Size = new Vector2((float)layout.Area.Width, (float)layout.Area.Depth) + Vector2.One * Surroundings * 2 },
            Position = layout.Area.Center.ToWorld(),
            MaterialOverride = CityMaterials.Grass,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        root.AddChild(StreetBuilder.Build(layout, plan));
        root.AddChild(CityDecoration.Build(layout, plan));

        foreach (Building building in layout.Buildings)
        {
            float walls = FacadePlan.WallHeightOf(building);
            StaticBody3D body = AddCollider(root, building.Id, building.Center.ToWorld(walls / 2), new Vector3((float)building.Width, walls, (float)building.Depth));
            Node3D shell = BuildingBuilder.Build(layout, building);
            shell.Position = Vector3.Down * walls / 2;
            body.AddChild(shell);
        }

        foreach (Hydrant hydrant in layout.Hydrants)
            AddCollider(root, hydrant.Id, hydrant.Position.ToWorld(0.5f), new Vector3(0.4f, 1, 0.4f));
        AddParkedCars(root, layout, plan);
        return root;
    }

    private static void AddParkedCars(Node3D root, CityLayout layout, GroundPlan plan)
    {
        for (int i = 0; i < plan.Driveways.Count; i++)
        {
            if (i % 4 == 3)
                continue;

            MapArea driveway = plan.Driveways[i];
            Building house = layout.Buildings.Where(b => b.Kind == BuildingKind.House).ElementAt(i);
            var place = new MapPoint(driveway.Center.X, house.Center.Z);
            StaticBody3D body = AddCollider(root, "Auto", place.ToWorld(CarModel.Height / 2), new Vector3(CarModel.Width, CarModel.Height, CarModel.Length));
            CarModel car = CarModel.Create(CarModel.Paint(CarColors[i % CarColors.Length]), i % 2 == 0);
            car.Position = Vector3.Down * CarModel.Height / 2;
            body.AddChild(car);
        }
    }

    private static StaticBody3D AddCollider(Node3D parent, string name, Vector3 center, Vector3 size)
    {
        // Punkte sind in Godot-Knotennamen nicht erlaubt, die ID bleibt deshalb zusätzlich als Metadatum erhalten.
        var body = new StaticBody3D { Name = name.Replace('.', '_'), Position = center };
        body.SetMeta("id", name);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        parent.AddChild(body);
        return body;
    }
}
