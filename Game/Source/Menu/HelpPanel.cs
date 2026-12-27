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
        ("Leertaste", "Pause, Befehle bleiben möglich"),
        ("V, L, X", "Absitzen, Drehleiter, Auftrag abbrechen"),
        ("Esc", "Auswahl aufheben, danach Menü"),
        ("F1", "Diese Hilfe")
    };

    private static readonly string[] Rules =
    {
        "Notrufe nimmst du oben in der Mitte an und alarmierst dort die Fahrzeuge. Sie rücken von selbst aus und kehren nach dem Einsatz zurück.",
        "Vor Ort das Löschfahrzeug auswählen und „Löschangriff aufbauen“ wählen. Der Angriffstrupp erkundet, rettet und löscht, der Wassertrupp legt die Leitungen zu Verteiler und Hydrant, der Schlauchtrupp die Schläuche zu den Rohren.",
        "Jeder andere Befehl nimmt einen Trupp aus dem Löschangriff heraus. An einen Verteiler passen drei Rohre. Der Rettungsdienst versorgt Patienten selbstständig.",
        "In die Klinik geht es erst auf deinen Befehl. Bei Lebensgefahr gehört ein Notarzt dazu.",
        "Die Polizei sperrt von selbst ab. Ohne Absperrung stehen nach einer Weile Schaulustige im Weg, dann dauern Versorgung und Befreiung länger.",
        "TLF, Rüstwagen und GW-Atemschutz haben keine eigene Besatzung, ein Trupp der Wache wechselt beim Alarm herüber. Das TLF bringt 4000 Liter mit, der Rüstwagen befreit schneller, am GW-Atemschutz geht der Flaschenwechsel schneller.",
        "Ins Gebäude dürfen nur Trupps aus zwei Kräften mit Atemschutz. Bei wenig Luft kommen sie von selbst heraus.",
        "Der Tank des Löschfahrzeugs reicht nicht lange. Hydranten sind blaue Punkte auf der Karte.",
        "Bei einem Unfall zuerst den Brandschutz sicherstellen, sonst kann sich auslaufender Kraftstoff entzünden.",
        "Funkstatus der Fahrzeuge: 1 frei unterwegs, 2 auf der Wache, 3 auf Anfahrt, 4 am Einsatzort, 6 nicht einsatzbereit, 7 Patient an Bord.",
        "Brennt es lange, stürzt das Dach ein. Fahrzeuge direkt am Feuer nehmen Schaden und müssen in die Werkstatt.",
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
