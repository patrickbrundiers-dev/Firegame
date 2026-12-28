using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.CameraControl;
using FireCommand.Application.Dispatch;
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
    private const double MetersAroundSite = 80;
    private const int DistanceToEdge = 16;
    private const int Width = 400;
    private const int MaxDangers = 3;

    private TacticalCommands _commands;
    private Label _title;
    private Label _status;
    private Label _hint;
    private VBoxContainer _hintBox;
    private VBoxContainer _tacticsBox;
    private Label _stance;
    private Label _dangers;
    private Button _retreat;
    private GameSettings _settings;
    private PanelContainer _report;
    private Label _reportPoints;
    private GridContainer _reportTable;
    private Button _reopen;
    private Button _jump;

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
        _jump = UiStyle.AddButton(list, "Zum Einsatzort springen", () => camera.LookAt(Incident.Entrance));
        AddTactics(list);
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
        VBoxContainer reportList = UiStyle.AddDialog(center, commands.Center.HasCalls ? "Dienst beendet" : "Einsatz beendet", out _report);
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

    /// <summary>Lagebeurteilung des Einsatzleiters und der Befehl, der für alle Trupps zugleich gilt.</summary>
    private void AddTactics(Container list)
    {
        _tacticsBox = new VBoxContainer { Name = "Lagebeurteilung" };
        list.AddChild(_tacticsBox);
        _tacticsBox.AddChild(new HSeparator());
        UiStyle.AddLabel(_tacticsBox, "LAGEBEURTEILUNG", 13, UiStyle.Warning);
        _stance = UiStyle.AddLabel(_tacticsBox, string.Empty);
        _dangers = UiStyle.AddLabel(_tacticsBox, string.Empty);
        _dangers.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _dangers.CustomMinimumSize = new Vector2(Width - 40, 0);
        _retreat = UiStyle.AddButton(_tacticsBox, string.Empty, () =>
        {
            if (_commands.Operations.IsDefensive)
                _commands.AllowEntry();
            else
                _commands.OrderRetreat();
        });
    }

    private void ShowTactics(bool answered)
    {
        SituationReport report = answered ? SituationReport.Of(_commands.Operations) : null;
        _tacticsBox.Visible = report != null;
        if (report == null)
            return;

        _stance.Text = IncidentTexts.StanceOf(report.Stance);
        List<string> lines = report.Dangers.Take(MaxDangers).Select(danger => IncidentTexts.DangerOf(danger, Incident, report.IsExact)).ToList();
        if (report.Advice != TacticalAdvice.None)
            lines.Add($"Vorschlag: {IncidentTexts.AdviceOf(report.Advice)}");
        _dangers.Text = string.Join('\n', lines);
        _dangers.Visible = lines.Count > 0;
        _dangers.AddThemeColorOverride("font_color", report.Stance == TacticalStance.Withdraw ? UiStyle.Bad : UiStyle.Muted);
        _retreat.Visible = Incident.Scenario.HasInterior;
        _retreat.Text = _commands.Operations.IsDefensive ? "Innenangriff wieder freigeben" : "Rückzug: alle aus dem Gebäude";
    }

    /// <summary>Solange der Spieler sich umsieht, führt ein Knopf zur Auswertung zurück.</summary>
    private void ToggleReport()
    {
        _report.Visible = !_report.Visible;
        _reopen.Visible = !_report.Visible;
    }

    public override void _Process(double delta)
    {
        bool answered = _commands.Center.IsAnswered(_commands.Operations);
        _jump.Visible = answered && Incident.Phase != IncidentPhase.Waiting;
        _title.Text = Incident.Phase == IncidentPhase.Active
            ? !answered ? "Notruf" : $"{IncidentTexts.NameOf(Incident)}   {Clock(Incident.Seconds)}"
            : Incident.Phase == IncidentPhase.Waiting ? "Bereitschaft" : "Einsatz beendet";
        GuideStep step = IncidentGuide.NextStep(_commands);
        ShowTactics(answered);
        _hintBox.Visible = _settings.ShowHints && step != GuideStep.None;
        _hint.Text = IncidentTexts.HintFor(step, Incident.Scenario);
        _status.Text = Incident.Phase switch
        {
            IncidentPhase.Waiting => _commands.Center.HasCalls ? "Alle Wachen sind bereit." : "Die Feuerwehr ist bereit.",
            IncidentPhase.Active when !answered => "Die Leitstelle hat noch nicht abgenommen.",
            IncidentPhase.Active => DescribeSituation(),
            _ => $"{Incident.Report.Points} von 100 Punkten"
        };

        if (_commands.Center.IsOver && _reportPoints.Text.Length == 0)
        {
            Show(_commands.Center.All.Select(operations => operations.Incident).ToList());
            _report.Visible = true;
        }
    }

    private const int MostPlacesShown = 2;

    private string DescribeSituation()
    {
        if (Incident.Scenario.IsMedical)
            return $"{Incident.Scenario.Place}\n{DescribeComplaint()}\n{(Incident.IsExplored || !_commands.Center.HasCalls ? DescribePatients() : "○ Patient versorgen")}";

        int burning = Incident.Fire.Cells.Count(cell => cell.State == FireCellState.Burning);
        IncidentScenario scenario = Incident.Scenario;
        var lines = new List<string>
        {
            scenario.Place,
            Incident.IsExplored ? "✓ Lage erkundet" : "○ Lage erkunden",
            DescribeCasualty()
        };
        if (!Incident.IsReached && !Incident.IsExplored && _commands.Center.HasCalls)
        {
            lines.Add("Noch niemand vor Ort");
            return string.Join('\n', lines);
        }

        if (_commands.Operations.CommandLevel != CommandLevel.None)
            lines.Add(_commands.Operations.HasCommandPost ? "✓ Führungsstelle steht am ELW" : "✓ Gruppenführer führt");
        if (burning > 0)
            lines.Add($"○ Feuer löschen: {IncidentTexts.BurningUnits(scenario.Kind, burning)}");
        else if (Incident.HasFuelLeak)
            lines.Add("○ Brandschutz sicherstellen: Kraftstoff läuft aus");
        else if (Incident.Fire.Damage > 0 || CanBurn(scenario))
            lines.Add(scenario.HasFuelLeak ? "✓ Brandschutz steht" : DescribeNoFire());
        if (Incident.IsExplored)
            lines.AddRange(Incident.Works.Select(work => $"{(work.IsDone ? "✓" : "○")} {IncidentTexts.OrderOf(work.Kind)}{(work.Progress is > 0 and < 1 ? $": {work.Progress * 100:0} %" : string.Empty)}"));
        foreach (var burningNearby in Incident.Surroundings.All.Where(exposure => exposure.IsBurning).GroupBy(exposure => exposure.Kind))
            lines.Add($"○ Übergegriffen: {IncidentTexts.NameOf(burningNearby.Key)}{(burningNearby.Count() > 1 ? $" ({burningNearby.Count()})" : string.Empty)}");
        int glowing = Incident.Fire.Cells.Count(cell => cell.Embers > 0);
        if (burning == 0 && glowing > 0 && !(scenario.HasInterior && Incident.IsExplored))
            lines.Add(glowing == 1 ? "○ Nachlöschen: noch 1 Glutnest" : $"○ Nachlöschen: noch {glowing} Glutnester");
        lines.AddRange(DescribeUnits());
        if (scenario.HasInterior && Incident.Fire.MaxSmoke > 0.3)
            lines.Add(_commands.Operations.Fan != null ? "Rauch zieht ab, der Lüfter läuft" : "Dichter Rauch im Gebäude");
        if (Incident.Patients.Count > 0)
            lines.Add(DescribePatients());
        if (Incident.Fire.HasCollapsed)
            lines.Add(Incident.IsUnsafe ? "✖ Dach eingestürzt: nur von außen löschen" : "Das Dach ist eingestürzt, Rettung aus den Trümmern ist möglich");
        else if (Incident.IsCollapseImminent)
            lines.Add("! Einsturzgefahr, Betreten verboten");
        if (Incident.Scenario.HasInterior && Incident.Fire.Damage > 0.01)
            lines.Add($"Gebäudeschaden: {Incident.Fire.Damage * 100:0} %");
        lines.AddRange(DescribeWater());
        return string.Join('\n', lines);
    }

    /// <summary>Wie weit die Trupps im Haus sind: Fertig ist eine Wohnung erst, wenn auch die Glut aus ist.</summary>
    private IEnumerable<string> DescribeUnits()
    {
        if (!Incident.Scenario.HasInterior || !Incident.IsExplored)
            yield break;

        List<FireCell> affected = Incident.Fire.Cells.Where(cell => cell.State == FireCellState.Burning || cell.Embers > 0 || cell.Damage != DamageLevel.None).ToList();
        List<FireCell> open = affected.Where(cell => cell.State == FireCellState.Burning || cell.Embers > 0).ToList();
        if (affected.Count == 0)
            yield break;

        yield return $"{(open.Count == 0 ? "✓" : "○")} Abgelöscht: {affected.Count - open.Count} von {affected.Count} {IncidentTexts.UnitsOf(Incident.Scenario.Kind, affected.Count)}";
        var places = open.OrderBy(cell => cell.Floor).ThenBy(cell => cell.Column).GroupBy(cell => IncidentTexts.PlaceOf(cell, Incident)).ToList();
        int shown = places.Count > MostPlacesShown ? MostPlacesShown - 1 : places.Count;
        foreach (var place in places.Take(shown))
            yield return $"    {place.Key}: {(place.Any(cell => cell.State == FireCellState.Burning) ? "brennt" : "Glut")}";
        if (places.Count > shown)
            yield return $"    und an {places.Count - shown} weiteren Stellen";
    }

    /// <summary>Bei Ölspur, Aufzug oder Katze fragt niemand nach Feuer.</summary>
    private static bool CanBurn(IncidentScenario scenario) => scenario.HasFuelLeak || scenario.InitialIntensity > 0 || scenario.SecondsToIgnition > 0;

    private string DescribeNoFire()
    {
        if (Incident.Fire.Damage > 0)
            return Incident.IsBatteryHot ? "! Flammen aus, der Akku ist noch heiß" : Incident.Fire.HasEmbers ? "○ Keine Flammen mehr, Glut ablöschen" : "✓ Feuer gelöscht";
        return Incident.CanFlash ? "! Es kann sich jeden Moment entzünden" : Incident.IsExplored ? "✓ Hier brennt nichts" : "– Kein Feuer zu sehen";
    }

    private string DescribeComplaint()
    {
        if (Incident.IsExplored)
            return Incident.Scenario.Complaint;
        return "Laut Anrufer: " + (Incident.Call.ReportsSevere ? "Lebensgefahr" : "keine Lebensgefahr");
    }

    private string DescribeCasualty()
    {
        Casualty person = Incident.Casualty;
        if (!Incident.IsExplored && person?.IsResolved != true && _commands.Center.HasCalls)
            return Incident.Call.ReportsPerson ? "○ Laut Anrufer ist jemand in Gefahr" : "– Laut Anrufer ist niemand in Gefahr";
        if (person == null && Incident.Patients.Count > 0)
            return Incident.Patients.Count == 1 ? "! Eine Person ist verletzt" : $"! {Incident.Patients.Count} Personen sind verletzt";
        if (person == null && Incident.Scenario.ChanceOfPatientAfterWork > 0 && Incident.OpenWork != null)
        {
            return Incident.Scenario.Kind switch
            {
                IncidentKind.WaterRescue or IncidentKind.RiverRescue => "! Eine Person ist im Wasser",
                IncidentKind.CarInWater => "! Eine Person ist im versunkenen Auto",
                IncidentKind.MissingPerson => "! Eine Person wird vermisst",
                IncidentKind.TrappedChild => "! Ein Kind steckt fest",
                _ => "– Hinter der Tür antwortet niemand"
            };
        }

        if (person == null)
            return Incident.IsExplored ? "✓ Niemand in Gefahr" : "– Keine Person gemeldet";

        string task = person.IsTrapped ? "Person befreien" : "Person retten";
        return person.State switch
        {
            CasualtyState.Missing => $"○ {task}: {(person.IsTrapped ? "eingeklemmt" : "noch vermisst")}",
            CasualtyState.Located when Incident.TechnicalRescue is { } rescue && (rescue.Stage > RescueStage.Stabilise || rescue.Share > 0) =>
                $"○ {NameOf(rescue.Stage)}: {rescue.Share * 100:0} %, {DescribeHealth(person.Health)}",
            CasualtyState.Located => $"○ {task}: {IncidentTexts.PlaceOf(person.Cell, Incident)}, {DescribeHealth(person.Health)}",
            CasualtyState.BeingRescued => $"○ {task}: Rettung läuft",
            CasualtyState.Rescued => "✓ Person gerettet",
            _ => "✖ Person verstorben"
        };
    }

    private bool IsPlane => Incident.Scenario.Kind == IncidentKind.PlaneCrash;

    private string NameOf(RescueStage stage) => stage switch
    {
        RescueStage.Stabilise when IsPlane => "Flugzeug sichern und abstützen",
        RescueStage.Stabilise => Incident.Scenario.IsCrash ? "Auto sichern und unterbauen" : "Last sichern und unterbauen",
        RescueStage.Access => "Zugang zur Person schaffen",
        _ when IsPlane => "Kabine öffnen und befreien",
        _ => Incident.Scenario.IsCrash ? "Dach abnehmen und befreien" : "Last anheben und befreien"
    };

    private string DescribePatients() => string.Join('\n', Incident.Waiting
        .Concat(Incident.Patients.Where(patient => patient.IsResolved))
        .Select(patient => Describe(patient, Incident.Patients.Count > 1 ? IncidentTexts.NameOf(patient.Category) : "Patient")));

    private static string Describe(Patient patient, string name) => patient.State switch
    {
        PatientState.OnScene when patient.Category == null => $"○ {name}: Sichtung fehlt",
        PatientState.OnScene when patient.Care >= 1 => $"○ {name}: versorgt, Transport fehlt, Lebenswert {patient.Health * 100:0} %",
        PatientState.OnScene when patient.NeedsDoctor && patient.IsReadyForTransport => $"○ {name}: wartet auf den Notarzt, Lebenswert {patient.Health * 100:0} %",
        PatientState.OnScene => $"○ {name}: Versorgung {patient.Care * 100:0} %, Lebenswert {patient.Health * 100:0} %",
        PatientState.Dead => $"✖ {name}: verstorben",
        PatientState.Aboard => $"✓ {name}: auf dem Weg in die Klinik",
        _ => $"✓ {name}: in der Klinik"
    };

    private static string DescribeHealth(double health) => health switch
    {
        > 0.7 => "ansprechbar",
        > 0.35 => "geschwächt",
        _ => "in Lebensgefahr"
    };

    private IEnumerable<string> DescribeWater()
    {
        WaterSupply water = _commands.Operations.Water;
        foreach (Vehicle vehicle in _commands.Traffic.Vehicles.Where(v => v.Type.TankLiters > 0)
            .Where(v => _commands.Center.HasCalls
                ? _commands.Center.AssignmentOf(v.Id) == _commands.Operations
                : !_commands.Traffic.IsAtStation(v.Id) && _commands.Traffic.PoseOf(v.Id).Position.DistanceTo(Incident.Entrance) < MetersAroundSite))
        {
            string supply = water.Hydrants.ContainsKey(vehicle.Id) ? $"Hydrant {water.FlowFromHydrant(vehicle.Id) * 60:0} l/min"
                : water.IsFed(vehicle.Id) ? "vom Tankwagen gespeist" : "ohne Hydrant";
            string pump = water.PumpOf(vehicle.Id) switch
            {
                PumpStage.Starting => ", Maschinist startet die Pumpe",
                PumpStage.Running => ", Pumpe läuft",
                _ => string.Empty
            };
            yield return water.LitersIn(vehicle.Id) < 1
                ? $"! Tank im {vehicle.Type.Name} ist leer, {supply}"
                : $"Wasser im {vehicle.Type.Name}: {water.LitersIn(vehicle.Id):0} l, {supply}{pump}";
        }

        if (_commands.Operations.Distributor is { } distributor)
        {
            int used = _commands.Operations.Tasks.Count(task => task.UsesNozzle);
            yield return distributor.IsConnected
                ? $"Verteiler: {used} von {HoseDistributor.Outlets} Rohren im Einsatz"
                : "Verteiler steht, noch ohne Wasser";
        }
    }

    /// <summary>Ein Einsatz mit allen Einzelheiten, mehrere als Liste mit dem Schnitt darüber.</summary>
    private void Show(IReadOnlyList<Incident> incidents)
    {
        double points = incidents.Average(incident => incident.Report.Points);
        _reportPoints.Text = $"{points:0} von 100";
        _reportPoints.AddThemeColorOverride("font_color", points >= 75 ? UiStyle.Good : points >= 50 ? UiStyle.Warning : UiStyle.Bad);
        if (incidents.Count == 1)
        {
            ShowDetails(incidents[0].Report);
        }
        else
        {
            foreach (Incident incident in incidents)
                AddLine($"{IncidentTexts.NameOf(incident.Scenario.Kind)}, {incident.Scenario.Place}\n{Summarize(incident.Report)}", incident.Report.Points, 100);
        }

        foreach (Vehicle vehicle in _commands.Traffic.Vehicles.Where(v => _commands.Center.Heat.Of(v.Id) >= 0.01))
        {
            UiStyle.AddLabel(_reportTable, $"Hitzeschaden am {vehicle.Type.Name}", 19);
            UiStyle.AddLabel(_reportTable, $"{_commands.Center.Heat.Of(vehicle.Id) * 100:0} %", 19, UiStyle.Bad).HorizontalAlignment = HorizontalAlignment.Right;
        }
    }

    private static string Summarize(IncidentReport report)
    {
        var parts = new List<string>();
        if (report.HadCasualty || report.IsMedical)
            parts.Add(DescribeRescued(report));
        if (!report.IsMedical)
            parts.Add($"Sachschaden {report.Damage * 100:0} %");
        if (report.HasCollapsed)
            parts.Add("Dach eingestürzt");
        if (report.SpreadTo.Count > 0)
            parts.Add($"übergegriffen auf {DescribeSpread(report)}");
        parts.Add($"Dauer {Clock(report.Seconds)}");
        return string.Join(", ", parts);
    }

    private static string DescribeSpread(IncidentReport report) => string.Join(", ", report.SpreadTo.GroupBy(kind => kind).OrderBy(group => group.Key)
        .Select(group => (group.Key, group.Count()) switch
        {
            (ExposureKind.House, 1) => "ein Nachbarhaus",
            (ExposureKind.House, int count) => $"{count} Nachbarhäuser",
            (ExposureKind.Tree, 1) => "einen Baum",
            (ExposureKind.Tree, int count) => $"{count} Bäume",
            (_, 1) => "ein geparktes Auto",
            (_, int count) => $"{count} geparkte Autos"
        }));

    private static string DescribeRescued(IncidentReport report) => report.PeopleHurt > 1
        ? $"{report.PeopleSaved} von {report.PeopleHurt} Personen gerettet"
        : report.PersonRescued ? "Person gerettet" : "Person nicht gerettet";

    private void ShowDetails(IncidentReport report)
    {
        if (report.HadCasualty || report.IsMedical)
            AddLine(DescribeRescued(report), report.RescuePoints, report.MaxRescuePoints);
        if (!report.IsMedical)
            AddLine($"Sachschaden {report.Damage * 100:0} %{(report.HasCollapsed ? ", Dach eingestürzt" : string.Empty)}", report.DamagePoints, report.MaxDamagePoints);
        if (report.SpreadTo.Count > 0)
        {
            UiStyle.AddLabel(_reportTable, $"Übergegriffen auf: {DescribeSpread(report)}", 19, UiStyle.Bad);
            UiStyle.AddLabel(_reportTable, string.Empty, 19);
        }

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
