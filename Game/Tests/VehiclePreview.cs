using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using FireCommand.Game.Vehicles;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>Kontrollbild der Fahrzeuge für die Arbeit an den Modellen. Aufruf mit -- --bild=Pfad, wahlweise --kamera=x,y,z,zielX,zielY,zielZ, --winkel=Öffnungswinkel, --licht=Drehung der Sonne in Grad und --nur=vehicle.hlf-01,vehicle.dlk-01 für eine Reihe aus bestimmten Fahrzeugen, dazu --leuchten für Bremslicht und Blinker rechts.</summary>
public partial class VehiclePreview : Node3D
{
    private static readonly Vehicle[] All =
    {
        StarterFleet.Engine, StarterFleet.EastEngine, StarterFleet.Ladder, StarterFleet.Tanker, StarterFleet.RescueTruck,
        StarterFleet.AirSupplyTruck, RescueService.Ambulance1, RescueService.Doctor, PoliceService.Patrol1
    };

    private int _frame;

    public override void _Ready()
    {
        var light = new Node3D();
        AddChild(light);
        light.AddChild(new Daylight());
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--licht=")) is { } turn)
            light.RotationDegrees = new Vector3(0, turn.Split('=')[1].ToFloat(), 0);
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(80, 80) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.25f, 0.26f) } });
        var camera = new Camera3D { Fov = 30, Position = new Vector3(13, 9, -21) };
        AddChild(camera);
        camera.LookAt(new Vector3(-1, 1.2f, 0));
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--winkel=")) is { } angle)
            camera.Fov = angle.Split('=')[1].ToFloat();
        string view = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--kamera="));
        if (view != null)
        {
            float[] v = view.Split('=')[1].Split(',').Select(number => number.ToFloat()).ToArray();
            camera.LookAtFromPosition(new Vector3(v[0], v[1], v[2]), new Vector3(v[3], v[4], v[5]));
        }

        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--nur=")) is { } only)
        {
            string[] ids = only.Split('=')[1].Split(',');
            for (int i = 0; i < ids.Length; i++)
            {
                VehicleNode single = VehicleNode.Create(All.First(vehicle => vehicle.Id == ids[i]));
                AddChild(single);
                single.Position = new Vector3((i - (ids.Length - 1) / 2f) * 4.5f, 0, 0);
                if (OS.GetCmdlineUserArgs().Contains("--leuchten"))
                    ((VehicleLamps)single.FindChild("Leuchten", true, false)).Show(true, 1, false, 0);
            }

            return;
        }

        Vehicle[] vehicles = { StarterFleet.Ladder, StarterFleet.Engine, StarterFleet.EastEngine, StarterFleet.Engine, StarterFleet.Ladder };
        for (int i = 0; i < vehicles.Length; i++)
        {
            VehicleNode node = VehicleNode.Create(vehicles[i]);
            AddChild(node);
            node.Position = new Vector3(i < 3 ? 5 - i * 5 : -4 + (i - 3) * 8, 0, i < 3 ? -4 : 9);
            node.Rotation = new Vector3(0, i < 3 ? 0 : Mathf.Pi * 0.9f, 0);
            node.ShowBeacons(i == 1, 0);
            if (i == 1)
            {
                node.OpenDoors(5);
                var pose = new VehiclePose(node.Position.ToMap(), 0);
                node.ShowPose(pose, pose, 1, 1);
            }

            node.ShowLadder(i == 4 ? 1 : 0, new MapPoint(-14, -20).ToWorld(10));
        }

        for (int i = 0; i < 3; i++)
        {
            CarModel car = CarModel.Create(CarModel.Paint(new Color[] { new(0.16f, 0.30f, 0.55f), new(0.55f, 0.57f, 0.60f), new(0.45f, 0.06f, 0.05f) }[i]), i);
            AddChild(car);
            car.Position = new Vector3(14 + i * 3, 0, -10);
            car.Rotation = new Vector3(0, i == 1 ? 2.6f : 0.4f, 0);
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
