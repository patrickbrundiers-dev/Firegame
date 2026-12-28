# AGENTS.md – FIRE COMMAND

## Mission
Entwickle FIRE COMMAND als eigenständiges, modular aufgebautes 3D-Echtzeitstrategiespiel für Windows-PC. Dieses Dokument gilt für alle KI-Agenten und Entwickler im Repository.

## Nicht verhandelbare Produktentscheidungen
1. Godot 4 (.NET), C#, Windows x64. Am 27.12.2026 vom Projektinhaber anstelle von Unity festgelegt.
2. 3D-Welt mit isometrischer, frei drehbarer und zoombarer Kamera.
3. Einsatzsimulation und Feuerwehrmanagement sind gleichwertige Hauptsäulen.
4. Hybrides Spielgefühl: glaubwürdige Systeme, verständliche Bedienung.
5. Direkte Auswahl und Steuerung einzelner Einsatzkräfte und Gruppen.
6. KI führt konkrete Aufträge aus, trifft aber nicht eigenmächtig die übergeordneten taktischen Entscheidungen.
7. Weltwachstum von kleinem Stadtgebiet zur Region.
8. Ausschließlich Einzelspieler; keine Multiplayer-, Koop-, Server- oder Netzwerkarchitektur.
9. Lokale Spielstände; keine Online-Pflicht.
10. Große Meilensteine benötigen die ausdrückliche Freigabe des Projektinhabers.

## Arbeitsweise
- Vor Änderungen zuerst relevante Dokumentation und bestehenden Code lesen.
- Kleine, überprüfbare Arbeitspakete verwenden.
- Vor großen Umbauten einen Vorschlag mit Auswirkungen, Risiken und Migrationsweg vorlegen.
- Keine Funktionen stillschweigend entfernen.
- Keine Platzhalter als fertig implementierte Funktion ausgeben.
- Keine erfundenen Testergebnisse oder Builds melden.
- Bei nicht ausführbaren Tests den Grund nennen.
- Nach jeder Änderung betroffene Tests ausführen.
- Änderungen, offene Punkte und bekannte Einschränkungen dokumentieren.

## Architekturregeln
- Simulation, Präsentation, Eingabe und Persistenz trennen.
- Abhängigkeiten möglichst über Interfaces und klar definierte Events.
- Keine monolithischen God-Objects oder unkontrollierten Singletons.
- Statische Spieldaten und Konfigurationen als eigene Daten, getrennt vom Laufzeitzustand.
- Laufzeit-Zustände nicht versehentlich als globale Asset-Daten speichern.
- Missions- und Einsatzdefinitionen datengetrieben halten.
- Datenorientierte Sonderlösungen nur nach messbarem Performancebedarf einführen.
- Kein Multiplayer-Framework und keine Netzwerkabhängigkeit hinzufügen.
- Speichern/Laden versionieren und migrationsfähig planen.

## Godot- und C#-Regeln
- Reine Spiellogik liegt in `Logic/` und verweist nicht auf Godot. Godot-Aufrufe gehören nach `Game/`.
- Keine unnötigen `_Process()`-Schleifen pro Objekt; zentrale Ticks oder Events bevorzugen, wenn sinnvoll.
- Zeitabhängige Simulation über kontrollierte Simulationszeit führen.
- Zufallsgeneratoren seedbar machen, damit Tests reproduzierbar sind.
- Null-/Fehlerzustände explizit behandeln.
- Öffentliche APIs dokumentieren.
- Keine Asset- oder Paketabhängigkeit ohne Begründung.

## Qualitätssicherung
- NUnit-Tests in `Tests/` für deterministische Logik.
- Godot-Testszenen in `Game/Tests/` für Szenen, Navigation und Interaktionen.
- Kritische Tests für Befehlszustände, Navigation, Feuer, Wasser, Rettung und Save/Load.
- Vor Meilensteinabnahme einen Windows-x64-Build erstellen und manuell smoke-testen.
- Codex prüft Architektur, Korrektheit, Risiken und Testabdeckung unabhängig.

## Definition of Done
Ein Arbeitspaket ist erst fertig, wenn:
1. Implementierung vollständig und integriert ist.
2. Tests hinzugefügt/aktualisiert und ausgeführt wurden.
3. Keine bekannten Blocker offen sind oder diese klar dokumentiert sind.
4. Dokumentation und CHANGELOG aktualisiert sind.
5. Build-/Teststatus ehrlich berichtet wurde.

## Freigaberegel
Claude darf Phase 0 vorbereiten und ausführen. Für Phase 1 und jeden späteren großen Meilenstein ist eine ausdrückliche Freigabe des Projektinhabers erforderlich. Keine selbstständige Scope-Erweiterung.
