# PHASE 2 – STATUS

Stand: 27.12.2026, zur Abnahme.

![Auswahl](Images/phase-2-auswahl.png)
![Gruppe unterwegs](Images/phase-2-unterwegs.png)
![Blockierter Auftrag](Images/phase-2-blockiert.png)

*Bilder aus dem laufenden Spiel, aufgenommen ohne Grafikkarte. Die angezeigte Bildrate ist deshalb nicht aussagekräftig.*

## Umfang
| Funktion | Stand |
|---|---|
| Einzel- und Mehrfachauswahl, Auswahlrahmen | Fertig und getestet |
| Drei Trupps mit je zwei Kräften | Fertig, Auswahl über die Liste |
| Bewegungsauftrag für Einzelne und Gruppen mit Abstand am Ziel | Fertig und getestet |
| Auftragsstatus nach `CONTROL_SYSTEM.md` | Fertig und getestet |
| Blockade melden, dreimal neu versuchen, dann beenden | Fertig und getestet |
| Befehle während der Pause | Fertig und getestet |
| Weg- und Zielanzeige | Fertig |

## Bedienung
| Eingabe | Wirkung |
|---|---|
| Linksklick / Ziehrahmen | auswählen |
| Strg + Klick oder Rahmen | Auswahl ergänzen, per Klick auch entfernen |
| Rechtsklick | Auswahl dorthin schicken |
| Doppelklick | Kamera auf die Einsatzkraft richten |
| X | Auftrag abbrechen |
| Esc | Auswahl aufheben |
| Leertaste | Pause |
| Mausrad, mittlere Taste, Bildschirmrand oder WASD | Zoom, drehen, verschieben |

## Tests
- Logik: 43 Tests mit `dotnet test Tests/FireCommand.Logic.Tests`
- Navigation: 7 Prüfungen in `Game/Tests/WalkerTest.tscn`
- Bedienung: 20 Prüfungen mit simulierten Eingaben in `Game/Tests/ControlTest.tscn`

## Bekannte Einschränkungen
- Einsatzkräfte weichen einander unterwegs nicht aus und können sich durchlaufen.
- Tastenbelegung ist noch nicht änderbar, Gruppen-Hotkeys fehlen (laut `GAMEPLAY_DESIGN.md` später vorgesehen).
- Figuren sind Platzhalter ohne Animation.
- Bedienung mit echter Maus und Bildrate auf einem Windows-PC sind noch nicht geprüft.
- Die unabhängige Prüfung durch Codex steht aus.
