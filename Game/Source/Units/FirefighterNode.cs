using FireCommand.Domain.Units;
using FireCommand.Game.Navigation;
using Godot;

namespace FireCommand.Game.Units;

/// <summary>Sichtbare Einsatzkraft mit Auswahlring. Platzhalter aus einfachen Körpern.</summary>
public partial class FirefighterNode : PersonWalker
{
    private static readonly Color Jacket = new(0.03f, 0.04f, 0.08f);
    private static readonly Color Reflective = new(0.75f, 0.85f, 0.05f);
    private static readonly Color Ring = new(0.15f, 1f, 0.25f);

    private MeshInstance3D _ring;

    public Firefighter Unit { get; private set; }

    public bool IsSelected
    {
        get => _ring.Visible;
        set => _ring.Visible = value;
    }

    public static FirefighterNode Create(Firefighter unit, Vector3 position)
    {
        var node = new FirefighterNode
        {
            Unit = unit,
            Name = unit.Id.Replace('.', '_'),
            Position = position,
            ProcessMode = ProcessModeEnum.Pausable
        };
        node.AddPart(new CapsuleMesh { Radius = 0.28f, Height = 1.6f }, 0.8f, Jacket);
        node.AddPart(new CylinderMesh { TopRadius = 0.30f, BottomRadius = 0.30f, Height = 0.10f }, 0.75f, Reflective);
        node.AddPart(new CylinderMesh { TopRadius = 0.30f, BottomRadius = 0.30f, Height = 0.10f }, 1.15f, Reflective);
        node.AddPart(new SphereMesh { Radius = 0.24f, Height = 0.40f }, 1.65f, Reflective);
        node._ring = node.AddPart(new TorusMesh { InnerRadius = 0.55f, OuterRadius = 0.72f }, 0.08f, Ring);
        ((StandardMaterial3D)node._ring.MaterialOverride).ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        node._ring.Visible = false;
        return node;
    }

    private MeshInstance3D AddPart(Mesh mesh, float height, Color color)
    {
        var part = new MeshInstance3D
        {
            Mesh = mesh,
            Position = Vector3.Up * height,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.7f }
        };
        AddChild(part);
        return part;
    }
}
