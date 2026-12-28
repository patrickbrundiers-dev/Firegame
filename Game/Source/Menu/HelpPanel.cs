using System;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Menu;

/// <summary>Übersicht über Bedienung und Ablauf eines Einsatzes.</summary>
public partial class HelpPanel : Control
{
    private static readonly (string Input, string Effect)[] Controls =
    {
        ("Linksklick", "Einheit auswählen"),
        ("Linke Taste ziehen", "Mehrere Einheiten auswählen"),
        ("Strg und Linksklick", "Auswahl ergänzen"),
        ("Rechtsklick", "Gehen, fahren, einsteigen, Einsatzort oder Hydrant"),
        ("Doppelklick", "Zur Einheit springen"),
        ("WASD oder Bildrand", "Karte verschieben"),
        ("Mausrad", "Heran- und herauszoomen"),
        ("Mittlere Taste ziehen", "Ansicht drehen"),
        ("Tab", "Zum nächsten laufenden Einsatz springen"),
        ("Strg und 1 bis 9", "Auswahl als Gruppe merken"),
        ("1 bis 9", "Gruppe auswählen, zweimal drücken springt hin"),
        ("Leertaste", "Pause, Befehle bleiben möglich"),
        ("Maus auf einem Icon ruhen lassen", "Name des Befehls anzeigen"),
        ("V, L, X", "Absitzen, Drehleiter, Auftrag abbrechen"),
        ("Esc", "Auswahl aufheben, danach Menü"),
        ("F1", "Diese Hilfe")
    };

    private static readonly string[] Rules =
    {
        "Notrufe nimmst du oben in der Mitte an und alarmierst dort die Fahrzeuge. Sie rücken von selbst aus und kehren nach dem Einsatz zurück.",
        "Vor Ort das Löschfahrzeug auswählen und „Löschangriff aufbauen“ wählen. Der Angriffstrupp erkundet, rettet und löscht, der Wassertrupp legt die Leitungen zu Verteiler und Hydrant, der Schlauchtrupp die Schläuche zu den Rohren.",
        "Danach steht der Wassertrupp als Sicherheitstrupp vor dem Eingang und kommt Trupps in Not entgegen. Der Angriffstrupp geht mit Rohr vor und hängt einen Rauchvorhang in die Tür. In einen Raum mit eigenem Trupp kommt kein Wasser von außen.",
        "Droht einer Person der Tod, geht der Trupp sofort ohne Rohr hinein. Trupps mit Fortbildung erkennen das früher und kommen im Rauch schneller voran.",
        "Der „Schnellangriff“ spart den Verteiler: Ein Trupp löscht gleich mit der Leitung am Fahrzeug, aber mit weniger Wasser. Das Löschfahrzeug muss dafür höchstens 50 Meter vom Eingang stehen.",
        "Am Einsatzort stellen sich die Fahrzeuge selbst auf: Löschfahrzeuge vor und hinter dem Gebäude, die Drehleiter davor, der Rettungsdienst mit freier Abfahrt. Von Hand umgestellte Fahrzeuge bleiben stehen.",
        "Fahrzeuge fahren mit Rechtsklick auch über Höfe und Wiesen. „Nah heranfahren“ bringt sie vor das Gebäude, mit Abstand zur Hitze.",
        "Jeder andere Befehl nimmt einen Trupp aus dem Löschangriff heraus. An einen Verteiler passen drei Rohre. Der Rettungsdienst versorgt Patienten selbstständig.",
        "In die Klinik geht es erst auf deinen Befehl. Bei Lebensgefahr gehört ein Notarzt dazu.",
        "Die Polizei sperrt von selbst ab. Ohne Absperrung stehen nach einer Weile Schaulustige im Weg, dann dauern Versorgung und Befreiung länger.",
        "TLF, Rüstwagen und GW-Atemschutz haben keine eigene Besatzung, ein Trupp der Wache wechselt beim Alarm herüber. Das TLF bringt 4000 Liter mit, der Rüstwagen befreit schneller, am GW-Atemschutz geht der Flaschenwechsel schneller.",
        "Nach dem Feuer bleiben Glutnester, die wieder aufflammen können. Der Löschangriff löscht sie mit ab. Ein Lüfter drückt den Rauch hinaus und beschleunigt die Trupps, facht ein offenes Feuer aber an.",
        "Ist ein Trupp im Gebäude, öffnet sich das Haus auf seinem Geschoss, und du siehst ihn arbeiten. In den Einstellungen lässt sich das abschalten.",
        "Ins Gebäude dürfen nur Trupps aus zwei Kräften mit Atemschutz. Bei wenig Luft kommen sie von selbst heraus.",
        "Der Tank des Löschfahrzeugs reicht nicht lange. Hydranten sind blaue Punkte auf der Karte. Eine Leitung reicht bis 300 Meter, dauert dann aber länger. Ohne Hydrant speist das Tanklöschfahrzeug ein und holt im Pendelverkehr Nachschub.",
        "Ein großes Feuer strahlt auf Nachbarhäuser, Bäume und geparkte Autos. Werden sie zu heiß, brennen sie mit. Eine Riegelstellung hält sie nass.",
        "Bei einem Unfall zuerst den Brandschutz sicherstellen, sonst kann sich auslaufender Kraftstoff entzünden. Dann sichert der Trupp das Auto, schafft einen Zugang und befreit die Person. „Sofortrettung“ geht schneller, verletzt sie aber zusätzlich.",
        "Bei mehreren Verletzten sichtet der Rettungsdienst zuerst: Rot wird sofort versorgt und gefahren, Gelb danach, Grün kann warten. Jeder Rettungswagen nimmt eine Person mit.",
        "Geräte holt der Trupp erst am Fahrzeug, das sie geladen hat. Steht es weit weg, dauert es länger.",
        "Funkstatus der Fahrzeuge: 1 frei unterwegs, 2 auf der Wache, 3 auf Anfahrt, 4 am Einsatzort, 6 nicht einsatzbereit, 7 Patient an Bord.",
        "Brennt es lange, stürzt das Dach ein. Fahrzeuge direkt am Feuer nehmen Schaden und müssen in die Werkstatt.",
        "Links steht nach der Erkundung die Lagebeurteilung: größte Gefahr, geschätzte Zeit und ein Vorschlag. Entscheiden musst du.",
        "Wer am Fenster noch klettern kann, kommt über die Steckleiter heraus, vier Kräfte sind schneller als zwei. Das Sprungpolster geht am schnellsten, die Person verletzt sich aber. Beides geht ohne Atemschutz.",
        "Bei der Riegelstellung kühlt ein Trupp, was neben dem Brand noch heil ist. „Rückzug“ holt alle rechtzeitig heraus und kostet anders als ein Notrückzug keine Punkte.",
        "Gruppenführer (GF, blaue Weste) und Einsatzleiter (EL, gelbe Weste, kommt mit dem ELW) erkunden und führen von selbst. Unter Führung arbeiten die Trupps schneller, mit Führungsstelle am ELW siehst du Gefahren früher. Hast du sie weggeschickt, holt „Einsatz führen“ sie zurück.",
        "Das Tanklöschfahrzeug hat einen Wasserwerfer für 55 Meter. Er leert den Tank schnell und ruht, solange ein Trupp im Gebäude ist.",
        "Bei technischer Hilfe erst die Lage erkunden, dann den angezeigten Arbeitsschritt wählen. Die Trupps machen mit dem nächsten Schritt von selbst weiter. Rüstwagen oder Drehleiter beschleunigen manche Arbeiten.",
        "Oben stehen Uhrzeit und Wetter. Wind treibt Feuer und Rauch, Regen macht Straßen glatt. Der zweite Rettungswagen und die zweite Streife haben nur tagsüber Dienst.",
        "Bei großen Lagen erscheint oben „Alarmstufe erhöhen“, sobald vor Ort jemand führt. Dann kommen auch dienstfreie Besatzungen und alle Freiwilligen, kleine Notrufe warten.",
        "Winkt vor einem brennenden Wohnhaus ein Zeuge, sagt er dem erkundenden Trupp sofort, ob noch jemand drin ist. Das spart Zeit.",
        "Die Notaufnahme hat drei Plätze, oben steht, wie viele frei sind. Ist sie voll, wartet der Rettungswagen davor, nur Lebensgefahr geht vor. Nach manchen Fahrten wird er desinfiziert und ist so lange in Status 6.",
        "Im Dunkeln stellt das nächste Löschfahrzeug seinen Lichtmast auf. Bis er leuchtet, vergehen einige Sekunden.",
        "Wer mit Gefahrstoff gearbeitet hat, steigt erst nach der Dekontamination wieder ein.",
        "Notrückzüge kosten Punkte, Zeit zählt am wenigsten."
    };

    public static HelpPanel Create(Action onClose)
    {
        var help = new HelpPanel { Name = "Hilfe", ProcessMode = ProcessModeEnum.Always };
        help.SetAnchorsPreset(LayoutPreset.FullRect);
        VBoxContainer list = UiStyle.AddDialog(help, "Hilfe", out _);
        var table = new GridContainer { Columns = 2 };
        table.AddThemeConstantOverride("h_separation", 28);
        list.AddChild(table);
        foreach ((string input, string effect) in Controls)
        {
            UiStyle.AddLabel(table, input, 17, UiStyle.Warning);
            UiStyle.AddLabel(table, effect, 17);
        }

        list.AddChild(new HSeparator());
        foreach (string rule in Rules)
        {
            Label label = UiStyle.AddLabel(list, rule, 17);
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.CustomMinimumSize = new Vector2(760, 0);
        }

        UiStyle.AddMenuButton(list, "Schließen", onClose).SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        return help;
    }
}
