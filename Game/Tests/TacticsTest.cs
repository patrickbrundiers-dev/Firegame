using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Vehicles;
using FireCommand.Game.Incidents;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>Prüft die Rettung über die Steckleiter, Rückzug und Riegelstellung mit den Knöpfen des Spiels.</summary>
public partial class TacticsTest : SceneTest
{
    private static readonly string Engine = StarterFleet.Engine.Id;
    private static readonly string[] Attack = { "unit.01", "unit.02" };
    private static readonly string[] Water = { "unit.03", "unit.04" };

    private Incident Incident => Scene.Commands.Operations.Incident;
    private IncidentOperations Operations => Scene.Commands.Operations;

    protected override async Task Run()
    {
        Check(await Until(() => Incident.Phase == IncidentPhase.Active), "Der Alarm kommt von selbst");
        Select(Attack.Concat(Water).ToArray());
        Scene.Commands.Board(Engine);
        Check(await Until(() => Scene.Commands.Crew.CrewOf(Engine).Count == 4), "Vier Kräfte sitzen auf");
        Select(Engine);
        Scene.Commands.DriveToIncident();
        await Frames(30);
        Check(await Until(() => !Scene.Commands.Traffic.IsMoving(Engine)), "Das HLF ist vor Ort");
        Scene.Commands.Leave();
        await Frames(90);
        await Scene.Walkable.WaitUntilReady();

        Select(Attack);
        Check(ButtonNamed("Person über Steckleiter retten") == null, "Vor der Erkundung gibt es keinen Knopf für die Leiter");
        Press("Lage erkunden");
        Check(await Until(() => Incident.IsExplored), "Die Lage ist erkundet");
        await Frames(2);
        Check(((Control)Scene.FindChild("Lagebeurteilung", true, false)).Visible, "Die Lagebeurteilung ist zu sehen");
        await RescueByLadder();
        await RetreatAndShield();
    }

    private async Task RescueByLadder()
    {
        Select(Attack.Concat(Water).ToArray());
        await Frames(2);
        Press("Person über Steckleiter retten");
        CrewTask task = Operations.Tasks.Single();
        Check(await Until(() => task.RescueStage == WindowRescueStage.Climbing), "Die Leiter steht");
        await Frames(30);
        var ladder = (Node3D)Scene.FindChild("Steckleiter", true, false);
        Check(ladder.IsVisibleInTree(), "Die Leiter ist zu sehen");
        Check(Scene.Units[task.UnitIds[0]].FigureTransform.Origin.Y > 0.5f, "Eine Einsatzkraft steigt hinauf");
        Check(await Until(() => task.RescueStage == WindowRescueStage.ComingDown), "Die Person steigt auf die Leiter");
        await Frames(5);
        WindowRescueView view = Scene.FindChildren("Fensterrettung", "", true, false).OfType<WindowRescueView>().First(found => found.Person != null);
        Check(view.Person.Value.Origin.Y > 3, "Die Person ist auf der Leiter zu sehen");
        Check(await Until(() => Incident.Casualty.State == CasualtyState.Rescued), "Die Person ist gerettet");
        await Frames(5);
        Check(Scene.Units.Values.All(unit => unit.FigureTransform.Origin.Y < 0.5f), "Alle stehen wieder am Boden");
        Check(ButtonNamed("Person über Steckleiter retten") == null, "Der Knopf für die Leiter verschwindet");
    }

    private async Task RetreatAndShield()
    {
        Press("Löschangriff aufbauen");
        Check(await Until(() => Operations.Tasks.Any(task => task.IsInside)), "Ein Trupp geht ins Gebäude");
        await Frames(30);
        Press("Rückzug: alle aus dem Gebäude");
        Check(await Until(() => Operations.Tasks.All(task => !task.IsInside)), "Nach dem Rückzug ist niemand mehr im Gebäude");
        await Frames(5);
        Check(Attack.Concat(Water).All(id => Scene.Units[id].Visible), "Alle vier stehen vor dem Haus");
        Check(Operations.IsDefensive && ButtonNamed("Innenangriff (Atemschutz)") == null, "Während des Rückzugs gibt es keinen Innenangriff");
        Check(await Until(() => Operations.CanShield), "Das Feuer droht überzuspringen");
        await Frames(2);
        Press("Riegelstellung (Nachbarn kühlen)");
        Check(await Until(() => Incident.Fire.Cells.Any(cell => cell.Moisture > 0.3)), "Die Riegelstellung kühlt eine Wohnung neben dem Brand");
        Press("Innenangriff wieder freigeben");
        await Frames(2);
        Check(!Operations.IsDefensive && ButtonNamed("Innenangriff (Atemschutz)") != null, "Der Innenangriff ist wieder frei");
    }

    private void Select(params string[] ids) => Scene.Commands.Selection.Set(ids);

    private void Press(string text)
    {
        Button button = ButtonNamed(text);
        Check(button != null, $"Knopf „{text}“ ist da");
        button?.EmitSignal(BaseButton.SignalName.Pressed);
    }

    private Button ButtonNamed(string text) => Scene.FindChildren("*", nameof(Button), true, false).Cast<Button>()
        .FirstOrDefault(button => button.IsVisibleInTree() && button.Text == text && !button.IsQueuedForDeletion());
}
