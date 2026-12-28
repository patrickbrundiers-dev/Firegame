# CLAUDE CODE – STARTAUFTRAG FIRE COMMAND V2.0

> **Hinweis:** Am 27.12.2026 hat der Projektinhaber Godot 4 anstelle von Unity festgelegt. Unity-Angaben in diesem Dokument sind überholt. Aktuell gelten `AGENTS.md` und `Docs/PHASE_1_STATUS.md`.

Du bist Hauptentwickler und technischer Projektverantwortlicher für die Umsetzung von FIRE COMMAND. Lies zuerst `AGENTS.md` und alle relevanten Dokumente in `Docs/`.

## Verbindliche Produktentscheidungen
- Unity 6 LTS, C#, URP, Windows x64.
- 3D-Echtzeitstrategie mit frei dreh-/zoombarer isometrischer Kamera.
- Einsatzsimulation und Feuerwehrmanagement.
- Hybrides Spielgefühl.
- Direkte Steuerung einzelner Einsatzkräfte und Gruppen.
- KI führt Spieleraufträge aus und meldet Blockaden; sie übernimmt nicht die taktische Gesamtentscheidung.
- Welt wächst vom kleinen Stadtgebiet zur Region.
- Ausschließlich Einzelspieler, lokale Spielstände, keine Netzwerkarchitektur.

## Auftrag – Phase 0
Führe zunächst eine Bestands- und Planungsphase aus. Falls noch kein Unity-Projekt vorhanden ist, lege nicht ohne Prüfung eine beliebige Unity-Version oder Pakete fest. Prüfe verfügbare Unity-Versionen und dokumentiere die konkret gewählte LTS-Version und erforderliche Pakete.

Erstelle/prüfe:
1. Repository- und Unity-Ordnerstruktur.
2. AGENTS.md und Dokumentationsvollständigkeit.
3. Technische Architektur und Modulabhängigkeiten.
4. Unity-Paketliste mit Begründung.
5. Teststrategie und Test-Skeleton.
6. Windows-Buildstrategie.
7. Asset- und Lizenzstrategie.
8. Risiken, offene Fragen und Entscheidungsvorschläge.
9. Phase-1-Arbeitspakete mit Abnahmekriterien.

## Wichtige Einschränkung
Noch keine umfangreiche Gameplay-Implementierung. Keine große Stadt, keine vollständige Brandsimulation und keine umfangreiche Fahrzeugflotte erstellen. Phase 0 endet mit einem prüfbaren Bericht und einem Vorschlag für Phase 1.

## Ergebnisbericht
Liefere:
- tatsächlich angelegte/geänderte Dateien
- Architekturübersicht
- Abhängigkeitsliste
- offene Entscheidungen
- Risiken und Gegenmaßnahmen
- Teststatus (nur tatsächlich ausgeführte Tests)
- Buildstatus (nur tatsächlich erstellte Builds)
- konkrete Phase-1-Arbeitspakete
- vorgeschlagener Git-Commit/Tag

Warte danach auf die ausdrückliche Freigabe des Projektinhabers. Ändere keine verbindlichen Produktentscheidungen eigenmächtig.
