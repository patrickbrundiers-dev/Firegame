using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.CameraControl;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Vehicles;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Zeigt Ziele und Lage des Einsatzes und danach die Bewertung.</summary>
public partial class IncidentPanel : CanvasLayer
{
    private const int TopBelowHeader = 150;

    private TacticalCommands _commands;
    private Label _status;
    private PanelContainer _report;
    private Label _reportText;

    private Incident Incident => _commands.Operations.Incident;

    public void Initialize(TacticalCommands commands, StrategyCamera camera, Action onLeave)
    {
        _commands = commands;
        ProcessMode = ProcessModeEnum.Always;

        PanelContainer panel = UiStyle.CreatePanel();
        panel.Position = new Vector2(16, TopBelowHeader);
        panel.CustomMinimumSize = new Vector2(400, 0);
        AddChild(panel);
        var list = new VBoxContainer();
        panel.AddChild(list);
        _status = new Label();
        list.AddChild(_status);
        UiStyle.AddButton(list, "Zum Einsatzort springen", () => camera.LookAt(Incident.Entrance));

        _report = UiStyle.CreatePanel();
        _report.Visible = false;
        _report.CustomMinimumSize = new Vector2(460, 0);
        AddChild(_report);
        _report.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _report.GrowHorizontal = Control.GrowDirection.Both;
        _report.GrowVertical = Control.GrowDirection.Both;
        var reportList = new VBoxContainer();
        _report.AddChild(reportList);
        _reportText = new Label();
        _reportText.AddThemeFontSizeOverride("font_size", 20);
        reportList.AddChild(_reportText);
        UiStyle.AddButton(reportList, "Zur Wache", onLeave);
        UiStyle.AddButton(reportList, "Einsatzort ansehen", () => _report.Visible = false);
    }

    public override void _Process(double delta)
    {
        _status.Text = Incident.Phase switch
        {
            IncidentPhase.Waiting => "Kein Einsatz. Die Feuerwehr ist bereit.",
            IncidentPhase.Active => DescribeSituation(),
            _ => $"Einsatz beendet: {Incident.Report.Points} von 100 Punkten"
        };

        if (Incident.Report != null && _reportText.Text.Length == 0)
        {
            _reportText.Text = Describe(Incident.Report);
            _report.Visible = true;
        }
    }

    private string DescribeSituation()
    {
        int burning = Incident.Fire.Cells.Count(cell => cell.State == FireCellState.Burning);
        IncidentScenario scenario = Incident.Scenario;
        var lines = new List<string>
        {
            $"{IncidentTexts.NameOf(scenario.Kind).ToUpperInvariant()}   {Clock(Incident.Seconds)}",
            scenario.Place,
            Incident.IsExplored ? "✓ Lage erkundet" : "○ Lage erkunden",
            DescribeCasualty()
        };
        if (burning > 0)
            lines.Add($"○ Feuer löschen: {IncidentTexts.BurningUnits(scenario.Kind, burning)}");
        else if (Incident.HasFuelLeak)
            lines.Add("○ Brandschutz sicherstellen: Kraftstoff läuft aus");
        else
            lines.Add(scenario.HasFuelLeak ? "✓ Brandschutz steht" : "✓ Feuer gelöscht");
        lines.AddRange(DescribeWater());
        return string.Join('\n', lines);
    }

    private string DescribeCasualty()
    {
        Casualty person = Incident.Casualty;
        if (person == null)
            return Incident.IsExplored ? "✓ Niemand in Gefahr" : "– Keine Person gemeldet";

        string task = person.IsTrapped ? "Person befreien" : "Person retten";
        return person.State switch
        {
            CasualtyState.Missing => $"○ {task}: {(person.IsTrapped ? "eingeklemmt" : "noch vermisst")}",
            CasualtyState.Located => $"○ {task}: {IncidentTexts.PlaceOf(person.Cell, Incident)}, {DescribeHealth(person.Health)}",
            CasualtyState.BeingRescued => $"○ {task}: Rettung läuft",
            CasualtyState.Rescued => "✓ Person gerettet",
            _ => "✖ Person verstorben"
        };
    }

    private static string DescribeHealth(double health) => health switch
    {
        > 0.7 => "ansprechbar",
        > 0.35 => "geschwächt",
        _ => "in Lebensgefahr"
    };

    private IEnumerable<string> DescribeWater()
    {
        WaterSupply water = _commands.Operations.Water;
        foreach (Vehicle vehicle in _commands.Traffic.Vehicles.Where(v => v.Type.TankLiters > 0))
        {
            string supply = water.Hydrants.ContainsKey(vehicle.Id) ? "am Hydranten" : "ohne Hydrant";
            yield return $"Wasser im {vehicle.Type.Name}: {water.LitersIn(vehicle.Id):0} l, {supply}";
        }
    }

    private static string Describe(IncidentReport report)
    {
        string person = report.PersonRescued ? "Person gerettet" : "Person nicht gerettet";
        return "EINSATZ BEENDET\n\n"
            + (report.HadCasualty ? $"{person}: {report.RescuePoints} von {report.MaxRescuePoints}\n" : string.Empty)
            + $"Brandschaden {report.Damage * 100:0} %: {report.DamagePoints} von {report.MaxDamagePoints}\n"
            + $"Notrückzüge {report.EmergencyRetreats}: {report.SafetyPoints} von {IncidentReport.MaxSafetyPoints}\n"
            + $"Dauer {Clock(report.Seconds)}: {report.TimePoints} von {IncidentReport.MaxTimePoints}\n"
            + $"Wasserverbrauch: {report.Liters:0} l\n\n"
            + $"Gesamt: {report.Points} von 100 Punkten\n";
    }

    private static string Clock(double seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
}
