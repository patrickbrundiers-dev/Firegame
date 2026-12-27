# PHASE 3 – STATUS

Stand: 27.12.2026, zur Abnahme.

![Aufsitzen an der Wache](Images/phase-3-aufsitzen.png)
![Anfahrt](Images/phase-3-anfahrt.png)
![Drehleiter am Einsatzort](Images/phase-3-einsatzort.png)

*Bilder aus dem laufenden Spiel, aufgenommen ohne Grafikkarte. Die angezeigte Bildrate ist deshalb nicht aussagekräftig.*

## Umfang
| Funktion | Stand |
|---|---|
| HLF 20 (9 Plätze) und DLK 23/12 (3 Plätze) | Fertig als einfache Körper |
| Straßenrouting mit Rechtsverkehr, Kurven und Abstand | Fertig und getestet |
| Freier Halteplatz am Ziel, rückwärts in die Stellplätze der Wache | Fertig und getestet |
| Ein- und Absitzen | Fertig und getestet |
| Drehleiter am nächsten Gebäude auf- und abbauen | Fertig und getestet |
| Begründung bei abgelehnten Befehlen | Fertig und getestet |

Ohne Besatzung fährt kein Fahrzeug, mit aufgebauter Leiter fährt die DLK nicht. Werden beide Fahrzeuge zusammen geschickt, bekommt die DLK den Platz direkt am Ziel.

## Neue Bedienung
| Eingabe | Wirkung |
|---|---|
| Rechtsklick auf Fahrzeug | ausgewählte Einsatzkräfte steigen ein |
| Rechtsklick auf Boden | ausgewählte Fahrzeuge fahren zum nächsten Halteplatz |
| V | Besatzung sitzt ab |
| L | Drehleiter auf- oder abbauen |
| X | Auftrag abbrechen, das Fahrzeug hält rechts an |

## Tests
- Logik: 58 Tests mit `dotnet test Tests/FireCommand.Logic.Tests`
- Navigation: 7 Prüfungen in `Game/Tests/WalkerTest.tscn`
- Bedienung: 20 Prüfungen in `Game/Tests/ControlTest.tscn`
- Fahrzeuge: 13 Prüfungen einer ganzen Anfahrt in `Game/Tests/VehicleTest.tscn`

## Bekannte Einschränkungen
- Fahrzeuge wenden fast auf der Stelle und beachten an Kreuzungen keine Vorfahrt.
- Fahrende Fahrzeuge und Einsatzkräfte weichen einander nicht aus.
- Die Drehleiter hat noch keine Wirkung im Einsatz. Feuer, Wasser und Rettung gehören zu Phase 4.
- Fahrzeugdaten sind für das Spiel gerundet, Modelle sind Platzhalter ohne Herstellervorbild.
- Bedienung mit echter Maus und Bildrate auf einem Windows-PC sind noch nicht geprüft.
- Die unabhängige Prüfung durch Codex steht aus.
