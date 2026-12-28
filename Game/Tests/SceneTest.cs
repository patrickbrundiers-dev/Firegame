using System;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Management;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>
/// Grundlage für Tests der ganzen Spielszene mit simulierten Eingaben.
/// Beendet Godot mit Code 0 bei Erfolg, sonst 1.
/// </summary>
public abstract partial class SceneTest : Node
{
    private const int FramesToSettle = 5;

    private int _failures;

    protected DistrictScene Scene { get; private set; }

    /// <summary>Lädt einen Einsatz und ersetzt den vorherigen.</summary>
    protected async Task Load(Deployment deployment)
    {
        Scene?.QueueFree();
        Scene = GD.Load<PackedScene>("res://Scenes/DistrictTest.tscn").Instantiate<DistrictScene>();
        Scene.Deployment = deployment;
        AddChild(Scene);
        // Je nach Rechner dauert das Laden verschieden viele Bilder. Der Dienst beginnt erst danach.
        GetTree().Paused = true;
        await Scene.Walkable.WaitUntilReady();
        GetTree().Paused = false;
        // Fahrzeuge erreichen ihren Platz im ersten Bild, die Physik kennt sie kurz danach.
        await Frames(FramesToSettle);
    }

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
        SceneTree tree = GetTree();
        tree.Paused = false;
        await GameExit.Quit(tree, this, _failures == 0 ? 0 : 1);
    }

    /// <summary>Startet den Einsatz mit voller Besetzung ohne Umweg über die Wache.</summary>
    protected virtual Task Prepare() => Load(Deployment.Starter());

    protected abstract Task Run();

    protected Vector2 ScreenOf(string vehicleId) => ScreenOf(Scene.Vehicles[vehicleId].GlobalPosition + Vector3.Up * 2);

    protected Vector2 ScreenOf(Vector3 position) => GetViewport().GetCamera3D().UnprojectPosition(position);

    protected async Task Click(Vector2 at, MouseButton button)
    {
        foreach (bool pressed in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = pressed }, true);
        await Frames(2);
    }

    /// <summary>Öffnet mit einem Rechtsklick das Einsatzmenü und wählt einen Eintrag.</summary>
    protected async Task ChooseAt(Vector3 place, string entry)
    {
        Scene.StrategyCamera.LookAt(place.ToMap());
        await Frames(2);
        await Click(ScreenOf(place), MouseButton.Right);
        var menu = (ContextMenu)Scene.FindChild("Menue", true, false);
        Button button = menu.FindChildren("*", nameof(Button), true, false).Cast<Button>().SingleOrDefault(b => b.Text == entry);
        if (menu.Visible && button != null)
            await Click(button.GetGlobalRect().GetCenter(), MouseButton.Left);
        Check(button != null && !menu.Visible, $"Menüpunkt „{entry}“ lässt sich wählen");
    }

    protected async Task Press(Key key, bool withControl = false)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true, CtrlPressed = withControl }, true);
        GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key }, true);
        await Frames(2);
    }

    protected Button ButtonNamed(string text) => Scene.FindChildren("*", nameof(Button), true, false).Cast<Button>()
        .FirstOrDefault(button => button.IsVisibleInTree() && NameOf(button) == text && !button.IsQueuedForDeletion());

    /// <summary>Knöpfe mit Icon tragen ihren Namen nur im Hinweis.</summary>
    protected static string NameOf(Button button) => button.Text.Length > 0 ? button.Text : button.TooltipText.Split('\n')[0];

    protected void Press(string text)
    {
        Button button = ButtonNamed(text);
        Check(button is { Disabled: false }, $"Knopf „{text}“ ist da und geht");
        button?.EmitSignal(BaseButton.SignalName.Pressed);
    }

    protected async Task<bool> Until(Func<bool> condition, int maxSeconds = 80)
    {
        for (int i = 0; i < maxSeconds * 60; i++)
        {
            if (condition())
                return true;
            await Frames(1);
        }

        PrintSituation();
        return false;
    }

    /// <summary>Hilft bei der Fehlersuche, wenn eine Bedingung nicht eintritt.</summary>
    private void PrintSituation()
    {
        if (!IsInstanceValid(Scene))
            return;

        TacticalCommands commands = Scene.Commands;
        foreach ((string id, FirefighterNode unit) in Scene.Units)
            GD.Print($"       {id} {unit.State} {unit.GlobalPosition} {commands.CrewOrders.LatestOrderOf(id)?.Status}"
                + $" {commands.Operations.TaskOf(id)?.Kind} {commands.Operations.TaskOf(id)?.Phase}");
        foreach (FireCell cell in commands.Operations.Incident.Fire.Cells.Where(c => c.State != FireCellState.Intact))
            GD.Print($"       {cell.Floor}/{cell.Column} {cell.State} {cell.Intensity:0.00}");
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
