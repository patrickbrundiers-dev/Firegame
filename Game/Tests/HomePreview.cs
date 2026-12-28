using System.Linq;
using FireCommand.Core;
using FireCommand.Domain.Fire;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Incidents;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>Kontrollbild eingerichteter Geschosse nebeneinander. Aufruf mit -- --bild=Pfad --haus=building.apartments-01,…, wahlweise --kamera=x,y,z,zielX,zielY,zielZ.</summary>
public partial class HomePreview : Node3D
{
    private int _frame;

    public override void _Ready()
    {
        AddChild(new Daylight());
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(160, 160) }, Position = Vector3.Down * 0.1f, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.25f, 0.26f) } });
        CityLayout layout = Domain.World.City.Create();
        float z = 0;
        foreach (string id in Argument("haus").Split(','))
        {
            Building building = layout.Buildings.First(b => b.Id == id);
            FacadePlan facade = FacadePlan.Of(layout, building);
            var fire = new BuildingFire(facade.Floors, facade.Columns, new SeededRandom(1), isEnclosed: true);
            var plan = new InteriorPlan((float)building.Width, (float)building.Depth, facade);
            for (int floor = 0; floor < facade.Floors; floor++)
            {
                InteriorFloor node = InteriorFloor.Create(plan, floor, fire, building);
                AddChild(node);
                node.Position = new Vector3(0, 0, z);
                node.Show(new Vector3(0, 1, 1), 0.1f);
                z -= plan.Depth + 2;
            }
        }

        float[] v = Argument("kamera").Split(',').Select(number => number.ToFloat()).ToArray();
        var camera = new Camera3D { Fov = 40 };
        AddChild(camera);
        camera.LookAtFromPosition(new Vector3(v[0], v[1], v[2]), new Vector3(v[3], v[4], v[5]));
    }

    private static string Argument(string name) => OS.GetCmdlineUserArgs().First(a => a.StartsWith($"--{name}=")).Split('=')[1];

    public override void _Process(double delta)
    {
        if (++_frame < 4)
            return;

        GetViewport().GetTexture().GetImage().SavePng(Argument("bild"));
        GetTree().Quit();
    }
}
