# PHASE 7 – STATUS

Stand: 27.12.2026, Release-Kandidat 1.0.0-rc1, am 27.12.2026 vom Projektinhaber abgenommen.

![Startmenü](Images/phase-7-startmenue.png)
![Ausrücken](Images/phase-7-ausruecken.png)
![Wohnungsbrand](Images/phase-7-einsatz.png)
![Verkehrsunfall](Images/phase-7-unfall.png)
![Wache](Images/phase-7-wache.png)
![Einstellungen](Images/phase-7-einstellungen.png)

*Bilder aus dem laufenden Spiel, aufgenommen ohne Grafikkarte.*

## Umfang
| Bereich | Stand |
|---|---|
| Menüs | Startmenü, Pausemenü, Einstellungen, Hilfe, automatischer Spielstand neben den drei eigenen |
| Bedienung im Einsatz | Übersichtskarte, Befehlsleiste zur Auswahl, Vorschlag für den nächsten Schritt (abschaltbar), „Zum Einsatzort fahren“ |
| Funk | Rufname und Status je Fahrzeug: 1 frei unterwegs, 2 auf der Wache, 3 auf Anfahrt, 4 am Einsatzort, 6 nicht einsatzbereit |
| Sammelbefehl | „Alle abbauen und aufsitzen“ beendet Aufträge und schickt jeden zu dem Fahrzeug, mit dem er kam. Trupps im Gebäude kommen erst heraus und brauchen den Befehl dann noch einmal |
| Geräusche | Motor, Martinhorn, Feuer, Wasser, Rettungsgerät, Tore, Stadt und Meldetöne, alle rechnerisch erzeugt (`Tools/Ton`) |
| Leistung | Grafikstufen Niedrig, Mittel und Hoch |
| Installation | `FireCommand-Setup.exe`, nur für den angemeldeten Benutzer, ohne Administratorrechte, mit Deinstallation. Spielstände bleiben beim Entfernen erhalten |

## Spielbalance
Gemessen mit simulierten Spielern, nicht mit Menschen.

- Wer den Hinweisen folgt und vor jedem Befehl 10 Sekunden überlegt, erreicht 81 bis 100 Punkte, bei 25 Sekunden 61 bis 100, bei 40 Sekunden 27 bis 99.
- Selbst mit 5 Punkten je Einsatz geht die Feuerwehr in 40 Tagen nicht pleite. Die Feuerwache Ost ist mit 90 Punkten ab Tag 5 bezahlbar, mit 60 Punkten ab Tag 11.
- Vergütung je Einsatz: 600 € und 30 € je Punkt. Die Feuerwache Ost kostet jetzt 25.000 € statt 15.000 €.
- Von außen löscht Wasser an Fahrzeugen schlechter als vorher. Meist braucht es dort zwei Trupps.

## Testbericht
| Prüfung | Ergebnis |
|---|---|
| Logik, `dotnet test Tests/FireCommand.Logic.Tests` | 154 bestanden |
| Navigation, Bedienung, Fahrzeuge (`Game/Tests`) | 7, 20 und 18 bestanden |
| Einsatz, Wache, Stadt | 19, 20 und 35 bestanden |
| Menüs, Einstellungen, Speichern, Beenden | 34 bestanden |
| Windows | GitHub Actions installiert das Spiel ohne Bildausgabe, startet einen Einsatz, beendet es und entfernt es wieder. Ergebnis im Pull Request |

Aufwand je Grafikstufe in der Stadtansicht, gemessen ohne Grafikkarte und deshalb nur untereinander vergleichbar:

| Stufe | Zeit je Bild | Zeichenaufrufe | Grafikspeicher |
|---|---|---|---|
| Hoch | 590 bis 700 ms | 1.092 bis 1.408 | 124 MB |
| Mittel | 475 bis 660 ms | 594 bis 1.075 | 102 MB |
| Niedrig | 165 bis 180 ms | 483 bis 637 | 69 MB |

## Bekannte Einschränkungen
- Die Bildrate auf einem echten PC ist nicht gemessen, das Spiel wurde noch von keinem Menschen auf Windows gespielt.
- Die Geräusche sind nur auf Pegel und saubere Übergänge geprüft, angehört hat sie noch niemand.
- Das Installationsprogramm ist nicht signiert. Windows warnt deshalb beim ersten Start vor einem unbekannten Herausgeber.
- Tastenbelegung und Sprache sind fest, Deutsch ist die einzige Sprache.
- Ein laufender Einsatz lässt sich nicht speichern. Nach einem Abbruch geht es vor dem Einsatz weiter.
- Immer nur ein Einsatz gleichzeitig, nur Feuerwehr, kein Verkehr, immer Abendlicht.
- Die unabhängige Prüfung durch Codex steht aus.

## Backup
Der vollständige Projektverlauf liegt als Git-Bündel im Projektordner unter `phase-7/FireCommand-Quellstand-1.0.0-rc1.bundle`. Wiederherstellen mit `git clone FireCommand-Quellstand-1.0.0-rc1.bundle firegame`. Dieselbe Fassung liegt auf GitHub.
