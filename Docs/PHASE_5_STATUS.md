# PHASE 5 – STATUS

Stand: 27.12.2026, zur Abnahme.

![Wache am ersten Tag](Images/phase-5-wache.png)
![Wache im Betrieb](Images/phase-5-betrieb.png)
![Ausrücken ohne Drehleiter](Images/phase-5-ausruecken.png)

*Bilder aus dem laufenden Spiel, aufgenommen ohne Grafikkarte. Die angezeigte Bildrate ist deshalb nicht aussagekräftig.*

## Ablauf
Das Spiel startet auf der Wache. Jeder Einsatz und jeder Tag ohne Einsatz kostet einen Tag. Dabei laufen Lehrgänge und Werkstatt weiter, das Personal erholt sich, und die Kasse bucht Zuschuss, Gehälter und Fahrzeugkosten.

## Umfang
| Funktion | Stand | Wirkung auf den Einsatz |
|---|---|---|
| Einstellen, höchstens neun Kräfte | Fertig und getestet | Mehr Kräfte rücken aus |
| Trupps einteilen, Reserve | Fertig und getestet | Reserve bleibt auf der Wache |
| Lehrgang Atemschutz (2 Tage) | Fertig und getestet | Erlaubt Rettung und Innenangriff |
| Fortbildung in drei Stufen (je 1 Tag) | Fertig, Wirkung nicht eigens getestet | Atemluft reicht je Stufe 10 % länger |
| Müdigkeit | Fertig und getestet | Ab 80 % fällt die Kraft aus |
| Verschleiß und Werkstatt | Fertig und getestet | Ohne HLF kein Einsatz, ohne DLK nur mit Atemschutzrettung |
| Kasse mit Buchungen | Fertig und getestet | Punkte im Einsatz bringen Geld |
| Drei Spielstände | Fertig und getestet | |

## Spielstände
- Versioniertes JSON im Benutzerordner von Godot, Unterordner `spielstaende`.
- Beim Überschreiben bleibt der vorherige Stand als Sicherung erhalten und wird bei Schäden automatisch geladen.
- Beschädigte, unvollständige oder neuere Dateien werden mit einer Meldung abgelehnt.

## Tests
- Logik: 97 Tests mit `dotnet test Tests/FireCommand.Logic.Tests`
- Navigation 7, Bedienung 20, Fahrzeuge 13 und Einsatz 19 Prüfungen in `Game/Tests/`
- Wache: 16 Prüfungen in `Game/Tests/StationTest.tscn` mit simulierten Mausklicks

## Bekannte Einschränkungen
- Gespeichert wird nur auf der Wache, nicht mitten im Einsatz. Es gibt kein automatisches Speichern.
- Laden und Überschreiben fragen nicht nach.
- Personal lässt sich nicht entlassen, neue Fahrzeuge lassen sich nicht kaufen.
- Beträge und Müdigkeit sind nur rechnerisch abgestimmt.
- Bedienung mit echter Maus und Bildrate auf einem Windows-PC sind noch nicht geprüft.
- Die unabhängige Prüfung durch Codex steht aus.
