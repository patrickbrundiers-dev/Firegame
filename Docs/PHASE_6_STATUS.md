# PHASE 6 – STATUS

Stand: 27.12.2026, zur Abnahme.

![Verkehrsunfall](Images/phase-6-unfall.png)
![Gewerbebrand](Images/phase-6-lagerhalle.png)
![Oststadt](Images/phase-6-oststadt.png)
![Zwei Wachen](Images/phase-6-wache.png)

*Bilder aus dem laufenden Spiel, aufgenommen ohne Grafikkarte. Die angezeigte Bildrate ist deshalb nicht aussagekräftig.*

## Einsatzarten
| Art | Orte | Besonderheit |
|---|---|---|
| Wohnungsbrand | Weststadt, Oststadt | Wie in Phase 4 |
| Hausbrand | Weststadt, Oststadt | Zwei Geschosse, Person im 1. OG |
| Gewerbebrand | Möbelhaus, Lagerhalle | In der Lagerhalle ist niemand in Gefahr, dafür zählt der Sachschaden mehr |
| Fahrzeugbrand | Zwei Parkplätze | Nur Außenangriff, Feuer greift auf Nachbarautos über |
| Verkehrsunfall | Landstraße, Oststadt | Eingeklemmte Person, nur das HLF 20 hat Rettungsgerät. Ohne Brandschutz entzündet sich der Kraftstoff nach 150 bis 240 Sekunden |

Der erste Einsatz einer neuen Wache ist immer der Wohnungsbrand in der Weststadt. Danach wechselt die Lage zufällig, nie zweimal dieselbe hintereinander.

## Feuerwache Ost
Kostet 15.000 €. Sie bringt ein LF 10, den Angriffstrupp Ost, den Wassertrupp Ost und sechs weitere Plätze. Zugeteilte Kräfte starten dort und sind in der Oststadt schneller vor Ort.

## Abnahmekriterium: Erweiterung ohne Umbau
Stadtteile, Einsatzlagen und Wachen sind Dateneinträge. Die Schritte stehen in [TECHNICAL_ARCHITECTURE.md](TECHNICAL_ARCHITECTURE.md) unter „Erweiterung der Welt“.

## Spielstände
Das Format hat jetzt Version 2. Ein mit Phase 5 geschriebener Spielstand liegt als Testdatei bei und wird beim Laden umgewandelt. Phase 5 kann neue Spielstände nicht lesen.

## Tests
- Logik: 121 Tests mit `dotnet test Tests/FireCommand.Logic.Tests`
- Navigation 7, Bedienung 20, Fahrzeuge 13, Einsatz 19 und Wache 20 Prüfungen in `Game/Tests/`
- Stadt: 34 Prüfungen in `Game/Tests/CityTest.tscn`. Verkehrsunfall und Fahrzeugbrand werden mit simulierten Mausklicks bis zur Bewertung gespielt, jede der neun Lagen wird gestartet und bedient.

## Bekannte Einschränkungen
- Hausbrand und Gewerbebrand sind nur in der Logik bis zum Ende durchgespielt, nicht mit Mausklicks.
- Es gibt keine Übersichtskarte. Zum Einsatzort führt der Knopf in der Lagetafel.
- Immer nur ein Einsatz gleichzeitig.
- Krankenhaus, Bahnhof und dichte Innenstadt aus dem Weltkonzept fehlen noch.
- Es fahren keine Autos im Verkehr, und Einsatzfahrzeuge weichen Unfallautos nicht aus. Diese stehen deshalb neben der Straße.
- Gebäude und Autos sind weiterhin einfache Körper.
- Schwierigkeit und Beträge sind nur rechnerisch abgestimmt, Bedienung mit echter Maus und Bildrate auf einem Windows-PC nicht geprüft.
- Die unabhängige Prüfung durch Codex steht aus.
