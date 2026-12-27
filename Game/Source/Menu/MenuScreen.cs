using System;
using System.Collections.Generic;
using FireCommand.Domain.Management;
using FireCommand.Game.Presentation;
using FireCommand.Game.Settings;
using FireCommand.Infrastructure;
using Godot;

namespace FireCommand.Game.Menu;

/// <summary>
/// Startmenü und Pausemenü. Zeigt immer genau eine Seite: Hauptseite, Spielstände, Einstellungen oder Hilfe.
/// </summary>
public partial class MenuScreen : CanvasLayer
{
    private GameSettings _settings;
    private SaveGameStore _store;
    private TextureRect _picture;
    private ColorRect _shade;
    private Control _page;
    private Action _showMain;
    private string _problem;

    public event Action NewGameRequested;
    public event Action<int> LoadRequested;
    public event Action TitleRequested;
    public event Action QuitRequested;

    /// <summary>Das Menü wurde geschlossen, ohne das Spiel zu verlassen.</summary>
    public event Action Closed;

    public void Initialize(GameSettings settings, SaveGameStore store)
    {
        _settings = settings;
        _store = store;
        Layer = 10;
        ProcessMode = ProcessModeEnum.Always;
        _picture = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://Assets/Oberflaeche/titel.jpg"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered
        };
        _shade = new ColorRect { Color = new Color(0.02f, 0.03f, 0.05f, 0.62f) };
        _page = new Control { Name = "Seite", MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (Control layer in new Control[] { _picture, _shade, _page })
        {
            AddChild(layer);
            layer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }

        Visible = false;
    }

    /// <param name="problem">Meldung über einen fehlgeschlagenen Ladeversuch oder null.</param>
    public void ShowTitle(string problem = null)
    {
        _problem = problem;
        _picture.Visible = true;
        _shade.Visible = false;
        Open(ShowTitlePage);
    }

    /// <summary>Pausemenü über dem laufenden Spiel.</summary>
    /// <param name="duringIncident">Weist darauf hin, dass der Einsatz nicht gespeichert wird.</param>
    public void ShowPause(bool duringIncident)
    {
        _picture.Visible = false;
        _shade.Visible = true;
        Open(() => ShowPausePage(duringIncident));
    }

    public void ShowHelp()
    {
        _picture.Visible = false;
        _shade.Visible = true;
        Open(() => Replace(HelpPanel.Create(Close)));
    }

    public override void _Input(InputEvent input)
    {
        if (!Visible || input is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        // Solange das Menü offen ist, erreichen Tasten das Spiel darunter nicht.
        GetViewport().SetInputAsHandled();
        if (key.Keycode == Key.Escape && !_picture.Visible)
            Close();
        else if (key.Keycode == Key.Escape)
            _showMain();
    }

    private void Open(Action showMain)
    {
        _showMain = showMain;
        Visible = true;
        showMain();
    }

    private void Close()
    {
        Visible = false;
        UiStyle.Clear(_page);
        Closed?.Invoke();
    }

    private void Replace(Control content)
    {
        UiStyle.Clear(_page);
        _page.AddChild(content);
    }

    private void ShowTitlePage()
    {
        var content = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        content.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        Replace(content);

        PanelContainer panel = UiStyle.CreatePanel(accented: true);
        content.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterLeft, Control.LayoutPresetMode.Minsize, 70);
        panel.GrowVertical = Control.GrowDirection.Both;
        var margin = new MarginContainer();
        foreach (string side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 16);
        panel.AddChild(margin);
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 10);
        margin.AddChild(list);
        UiStyle.AddLabel(list, "FIRE COMMAND", 46);
        UiStyle.AddLabel(list, "Führe deine Feuerwehr", 20, UiStyle.Muted);
        list.AddChild(new Control { CustomMinimumSize = new Vector2(0, 12) });

        int? latest = _store.LatestSlot();
        if (latest is { } slot)
        {
            Button resume = UiStyle.AddMenuButton(list, "Fortsetzen", () => LoadRequested?.Invoke(slot));
            UiStyle.Highlight(resume);
        }

        Button start = UiStyle.AddMenuButton(list, "Neue Feuerwehr", () => NewGameRequested?.Invoke());
        if (latest == null)
            UiStyle.Highlight(start);
        else
            UiStyle.AddMenuButton(list, "Spielstand laden", ShowSaves);
        AddCommonButtons(list);
        UiStyle.AddMenuButton(list, "Beenden", () => QuitRequested?.Invoke());
        if (_problem != null)
            UiStyle.AddLabel(list, _problem, 16, UiStyle.Bad);

        Label version = new() { Text = $"Version {ProjectSettings.GetSetting("application/config/version")}" };
        content.AddChild(version);
        version.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 16);
        version.GrowHorizontal = Control.GrowDirection.Begin;
    }

    private void ShowPausePage(bool duringIncident)
    {
        VBoxContainer list = CreateDialog("Pause");
        UiStyle.Highlight(UiStyle.AddMenuButton(list, "Weiterspielen", Close));
        AddCommonButtons(list);
        UiStyle.AddMenuButton(list, "Zum Startmenü", () => TitleRequested?.Invoke());
        UiStyle.AddMenuButton(list, "Spiel beenden", () => QuitRequested?.Invoke());
        string note = duringIncident
            ? "Der laufende Einsatz wird nicht gespeichert.\nFortsetzen beginnt vor diesem Einsatz."
            : "Der Stand wird automatisch gespeichert.";
        UiStyle.AddLabel(list, note, 15, UiStyle.Muted).HorizontalAlignment = HorizontalAlignment.Center;
    }

    private void AddCommonButtons(Container list)
    {
        UiStyle.AddMenuButton(list, "Einstellungen", () => Replace(SettingsPanel.Create(_settings, _showMain)));
        UiStyle.AddMenuButton(list, "Hilfe", () => Replace(HelpPanel.Create(_showMain)));
    }

    private void ShowSaves()
    {
        VBoxContainer list = CreateDialog("Spielstand laden");
        foreach ((int slot, string name) in SlotNames())
        {
            FireDepartment department = _store.Peek(slot);
            string text = department != null
                ? $"{name}: Tag {department.Day}, {UiStyle.Euro(department.Budget)}, Einsätze: {department.IncidentCount}"
                : _store.Exists(slot) ? $"{name}: nicht lesbar" : $"{name}: leer";
            Button button = UiStyle.AddMenuButton(list, text, () => LoadRequested?.Invoke(slot));
            button.Disabled = department == null;
        }

        UiStyle.AddMenuButton(list, "Zurück", _showMain);
    }

    private static IEnumerable<(int Slot, string Name)> SlotNames()
    {
        yield return (SaveGameStore.AutomaticSlot, "Automatisch");
        for (int slot = 1; slot <= SaveGameStore.SlotCount; slot++)
            yield return (slot, $"Platz {slot}");
    }

    private VBoxContainer CreateDialog(string title)
    {
        var content = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        content.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        Replace(content);
        return UiStyle.AddDialog(content, title, out _);
    }
}
