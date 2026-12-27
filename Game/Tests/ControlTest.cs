using System;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application.Orders;
using FireCommand.Domain.Orders;
using FireCommand.Domain.World;
using FireCommand.Game.Navigation;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>
/// Bedient die Testszene mit simulierten Maus- und Tastatureingaben.
/// Beendet Godot mit Code 0 bei Erfolg, sonst 1.
/// </summary>
public partial class ControlTest : Node
{
    private DistrictScene _scene;
    private int _failures;

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        try
        {
            _scene = GD.Load<PackedScene>("res://Scenes/DistrictTest.tscn").Instantiate<DistrictScene>();
            AddChild(_scene);
            await _scene.Walkable.WaitUntilReady();
            await Frames(2);

            await SelectWithMouse();
            await SelectWithPanel();
            await MoveGroupAndPause();
            await CancelWithKey();
            await ReportUnreachableTarget();
            await ReportBlockadeOnTheWay();
        }
        catch (Exception exception)
        {
            Check(false, exception.ToString());
        }

        GD.Print(_failures == 0 ? "ControlTest: bestanden" : $"ControlTest: {_failures} Fehler");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private async Task SelectWithMouse()
    {
        await Click(ScreenOf("unit.01"));
        Check(IsSelected("unit.01"), "Linksklick wählt eine Einheit");
        Check(_scene.Units["unit.01"].IsSelected && !_scene.Units["unit.02"].IsSelected, "Nur sie trägt den Auswahlring");

        await Click(ScreenOf("unit.02"), ctrl: true);
        Check(IsSelected("unit.01", "unit.02"), "Strg+Klick ergänzt");
        await Click(ScreenOf("unit.01"), ctrl: true);
        Check(IsSelected("unit.02"), "Strg+Klick entfernt");

        Vector2[] positions = _scene.Units.Keys.Select(ScreenOf).ToArray();
        var topLeft = new Vector2(positions.Min(p => p.X) - 20, positions.Min(p => p.Y) - 20);
        var bottomRight = new Vector2(positions.Max(p => p.X) + 20, positions.Max(p => p.Y) + 20);
        await Drag(bottomRight, topLeft);
        Check(_scene.Commands.Selection.UnitIds.Count == 6, "Rahmen wählt alle, auch rückwärts gezogen");

        _scene.StrategyCamera.Rotate(90);
        await Frames(2);
        Check(_scene.Commands.Selection.UnitIds.Count == 6, "Auswahl bleibt bei Kamerabewegung erhalten");
        _scene.StrategyCamera.Rotate(-90);
        await Frames(2);

        await Click(topLeft - new Vector2(60, 0));
        Check(_scene.Commands.Selection.UnitIds.Count == 0, "Klick ins Leere hebt die Auswahl auf");

        _scene.StrategyCamera.Pan(5, 5);
        await Frames(2);
        await Click(ScreenOf("unit.05"), doubleClick: true);
        MapPoint unit = _scene.Units["unit.05"].GlobalPosition.ToMap();
        Check(_scene.StrategyCamera.Focus.DistanceTo(unit) < 0.1, "Doppelklick richtet die Kamera auf die Einheit");
    }

    private async Task SelectWithPanel()
    {
        var button = (Button)_scene.FindChild("squad_water", true, false);
        await Click(button.GetGlobalRect().GetCenter());
        Check(IsSelected("unit.03", "unit.04"), "Truppknopf wählt den ganzen Trupp");
    }

    private async Task MoveGroupAndPause()
    {
        _scene.Commands.Selection.Set(_scene.Units.Keys);
        MapPoint target = _scene.Units["unit.01"].GlobalPosition.ToMap();
        target = new MapPoint(target.X + 6, target.Z + 6);

        await Press(Key.Space);
        Vector3 before = _scene.Units["unit.01"].GlobalPosition;
        await Click(ScreenOf(target.ToWorld()), MouseButton.Right);
        await Frames(30);
        Check(Status("unit.01") == OrderStatus.Executing, "Auftrag lässt sich in der Pause erteilen");
        Check(_scene.Units["unit.01"].GlobalPosition == before, "In der Pause bewegt sich niemand");

        await Press(Key.Space);
        bool completed = await Until(() => _scene.Units.Keys.All(id => Status(id) == OrderStatus.Completed));
        Check(completed, "Alle sechs erreichen ihr Ziel");
        Vector3[] positions = _scene.Units.Values.Select(u => u.GlobalPosition).ToArray();
        bool atTarget = positions.All(p => p.ToMap().DistanceTo(target) < 3);
        Check(atTarget, "Sie stehen am angeklickten Ort");
        bool apart = positions.All(a => positions.Count(b => a.DistanceTo(b) < 1) == 1);
        Check(apart, "Am Ziel stehen sie mit Abstand");
    }

    private async Task CancelWithKey()
    {
        _scene.Commands.Selection.Set(new[] { "unit.01" });
        _scene.Commands.CrewOrders.Move(_scene.Commands.Selection.UnitIds, new MapPoint(50, 67));
        await Frames(10);
        await Press(Key.X);
        Vector3 stopped = _scene.Units["unit.01"].GlobalPosition;
        await Frames(10);
        Check(Status("unit.01") == OrderStatus.Cancelled, "Taste X bricht den Auftrag ab");
        Check(_scene.Units["unit.01"].GlobalPosition == stopped, "Die Einheit bleibt stehen");
    }

    private async Task ReportUnreachableTarget()
    {
        Building station = _scene.Layout.Buildings.Single(b => b.Id == _scene.Layout.Stations[0].BuildingId);
        _scene.Commands.CrewOrders.Move(new[] { "unit.02" }, station.Center);
        Check(Status("unit.02") == OrderStatus.Blocked, "Unerreichbares Ziel wird sofort gemeldet");
        Check(await Until(() => Status("unit.02") == OrderStatus.Failed), "Nach begrenzten Versuchen endet der Auftrag");
    }

    private async Task ReportBlockadeOnTheWay()
    {
        FirefighterNode unit = _scene.Units["unit.03"];
        MapPoint start = unit.GlobalPosition.ToMap();
        var target = new MapPoint(start.X, start.Z - 25);
        _scene.Commands.CrewOrders.Move(new[] { "unit.03" }, target);
        await Frames(10);

        Node3D fence = CreateFenceAround(target.ToWorld());
        _scene.City.AddChild(fence);
        await RebuildWalkableArea();
        Check(await Until(() => Status("unit.03") == OrderStatus.Blocked), "Blockade auf dem Weg wird gemeldet");

        _scene.City.RemoveChild(fence);
        fence.Free();
        await RebuildWalkableArea();
        Check(await Until(() => Status("unit.03") == OrderStatus.Completed), "Nach dem Räumen geht es weiter bis ans Ziel");
    }

    private async Task RebuildWalkableArea()
    {
        // Der Test läuft schneller als Echtzeit. Ohne Pause wäre die Figur vor dem Ende der Berechnung am Ziel.
        GetTree().Paused = true;
        _scene.Walkable.Build(_scene.City, _scene.Layout.Area);
        await _scene.Walkable.WaitUntilReady();
        GetTree().Paused = false;
    }

    private static Node3D CreateFenceAround(Vector3 center)
    {
        var fence = new Node3D();
        foreach (Vector3 side in new[] { Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back })
        {
            var wall = new StaticBody3D { Position = center + side * 4 + Vector3.Up };
            Vector3 size = side.X != 0 ? new Vector3(0.5f, 2, 9) : new Vector3(9, 2, 0.5f);
            wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
            fence.AddChild(wall);
        }

        return fence;
    }

    private OrderStatus? Status(string unitId) => _scene.Commands.CrewOrders.LatestOrderOf(unitId)?.Status;

    private bool IsSelected(params string[] unitIds) => _scene.Commands.Selection.UnitIds.SequenceEqual(unitIds);

    private Vector2 ScreenOf(string unitId) => ScreenOf(_scene.Units[unitId].GlobalPosition + Vector3.Up * 0.9f);

    private Vector2 ScreenOf(Vector3 position) => GetViewport().GetCamera3D().UnprojectPosition(position);

    private async Task Click(Vector2 at, MouseButton button = MouseButton.Left, bool ctrl = false, bool doubleClick = false)
    {
        foreach (bool pressed in new[] { true, false })
        {
            Push(new InputEventMouseButton
            {
                Position = at,
                GlobalPosition = at,
                ButtonIndex = button,
                Pressed = pressed,
                CtrlPressed = ctrl,
                DoubleClick = doubleClick && pressed
            });
        }

        await Frames(2);
    }

    private async Task Drag(Vector2 from, Vector2 to)
    {
        Push(new InputEventMouseButton { Position = from, GlobalPosition = from, ButtonIndex = MouseButton.Left, Pressed = true });
        Push(new InputEventMouseMotion { Position = to, GlobalPosition = to, ButtonMask = MouseButtonMask.Left });
        Push(new InputEventMouseButton { Position = to, GlobalPosition = to, ButtonIndex = MouseButton.Left });
        await Frames(2);
    }

    private async Task Press(Key key)
    {
        Push(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
        Push(new InputEventKey { Keycode = key, PhysicalKeycode = key });
        await Frames(2);
    }

    /// <summary>Positionen gelten im Spielbild, unabhängig von der Fenstergröße.</summary>
    private void Push(InputEvent input) => GetViewport().PushInput(input, true);

    private async Task<bool> Until(Func<bool> condition)
    {
        for (int i = 0; i < 1800; i++)
        {
            if (condition())
                return true;
            await Frames(1);
        }

        return false;
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(bool condition, string description)
    {
        GD.Print($"{(condition ? "ok    " : "FEHLER")} {description}");
        if (!condition)
            _failures++;
    }
}
