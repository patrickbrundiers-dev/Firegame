using System;
using System.Threading.Tasks;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>
/// Grundlage für Tests der ganzen Spielszene mit simulierten Eingaben.
/// Beendet Godot mit Code 0 bei Erfolg, sonst 1.
/// </summary>
public abstract partial class SceneTest : Node
{
    private int _failures;

    protected DistrictScene Scene { get; private set; }

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        try
        {
            await Prepare();
            await Run();
        }
        catch (Exception exception)
        {
            Check(false, exception.ToString());
        }

        GD.Print(_failures == 0 ? $"{GetType().Name}: bestanden" : $"{GetType().Name}: {_failures} Fehler");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    /// <summary>Startet den Einsatz mit voller Besetzung ohne Umweg über die Wache.</summary>
    protected virtual async Task Prepare()
    {
        Scene = GD.Load<PackedScene>("res://Scenes/DistrictTest.tscn").Instantiate<DistrictScene>();
        AddChild(Scene);
        await Scene.Walkable.WaitUntilReady();
    }

    protected abstract Task Run();

    protected Vector2 ScreenOf(string vehicleId) => ScreenOf(Scene.Vehicles[vehicleId].GlobalPosition + Vector3.Up * 2);

    protected Vector2 ScreenOf(Vector3 position) => GetViewport().GetCamera3D().UnprojectPosition(position);

    protected async Task Click(Vector2 at, MouseButton button)
    {
        foreach (bool pressed in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = pressed }, true);
        await Frames(2);
    }

    protected async Task Press(Key key)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true }, true);
        GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key }, true);
        await Frames(2);
    }

    protected async Task<bool> Until(Func<bool> condition, int maxSeconds = 80)
    {
        for (int i = 0; i < maxSeconds * 60; i++)
        {
            if (condition())
                return true;
            await Frames(1);
        }

        return false;
    }

    protected async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    protected void Check(bool condition, string description)
    {
        GD.Print($"{(condition ? "ok    " : "FEHLER")} {description}");
        if (!condition)
            _failures++;
    }
}
