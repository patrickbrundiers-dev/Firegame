using System;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.Navigation;
using FireCommand.Game.Presentation;
using FireCommand.Game.Vehicles;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>
/// Spielt eine Anfahrt mit simulierten Eingaben durch: einsteigen, fahren, absitzen, Drehleiter aufbauen.
/// Beendet Godot mit Code 0 bei Erfolg, sonst 1.
/// </summary>
public partial class VehicleTest : Node
{
    private static readonly string Engine = StarterFleet.Engine.Id;
    private static readonly string Ladder = StarterFleet.Ladder.Id;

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
            await Frames(60);

            await SelectVehicle();
            await BoardVehicles();
            await DriveToIncident();
            await LeaveAndWalkAroundVehicle();
            await RaiseLadder();
        }
        catch (Exception exception)
        {
            Check(false, exception.ToString());
        }

        GD.Print(_failures == 0 ? "VehicleTest: bestanden" : $"VehicleTest: {_failures} Fehler");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private async Task SelectVehicle()
    {
        await Click(ScreenOf(Engine), MouseButton.Left);
        Check(_scene.Commands.Selection.UnitIds.SequenceEqual(new[] { Engine }), "Linksklick wählt das HLF");
        Check(_scene.Vehicles[Engine].IsSelected, "Das HLF trägt den Auswahlrahmen");
    }

    private async Task BoardVehicles()
    {
        string[] engineCrew = { "unit.01", "unit.02", "unit.03", "unit.04" };
        string[] ladderCrew = { "unit.05", "unit.06" };
        _scene.Commands.Selection.Set(engineCrew);
        await Click(ScreenOf(Engine), MouseButton.Right);
        _scene.Commands.Selection.Set(ladderCrew);
        await Click(ScreenOf(Ladder), MouseButton.Right);

        bool aboard = await Until(() => _scene.Commands.Crew.CrewOf(Engine).SequenceEqual(engineCrew)
            && _scene.Commands.Crew.CrewOf(Ladder).SequenceEqual(ladderCrew));
        Check(aboard, "Rechtsklick auf Fahrzeuge lässt die Trupps einsteigen");
        Check(_scene.Units.Values.All(unit => !unit.Visible), "Eingestiegene Kräfte sind nicht mehr zu sehen");
    }

    private async Task DriveToIncident()
    {
        MapPoint incident = _scene.Layout.Roads.PositionOf(_scene.Layout.IncidentSites[0].RoadNodeId);
        _scene.Commands.Selection.Set(new[] { Engine, Ladder });
        _scene.StrategyCamera.LookAt(incident);
        await Frames(2);
        await Click(GetViewport().GetCamera3D().UnprojectPosition(incident.ToWorld()), MouseButton.Right);
        Check(Status(Engine) == OrderStatus.Executing && Status(Ladder) == OrderStatus.Executing, "Rechtsklick auf die Straße startet die Anfahrt");

        Check(await Until(() => Status(Engine) == OrderStatus.Completed && Status(Ladder) == OrderStatus.Completed), "Beide Fahrzeuge kommen an");
        await Frames(10);
        VehicleNode node = _scene.Vehicles[Engine];
        VehiclePose pose = _scene.Commands.Traffic.PoseOf(Engine);
        Check(node.GlobalPosition.DistanceTo(pose.Position.ToWorld()) < 0.05f, "Das Modell steht an der berechneten Stelle");
        Vector3 front = node.GlobalPosition - node.GlobalBasis.Z * 5;
        Check(front.DistanceTo(pose.Local(5, 0).ToWorld()) < 0.1f, "Das Modell zeigt in Fahrtrichtung");
    }

    private async Task LeaveAndWalkAroundVehicle()
    {
        _scene.Commands.Selection.Set(new[] { Engine });
        await Press(Key.V);
        string[] crew = { "unit.01", "unit.02", "unit.03", "unit.04" };
        Check(crew.All(id => _scene.Units[id].Visible), "Taste V lässt die Besatzung absitzen");
        Check(_scene.Commands.Selection.UnitIds.SequenceEqual(crew), "Die abgesessene Besatzung ist ausgewählt");
        await _scene.Walkable.WaitUntilReady();

        // Ziel auf der anderen Fahrzeugseite: Der Weg muss um das HLF herumführen.
        VehiclePose pose = _scene.Commands.Traffic.PoseOf(Engine);
        VehicleType type = StarterFleet.Engine.Type;
        _scene.Commands.CrewOrders.Move(new[] { "unit.01" }, pose.Local(0, -4));
        bool insideVehicle = false;
        bool arrived = await Until(() =>
        {
            Vector3 local = _scene.Vehicles[Engine].ToLocal(_scene.Units["unit.01"].GlobalPosition);
            insideVehicle |= Math.Abs(local.X) < type.Width / 2 && Math.Abs(local.Z) < type.Length / 2;
            return _scene.Commands.CrewOrders.LatestOrderOf("unit.01").Status == OrderStatus.Completed;
        });
        Check(arrived && !insideVehicle, "Einsatzkräfte gehen um das Fahrzeug herum");
    }

    private async Task RaiseLadder()
    {
        _scene.Commands.Selection.Set(new[] { Ladder });
        await Press(Key.L);
        Check(await Until(() => _scene.Commands.Ladders.StateOf(Ladder) == LadderState.Raised), "Taste L bringt die Drehleiter in Stellung");

        _scene.Commands.Move(new MapPoint(-60, 80));
        await Frames(30);
        Check(!_scene.Commands.Traffic.IsMoving(Ladder), "Mit aufgebauter Leiter fährt die DLK nicht los");
    }

    private OrderStatus? Status(string vehicleId) => _scene.Commands.VehicleOrders.LatestOrderOf(vehicleId)?.Status;

    private Vector2 ScreenOf(string vehicleId)
    {
        return GetViewport().GetCamera3D().UnprojectPosition(_scene.Vehicles[vehicleId].GlobalPosition + Vector3.Up * 2);
    }

    private async Task Click(Vector2 at, MouseButton button)
    {
        foreach (bool pressed in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = pressed }, true);
        await Frames(2);
    }

    private async Task Press(Key key)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true }, true);
        GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key }, true);
        await Frames(2);
    }

    private async Task<bool> Until(Func<bool> condition)
    {
        for (int i = 0; i < 4800; i++)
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
