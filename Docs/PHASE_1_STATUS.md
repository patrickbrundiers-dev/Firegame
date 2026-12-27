# PHASE 1 – STATUS

Stand: 27.12.2026. Engine: Godot 4.8 (.NET).

![Stadtgebiet](Images/phase-1-stadt.png)
![Feuerwache](Images/phase-1-wache.png)
![Einsatzort](Images/phase-1-einsatzort.png)

*Bilder aus dem laufenden Spiel, aufgenommen ohne Grafikkarte. Die angezeigte Bildrate ist deshalb nicht aussagekräftig.*

| Nr. | Arbeitspaket | Stand |
|---|---|---|
| 1.1 | Spielprojekt anlegen | Fertig, mit Godot statt Unity |
| 1.2 | Greybox-Stadt | Fertig: Straßen, Wache, Mehrfamilienhaus, Gewerbe, Wohnhäuser, Hydranten |
| 1.3 | Kamera | Umgesetzt, Rechenlogik getestet. Bedienung mit echter Maus noch nicht geprüft |
| 1.4 | Personennavigation | Fertig und getestet |
| 1.5 | Straßengraph | Fertig und getestet |
| 1.6 | Windows-Build und Messung | Der Build wird bei jedem Pull Request erstellt und unter Windows ohne Bildausgabe gestartet. Die Messung der Bildrate auf einem echten PC steht aus |

## Tests
- Logik: `dotnet test Tests/FireCommand.Logic.Tests` (28 Tests)
- Stadt und Navigation: `godot --path Game --headless res://Tests/WalkerTest.tscn` (7 Prüfungen)
- Beides läuft bei jedem Pull Request. Dort entsteht auch das Windows-Programm `FireCommand-Windows`.

## Spielbilder aufnehmen
Unter Linux ohne Grafikkarte, vorher einmal `dotnet build Game/FireCommand.sln`:

`xvfb-run -a -s "-screen 0 1600x900x24" godot --path Game --rendering-driver opengl3 --rendering-method gl_compatibility --fixed-fps 10 -- --screenshot=/tmp/spiel.png`

## Bedienung der Testszene
Rechtsklick: Testfigur gehen lassen. Mausrad: Zoom. Mittlere Maustaste: drehen. Bildschirmrand oder WASD: verschieben. Leertaste: Pause.
