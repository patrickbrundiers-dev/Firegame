using System.Linq;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.Vehicles;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>Kontrollbild der Fahrzeuge für die Arbeit an den Modellen. Aufruf mit -- --bild=Pfad.</summary>
public partial class VehiclePreview : Node3D
{
    private int _frame;

    public override void _Ready()
    {
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-45, 150, 0), ShadowEnabled = true, LightEnergy = 1.2f });
        AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial() } } });
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(80, 80) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.25f, 0.26f) } });
        var camera = new Camera3D { Fov = 30, Position = new Vector3(13, 9, -21) };
        AddChild(camera);
        camera.LookAt(new Vector3(-1, 1.2f, 0));
        Vehicle[] vehicles = { StarterFleet.Ladder, StarterFleet.Engine, StarterFleet.EastEngine, StarterFleet.Engine, StarterFleet.Ladder };
        for (int i = 0; i < vehicles.Length; i++)
        {
            VehicleNode node = VehicleNode.Create(vehicles[i]);
            AddChild(node);
            node.Position = new Vector3(i < 3 ? 5 - i * 5 : -4 + (i - 3) * 8, 0, i < 3 ? -4 : 9);
            node.Rotation = new Vector3(0, i < 3 ? 0 : Mathf.Pi * 0.9f, 0);
            node.ShowBeacons(i == 1, 0);
            node.ShowLadder(i == 4 ? 1 : 0, new MapPoint(-14, -20));
        }
    }

    public override void _Process(double delta)
    {
        if (++_frame < 4)
            return;

        string path = OS.GetCmdlineUserArgs().First(a => a.StartsWith("--bild=")).Split('=')[1];
        GetViewport().GetTexture().GetImage().SavePng(path);
        GetTree().Quit();
    }
}
