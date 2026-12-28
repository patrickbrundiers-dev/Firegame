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

    public static readonly Color[] CarColors = { new(0.55f, 0.57f, 0.60f), new(0.10f, 0.18f, 0.32f), new(0.75f, 0.74f, 0.71f), new(0.08f, 0.08f, 0.09f), new(0.35f, 0.07f, 0.06f) };

    public static Node3D Build(CityLayout layout)
    {
        var root = new Node3D { Name = "Stadtgebiet" };
        var plan = new GroundPlan(layout);
        AddCollider(root, "Boden", layout.Area.Center.ToWorld(-0.5f), new Vector3((float)layout.Area.Width, 1, (float)layout.Area.Depth));
        var landscape = new Landscape(layout, plan, Surroundings);
        root.AddChild(landscape.Build());
        root.AddChild(StreetBuilder.Build(layout, plan));
        root.AddChild(CityDecoration.Build(layout, plan, landscape.Solids));

        foreach (Building building in layout.Buildings)
        {
            float walls = FacadePlan.WallHeightOf(building);
            StaticBody3D body = AddCollider(root, building.Id, building.Center.ToWorld(walls / 2), new Vector3((float)building.Width, walls, (float)building.Depth));
            AddRoofCollider(body, building, walls);
            MeshInstance3D shell = BuildingBuilder.Build(layout, building);
            if (shell.GetNodeOrNull<MeshInstance3D>(BuildingBuilder.Roof) is { } roof)
                ShadowCaster.Simplify(roof);
            ShadowCaster.Simplify(shell);
            shell.Position = Vector3.Down * walls / 2;
            shell.RotationDegrees = Vector3.Up * (building.IsTurned ? 90 : 0);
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
            MapPoint place = house.IsTurned ? new MapPoint(house.Center.X, driveway.Center.Z) : new MapPoint(driveway.Center.X, house.Center.Z);
            StaticBody3D body = AddCollider(root, "Auto", place.ToWorld(CarModel.Height / 2), house.IsTurned
                ? new Vector3(CarModel.Length, CarModel.Height, CarModel.Width)
                : new Vector3(CarModel.Width, CarModel.Height, CarModel.Length));
            CarModel car = CarModel.Create(CarModel.Paint(CarColors[i % CarColors.Length]), i);
            car.Position = Vector3.Down * CarModel.Height / 2;
            car.RotationDegrees = Vector3.Up * (house.IsTurned ? 90 : 0);
            body.AddChild(car);
        }
    }

    /// <summary>Unter einem hohen Dach träfe ein Mausklick sonst das Haus dahinter.</summary>
    private static void AddRoofCollider(StaticBody3D body, Building building, float walls)
    {
        float rise = (float)building.Height - walls;
        if (rise < 1)
            return;

        // Zwei Stufen nähern die Schräge an.
        foreach ((float share, float depth) in new[] { (0.5f, 0.75f), (1f, 0.3f) })
        {
            float height = rise * share;
            body.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = building.IsTurned
                    ? new Vector3((float)building.Width * depth, height, (float)building.Depth)
                    : new Vector3((float)building.Width, height, (float)building.Depth * depth) },
                Position = Vector3.Up * (walls + height) / 2
            });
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
