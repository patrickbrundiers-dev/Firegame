using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.Audio;
using FireCommand.Game.Incidents;
using FireCommand.Game.Presentation;
using FireCommand.Game.Settings;
using FireCommand.Infrastructure;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>
/// Prüft Startmenü, Einstellungen, Pausemenü, automatisches Speichern, Übersichtskarte, Befehlsleiste und Geräusche.
/// </summary>
public partial class MenuTest : SceneTest
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "firecommand-" + Guid.NewGuid());
    private MainScene _main;

    private string SettingsPath => Path.Combine(_folder, "einstellungen.cfg");

    protected override async Task Prepare()
    {
        Directory.CreateDirectory(_folder);
        await StartGame();
    }

    protected override async Task Run()
    {
        try
        {
            await ChangeSettings();
            await PlayAndPause();
            await UseMapAndActions();
            await HearIncident();
            await Continue();
            await SurviveDamagedFiles();
        }
        finally
        {
            Directory.Delete(_folder, true);
        }
    }

    private async Task StartGame()
    {
        _main?.QueueFree();
        _main = new MainScene { SaveDirectory = _folder, SettingsPath = SettingsPath };
        AddChild(_main);
        await Frames(3);
    }

    private async Task ChangeSettings()
    {
        Check(_main.Menu.Visible && _main.Station == null, "Das Spiel beginnt mit dem Startmenü");
        Check(FindButton("Fortsetzen") == null, "Ohne Spielstand gibt es nichts fortzusetzen");

        await ClickButton("Einstellungen");
        var volume = (HSlider)_main.FindChild("Regler_Gesamtlautstärke", true, false);
        volume.Value = 0;
        Check(AudioServer.IsBusMute(0), "Der Regler ganz links schaltet den Ton aus");
        volume.Value = 0.5;
        Check(!AudioServer.IsBusMute(0) && Mathf.Abs(AudioServer.GetBusVolumeDb(0) + 6) < 0.1f, "Der Regler stellt die Lautstärke ein");
        var quality = (OptionButton)_main.FindChild("Grafik", true, false);
        quality.EmitSignal(OptionButton.SignalName.ItemSelected, (int)GraphicsQuality.Low);
        await ClickButton("Fertig");

        GameSettings saved = GameSettings.Load(SettingsPath);
        Check(Mathf.IsEqualApprox(saved.MasterVolume, 0.5f) && saved.Quality == GraphicsQuality.Low, "Die Einstellungen bleiben gespeichert");
        await ClickButton("Hilfe");
        Check(_main.FindChild("Hilfe", true, false) != null, "Die Hilfe lässt sich öffnen");
        await Press(Key.Escape);
        Check(FindButton("Neue Feuerwehr") != null, "Esc führt aus der Hilfe zurück");
    }

    private async Task PlayAndPause()
    {
        await ClickButton("Neue Feuerwehr");
        Check(_main.Station?.Visible == true && !_main.Menu.Visible, "Neue Feuerwehr öffnet die Wache");
        Check(File.Exists(Path.Combine(_folder, "automatisch.json")), "Der Beginn wird automatisch gespeichert");
        await ClickButton("Tag ohne Einsatz beenden");
        Check(new SaveGameStore(_folder).Load(SaveGameStore.AutomaticSlot).Department.Day == 2, "Jeder Tag wird automatisch gespeichert");

        await ClickButton("Dienst beginnen");
        await _main.District.Walkable.WaitUntilReady();
        Check(GetViewport().Scaling3DScale < 1 && GetViewport().Msaa3D == Viewport.Msaa.Disabled, "Niedrige Grafik gilt auch im Einsatz");
        _main.District.Commands.Selection.Set(new[] { "unit.01" });
        await Press(Key.Escape);
        Check(!_main.Menu.Visible && _main.District.Commands.Selection.UnitIds.Count == 0, "Esc hebt zuerst die Auswahl auf");
        await Press(Key.Escape);
        Check(_main.Menu.Visible && GetTree().Paused, "Esc ohne Auswahl öffnet das Pausemenü");
        await Press(Key.Space);
        Check(GetTree().Paused, "Die Leertaste wirkt nicht hinter dem Menü");
        await ClickButton("Weiterspielen");
        Check(!_main.Menu.Visible && !GetTree().Paused, "Weiterspielen setzt den Einsatz fort");

        await Press(Key.Space);
        await Press(Key.F1);
        await Press(Key.Escape);
        Check(!_main.Menu.Visible && GetTree().Paused, "Eine Pause des Spielers bleibt nach dem Menü bestehen");
        await Press(Key.Space);
    }

    private async Task UseMapAndActions()
    {
        DistrictScene district = _main.District;
        var map = (MiniMap)_main.FindChild("Karte", true, false);
        MapPoint site = district.Commands.Operations.Incident.Entrance;
        await Click(map.GetGlobalRect().Position + map.PlaceOf(site), MouseButton.Left);
        Check(district.StrategyCamera.Focus.DistanceTo(site) < 5, "Ein Klick auf die Übersichtskarte springt zum Ort");
        Check(map.GetGlobalRect().End.X <= GetViewport().GetVisibleRect().Size.X, "Die Übersichtskarte liegt im Bild");

        string engine = district.Vehicles.Keys.First();
        // Der Notruf kann schon früher eingegangen sein, wenn das Wegenetz lange braucht. Dann ist zuletzt ein Klick zu hören, bis es wieder klingelt.
        var sound = (InterfaceSound)district.FindChild("Meldetoene", true, false);
        Check(await Until(() => district.Commands.Operations.Incident.Phase == IncidentPhase.Active && sound.LastPlayed == "notruf", 20), "Der Notruf klingelt");
        await ClickButton("Annehmen");
        Check(district.Commands.Center.IsAnswered(district.Commands.Operations), "Die Leitstelle nimmt den Notruf an");
        await ClickButton("Schließen");
        string[] crew = district.Units.Values.Where(unit => unit.Unit.IsFireService && !VolunteerService.Includes(unit.Unit.Id)).Select(unit => unit.Unit.Id).ToArray();
        district.Commands.Selection.Set(crew);
        await Frames(2);
        Check(FindButton("Lage erkunden") != null, "Die Befehlsleiste zeigt Aufträge für Einsatzkräfte");
        await CheckIcons();
        district.Commands.Board(engine);
        Check(await Until(() => district.Commands.Crew.CrewOf(engine).Count == crew.Length, 60), "Alle steigen ein");
        district.Commands.Selection.Set(new[] { engine });
        await Frames(2);
        await ClickButton("Zum Einsatzort fahren");
        Check(await Until(() => district.Commands.Traffic.IsMoving(engine), 5), "Das Fahrzeug fährt über die Befehlsleiste los");
        await Frames(3);
        Check(district.Sound.SirenVehicle == engine, "Auf der Anfahrt läuft das Martinhorn");
        Check(await Until(() => !district.Commands.Traffic.IsMoving(engine), 90), "Das Fahrzeug kommt an");
        await Frames(3);
        Check(district.Sound.SirenVehicle == null, "Am Ziel verstummt das Martinhorn");
        Check(IncidentGuide.NextStep(district.Commands) == GuideStep.StartFireAttack, "Der Hinweis rät zum Löschangriff");
    }

    private async Task CheckIcons()
    {
        Check(CommandIcons.Commands.All(command => CommandIcons.Of(command) != null)
            && Enum.GetValues<WorkKind>().All(kind => CommandIcons.Of(IncidentTexts.OrderOf(kind)) != null), "Jeder Befehl hat ein Icon");
        Button[] buttons = _main.District.FindChild("Befehle", true, false).FindChildren("*", nameof(Button), true, false).Cast<Button>().ToArray();
        Check(buttons.Length > 1 && buttons.All(button => button.Icon != null && button.Text.Length == 0), "Die Befehlsleiste zeigt nur Icons");
        Button explore = FindButton("Lage erkunden");
        Vector2 center = explore.GetGlobalRect().GetCenter();
        Check(TooltipLabel() == null, "Ohne Maus gibt es keinen Hinweis");
        GetViewport().PushInput(new InputEventMouseMotion { Position = center, GlobalPosition = center, Relative = Vector2.One }, true);
        Check(await Until(() => TooltipLabel()?.Text == "Lage erkunden", 3), "Bleibt die Maus stehen, erscheint der Name des Befehls");
        Vector2 away = new(center.X, 300);
        GetViewport().PushInput(new InputEventMouseMotion { Position = away, GlobalPosition = away, Relative = away - center }, true);
        Check(await Until(() => TooltipLabel() == null, 3), "Danach verschwindet der Name wieder");
        Check(FindButton("Abbrechen") == null, "Ohne laufenden Auftrag gibt es nichts abzubrechen");
        await CheckHints();
    }

    /// <summary>Das Icon am Mauszeiger zeigt, was der Rechtsklick an dieser Stelle auslöst.</summary>
    private async Task CheckHints()
    {
        DistrictScene district = _main.District;
        var input = (UnitCommandInput)district.FindChild("Eingabe", true, false);
        string[] crew = district.Commands.Selection.UnitIds.ToArray();
        MapPoint entrance = district.Commands.Operations.Incident.Entrance;
        district.StrategyCamera.LookAt(entrance);
        await Frames(3);
        Vector3 lawn = new MapPoint(entrance.X, entrance.Z - 12).ToWorld();
        await Hover(lawn);
        Check(input.Hint == CommandIcons.Walk, "Am Boden zeigt der Mauszeiger Gehen");
        await Hover(new MapPoint(entrance.X, entrance.Z + 3).ToWorld() + Vector3.Up * 2);
        Check(input.Hint == CommandIcons.FileOf("Lage erkunden"), $"Am Gebäude zeigt er den ersten möglichen Auftrag ({input.Hint})");
        district.Commands.Selection.Set(new[] { district.Vehicles.Keys.First() });
        await Hover(lawn);
        Check(input.Hint == CommandIcons.Impossible, "Ein Fahrzeug ohne Besatzung zeigt das Verbotszeichen");
        district.Commands.Selection.Set(Array.Empty<string>());
        await Hover(lawn);
        Check(input.Hint == null, "Ohne Auswahl gibt es kein Icon am Mauszeiger");
        district.Commands.Selection.Set(crew);
        await Frames(2);
    }

    private async Task Hover(Vector3 place)
    {
        Vector2 at = ScreenOf(place);
        GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = Vector2.One }, true);
        await Frames(15);
    }

    private Label TooltipLabel() => GetTree().Root.FindChildren("*", nameof(Label), true, false).Cast<Label>()
        .FirstOrDefault(label => label.ThemeTypeVariation == "TooltipLabel" && label.IsVisibleInTree());

    private async Task HearIncident()
    {
        DistrictScene district = _main.District;
        Check(district.Sound.IsFireAudible, "Das Feuer ist zu hören");
        await ClickButton("Absitzen (V)");
        await district.Walkable.WaitUntilReady();
        string[] squad = district.Units.Values.Where(unit => unit.Unit.SquadId == "squad.attack").Select(unit => unit.Unit.Id).ToArray();
        district.Commands.Selection.Set(squad);
        await Frames(2);
        await ClickButton("Außenangriff");
        Check(await Until(() => district.Sound.IsWaterAudible, 120), "Der Wasserstrahl ist zu hören");
        foreach (FireCell cell in district.Commands.Operations.Incident.Fire.Cells)
            district.Commands.Operations.Incident.Fire.ApplyWater(cell, 1000);
        await Until(() => !district.Commands.Operations.Incident.Fire.IsBurning, 5);
        await Frames(20);
        Check(!district.Sound.IsFireAudible && !district.Sound.IsWaterAudible, "Nach dem Löschen ist es wieder still");
    }

    private async Task Continue()
    {
        await Press(Key.Escape);
        await Press(Key.Escape);
        await ClickButton("Zum Startmenü");
        await Frames(3);
        Check(_main.Station == null && _main.District == null && !GetTree().Paused, "Das Startmenü beendet den Einsatz");
        await StartGame();
        await ClickButton("Fortsetzen");
        Check(_main.Station.Department.Day == 2, "Fortsetzen lädt nach einem Neustart den letzten Stand");
    }

    private async Task SurviveDamagedFiles()
    {
        File.WriteAllText(SettingsPath, "[spiel]\ngesamt=\"laut\"\ngrafik=\"99\"\neffekte=nan\nvollbild=3\n");
        foreach (string save in Directory.GetFiles(_folder, "automatisch*"))
            File.WriteAllText(save, "kaputt");
        await StartGame();
        Check(_main.Settings.MasterVolume is > 0 and <= 1 && _main.Settings.EffectsVolume > 0 && Enum.IsDefined(_main.Settings.Quality),
            "Unbrauchbare Einstellungen fallen auf den Standard zurück");
        await ClickButton("Fortsetzen");
        Check(_main.Station == null && _main.Menu.Visible, "Ein unlesbarer Spielstand führt zurück ins Startmenü");
        await ClickButton("Neue Feuerwehr");
        Check(_main.Station?.Visible == true, "Danach lässt sich neu beginnen");
    }

    private Button FindButton(string text) => _main.FindChildren("*", nameof(Button), true, false).Cast<Button>()
        .FirstOrDefault(button => button.IsVisibleInTree() && NameOf(button).StartsWith(text, StringComparison.Ordinal));

    private async Task ClickButton(string text)
    {
        // Die Befehlsleiste prüft fünfmal je Sekunde, was geht, und kann den Knopf dabei neu anlegen.
        bool isReady = await Until(() => FindButton(text) is { Disabled: false }, 1);
        Check(isReady, $"Knopf „{text}“ ist da und geht");
        if (isReady)
            await Click(FindButton(text).GetGlobalRect().GetCenter(), MouseButton.Left);
    }
}
