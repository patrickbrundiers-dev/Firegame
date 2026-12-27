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
- Unity 6 LTS, C#, URP, Windows x64

## Aktueller Stand
Phase 1 läuft: [Docs/PHASE_1_STATUS.md](Docs/PHASE_1_STATUS.md). Grundlage ist der [Phase-0-Bericht](Docs/PHASE_0_BERICHT.md).

Logik-Tests ohne Unity ausführen (benötigt .NET 8 SDK): `dotnet test Tests/FireCommand.Logic.Tests`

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
- `Game/`: Unity-Projekt
- `Tests/`: Testlauf der Spiellogik ohne Unity
- `Assets/`: Konzeptreferenzen (nicht Teil des Unity-Projekts) und eigens erstellte schematische UI-/Icon-Referenzen

## Hinweis zu Assets
Die enthaltenen Grafiken sind Konzept- und Platzhalterreferenzen, keine fertigen, produktionsreifen 3D-Modelle oder lizenzierten Fahrzeugdaten. Vor Veröffentlichung müssen alle externen Assets und Marken-/Fahrzeugdarstellungen auf Nutzungsrechte geprüft werden.

## Rechte
Alle Rechte vorbehalten. Keine Nutzung, Vervielfältigung oder Weitergabe ohne Erlaubnis des Projektinhabers.
