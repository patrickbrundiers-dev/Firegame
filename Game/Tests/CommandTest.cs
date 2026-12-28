using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>Prüft im laufenden Spiel, dass Gruppenführer und Einsatzleiter selbstständig absitzen, erkunden und führen.</summary>
public partial class CommandTest : SceneTest
{
    private static readonly string Engine = StarterFleet.Engine.Id;
    private static readonly string Car = CommandService.CommandCar.Id;
    private static readonly string Leader = StationCatalog.Main.Leader.Id;

    private ControlCenter Center => Scene.Commands.Center;
    private IncidentOperations Operations => Scene.Commands.Operations;

    protected override Task Prepare() => Load(new Deployment(
        StarterCrew.Members.Append(StationCatalog.Main.Leader).Concat(CommandService.Crew).ToList(),
        new[] { StarterFleet.Engine, StarterFleet.Ladder, CommandService.CommandCar }, 1,
        new[] { new PlannedCall(1, IncidentCatalog.First) }));

    protected override async Task Run()
    {
        await Scene.Walkable.WaitUntilReady();
        Check(await Until(() => Operations.Incident.Phase == IncidentPhase.Active), "Der Notruf kommt");
        Center.Answer(Operations);
        Center.Dispatch(new[] { Engine, Car }, Operations);
        Check(await Until(() => Operations.Tasks.Any(task => task.Kind == CrewTaskKind.Explore), 150), "Die erste Führungskraft am Ort sitzt ab und erkundet");
        Check(await Until(() => Operations.Incident.IsExplored, 90), "Die Lage ist erkundet");
        Check(await Until(() => Operations.TaskOf(Leader) is { Kind: CrewTaskKind.Lead, Phase: CrewTaskPhase.Working }, 60), "Danach führt er");
        Check(Scene.Commands.Crew.CrewOf(Engine).Count == 4, "Die Trupps bleiben bis zum Befehl sitzen");
        Check(await Until(() => Operations.HasCommandPost, 90), "Die Führungsstelle steht am ELW");
        var vest = (MeshInstance3D)Scene.Units[Leader].FindChild("Weste", true, false);
        Check(vest != null && vest.Mesh.GetSurfaceCount() == 1 && vest.IsVisibleInTree(), "Die Weste des Gruppenführers ist zu sehen");

        Scene.Commands.Selection.Set(CommandService.Crew.Select(unit => unit.Id));
        await Frames(2);
        Check(ButtonNamed("Einsatz führen") != null && ButtonNamed("Außenangriff") == null, "Führungskräfte bekommen eigene Befehle");
        Scene.Commands.Selection.Set(new[] { Engine });
        Press("Löschangriff aufbauen");
        Check(await Until(() => Operations.Distributor?.Lines > 1, 120), "Die Trupps bauen den Löschangriff auf");
        Check(Operations.TaskOf(Leader)?.Kind == CrewTaskKind.Lead, "Der Gruppenführer führt dabei weiter");

        Center.SendHome(new[] { Car });
        Check(await Until(() => Scene.Commands.Crew.CrewOf(Car).Count == 2, 60), "Der Führungstrupp sitzt wieder auf");
        Check(await Until(() => Scene.Commands.Traffic.IsAtStation(Car), 150), "Der ELW ist zurück an der Wache");
        Check(!Operations.HasCommandPost, "Die Führungsstelle ist aufgelöst");
    }
}
