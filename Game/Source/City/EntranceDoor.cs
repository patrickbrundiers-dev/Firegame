using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Offene Haustür auf der Südseite. Sie liegt vor der geschlossenen Tür der Gebäudehülle.</summary>
public sealed partial class EntranceDoor : Node3D
{
    private const float Clearance = 0.17f;

    public static EntranceDoor Create(Building building)
    {
        (float width, float height, float offset) = FacadePlan.EntranceOf(building);
        var surfaces = new SurfaceBuilder();
        surfaces.Box(CityMaterials.Dark, new Vector3(0, height / 2, 0), new Vector3(width, height, 0.02f));
        int leaves = width > 1.5f ? 2 : 1;
        float leaf = width / leaves;
        for (int i = 0; i < leaves; i++)
        {
            // Der Flügel ist fast bis an die Wand aufgeschlagen.
            float side = i == 0 ? -1 : 1;
            var swing = new Vector3(side * 0.42f, 0, 0.91f);
            Vector3 center = new Vector3(side * width / 2, height / 2, 0) + swing.Normalized() * leaf / 2;
            surfaces.Box(building.Kind == BuildingKind.House ? CityMaterials.Door : CityMaterials.Anthracite, center, swing.Normalized(), Vector3.Up, new Vector3(leaf, height - 0.04f, 0.06f));
            surfaces.Box(CityMaterials.Glass, center + Vector3.Up * height * 0.12f, swing.Normalized(), Vector3.Up, new Vector3(leaf * 0.6f, height * 0.5f, 0.075f));
        }

        var door = new EntranceDoor { Name = "OffeneTuer", Position = building.Center.ToWorld() + new Vector3(0, 0, (float)building.Depth / 2 + offset + Clearance), Visible = false };
        door.AddChild(surfaces.Build("Fluegel"));
        return door;
    }
}
