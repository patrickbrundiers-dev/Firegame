using System;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Game.City;
using FireCommand.Game.Incidents;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using FireCommand.Game.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.Stations;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>Spielt einen Dienst mit zwei Notrufen über die Leitstelle und prüft die sichtbaren Schäden.</summary>
public partial class DispatchTest : SceneTest
{
    private static readonly IncidentScenario Fire = IncidentCatalog.All.Single(s => s.Id == "incident.house-01");
    private static readonly IncidentScenario Emergency = IncidentCatalog.Medical.Single(s => s.Id == "incident.medical-02");

    private ControlCenter Center => Scene.Commands.Center;

    protected override Task Prepare() => Load(new Deployment(
        StarterCrew.Members.Concat(RescueService.Crew).Concat(PoliceService.Crew).ToList(),
        StationCatalog.Main.AllVehicles.Concat(RescueService.Station.Vehicles).Concat(PoliceService.Station.Vehicles).ToList(),
        1, new[] { new PlannedCall(2, Emergency), new PlannedCall(4, Fire) }));

    protected override async Task Run()
    {
        await WatchStation();
        await AnswerCalls();
        await CheckDressing();
        await CheckGroupsAndJumps();
        await CheckMast();
        CheckStationSignals();
        await CheckCordon();
        await SwitchToReserve();
        await BringPatientToClinic();
        await ShowDamage();
    }

    private Building Station => Scene.Layout.Buildings.Single(building => building.Kind == BuildingKind.FireStation && building.Id == "building.station-01");

    private FirefighterNode[] StationCrew => Scene.Units.Where(entry => Center.Life.IsInside(entry.Key) && Center.Life.BuildingOf(entry.Key) == Station.Id)
        .Select(entry => entry.Value).ToArray();

    private async Task WatchStation()
    {
        StationInterior interior = Scene.GetChildren().OfType<StationInterior>().Single(node => node.BuildingId == Station.Id);
        Scene.StrategyCamera.LookAt(new MapPoint(150, 80));
        await Frames(3);
        Check(!interior.IsOpen && StationCrew.Length > 0 && StationCrew.All(node => !node.Visible), "Aus der Ferne ist die Wache geschlossen");
        Scene.StrategyCamera.LookAt(Station.Center);
        await Frames(6);
        Check(interior.IsOpen && StationCrew.All(node => node.Visible && !node.WearsGear), "Aus der Nähe ist das Personal in Dienstkleidung zu sehen");
    }

    private async Task CheckDressing()
    {
        FirefighterNode[] crew = StationCrew;
        Check(await Until(() => crew.Any(node => node.Activity == FigureActivity.Dress), 40), "Nach dem Alarm zieht sich die Besatzung am Spind um");
        Check(await Until(() => crew.Any(node => Scene.Commands.Crew.VehicleOf(node.Unit.Id) != null), 40), "Danach steigt sie ein");
        await Frames(2);
        Check(crew.Where(node => Scene.Commands.Crew.VehicleOf(node.Unit.Id) != null).All(node => node.WearsGear), "Aufgesessen wird in Einsatzkleidung");
    }

    private async Task AnswerCalls()
    {
        Check(Scene.Commands.Traffic.IsInHall(RescueService.Ambulance1.Id), "Der Rettungswagen steht in der Halle");
        Check(await Until(() => Center.Reported.Count() == 2), "Zwei Notrufe gehen ein");
        await Frames(2);
        await ClickButton("Annehmen");
        Check(Center.IsAnswered(Center.All[0]) && !Center.IsAnswered(Center.All[1]), "Der ältere Notruf kommt zuerst dran");
        await ClickButton("Alarmieren");
        VehicleType[] sent = Center.VehiclesAt(Center.All[0]).Select(vehicle => vehicle.Type).ToArray();
        Check(sent.Length == 3 && sent.Any(type => type.CarriesPatients) && sent.Any(type => type.CarriesDoctor) && sent.Any(type => type.IsPolice),
            "Vorgeschlagen sind Rettungswagen, Notarzt und eine Streife");
        await ClickButton("Annehmen");
        Check(Center.Focused == Center.All[1], "Mit dem Annehmen wechselt die Lagetafel zum neuen Einsatz");
        await ClickButton("Alarmieren");
        Check(Center.VehiclesAt(Center.All[1]).Contains(StarterFleet.Engine), "Zum Brand fährt das HLF");
        StationGates rescueGates = Scene.GetChildren().OfType<StationGates>().Single(node => node.GlobalPosition.DistanceTo(Scene.Vehicles[RescueService.Ambulance1.Id].GlobalPosition) < 40);
        Check(await Until(() => rescueGates.OpeningOf(0) > 0.95f, 40), "Das Tor vor dem Rettungswagen geht auf");
    }

    private async Task CheckGroupsAndJumps()
    {
        string[] group = { StarterFleet.Engine.Id, RescueService.Ambulance1.Id };
        Scene.Commands.Selection.Set(group);
        await Press(Key.Key3, withControl: true);
        Scene.Commands.Selection.Set(Array.Empty<string>());
        await Press(Key.Key3);
        Check(Scene.Commands.Selection.UnitIds.SequenceEqual(group), "Strg und Ziffer merkt eine Gruppe, die Ziffer holt sie zurück");
        Scene.Commands.Selection.Set(Array.Empty<string>());

        IncidentOperations before = Center.Focused;
        await Press(Key.Tab);
        Check(Center.Focused != before, "Tab wechselt zum anderen Einsatz");
        Check(Scene.StrategyCamera.Focus.DistanceTo(Center.Focused.Incident.Entrance) < 1, "Die Kamera springt mit");
        await Press(Key.Tab);
        Check(Center.Focused == before, "Noch einmal Tab führt zurück");
        Witness witness = Scene.FindChildren("Zeuge*", nameof(Node3D), true, false).OfType<Witness>().SingleOrDefault();
        Check(witness?.Visible == (Center.All[1].Incident.HasWitness ? true : null), "Ein Zeuge steht nur dort, wo es einen gibt");
    }

    private void CheckStationSignals()
    {
        var signals = (TrafficSignals)Scene.City.FindChild("Ampeln", true, false);
        foreach (StationSignal signal in Scene.Civil.StationSignals)
        {
            Node3D[] lamps = Enumerable.Range(0, 2).Select(color => signals.GetNodeOrNull<Node3D>($"Wachampel{color}-{signal.StationId}".ValidateNodeName())).ToArray();
            signals.ShowStation(signal.StationId, StationSignalPhase.Red);
            Check(lamps[0]?.Visible == true && lamps[1]?.Visible == false, $"Die Ampel vor {signal.StationId} zeigt Rot");
            signals.ShowStation(signal.StationId, StationSignalPhase.Dark);
            Check(lamps.All(lamp => lamp?.Visible == false), "Ohne Alarm ist sie dunkel");
            signals.ShowStation(signal.StationId, signal.Phase);
        }
    }

    private async Task CheckMast()
    {
        VehicleNode engine = Scene.Vehicles[StarterFleet.Engine.Id];
        Check(engine.Body.HasNode("Heckwarnlicht") && engine.Body.HasNode("Lichtmast"), "Das HLF hat Heckwarnlicht und Lichtmast");
        Check(!Scene.Vehicles[StarterFleet.Ladder.Id].HasNode("Lichtmast"), "Die Drehleiter hat keinen Lichtmast");

        LightMast mast = LightMast.Create(Vector3.Zero);
        AddChild(mast);
        for (int second = 0; second < 4; second++)
            mast.Show(isWanted: true, isDriving: false, 1);
        Check(mast.Visible && mast.Extension is > 0 and < 1 && mast.Light <= 0, "Nach dem Start des Stromerzeugers fährt der Mast aus, noch ohne Licht");
        for (int second = 0; second < 8; second++)
            mast.Show(isWanted: true, isDriving: false, 1);
        Check(mast.Light >= 1 && mast.Head.Y > 3, "Ausgefahren leuchtet er");
        for (int second = 0; second < 3; second++)
            mast.Show(isWanted: true, isDriving: true, 1);
        Check(!mast.Visible && mast.Light <= 0, "Beim Losfahren ist er wieder unten");
        mast.QueueFree();
        await Frames(1);
    }

    private async Task CheckCordon()
    {
        IncidentOperations operations = Center.All[1];
        Vehicle patrol = Center.VehiclesAt(operations).FirstOrDefault(vehicle => vehicle.Type.IsPolice);
        Check(patrol != null, "Zum Brand fährt auch eine Streife");
        var onlookers = Scene.FindChildren("Schaulustige*", nameof(Node3D), true, false).Cast<Onlookers>()
            .MinBy(node => node.GlobalPosition.DistanceTo(operations.Incident.Entrance.ToWorld()));
        var tape = onlookers.GetNode<Node3D>(Onlookers.Tape);
        Check(!onlookers.Visible, "Anfangs steht niemand im Weg");
        Check(await Until(() => operations.Incident.IsCordoned, 120), "Die Streife sperrt von selbst ab");
        await Frames(2);
        Check(onlookers.Visible && tape.Visible, "Die Schaulustigen stehen hinter dem Absperrband");
        MapArea area = operations.Incident.Area;
        Check(!GroundPlan.Contains(area, onlookers.GlobalPosition.ToMap(), 12), "Sie halten Abstand zur Einsatzstelle");
    }

    private async Task SwitchToReserve()
    {
        string tanker = StarterFleet.Tanker.Id;
        Check(Scene.Commands.Traffic.IsInHall(tanker), "Das TLF steht in der Halle");
        string donor = Center.DonorOf(tanker);
        await ClickButton("Hausbrand");
        await ClickButton("Kräfte nachalarmieren");
        if (donor != null)
        {
            Button button = ButtonOf(StarterFleet.Tanker.Type.Name);
            Check(button?.Text.Contains("Besatzung von") == true, "Die Leitstelle zeigt, wer das TLF besetzt");
            await Click(button.GetGlobalRect().GetCenter(), MouseButton.Left);
            await ClickButton("Alarmieren");
            StationGates gates = Scene.GetChildren().OfType<StationGates>().MinBy(node => node.GlobalPosition.DistanceTo(Scene.Vehicles[tanker].GlobalPosition));
            Check(await Until(() => gates.OpeningOf(0) > 0.95f, 60), "Das Tor der Reservehalle geht auf");
            Check(await Until(() => !Scene.Commands.Traffic.IsInHall(tanker), 60), "Das TLF rückt mit dem gewechselten Trupp aus");
        }
        else
        {
            Check(false, "Ein Trupp der Wache kann auf das TLF wechseln");
        }
    }

    private async Task BringPatientToClinic()
    {
        IncidentOperations operations = Center.All[0];
        Patient patient = operations.Incident.Patient;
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

    private Button ButtonOf(string text) => Scene.FindChildren("*", nameof(Button), true, false).Cast<Button>()
        .FirstOrDefault(b => b.IsVisibleInTree() && NameOf(b).StartsWith(text, StringComparison.Ordinal));

    private async Task ClickButton(string text)
    {
        Button button = ButtonOf(text);
        Check(button != null, $"Knopf „{text}“ ist vorhanden");
        if (button != null)
            await Click(button.GetGlobalRect().GetCenter(), MouseButton.Left);
        await Frames(2);
    }
}
