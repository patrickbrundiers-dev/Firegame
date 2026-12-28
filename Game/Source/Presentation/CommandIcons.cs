using System;
using System.Collections.Generic;
using FireCommand.Domain.Incidents;
using FireCommand.Game.Incidents;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Icons der Befehlsleiste. Gezeichnet werden sie von <c>Tools/Grafik/befehle.py</c>.</summary>
public static class CommandIcons
{
    public const string People = "auswahl-kraefte";
    public const string Vehicles = "auswahl-fahrzeuge";

    // Was der Rechtsklick auslöst
    public const string Walk = "maus-gehen";
    public const string Drive = "maus-fahren";
    public const string Board = "maus-einsteigen";
    public const string Hydrant = "maus-hydrant";
    public const string Menu = "maus-menue";
    public const string Impossible = "maus-nicht-moeglich";

    private const string Folder = "res://Assets/Oberflaeche/Befehle/";

    private static readonly Dictionary<string, string> Files = new()
    {
        ["Löschangriff aufbauen"] = "loeschangriff",
        ["Schnellangriff"] = "schnellangriff",
        ["Innenangriff (Atemschutz)"] = "innenangriff",
        ["Außenangriff"] = "aussenangriff",
        ["Tor öffnen (Trennschleifer)"] = "tor-oeffnen",
        ["Feuer löschen"] = "feuer-loeschen",
        ["Riegelstellung (Nachbarn kühlen)"] = "riegelstellung",
        ["Sicherheitstrupp stellen"] = "sicherheitstrupp",
        ["Lüfter aufstellen"] = "luefter",
        ["Glutnester ablöschen"] = "glutnester",
        ["Trupp in Not helfen"] = "trupp-in-not",
        ["Brandschutz sicherstellen"] = "brandschutz",
        ["Person retten (Atemschutz)"] = "person-retten",
        ["Person über Steckleiter retten"] = "steckleiter-retten",
        ["Sprungpolster (letztes Mittel)"] = "sprungpolster",
        ["Löschangriff über Drehleiter"] = "drehleiter-loeschen",
        ["Löschangriff über Drehleiter beenden"] = "drehleiter-loeschen-beenden",
        ["Person über Drehleiter retten"] = "drehleiter-retten",
        ["Person befreien (Rettungsgerät)"] = "befreien",
        ["Sofortrettung (Lebensgefahr)"] = "sofortrettung",
        ["Lage erkunden"] = "erkunden",
        ["Einsatz führen"] = "fuehren",
        ["Einsatzstelle absperren"] = "absperren",
        ["Verletzte sichten"] = "sichten",
        ["Patient versorgen"] = "versorgen",
        ["In den Rettungswagen bringen"] = "in-rettungswagen",
        ["Zum Einsatzort fahren"] = "zum-einsatzort",
        ["Nah heranfahren"] = "nah-heranfahren",
        ["Zur Wache fahren"] = "zur-wache",
        ["Absitzen (V)"] = "absitzen",
        ["Drehleiter auf- oder abbauen"] = "drehleiter",
        ["Wasserwerfer an oder aus"] = "wasserwerfer",
        ["Wasser im Pendelverkehr holen"] = "pendelverkehr",
        ["Abbrechen (X)"] = "abbrechen",
        [IncidentTexts.OrderOf(WorkKind.ResetAlarm)] = "arbeit-anlage",
        [IncidentTexts.OrderOf(WorkKind.SilenceDetector)] = "arbeit-rauchmelder",
        [IncidentTexts.OrderOf(WorkKind.OpenDoor)] = "arbeit-tuer",
        [IncidentTexts.OrderOf(WorkKind.SpreadBinder)] = "arbeit-oel-streuen",
        [IncidentTexts.OrderOf(WorkKind.SweepBinder)] = "arbeit-kehren",
        [IncidentTexts.OrderOf(WorkKind.SawTree)] = "arbeit-baum",
        [IncidentTexts.OrderOf(WorkKind.ClearRoad)] = "arbeit-strasse",
        [IncidentTexts.OrderOf(WorkKind.ShutOffGas)] = "arbeit-gas",
        [IncidentTexts.OrderOf(WorkKind.MeasureGas)] = "arbeit-messen",
        [IncidentTexts.OrderOf(WorkKind.PumpWater)] = "arbeit-pumpen",
        [IncidentTexts.OrderOf(WorkKind.FreeLift)] = "arbeit-aufzug",
        [IncidentTexts.OrderOf(WorkKind.SweepChimney)] = "arbeit-schornstein",
        [IncidentTexts.OrderOf(WorkKind.SecureRoofPart)] = "arbeit-dachteil",
        [IncidentTexts.OrderOf(WorkKind.RescueAnimal)] = "arbeit-tier",
        [IncidentTexts.OrderOf(WorkKind.SecureVehicle)] = "arbeit-fahrzeug",
        [IncidentTexts.OrderOf(WorkKind.SealLeak)] = "arbeit-leck",
        [IncidentTexts.OrderOf(WorkKind.CollectHazmat)] = "arbeit-gefahrstoff",
        [IncidentTexts.OrderOf(WorkKind.RescueFromWater)] = "arbeit-wasserrettung",
        [IncidentTexts.OrderOf(WorkKind.CoolBattery)] = "arbeit-akku",
        [IncidentTexts.OrderOf(WorkKind.PropWall)] = "arbeit-stuetzen",
        [IncidentTexts.OrderOf(WorkKind.FreeChild)] = "arbeit-kind",
        [IncidentTexts.OrderOf(WorkKind.SawBranch)] = "arbeit-ast",
        [IncidentTexts.OrderOf(WorkKind.ClearDrains)] = "arbeit-gully",
        [IncidentTexts.OrderOf(WorkKind.SqueezePipe)] = "arbeit-gasleitung",
        [IncidentTexts.OrderOf(WorkKind.EarthLine)] = "arbeit-erden",
        [IncidentTexts.OrderOf(WorkKind.SearchArea)] = "arbeit-suchen",
        [IncidentTexts.OrderOf(WorkKind.LaunchBoat)] = "arbeit-boot",
        [IncidentTexts.OrderOf(WorkKind.DiveForPerson)] = "arbeit-taucher",
        [IncidentTexts.OrderOf(WorkKind.PullOutCar)] = "arbeit-winde"
    };

    private static readonly HashSet<string> ForFire = new()
    {
        "loeschangriff", "schnellangriff", "innenangriff", "aussenangriff", "feuer-loeschen", "riegelstellung", "sicherheitstrupp",
        "luefter", "glutnester", "wasserwerfer", "pendelverkehr", "drehleiter-loeschen", "drehleiter-loeschen-beenden"
    };

    private static readonly HashSet<string> ForHelp = new()
    {
        "trupp-in-not", "brandschutz", "person-retten", "steckleiter-retten", "sprungpolster", "drehleiter-retten", "befreien",
        "sofortrettung", "sichten", "versorgen", "in-rettungswagen"
    };

    /// <summary>Hintergrund je Bereich: Rot für Brandbekämpfung, Beige für Retten und Helfen, Blaugrau für alles andere.</summary>
    public static Color ColorOf(string command) => !Files.TryGetValue(command, out string file) ? UiStyle.GeneralCommand
        : ForFire.Contains(file) ? UiStyle.FireCommand
        : ForHelp.Contains(file) || file.StartsWith("arbeit-", StringComparison.Ordinal) ? UiStyle.HelpCommand : UiStyle.GeneralCommand;

    /// <summary>Alle Befehle, für die ein Icon hinterlegt ist.</summary>
    public static IReadOnlyCollection<string> Commands => Files.Keys;

    /// <returns>Icon zum Befehl oder null, wenn noch keins gezeichnet ist.</returns>
    public static Texture2D Of(string command) => FileOf(command) is { } file ? Load(file) : null;

    public static string FileOf(string command) => Files.GetValueOrDefault(command);

    public static Texture2D Load(string file) => GD.Load<Texture2D>($"{Folder}{file}.svg");
}
