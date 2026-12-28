# CONTROL SYSTEM

## Grundsatz
Direkte Steuerung ist verbindlich. Der Spieler kann Einzelpersonen oder Gruppen auswählen und Aufträge erteilen. Die KI führt Aufträge aus, ohne die strategische Kontrolle zu übernehmen.

## Eingabe-Mapping (Vorschlag, später remappable)
- Linksklick: Auswahl
- Strg+Linksklick: Auswahl hinzufügen/entfernen
- Ziehrahmen: Mehrfachauswahl
- Rechtsklick: Bewegen / Kontextaktion
- Doppelklick: Kamera fokussieren
- Mausrad: Zoom
- Mittlere Maustaste: Kamera drehen/verschieben
- Leertaste: Pause/Weiter
- Tab: zum nächsten angenommenen, laufenden Einsatz (`ControlCenter.FocusNext`)
- Strg und 1 bis 9: Auswahl als Gruppe merken, Ziffer allein: Gruppe auswählen, zweimal: Kamera springt hin (`SelectionGroups`). Gruppen gelten für den laufenden Dienst.
- Escape: Kontextmenü schließen, Auswahl aufheben, danach Pausemenü
- V: Absitzen, L: Drehleiter, X: Auftrag abbrechen
- F1: Hilfe

## Leitstelle
- Ein Notruf klingelt oben in der Mitte. „Annehmen“ zeigt Meldung, Ort und Vorschlag für die Fahrzeuge.
- „Alarmieren“ schickt die gewählten Fahrzeuge selbstständig los. „Kräfte nachalarmieren“ schickt weitere.
- Laufende Einsätze stehen in der Leiste oben, ein Klick wechselt dorthin.
- Rettungswagen: „Patient versorgen“ und „In den Rettungswagen bringen“, danach fährt er zur Klinik.

## Löschangriff
- „Löschangriff aufbauen“ gilt für die gewählten Trupps oder Fahrzeuge. Die Besatzung sitzt ab und erledigt Erkundung, Rettung, Verteiler, Leitungen, Hydrant und Löschen selbst.
- Ein einzelner Befehl an einen Trupp geht vor.
- Fahrzeuge in der Halle wählt ein Klick auf das Tor.

## Auswahlregeln
- Nur auswählbare, aktive Einheiten erhalten Selection State.
- Gruppen können mehrere Einheitstypen enthalten, sofern Befehle kompatibel sind.
- Nicht kompatible Befehle werden klar erklärt und nicht stillschweigend ausgeführt.
- Auswahl bleibt bei Kamerabewegung erhalten.

## Befehlslebenszyklus
Created → Validated → Accepted → Executing → Completed / Blocked / Failed / Cancelled.

## UX-Anforderungen
- Auswahlmarker gut sichtbar, aber nicht überladen.
- Befehlsziel und Pfadvorschau.
- Status-/Fehlerhinweise pro Einheit.
- Befehlsleiste am unteren Rand zeigt die Befehle zur aktuellen Auswahl als Icons ohne Text. Der Name erscheint, wenn die Maus auf dem Icon stehen bleibt. Neue Befehle brauchen ein Icon in `Tools/Grafik/befehle.py` und einen Eintrag in `CommandIcons.cs`, sonst erscheinen sie als Textknopf.
- Was die Lage gerade nicht zulässt, bleibt grau an seinem Platz und nennt den Grund. `TacticalCommands.ObstacleTo` prüft das mit denselben Regeln wie der Befehl selbst.
- Ein Icon am Mauszeiger zeigt vorab, was der Rechtsklick auslöst.
- Schneller Wechsel zwischen Einzel- und Gruppenansicht.
- Alle Aktionen per Maus ausführbar; Tastatur-Shortcuts ergänzen.
- Eingaben konfigurierbar halten.
