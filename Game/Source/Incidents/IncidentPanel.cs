using System.Linq;
using FireCommand.Application;
using FireCommand.Application.CameraControl;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Vehicles;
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

    public void Initialize(TacticalCommands commands, StrategyCamera camera)
    {
        _commands = commands;
        ProcessMode = ProcessModeEnum.Always;

        var panel = new PanelContainer { Position = new Vector2(16, TopBelowHeader), CustomMinimumSize = new Vector2(400, 0) };
        panel.AddThemeStyleboxOverride("panel", CreateBackground());
        AddChild(panel);
        var list = new VBoxContainer();
        panel.AddChild(list);
        _status = new Label();
        list.AddChild(_status);
        AddButton(list, "Zum Einsatzort springen", () => camera.LookAt(Incident.Entrance));

        _report = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(460, 0) };
        _report.AddThemeStyleboxOverride("panel", CreateBackground());
        AddChild(_report);
        _report.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _report.GrowHorizontal = Control.GrowDirection.Both;
        _report.GrowVertical = Control.GrowDirection.Both;
        var reportList = new VBoxContainer();
        _report.AddChild(reportList);
        _reportText = new Label();
        _reportText.AddThemeFontSizeOverride("font_size", 20);
        reportList.AddChild(_reportText);
        AddButton(reportList, "Neuer Einsatz", () => GetTree().ReloadCurrentScene());
        AddButton(reportList, "Einsatzort ansehen", () => _report.Visible = false);
    }

    public override void _Process(double delta)
    {
        _status.Text = Incident.Phase switch
        {
            IncidentPhase.Waiting => "Kein Einsatz. Die Wache ist bereit.",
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
        string fire = burning switch
        {
            0 => "✓ Feuer gelöscht",
            1 => "○ Feuer löschen: 1 Wohnung brennt",
            _ => $"○ Feuer löschen: {burning} Wohnungen brennen"
        };
        string explored = Incident.IsExplored ? "✓ Lage erkundet" : "○ Lage erkunden";
        return $"WOHNUNGSBRAND, Mehrfamilienhaus   {Clock(Incident.Seconds)}\n{explored}\n{DescribeCasualty()}\n{fire}\n{DescribeWater()}";
    }

    private string DescribeCasualty()
    {
        Casualty person = Incident.Casualty;
        return person.State switch
        {
            CasualtyState.Missing => "○ Person retten: noch vermisst",
            CasualtyState.Located => $"○ Person retten: 2. OG, Westgiebel, {DescribeHealth(person.Health)}",
            CasualtyState.BeingRescued => "○ Person retten: Rettung läuft",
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

    private string DescribeWater()
    {
        string id = StarterFleet.Engine.Id;
        string supply = _commands.Operations.Water.Hydrants.ContainsKey(id) ? "am Hydranten" : "ohne Hydrant";
        return $"Wasser im HLF: {_commands.Operations.Water.LitersIn(id):0} l, {supply}";
    }

    private static string Describe(IncidentReport report)
    {
        string person = report.PersonRescued ? "Person gerettet" : "Person nicht gerettet";
        return "EINSATZ BEENDET\n\n"
            + $"{person}: {report.RescuePoints} von {IncidentReport.MaxRescuePoints}\n"
            + $"Brandschaden {report.Damage * 100:0} %: {report.DamagePoints} von {IncidentReport.MaxDamagePoints}\n"
            + $"Notrückzüge {report.EmergencyRetreats}: {report.SafetyPoints} von {IncidentReport.MaxSafetyPoints}\n"
            + $"Dauer {Clock(report.Seconds)}: {report.TimePoints} von {IncidentReport.MaxTimePoints}\n"
            + $"Wasserverbrauch: {report.Liters:0} l\n\n"
            + $"Gesamt: {report.Points} von 100 Punkten\n";
    }

    private static string Clock(double seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";

    private static StyleBoxFlat CreateBackground()
    {
        var box = new StyleBoxFlat { BgColor = new Color(0.05f, 0.06f, 0.08f, 0.82f) };
        box.SetContentMarginAll(12);
        box.SetCornerRadiusAll(4);
        return box;
    }

    private static void AddButton(Container parent, string text, System.Action onPressed)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += onPressed;
        parent.AddChild(button);
    }
}
