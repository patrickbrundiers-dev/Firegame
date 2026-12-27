using System;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Game.City;
using FireCommand.Game.Incidents;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>Spielt einen Dienst mit zwei Notrufen über die Leitstelle und prüft die sichtbaren Schäden.</summary>
public partial class DispatchTest : SceneTest
{
    private static readonly IncidentScenario Fire = IncidentCatalog.All.Single(s => s.Id == "incident.house-01");
    private static readonly IncidentScenario Emergency = IncidentCatalog.Medical.Single(s => s.Id == "incident.medical-02");

    private ControlCenter Center => Scene.Commands.Center;

    protected override Task Prepare() => Load(new Deployment(
        StarterCrew.Members.Concat(RescueService.Crew).ToList(),
        new[] { StarterFleet.Engine, StarterFleet.Ladder }.Concat(RescueService.Station.Vehicles).ToList(),
        1, new[] { new PlannedCall(2, Emergency), new PlannedCall(4, Fire) }));

    protected override async Task Run()
    {
        await AnswerCalls();
        await BringPatientToClinic();
        await ShowDamage();
    }

    private async Task AnswerCalls()
    {
        Check(Scene.Commands.Traffic.IsInHall(RescueService.Ambulance1.Id), "Der Rettungswagen steht in der Halle");
        Check(await Until(() => Center.Reported.Count() == 2), "Zwei Notrufe gehen ein");
        await Frames(2);
        await ClickButton("Annehmen");
        Check(Center.IsAnswered(Center.All[0]) && !Center.IsAnswered(Center.All[1]), "Der ältere Notruf kommt zuerst dran");
        await ClickButton("Alarmieren");
        Check(Center.VehiclesAt(Center.All[0]).Count() == 2, "Vorgeschlagen sind Rettungswagen und Notarzt");
        await ClickButton("Annehmen");
        Check(Center.Focused == Center.All[1], "Mit dem Annehmen wechselt die Lagetafel zum neuen Einsatz");
        await ClickButton("Alarmieren");
        Check(Center.VehiclesAt(Center.All[1]).Contains(StarterFleet.Engine), "Zum Brand fährt das HLF");
    }

    private async Task BringPatientToClinic()
    {
        IncidentOperations operations = Center.All[0];
        Patient patient = operations.Incident.Patient;
        StationGates gates = Scene.GetChildren().OfType<StationGates>().Single(node => node.GlobalPosition.DistanceTo(Scene.Vehicles[RescueService.Ambulance1.Id].GlobalPosition) < 40);
        Check(await Until(() => gates.OpeningOf(0) > 0.95f, 40), "Das Tor vor dem Rettungswagen geht auf");
        FigureModel lying = FindFigure(operations);
        Check(lying.IsVisibleInTree() && lying.GlobalBasis.Y.Y < 0.1f, "Der Patient liegt am Einsatzort");
        Check(await Until(() => patient.IsReadyForTransport && patient.Care >= 1, 150), "Der Rettungsdienst versorgt den Patienten selbstständig");

        await ClickButton("Medizinischer Notfall");
        Check(Center.Focused == operations, "Ein Klick in der Leitstelle wechselt den Einsatz");
        Scene.Commands.Selection.Set(new[] { Center.VehiclesAt(operations).First(vehicle => vehicle.Type.CarriesPatients).Id });
        await Frames(2);
        await ClickButton("In den Rettungswagen bringen");
        Check(await Until(() => operations.Tasks.Any(task => task.CarriesStretcher), 40), "Die Trage kommt zum Einsatz");
        await Frames(2);
        Check(Scene.FindChildren("Trage*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>().Any(node => node.Visible), "Die Trage ist zu sehen");
        Check(await Until(() => patient.State == PatientState.Delivered, 200), "Der Rettungswagen bringt den Patienten in die Klinik");
        await Frames(2);
        Check(!lying.IsVisibleInTree(), "Am Einsatzort liegt niemand mehr");
    }

    private async Task ShowDamage()
    {
        IncidentOperations operations = Center.All[1];
        Check(await Until(() => operations.Incident.Fire.HasCollapsed, 900), "Ohne Löschangriff stürzt das Dach ein");
        await Frames(2);
        Check(Scene.City.FindChildren("Dachreste", nameof(MeshInstance3D), true, false).Count == 1, "Vom Dach bleiben verkohlte Reste");
        Check(Scene.City.FindChildren(BuildingBuilder.Roof, nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>().Count(roof => !roof.Visible) == 1, "Nur dieses Dach verschwindet");
    }

    private FigureModel FindFigure(IncidentOperations operations) => Scene.FindChildren("*", nameof(Node3D), true, false).OfType<FigureModel>()
        .MinBy(figure => figure.GlobalPosition.DistanceTo(operations.Incident.PatientPlace.ToWorld()));

    private async Task ClickButton(string text)
    {
        Button button = Scene.FindChildren("*", nameof(Button), true, false).Cast<Button>()
            .FirstOrDefault(b => b.IsVisibleInTree() && b.Text.StartsWith(text, StringComparison.Ordinal));
        Check(button != null, $"Knopf „{text}“ ist vorhanden");
        if (button != null)
            await Click(button.GetGlobalRect().GetCenter(), MouseButton.Left);
        await Frames(2);
    }
}
