# PHASE 4 – STATUS

Stand: 27.12.2026, zur Abnahme.

![Lage nach der Erkundung](Images/phase-4-lage.png)
![Außenangriff und Rettung](Images/phase-4-angriff.png)
![Einsatzbericht](Images/phase-4-abschluss.png)

*Bilder aus dem laufenden Spiel, aufgenommen ohne Grafikkarte. Die angezeigte Bildrate ist deshalb nicht aussagekräftig.*

## Ablauf des Einsatzes
1. Wenige Sekunden nach dem Start kommt der Alarm: Wohnungsbrand, eine Person wird vermisst.
2. Trupps aufsitzen lassen, Fahrzeuge zum Mehrfamilienhaus schicken, absitzen.
3. Lage erkunden. Erst danach ist bekannt, wo die Person ist.
4. Person durch einen Atemschutztrupp oder über die Drehleiter retten.
5. Innen oder außen löschen, Hydrant anschließen.
6. Sind Feuer und Rettung erledigt, folgt die Bewertung. Danach lässt sich ein neuer Einsatz starten.

## Umfang
| Funktion | Stand |
|---|---|
| Feuer und Rauch in zwölf Wohnungen, reproduzierbar | Fertig und getestet |
| Löschwasser aus dem Tank (2000 l) und vom Hydranten | Fertig und getestet |
| Erkundung, Rettung, Innen- und Außenangriff | Fertig und getestet |
| Rettung über die Drehleiter | Fertig, nur in der Logik getestet |
| Atemluft, Rückzug bei Hitze oder Luftmangel | Fertig und getestet |
| Bewertung mit höchstens 100 Punkten | Fertig und getestet |

## Neue Bedienung
| Eingabe | Wirkung |
|---|---|
| Rechtsklick auf das brennende Haus | Menü mit Aufträgen für Trupps oder Drehleiter |
| Rechtsklick auf einen Hydranten | Leitung zum HLF verlegen oder abbauen |

Ins Gebäude geht nur ein vollständiger Trupp mit Atemschutz, also Angriffs- oder Wassertrupp.

## Tests
- Logik: 73 Tests mit `dotnet test Tests/FireCommand.Logic.Tests`
- Navigation 7, Bedienung 20 und Fahrzeuge 13 Prüfungen in `Game/Tests/`
- Einsatz: 19 Prüfungen in `Game/Tests/IncidentTest.tscn`, vom Alarm bis zur Bewertung mit simulierten Mausklicks

## Bekannte Einschränkungen
- Innenräume sind nicht begehbar. Trupps im Gebäude werden als Beschriftung am Fenster gezeigt.
- Es gibt einen Einsatzort und immer dieselbe Person. Nur die Ausbreitung ändert sich von Einsatz zu Einsatz.
- Die Drehleiter löscht nicht, Rettungsdienst und Ton fehlen.
- Einsatzkräfte können sich nicht verletzen, sie ziehen sich vorher zurück.
- Der Schwierigkeitsgrad ist nur rechnerisch abgestimmt und noch von niemandem gespielt worden.
- Speichern und Laden folgt laut Meilensteinplan mit Phase 5.
- Bedienung mit echter Maus und Bildrate auf einem Windows-PC sind noch nicht geprüft.
- Die unabhängige Prüfung durch Codex steht aus.
