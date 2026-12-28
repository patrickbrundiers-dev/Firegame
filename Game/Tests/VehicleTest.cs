using System;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.Navigation;
using FireCommand.Game.Presentation;
using FireCommand.Game.City;
using FireCommand.Game.Vehicles;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>
/// Spielt eine Anfahrt mit simulierten Eingaben durch: einsteigen, fahren, absitzen, Drehleiter aufbauen.
/// </summary>
public partial class VehicleTest : SceneTest
{
    private static readonly string Engine = StarterFleet.Engine.Id;
    private static readonly string Ladder = StarterFleet.Ladder.Id;

    protected override async Task Run()
    {
        await SelectVehicle();
        await BoardVehicles();
        await DriveToIncident();
        await LeaveAndWalkAroundVehicle();
        await RaiseLadder();
        await DriveOverMeadow();
    }

    private async Task SelectVehicle()
    {
        Check(Scene.GetChildren().OfType<StationGates>().First().OpeningOf(0) == 0, "Das HLF steht hinter geschlossenem Tor");
        await Click(ScreenOf(Engine), MouseButton.Left);
        Check(Scene.Commands.Selection.UnitIds.SequenceEqual(new[] { Engine }), "Linksklick wählt das HLF");
        Check(Scene.Vehicles[Engine].IsSelected, "Das HLF trägt den Auswahlrahmen");
    }

    private async Task BoardVehicles()
    {
        string[] engineCrew = { "unit.01", "unit.02", "unit.03", "unit.04" };
        string[] ladderCrew = { "unit.05", "unit.06" };
        Scene.Commands.Selection.Set(engineCrew);
        await Click(ScreenOf(Engine), MouseButton.Right);
        Scene.Commands.Selection.Set(ladderCrew);
        await Click(ScreenOf(Ladder), MouseButton.Right);

        bool aboard = await Until(() => Scene.Commands.Crew.CrewOf(Engine).SequenceEqual(engineCrew)
            && Scene.Commands.Crew.CrewOf(Ladder).SequenceEqual(ladderCrew));
        Check(aboard, "Rechtsklick auf Fahrzeuge lässt die Trupps einsteigen");
        Check(Scene.Units.Values.All(unit => !unit.Visible), "Eingestiegene Kräfte sind nicht mehr zu sehen");
        VehicleNode engine = Scene.Vehicles[Engine];
        Check(await Until(() => engine.DoorOpening > 0.9f), "Zum Einsteigen gehen die Türen auf");
        Check(await Until(() => engine.DoorOpening == 0), "Danach schließen sich die Türen");
    }

    private async Task DriveToIncident()
    {
        MapPoint incident = Scene.Layout.Roads.PositionOf(Scene.Layout.IncidentSites[0].RoadNodeId);
        Scene.Commands.Selection.Set(new[] { Engine, Ladder });
        Scene.StrategyCamera.LookAt(incident);
        await Frames(2);
        await Click(GetViewport().GetCamera3D().UnprojectPosition(incident.ToWorld()), MouseButton.Right);
        Check(Status(Engine) == OrderStatus.Executing && Status(Ladder) == OrderStatus.Executing, "Rechtsklick auf die Straße startet die Anfahrt");

        StationGates gates = Scene.GetChildren().OfType<StationGates>().First();
        MapPoint bay = Scene.Commands.Traffic.HomeOf(Engine);
        float openingWhilePassing = 1;
        Check(await Until(() =>
        {
            double way = Scene.Commands.Traffic.PoseOf(Engine).Position.DistanceTo(bay);
            if (way is > 1 and < 12)
                openingWhilePassing = Math.Min(openingWhilePassing, gates.OpeningOf(0));
            return Status(Engine) == OrderStatus.Completed && Status(Ladder) == OrderStatus.Completed;
        }), "Beide Fahrzeuge kommen an");
        Check(openingWhilePassing > 0.9f, "Das HLF fährt erst durch das Tor, wenn es offen ist");
        Check(gates.OpeningOf(0) == 0 && gates.OpeningOf(1) == 0, "Nach der Ausfahrt schließen sich die Tore");
        await Frames(10);
        VehicleNode node = Scene.Vehicles[Engine];
        VehiclePose pose = Scene.Commands.Traffic.PoseOf(Engine);
        Check(node.GlobalPosition.DistanceTo(pose.Position.ToWorld()) < 0.05f, "Das Modell steht an der berechneten Stelle");
        Vector3 front = node.GlobalPosition - node.GlobalBasis.Z * 5;
        Check(front.DistanceTo(pose.Local(5, 0).ToWorld()) < 0.1f, "Das Modell zeigt in Fahrtrichtung");
        Check(node.FindChildren("RadHinten*", owned: false).Cast<Node3D>().All(wheel => Mathf.Abs(wheel.Rotation.X) > 0.001f), "Die Räder haben sich gedreht");
    }

    private async Task LeaveAndWalkAroundVehicle()
    {
        Scene.Commands.Selection.Set(new[] { Engine });
        await Press(Key.V);
        string[] crew = { "unit.01", "unit.02", "unit.03", "unit.04" };
        Check(crew.All(id => Scene.Units[id].Visible), "Taste V lässt die Besatzung absitzen");
        Check(Scene.Commands.Selection.UnitIds.SequenceEqual(crew), "Die abgesessene Besatzung ist ausgewählt");
        Check(await Until(() => crew.All(id => Scene.Units[id].FigureTransform.Origin.DistanceTo(Scene.Units[id].GlobalPosition) < 0.05f)), "Die Figuren steigen aus und gehen auf ihre Plätze");
        await Scene.Walkable.WaitUntilReady();

        // Ziel auf der anderen Fahrzeugseite: Der Weg muss um das HLF herumführen.
        VehiclePose pose = Scene.Commands.Traffic.PoseOf(Engine);
        VehicleType type = StarterFleet.Engine.Type;
        Scene.Commands.CrewOrders.Move(new[] { "unit.01" }, pose.Local(0, -4));
        bool insideVehicle = false;
        bool arrived = await Until(() =>
        {
            Vector3 local = Scene.Vehicles[Engine].ToLocal(Scene.Units["unit.01"].GlobalPosition);
            insideVehicle |= Math.Abs(local.X) < type.Width / 2 && Math.Abs(local.Z) < type.Length / 2;
            return Scene.Commands.CrewOrders.LatestOrderOf("unit.01").Status == OrderStatus.Completed;
        });
        Check(arrived && !insideVehicle, "Einsatzkräfte gehen um das Fahrzeug herum");
    }

    private async Task RaiseLadder()
    {
        Scene.Commands.Selection.Set(new[] { Ladder });
        await Press(Key.L);
        Check(await Until(() => Scene.Commands.Ladders.StateOf(Ladder) == LadderState.Raised), "Taste L bringt die Drehleiter in Stellung");

        Scene.Commands.Move(new MapPoint(-60, 80));
        await Frames(30);
        Check(!Scene.Commands.Traffic.IsMoving(Ladder), "Mit aufgebauter Leiter fährt die DLK nicht los");
    }

    private async Task DriveOverMeadow()
    {
        string[] crew = { "unit.01", "unit.02", "unit.03", "unit.04" };
        Scene.Commands.Selection.Set(crew);
        await Click(ScreenOf(Engine), MouseButton.Right);
        Check(await Until(() => Scene.Commands.Crew.CrewOf(Engine).Count == crew.Length), "Die Besatzung sitzt wieder auf");
        await Until(() => Scene.Commands.Operations.Incident.Phase == IncidentPhase.Active);

        Scene.Commands.Selection.Set(new[] { Engine });
        MapPoint entrance = Scene.Commands.Operations.Incident.Entrance;
        double before = Scene.Commands.Traffic.PoseOf(Engine).Position.DistanceTo(entrance);
        Scene.Commands.DriveCloser();
        Check(await Until(() => Status(Engine) == OrderStatus.Completed && !Scene.Commands.Traffic.IsMoving(Engine)), "„Nah heranfahren“ bringt das HLF ans Ziel");
        double after = Scene.Commands.Traffic.PoseOf(Engine).Position.DistanceTo(entrance);
        Check(Scene.Commands.Traffic.IsOnGround(Engine) && after < before - 5 && after < 25, $"Das HLF steht auf der Wiese vor dem Haus ({before:0} m, jetzt {after:0} m)");
    }

    private OrderStatus? Status(string vehicleId) => Scene.Commands.VehicleOrders.LatestOrderOf(vehicleId)?.Status;
}
