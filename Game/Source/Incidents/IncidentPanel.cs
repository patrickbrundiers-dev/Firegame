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
using FireCommand.Game.Settings;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Zeigt Ziele und Lage des Einsatzes und danach die Bewertung.</summary>
public partial class IncidentPanel : CanvasLayer
{
    private const int DistanceToEdge = 16;
    private const int Width = 400;

    private TacticalCommands _commands;
    private Label _title;
    private Label _status;
    private Label _hint;
    private VBoxContainer _hintBox;
    private GameSettings _settings;
    private PanelContainer _report;
    private Label _reportPoints;
    private GridContainer _reportTable;
    private Button _reopen;

    private Incident Incident => _commands.Operations.Incident;

    public void Initialize(TacticalCommands commands, StrategyCamera camera, GameSettings settings, Action onLeave)
    {
        _settings = settings;
        _commands = commands;
        ProcessMode = ProcessModeEnum.Always;

        PanelContainer panel = UiStyle.CreatePanel(accented: true);
        panel.Position = new Vector2(DistanceToEdge, DistanceToEdge);
        panel.CustomMinimumSize = new Vector2(Width, 0);
        AddChild(panel);
        var list = new VBoxContainer();
        panel.AddChild(list);
        _title = UiStyle.AddLabel(list, string.Empty, 22);
        _status = UiStyle.AddLabel(list, string.Empty);
        UiStyle.AddButton(list, "Zum Einsatzort springen", () => camera.LookAt(Incident.Entrance));
        _hintBox = new VBoxContainer();
        list.AddChild(_hintBox);
        _hintBox.AddChild(new HSeparator());
        UiStyle.AddLabel(_hintBox, "NÄCHSTER SCHRITT", 13, UiStyle.Warning);
        _hint = UiStyle.AddLabel(_hintBox, string.Empty);
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _hint.CustomMinimumSize = new Vector2(Width - 40, 0);

        var center = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        VBoxContainer reportList = UiStyle.AddDialog(center, "Einsatz beendet", out _report);
        _report.Visible = false;
        _reportPoints = UiStyle.AddLabel(reportList, string.Empty, 44, UiStyle.Good);
        _reportPoints.HorizontalAlignment = HorizontalAlignment.Center;
        _reportTable = new GridContainer { Columns = 2 };
        _reportTable.AddThemeConstantOverride("h_separation", 60);
        reportList.AddChild(_reportTable);
        reportList.AddChild(new HSeparator());
        UiStyle.Highlight(UiStyle.AddMenuButton(reportList, "Zur Wache", onLeave));
        UiStyle.AddMenuButton(reportList, "Einsatzort ansehen", ToggleReport);
        _reopen = UiStyle.AddButton(list, "Auswertung anzeigen", ToggleReport);
        _reopen.Visible = false;
    }

    /// <summary>Solange der Spieler sich umsieht, führt ein Knopf zur Auswertung zurück.</summary>
    private void ToggleReport()
    {
        _report.Visible = !_report.Visible;
        _reopen.Visible = !_report.Visible;
    }

    public override void _Process(double delta)
    {
        _title.Text = Incident.Phase == IncidentPhase.Active
            ? $"{IncidentTexts.NameOf(Incident.Scenario.Kind)}   {Clock(Incident.Seconds)}"
            : Incident.Phase == IncidentPhase.Waiting ? "Bereitschaft" : "Einsatz beendet";
        GuideStep step = IncidentGuide.NextStep(_commands);
        _hintBox.Visible = _settings.ShowHints && step != GuideStep.None;
        _hint.Text = IncidentTexts.HintFor(step, Incident.Scenario);
        _status.Text = Incident.Phase switch
        {
            IncidentPhase.Waiting => "Die Feuerwehr ist bereit.",
            IncidentPhase.Active => DescribeSituation(),
            _ => $"{Incident.Report.Points} von 100 Punkten"
        };

        if (Incident.Report != null && _reportPoints.Text.Length == 0)
        {
            Show(Incident.Report);
            _report.Visible = true;
        }
    }

    private string DescribeSituation()
    {
        int burning = Incident.Fire.Cells.Count(cell => cell.State == FireCellState.Burning);
        IncidentScenario scenario = Incident.Scenario;
        var lines = new List<string>
        {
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

    private void Show(IncidentReport report)
    {
        _reportPoints.Text = $"{report.Points} von 100";
        _reportPoints.AddThemeColorOverride("font_color", report.Points >= 75 ? UiStyle.Good : report.Points >= 50 ? UiStyle.Warning : UiStyle.Bad);
        if (report.HadCasualty)
            AddLine(report.PersonRescued ? "Person gerettet" : "Person nicht gerettet", report.RescuePoints, report.MaxRescuePoints);
        AddLine($"Brandschaden {report.Damage * 100:0} %", report.DamagePoints, report.MaxDamagePoints);
        AddLine($"Notrückzüge: {report.EmergencyRetreats}", report.SafetyPoints, IncidentReport.MaxSafetyPoints);
        AddLine($"Dauer {Clock(report.Seconds)}", report.TimePoints, IncidentReport.MaxTimePoints);
        UiStyle.AddLabel(_reportTable, "Wasserverbrauch", 19);
        UiStyle.AddLabel(_reportTable, $"{report.Liters:0} l", 19).HorizontalAlignment = HorizontalAlignment.Right;
    }

    private void AddLine(string text, int points, int maximum)
    {
        UiStyle.AddLabel(_reportTable, text, 19).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Color color = points >= maximum * 0.75 ? UiStyle.Good : points >= maximum * 0.4 ? UiStyle.Warning : UiStyle.Bad;
        UiStyle.AddLabel(_reportTable, $"{points} von {maximum}", 19, color).HorizontalAlignment = HorizontalAlignment.Right;
    }

    private static string Clock(double seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
}
