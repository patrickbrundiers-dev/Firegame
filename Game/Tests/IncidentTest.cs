using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.Incidents;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>
/// Spielt den ersten Brandeinsatz vom Alarm bis zur Bewertung nur mit Mausklicks und Tasten durch.
/// </summary>
public partial class IncidentTest : SceneTest
{
    private static readonly string Engine = StarterFleet.Engine.Id;
    private static readonly string Ladder = StarterFleet.Ladder.Id;
    private static readonly string[] Attack = { "unit.01", "unit.02" };
    private static readonly string[] Water = { "unit.03", "unit.04" };
    private static readonly string[] Hose = { "unit.05", "unit.06" };

    private Incident Incident => Scene.Commands.Operations.Incident;
    private IncidentOperations Operations => Scene.Commands.Operations;

    protected override async Task Run()
    {
        Check(await Until(() => Incident.Phase == IncidentPhase.Active), "Der Alarm kommt von selbst");
        await DriveToIncident();
        await Explore();
        await RescueAndExtinguish();
        await Finish();
    }

    private async Task DriveToIncident()
    {
        Select(Attack.Concat(Water).ToArray());
        await Click(ScreenOf(Engine), MouseButton.Right);
        Select(Hose);
        await Click(ScreenOf(Ladder), MouseButton.Right);
        Check(await Until(() => Scene.Units.Values.All(unit => !unit.Visible)), "Alle sitzen auf");

        MapPoint target = Scene.Layout.Roads.PositionOf(Scene.Layout.IncidentSites[0].RoadNodeId);
        Select(Engine, Ladder);
        Scene.StrategyCamera.LookAt(target);
        await Frames(2);
        await Click(ScreenOf(target.ToWorld()), MouseButton.Right);
        Check(await Until(() => Status(Engine) == OrderStatus.Completed && Status(Ladder) == OrderStatus.Completed), "Beide Fahrzeuge kommen an");
        await Press(Key.V);
        Check(Scene.Units.Values.All(unit => unit.Visible), "Alle sitzen ab");
        await Scene.Walkable.WaitUntilReady();
    }

    private async Task Explore()
    {
        Select(Attack);
        await ChooseAtBuilding("Lage erkunden");
        Check(await Until(() => Incident.IsExplored), "Die Erkundung findet die Person");
        Check(Incident.Casualty.State == CasualtyState.Located, "Die Person lebt noch");
    }

    private async Task RescueAndExtinguish()
    {
        Select(Attack);
        await ChooseAtBuilding("Person retten (Atemschutz)");
        Select(Water.Concat(Hose).ToArray());
        await ChooseAtBuilding("Löschangriff aufbauen");

        Check(await Until(() => Operations.IsInside("unit.01") && !Scene.Units["unit.01"].Visible), "Der Angriffstrupp geht ins Gebäude");
        await Frames(2);
        InteriorView interior = Scene.FindChildren("Innenansicht", "", true, false).OfType<InteriorView>().First(view => view.OpenFloor != null);
        Check(interior.Shows("unit.01") && interior.Shows("unit.02"), "Das Haus öffnet sich, der Trupp ist darin zu sehen");
        Check(await Until(() => Operations.Distributor != null), "Der Verteiler steht");
        await Frames(2);
        var manifold = (Node3D)Scene.FindChild("Verteiler", true, false);
        Check(manifold.Visible && manifold.GlobalPosition.DistanceTo(Operations.Distributor.Position.ToWorld()) < 0.1f, "Der Verteiler ist zu sehen");
        Check(await Until(() => Operations.Distributor is { IsConnected: true, Lines: > 0 }), "Die Leitungen am Verteiler liegen");
        Check(await Until(() => Operations.Water.Hydrants.ContainsKey(Engine)), "Der Hydrant versorgt das HLF");
        Check(await Until(() => Incident.Casualty.State == CasualtyState.Rescued), "Der Angriffstrupp rettet die Person");
        Check(Scene.Units["unit.01"].Visible, "Der Trupp steht wieder vor dem Haus");

        Check(await Until(() => Operations.Tasks.Any(task => task.IsSpraying) || !Incident.Fire.IsBurning), "Der Löschangriff gibt Wasser ab");
        // Vorher kühlt der Trupp von der Tür aus und öffnet ein Fenster für den Rauch.
        Check(await Until(() => Operations.Fan != null, maxSeconds: 120), "Danach steht der Lüfter vor dem Eingang");
        await Frames(2);
        Check(Scene.FindChildren("Luefter", "", true, false).OfType<Node3D>().Any(fan => fan.Visible), "Der Lüfter ist zu sehen");
    }

    private async Task Finish()
    {
        Check(await Until(() => Incident.Phase == IncidentPhase.Closed, maxSeconds: 400), "Feuer aus, der Einsatz endet");
        IncidentReport report = Incident.Report;
        GD.Print($"       {report.Points} Punkte, {report.Seconds:0} s, Schaden {report.Damage:P0}, {report.Liters:0} l, "
            + $"{report.EmergencyRetreats} Notrückzüge, Person bei {Incident.Casualty.Health:P0}");
        Check(report.PersonRescued && report.Points >= 80, "Die Bewertung belohnt den gelungenen Einsatz");
        await Frames(5);
        Check(Scene.FindChildren("Innenansicht", "", true, false).OfType<InteriorView>().All(view => view.OpenFloor == null), "Das Haus ist wieder geschlossen");
        Check(Scene.Units.Values.All(unit => unit.Visible), "Alle sind aus dem Gebäude zurück");
        Check(!Operations.Water.HasHoses(Engine), "Die Schläuche sind abgebaut");
    }

    private Task ChooseAtBuilding(string entry)
    {
        Building building = Scene.Layout.Buildings.Single(b => b.Id == Incident.Site.BuildingId);
        return ChooseAt(building.Center.ToWorld((float)building.Height - 1), entry);
    }

    private void Select(params string[] ids) => Scene.Commands.Selection.Set(ids);

    private OrderStatus? Status(string vehicleId) => Scene.Commands.VehicleOrders.LatestOrderOf(vehicleId)?.Status;
}
