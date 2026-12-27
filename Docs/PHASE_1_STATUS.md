# PHASE 1 – STATUS

Stand: 27.12.2026. Die Skripte sind geschrieben, wurden aber noch **nicht** in Unity ausgeführt.

![Vorschau der Teststadt](Images/phase-1-vorschau-stadt.png)

*Vorschau aus den Stadtdaten des Spiels, außerhalb von Unity gerendert. Kein Bild aus dem laufenden Spiel.*

| Nr. | Arbeitspaket | Stand |
|---|---|---|
| 1.1 | Unity-Projekt | Editor-Version, Paketliste und Einrichtungsskript vorhanden. Erstes Öffnen steht aus |
| 1.2 | Greybox-Stadt | Daten getestet, Aufbau in Unity steht aus |
| 1.3 | Kamera | Rechenlogik getestet, Bedienung in Unity steht aus |
| 1.4 | Personennavigation | Skript und PlayMode-Tests geschrieben, nicht ausgeführt |
| 1.5 | Straßengraph | Fertig und getestet |
| 1.6 | Windows-Build und Messung | Build-Skript geschrieben, nicht ausgeführt. Die Testszene zeigt die Bildrate an |

## Tests
- 28 von 28 Logik-Tests bestanden: `dotnet test Tests/FireCommand.Logic.Tests`.
- Die Laufzeit-Skripte wurden gegen die Schnittstellen von Unity 2021.3 kompiliert, das Input System dabei nur als Platzhalter. Das ersetzt keine Prüfung mit 6000.7.1f1.
- Die Editor-Skripte und PlayMode-Tests sind ungeprüft.

## Erster Start am Windows-PC
1. Unity Hub installieren und darüber den Editor `6000.7.1f1` mit „Windows Build Support“.
2. Im Hub „Add project from disk“ wählen und den Ordner `Game` öffnen.
3. Falls Unity fragt, das neue Input System aktivieren und den Editor neu starten lassen.
4. Im Menü **Fire Command > Projekt einrichten** wählen.
5. Szene `Assets/FireCommand/Scenes/DistrictTest` öffnen und auf Play drücken.
6. Tests über **Window > General > Test Runner** ausführen.

Die dabei erzeugten Dateien (`.meta`, `ProjectSettings`, `packages-lock.json`, Szene) gehören ins Repository.

## Bedienung der Testszene
Rechtsklick: Testfigur gehen lassen. Mausrad: Zoom. Mittlere Maustaste: drehen. Bildschirmrand oder WASD: verschieben. Leertaste: Pause.
