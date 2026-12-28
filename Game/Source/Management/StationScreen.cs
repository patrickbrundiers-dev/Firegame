using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
using FireCommand.Game.Presentation;
using FireCommand.Infrastructure;
using Godot;

namespace FireCommand.Game.Management;

/// <summary>
/// Bildschirm der Feuerwehr zwischen den Einsätzen: Wachen, Personal, Fahrzeuge, Bewerbungen, Kasse und Spielstände.
/// Wird nach jeder Entscheidung aus dem Zustand der Wache neu aufgebaut.
/// </summary>
public partial class StationScreen : CanvasLayer
{
    private const int VisibleLedgerEntries = 7;
    private const int MaxNews = 5;

    private readonly List<string> _news = new();
    private SaveGameStore _store;
    private MarginContainer _root;

    public event Action IncidentRequested;
    public event Action MenuRequested;

    /// <summary>Ein Tag ohne Einsatz ist vorbei.</summary>
    public event Action DayEnded;

    public FireDepartment Department { get; private set; }

    public void Initialize(FireDepartment department, SaveGameStore store)
    {
        Department = department;
        _store = store;

        var picture = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://Assets/Oberflaeche/titel.jpg"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered
        };
        var shade = new ColorRect { Color = new Color(0.07f, 0.09f, 0.12f, 0.80f) };
        foreach (Control background in new Control[] { picture, shade })
        {
            AddChild(background);
            background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }

        _root = new MarginContainer();
        foreach (string side in new[] { "left", "right", "top", "bottom" })
            _root.AddThemeConstantOverride($"margin_{side}", 20);
        AddChild(_root);
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Refresh();
    }

    public void ShowNews(IEnumerable<string> news)
    {
        _news.AddRange(news);
        if (_news.Count > MaxNews)
            _news.RemoveRange(0, _news.Count - MaxNews);
        Refresh();
    }

    private void Refresh()
    {
        UiStyle.Clear(_root);

        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation", 14);
        _root.AddChild(page);
        AddHeader(page);

        // Mit einer zweiten Wache passt nicht mehr alles auf kleine Bildschirme.
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        page.AddChild(scroll);
        var columns = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        columns.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(columns);
        VBoxContainer left = AddColumn(columns, 1.9f);
        VBoxContainer right = AddColumn(columns, 1f);

        AddCrew(AddSection(left, $"Personal ({Department.Members.Count} von {Department.Capacity})"));
        AddVehicles(AddSection(left, "Fahrzeuge"));
        AddStations(AddSection(left, "Wachen"));
        AddNews(AddSection(left, "Meldungen"));
        AddApplicants(AddSection(right, "Bewerbungen"));
        AddLedger(AddSection(right, "Kasse"));
        AddSaves(AddSection(right, "Spielstände"));
    }

    private void AddHeader(Container page)
    {
        PanelContainer panel = UiStyle.CreatePanel();
        page.AddChild(panel);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 28);
        panel.AddChild(row);
        UiStyle.AddLabel(row, "FEUERWEHR", 26);
        UiStyle.AddLabel(row, $"Tag {Department.Day}", 22);
        UiStyle.AddLabel(row, UiStyle.Euro(Department.Budget), 22, Department.Budget < 0 ? UiStyle.Bad : UiStyle.Good);
        UiStyle.AddLabel(row, $"Einsätze: {Department.IncidentCount}", 22);
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

        ManagementProblem problem = Department.CheckReadiness();
        if (problem != ManagementProblem.None)
            UiStyle.AddLabel(row, Describe(problem), 18, UiStyle.Warning);
        UiStyle.AddButton(row, "Tag ohne Einsatz beenden", EndDay);
        Button start = UiStyle.AddButton(row, "Dienst beginnen", () => IncidentRequested?.Invoke());
        start.Disabled = problem != ManagementProblem.None;
        start.AddThemeFontSizeOverride("font_size", 20);
        UiStyle.Highlight(start);
        UiStyle.AddButton(row, "Menü", () => MenuRequested?.Invoke());
    }

    private void EndDay()
    {
        ShowNews(Department.EndDay());
        DayEnded?.Invoke();
    }

    private void AddCrew(Container section)
    {
        GridContainer table = AddTable(section, "Name", "Trupp", "Atemschutz", "Stufe", "Müdigkeit", "Einsätze", "Status", "Lehrgang");
        foreach (CrewMember member in Department.Members)
        {
            AddCell(table, member.Name);
            AddSquadChoice(table, member);
            AddCell(table, member.HasBreathingApparatus ? "ja" : "nein", member.HasBreathingApparatus ? null : UiStyle.Muted);
            AddCell(table, $"{member.Level} von {CrewMember.MaxLevel}");
            AddCell(table, $"{member.Fatigue * 100:0} %", member.IsExhausted ? UiStyle.Bad : null);
            AddCell(table, member.IncidentCount.ToString());
            AddCell(table, DescribeState(member), member.IsDeployable ? UiStyle.Good : UiStyle.Warning);
            AddCourseButton(table, member);
        }
    }

    private void AddSquadChoice(Container table, CrewMember member)
    {
        IReadOnlyList<Squad> squads = Department.Squads;
        var choice = new OptionButton { FocusMode = Control.FocusModeEnum.None, Name = "Trupp_" + member.Id.Replace('.', '_') };
        foreach (Squad squad in squads)
            choice.AddItem(squad.Name);
        choice.AddItem("Reserve");
        int current = squads.ToList().FindIndex(squad => squad.Id == member.SquadId);
        choice.Selected = current < 0 ? squads.Count : current;
        choice.ItemSelected += index =>
        {
            Department.Assign(member, index < squads.Count ? squads[(int)index].Id : null);
            Refresh();
        };
        UiStyle.Style(choice);
        table.AddChild(choice);
    }

    private void AddCourseButton(Container table, CrewMember member)
    {
        Course course = Department.NextCourseOf(member);
        if (course == Course.None || member.Course != Course.None)
        {
            AddCell(table, course == Course.None ? "alles erreicht" : "läuft", UiStyle.Muted);
            return;
        }

        string name = course == Course.BreathingApparatus ? "Atemschutz" : "Fortbildung";
        UiStyle.AddButton(table, $"{name} ({UiStyle.Euro(FireDepartment.CostOf(course))})",
            () => Report(Department.StartCourse(member), $"{member.Name} beginnt einen Lehrgang"));
    }

    private void AddVehicles(Container section)
    {
        GridContainer table = AddTable(section, "Fahrzeug", "Zustand", "Status", "Werkstatt");
        foreach (VehicleRecord vehicle in Department.Vehicles)
        {
            string name = vehicle.Vehicle.Type.Name;
            AddCell(table, $"{name}, {vehicle.Vehicle.CallSign}");
            AddCell(table, $"{vehicle.Condition * 100:0} %", vehicle.Condition < VehicleRecord.MinCondition ? UiStyle.Bad : null);
            string state = vehicle.IsInWorkshop
                ? $"Werkstatt, noch {Days(vehicle.WorkshopDaysLeft)}"
                : vehicle.IsDeployable ? "einsatzbereit" : "nicht fahrbereit";
            RadioStatus status = vehicle.IsDeployable ? RadioStatus.ReadyAtStation : RadioStatus.NotReady;
            AddCell(table, $"{(int)status} – {state}", vehicle.IsDeployable ? UiStyle.Good : UiStyle.Warning);
            int cost = FireDepartment.RepairCostOf(vehicle);
            if (vehicle.IsInWorkshop || cost == 0)
                AddCell(table, vehicle.IsInWorkshop ? "in Arbeit" : "keine Wartung nötig", UiStyle.Muted);
            else
                UiStyle.AddButton(table, $"{name} warten ({UiStyle.Euro(cost)})",
                    () => Report(Department.Repair(vehicle), $"{name} ist in der Werkstatt"));
        }
    }

    private void AddStations(Container section)
    {
        foreach (StationProfile station in StationCatalog.All)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 18);
            section.AddChild(row);
            bool open = Department.Stations.Contains(station);
            UiStyle.AddLabel(row, station.Name, color: open ? null : UiStyle.Muted);
            string vehicles = string.Join(" und ", station.Vehicles.Select(vehicle => vehicle.Type.Name));
            UiStyle.AddLabel(row, $"{vehicles}, {station.Squads.Count} Trupps, {station.Capacity} Plätze", color: UiStyle.Muted);
            if (open && station.Reserve.Count > 0)
                UiStyle.AddLabel(row, "Reserve: " + string.Join(", ", station.Reserve.Select(vehicle => vehicle.Type.Name)), color: UiStyle.Muted);
            if (open)
                UiStyle.AddLabel(row, "in Betrieb", color: UiStyle.Good);
            else
                UiStyle.AddButton(row, $"{station.Name} eröffnen ({UiStyle.Euro(station.Price)})",
                    () => Report(Department.OpenStation(station), $"{station.Name} ist eröffnet, teile ihr jetzt Kräfte zu"));
        }
    }

    private void AddNews(Container section)
    {
        if (_news.Count == 0)
            UiStyle.AddLabel(section, "Alles ruhig. Teile Trupps ein, bilde Personal aus oder rücke aus.", color: UiStyle.Muted);
        foreach (string text in _news)
            UiStyle.AddLabel(section, text);
    }

    private void AddApplicants(Container section)
    {
        foreach (Applicant applicant in Department.Applicants)
        {
            var row = new HBoxContainer();
            section.AddChild(row);
            Label label = UiStyle.AddLabel(row, applicant.Name + (applicant.HasBreathingApparatus ? ", mit Atemschutz" : string.Empty));
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            UiStyle.AddButton(row, $"Einstellen ({UiStyle.Euro(FireDepartment.HiringCost)})",
                () => Report(Department.Hire(applicant), $"{applicant.Name} ist eingestellt und in Reserve"));
        }
    }

    private void AddLedger(Container section)
    {
        string balance = $"Tagessaldo ohne Einsatz: {UiStyle.Euro(Department.DailyBalance)}";
        UiStyle.AddLabel(section, balance, color: Department.DailyBalance < 0 ? UiStyle.Warning : UiStyle.Muted);
        foreach (LedgerEntry entry in Department.Ledger.Reverse().Take(VisibleLedgerEntries))
        {
            var row = new HBoxContainer();
            section.AddChild(row);
            Label label = UiStyle.AddLabel(row, $"Tag {entry.Day}: {entry.Text}", 14);
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            UiStyle.AddLabel(row, UiStyle.Euro(entry.Amount), 14, entry.Amount < 0 ? UiStyle.Bad : UiStyle.Good);
        }
    }

    private void AddSaves(Container section)
    {
        for (int i = 1; i <= SaveGameStore.SlotCount; i++)
        {
            int slot = i;
            var row = new HBoxContainer { Name = $"Platz_{slot}" };
            section.AddChild(row);
            Label label = UiStyle.AddLabel(row, $"Platz {slot}: {(_store.Exists(slot) ? "belegt" : "leer")}");
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            UiStyle.AddButton(row, _store.Exists(slot) ? "Überschreiben" : "Speichern", () => Save(slot)).Name = "Speichern";
            Button load = UiStyle.AddButton(row, "Laden", () => Load(slot));
            load.Name = "Laden";
            load.Disabled = !_store.Exists(slot);
        }
    }

    private void Save(int slot)
    {
        try
        {
            _store.Save(slot, Department);
            ShowNews(new[] { $"Auf Platz {slot} gespeichert" });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning(exception.Message);
            ShowNews(new[] { "✖ Speichern fehlgeschlagen. Ist der Datenträger voll oder schreibgeschützt?" });
        }
    }

    private void Load(int slot)
    {
        try
        {
            LoadedGame game = _store.Load(slot);
            Department = game.Department;
            _news.Clear();
            ShowNews(new[]
            {
                game.FromBackup
                    ? $"! Platz {slot} war beschädigt, die vorherige Sicherung ist geladen"
                    : $"Platz {slot} geladen"
            });
        }
        catch (InvalidSaveGameException exception)
        {
            ShowNews(new[] { "✖ " + exception.Message });
        }
    }

    private void Report(ManagementProblem problem, string success)
    {
        ShowNews(new[] { problem == ManagementProblem.None ? success : "✖ " + Describe(problem) });
    }

    private static VBoxContainer AddColumn(Container parent, float share)
    {
        var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = share };
        column.AddThemeConstantOverride("separation", 14);
        parent.AddChild(column);
        return column;
    }

    private static VBoxContainer AddSection(Container parent, string title)
    {
        PanelContainer panel = UiStyle.CreatePanel();
        parent.AddChild(panel);
        var list = new VBoxContainer();
        panel.AddChild(list);
        UiStyle.AddLabel(list, title, 20);
        return list;
    }

    private static GridContainer AddTable(Container parent, params string[] headings)
    {
        var table = new GridContainer { Columns = headings.Length };
        table.AddThemeConstantOverride("h_separation", 18);
        parent.AddChild(table);
        foreach (string heading in headings)
            UiStyle.AddLabel(table, heading, 14, UiStyle.Muted);
        return table;
    }

    private static void AddCell(Container table, string text, Color? color = null) => UiStyle.AddLabel(table, text, color: color);

    private static string DescribeState(CrewMember member)
    {
        if (member.Course != Course.None)
            return $"Lehrgang, noch {Days(member.CourseDaysLeft)}";
        if (member.IsExhausted)
            return "erschöpft";
        return member.SquadId == null ? "in Reserve" : "einsatzbereit";
    }

    private static string Days(int count) => count == 1 ? "1 Tag" : $"{count} Tage";

    private static string Describe(ManagementProblem problem) => problem switch
    {
        ManagementProblem.NotEnoughMoney => "Dafür reicht das Geld nicht",
        ManagementProblem.StationFull => "Auf den Wachen ist kein Platz mehr frei",
        ManagementProblem.InCourse => "Ist schon im Lehrgang",
        ManagementProblem.AlreadyQualified => "Alle Lehrgänge sind abgeschlossen",
        ManagementProblem.NothingToRepair => "Keine Wartung nötig",
        ManagementProblem.InWorkshop => "Ist schon in der Werkstatt",
        ManagementProblem.EngineMissing => "Ohne Löschfahrzeug kann niemand ausrücken",
        ManagementProblem.StationAlreadyOpen => "Diese Wache ist schon in Betrieb",
        ManagementProblem.TooFewCrew => $"Es fehlen einsatzbereite Kräfte (mindestens {Deployment.MinCrew})",
        _ => throw new ArgumentOutOfRangeException(nameof(problem))
    };
}
