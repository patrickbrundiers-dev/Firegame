# FIRE COMMAND – Projektpaket V2.0

Eigenständiges 3D-Feuerwehr-Echtzeitstrategiespiel für Windows-PC.

## Verbindliche Produktentscheidungen
- 3D-Echtzeitstrategie, isometrische und frei dreh-/zoombare Kamera
- Einsatzsimulation **und** Feuerwehrmanagement
- Hybrid aus nachvollziehbarem Realismus und zugänglichem Gameplay
- Direkte Steuerung einzelner Einsatzkräfte und Gruppen
- KI unterstützt die Ausführung erteilter Aufträge; die taktischen Entscheidungen bleiben beim Spieler
- Weltwachstum: kleines Stadtgebiet → Stadt → Region → Großregion
- Einzelspieler-only, lokale Simulation und Spielstände
- Godot 4.8 (.NET), C#, Windows x64 (ersetzt Unity seit dem 27.12.2026)

## Aktueller Stand
Fassung 1.11.0-rc1 mit sichtbaren [Schäden](Docs/SCHADENSMODELL.md), neuer Stadt, Dorf, Freiwilliger Feuerwehr, 35 neuen Einsätzen, Tag und Nacht und Wetter liegt zur Abnahme vor, siehe [Docs/WORLD_DESIGN.md](Docs/WORLD_DESIGN.md), [Docs/LEITSTELLE_UND_EINSAETZE.md](Docs/LEITSTELLE_UND_EINSAETZE.md) und [CHANGELOG.md](CHANGELOG.md). Schon enthalten ist die Fassung 1.6.0-rc1 mit berechnetem Raumbrand, sichtbarem Innenangriff, Ablauf nach FwDV 3 und 7, selbstständigem Löschangriff, Fahrzeughalle, Reservefahrzeugen und Polizei, ebenfalls noch nicht abgenommen: [Docs/PHASE_9_STATUS.md](Docs/PHASE_9_STATUS.md). Phase 8 mit Leitstelle, Rettungsdienst und Schadensmodell ist abgenommen. Grundlage ist der [Phase-0-Bericht](Docs/PHASE_0_BERICHT.md).

Voraussetzungen: .NET 10 SDK und [Godot 4.8, Ausgabe „.NET“](https://godotengine.org/download/archive/4.8-stable/).

- Logik-Tests: `dotnet test Tests/FireCommand.Logic.Tests`
- Spiel öffnen: in Godot `Game/project.godot` importieren und starten
- Installationsprogramm bauen: Windows-Export aus Godot nach `Builds/Windows`, danach der Aufruf aus `Tools/Installer/FireCommand.nsi` (NSIS)

## Einstieg für Claude Code
1. Repository in ein lokales Arbeitsverzeichnis entpacken.
2. `Tasks/Claude_Startauftrag.md` vollständig lesen.
3. `AGENTS.md` als verbindliche Arbeitsregeln lesen.
4. Phase 0 planen und Dokumente prüfen/ergänzen.
5. **Nicht** mit umfangreicher Gameplay-Implementierung beginnen, bevor der Projektinhaber Phase 0 freigegeben hat.

## Rollen
- Claude Code: Hauptentwickler und Umsetzer.
- Codex: unabhängiger Architektur- und Code-Prüfer.
- Projektinhaber: Freigabe großer Meilensteine und grundlegender Architekturänderungen.

## Paketinhalt
- `Docs/`: Game Design, Architektur, Systeme, Roadmap, Tests und Assetspezifikation
- `Tasks/`: Startauftrag für Claude und Review-Auftrag für Codex
- `Plans/`: Entwicklungsplan und Meilensteinplan
- `Logic/`: Spiellogik ohne Godot
- `Game/`: Godot-Projekt
- `Tests/`: Tests der Spiellogik
- `Assets/`: Konzeptreferenzen (nicht Teil des Spiels) und eigens erstellte schematische UI-/Icon-Referenzen

## Hinweis zu Assets
Die enthaltenen Grafiken sind Konzept- und Platzhalterreferenzen, keine fertigen, produktionsreifen 3D-Modelle oder lizenzierten Fahrzeugdaten. Vor Veröffentlichung müssen alle externen Assets und Marken-/Fahrzeugdarstellungen auf Nutzungsrechte geprüft werden.

## Rechte
Alle Rechte vorbehalten. Keine Nutzung, Vervielfältigung oder Weitergabe ohne Erlaubnis des Projektinhabers.
