using System;
using System.Linq;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>Kontrollbild aller Haltungen für die Arbeit an den Figuren. Aufruf mit -- --bild=Pfad.</summary>
public partial class FigurePreview : Node3D
{
    private int _frame;

    public override void _Ready()
    {
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-45, 35, 0), ShadowEnabled = true, LightEnergy = 1.3f });
        AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.5f, 0.55f, 0.6f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = 0.5f } });
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(40, 40) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.3f, 0.3f) } });
        var camera = new Camera3D { Fov = 26, Position = new Vector3(2, 3f, 9) };
        AddChild(camera);
        camera.LookAt(new Vector3(0, 0.9f, 0));
        int index = 0;
        void Place(FigureModel figure, FigureActivity activity, float speed, float seconds)
        {
            AddChild(figure);
            figure.Position = new Vector3(-4.2f + index % 7 * 1.4f, 0, index / 7 * -3f + 1f);
            figure.Rotation = new Vector3(0, index >= 7 ? Mathf.Pi * 0.6f : 0.5f, 0);
            for (float t = 0; t < seconds; t += 0.02f)
                figure.Animate(activity, speed, 0.02f);
            index++;
        }

        for (int row = 0; row < 2; row++)
        {
            foreach (FigureActivity activity in Enum.GetValues<FigureActivity>())
            {
                FigureModel figure = FigureModel.CreateFirefighter(row == 0 || activity == FigureActivity.Spray, 0);
                figure.HoldsNozzle = activity == FigureActivity.Spray;
                figure.WearsMask = activity is FigureActivity.Spray or FigureActivity.BraceHose;
                Place(figure, activity, 0, 2);
            }

            Place(FigureModel.CreateCivilian(row), FigureActivity.Idle, 0, 1);
            Place(FigureModel.CreateFirefighter(row == 0, 0), FigureActivity.Idle, 4, 2);
        }

        for (int i = 0; i < 7; i++)
            Place(FigureModel.CreateFirefighter(false, 0), FigureActivity.Idle, i < 5 ? 4 : 1.4f, 2 + i * 0.08f);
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
