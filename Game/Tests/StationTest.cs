using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Domain.Units;
using FireCommand.Application.Incidents;
using FireCommand.Application.Dispatch;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>
/// Prüft die Wache mit simulierten Mausklicks: Entscheidungen, Spielstand und Wirkung auf den nächsten Einsatz.
/// </summary>
public partial class StationTest : SceneTest
{
    private readonly string _saves = Path.Combine(Path.GetTempPath(), "firecommand-" + Guid.NewGuid());
    private MainScene _main;

    private FireDepartment Department => _main.Station.Department;

    protected override async Task Prepare()
    {
        _main = new MainScene { SaveDirectory = _saves, SettingsPath = Path.Combine(_saves, "einstellungen.cfg") };
        Directory.CreateDirectory(_saves);
        AddChild(_main);
        await Frames(3);
        await ClickButton("Neue Feuerwehr");
        await Frames(2);
    }

    protected override async Task Run()
    {
        try
        {
            await ManageStation();
            await SaveAndLoad();
            await RespondWithReadyCrew();
            await ReturnToStation();
            await OpenSecondStation();
        }
        finally
        {
            if (Directory.Exists(_saves))
                Directory.Delete(_saves, true);
        }
    }

    private async Task ManageStation()
    {
        await ClickButton("Einstellen");
        Check(Department.Members.Count == 7 && Department.Members[6].SquadId == null, "Neue Kraft ist eingestellt und in Reserve");

        await ClickButton("Atemschutz (");
        CrewMember trainee = Department.Members.Single(m => m.Course == Course.BreathingApparatus);
        Check(!trainee.IsDeployable, "Wer im Lehrgang ist, rückt nicht aus");

        var choice = (OptionButton)_main.FindChild("Trupp_unit_02", true, false);
        choice.EmitSignal(OptionButton.SignalName.ItemSelected, 3);
        await Frames(2);
        Check(Department.Members.Single(m => m.Id == "unit.02").SquadId == null, "Truppauswahl schickt eine Kraft in Reserve");

        int day = Department.Day;
        await ClickButton("Tag ohne Einsatz beenden");
        Check(Department.Day == day + 1, "Der Tag lässt sich ohne Einsatz beenden");
    }

    private async Task SaveAndLoad()
    {
        int budget = Department.Budget;
        await Click(SlotButton("Speichern"));
        await ClickButton("Tag ohne Einsatz beenden");
        await ClickButton("Einstellen");
        Check(Department.Budget != budget, "Nach dem Speichern geht das Spiel weiter");

        await Click(SlotButton("Laden"));
        Check(Department.Budget == budget && Department.Members.Count == 7, "Laden stellt den gespeicherten Stand her");
        Check(Department.Members.Count(m => m.Course != Course.None) == 1, "Der laufende Lehrgang bleibt erhalten");
    }

    private async Task RespondWithReadyCrew()
    {
        string[] expected = Department.Members.Where(m => m.IsDeployable).Select(m => m.Id)
            .Concat(RescueService.Crew.Concat(PoliceService.Crew).Concat(VolunteerService.Crew)
                .Append(StationCatalog.Main.Leader).Concat(CommandService.Crew).Select(unit => unit.Id)).ToArray();
        await ClickButton("Dienst beginnen");
        await _main.District.Walkable.WaitUntilReady();
        Check(!_main.Station.Visible, "Die Wache macht dem Einsatz Platz");
        Check(_main.District.Units.Keys.ToHashSet().SetEquals(expected), "Nur einsatzbereite Kräfte rücken aus");
        int expectedVehicles = new[] { StationCatalog.Main, RescueService.Station, PoliceService.Station, VolunteerService.Station, CommandService.Station }.Sum(station => station.AllVehicles.Count());
        Check(_main.District.Vehicles.Count == expectedVehicles, "Alle Fahrzeuge stehen bereit, auch Reserve, Polizei und Freiwillige");
    }

    private async Task ReturnToStation()
    {
        // Den Ablauf des Einsatzes prüft IncidentTest, hier zählt nur das Ergebnis.
        ControlCenter center = _main.District.Commands.Center;
        string engine = StarterFleet.Engine.Id;
        foreach (IncidentOperations operations in center.All)
        {
            Incident incident = operations.Incident;
            incident.RaiseAlarm();
            center.Answer(operations);
            if (operations == center.All[0])
            {
                center.Dispatch(new[] { engine }, operations);
                Check(await Until(() => center.UsedVehicles.Contains(engine)), "Das HLF rückt aus");
            }

            if (!incident.Scenario.IsMedical)
            {
                incident.Explore();
                incident.Casualty.PickUp();
                incident.Casualty.BringToSafety();
                foreach (FireCell cell in incident.Fire.Cells)
                {
                    incident.Fire.ApplyWater(cell, 1000);
                    incident.Fire.Cool(cell, 1);
                }
            }

            await Until(() => incident.Patient != null);
            incident.Patient.Load();
        }

        Check(await Until(() => center.IsOver), "Der Dienst wird ausgewertet");

        int budget = Department.Budget;
        await Frames(3);
        await ClickButton("Zur Wache");
        await Frames(3);
        Check(_main.Station.Visible && _main.District == null, "Danach geht es zurück zur Wache");
        Check(Department.Budget > budget, "Der Einsatz bringt Geld");
        Check(Department.Vehicles.All(v => v.Condition < 1 == (v.Vehicle.Id == engine)), "Nur das ausgerückte Fahrzeug nutzt sich ab");

        await ClickButton($"{StarterFleet.Engine.Type.Name} warten");
        Button start = FindButton("Dienst beginnen");
        Check(start.Disabled, "Ohne HLF kann die Wache nicht ausrücken");
        await ClickButton("Tag ohne Einsatz beenden");
        Check(!FindButton("Dienst beginnen").Disabled, "Nach der Werkstatt ist die Wache wieder bereit");
    }

    private async Task OpenSecondStation()
    {
        // Geld aus weiteren Einsätzen, ohne sie einzeln zu spielen.
        while (Department.Budget < StationCatalog.East.Price)
            Department.CompleteShift(new[] { new IncidentReport(true, 0, 0, 200, 500) }, Deployment.Starter());
        await ClickButton("Feuerwache Ost eröffnen");
        Check(Department.Stations.Contains(StationCatalog.East) && Department.Vehicles.Count == 3, "Die zweite Wache bringt ein Löschfahrzeug");
        while (Department.Members.Any(m => m.IsExhausted))
            Department.EndDay();

        var choice = (OptionButton)_main.FindChild("Trupp_unit_03", true, false);
        choice.EmitSignal(OptionButton.SignalName.ItemSelected, 3);
        await Frames(2);
        CrewMember member = Department.Members.Single(m => m.Id == "unit.03");
        Check(member.SquadId == "squad.east-attack", "Kräfte lassen sich der zweiten Wache zuteilen");

        await ClickButton("Dienst beginnen");
        Check(_main.District.Deployment.Calls[0].Scenario != IncidentCatalog.First, "Es folgt eine andere Einsatzlage");
        StationSite east = _main.District.Layout.Stations.Single(s => s.Id == StationCatalog.East.Id);
        // Welcher Raum es ist, entscheidet der Zufall, das Gebäude nicht.
        var life = _main.District.Commands.Center.Life;
        Check(life.IsInside("unit.03") && life.BuildingOf("unit.03") == east.HallId, "Zugeteilte Kräfte sind zu Dienstbeginn in der Ostwache");
    }

    private Button SlotButton(string name) => _main.FindChild("Platz_1", true, false).GetNode<Button>(name);

    private Button FindButton(string text)
    {
        return _main.FindChildren("*", nameof(Button), true, false).Cast<Button>()
            .First(button => button.IsVisibleInTree() && button.Text.StartsWith(text, StringComparison.Ordinal));
    }

    private Task ClickButton(string text) => Click(FindButton(text));

    private Task Click(Button button) => Click(button.GetGlobalRect().GetCenter(), MouseButton.Left);
}
