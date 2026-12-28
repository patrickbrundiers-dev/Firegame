# PHASE 0 – BERICHT UND VORSCHLAG FÜR PHASE 1

> **Hinweis:** Am 27.12.2026 hat der Projektinhaber Godot 4 anstelle von Unity festgelegt. Unity-Angaben in diesem Dokument sind überholt. Aktuell gelten `AGENTS.md` und `Docs/PHASE_1_STATUS.md`.

Stand: 27.12.2026. Der Projektinhaber hat Phase 1 am selben Tag mit Unity 6.7 LTS freigegeben. Fortschritt: [PHASE_1_STATUS.md](PHASE_1_STATUS.md).

## 1. Kurzfassung
- Das Konzept ist in sich tragfähig und für den Start vollständig genug.
- Empfehlung: Unity 6.7 LTS, Editor `6000.7.1f1`.
- Repository, Testskelett und ein kleiner Simulationskern (Uhr, Zufall) sind angelegt.
- Es gibt noch **kein** in Unity geöffnetes Projekt und **keinen** Windows-Build. In der Arbeitsumgebung war kein Unity-Editor installiert.

## 2. Repository-Struktur
| Pfad | Inhalt |
|---|---|
| `Game/` | Unity-Projekt. Editor-Version und Paketliste sind vorgegeben, den Rest erzeugt der Editor |
| `Game/Assets/FireCommand/` | Eigener Code und eigene Inhalte |
| `Tests/FireCommand.Logic.Tests/` | Führt die EditMode-Tests ohne Unity aus |
| `Assets/` | Konzeptreferenzen aus dem Projektpaket, nicht Teil des Spiels |
| `Docs/`, `Plans/`, `Tasks/` | Dokumentation, Planung, Aufträge |

Das Unity-Projekt liegt in `Game/`, weil Unity selbst einen Ordner `Assets/` benötigt. Im Wurzelverzeichnis würden die Konzeptbilder sonst als Spielinhalte importiert.

## 3. Prüfung der Unterlagen
### Unterschiede zwischen Übersichtsbild und ZIP
| Im Bild genannt | In der ZIP |
|---|---|
| `Entwicklungsplan.pdf`, `Meilensteinplan.xlsx` | als `.md` und `.csv` vorhanden |
| `Gantt_Plan.png` | fehlt |
| `Assets/Vehicles`, `Characters`, `Environment`, `Textures` | fehlen |
| Fahrzeug- und Einheitenskizzen, Mindmaps | fehlen |
| `LICENSE.md` | fehlt; nicht nötig, da alle Rechte vorbehalten sind |
| `Assets/UI_Design` | heißt `UI_Concepts` und enthält einen Entwurf |

Nichts davon blockiert Phase 1, die mit Greybox-Geometrie arbeitet.

### Widersprüche in den Dokumenten
| Thema | Befund | Vorschlag |
|---|---|---|
| Auftragsstatus | `GAMEPLAY_DESIGN` und `CONTROL_SYSTEM` nennen verschiedene Statuslisten | Lebenszyklus aus `CONTROL_SYSTEM` verwenden; „unterwegs“ und „aktiv“ werden Unterzustände von `Executing`. `Blocked` ist nicht endgültig |
| Weltstufen | Bild: 3 Stufen, `WORLD_DESIGN`: 4 Stufen | `WORLD_DESIGN` gilt |
| Mittlere Maustaste | Drehen und Verschieben sind doppelt belegt | Mittlere Taste dreht; der Bildschirmrand oder WASD verschiebt. So bleibt alles allein mit der Maus bedienbar |
| Speichern | Abnahme erst in M5, Tests und Architektur setzen es früher voraus | Zustände ab M2 speicherbar halten, einfaches Save/Load in M4 |

## 4. Architekturübersicht
Die vier Schichten aus `TECHNICAL_ARCHITECTURE.md` werden als Unity-Assemblies getrennt. Der Compiler verhindert so unerlaubte Abhängigkeiten.

| Assembly | Darf verwenden | Unity-API | Inhalt |
|---|---|---|---|
| `FireCommand.Core` | nichts | nein | Simulationsuhr, Zufall |
| `FireCommand.Domain` | Core | nein | Einheiten, Befehle, Feuer, Rauch, Wasser, Gebäude, Einsätze, Management, Wirtschaft |
| `FireCommand.Application` | Core, Domain | nein | Auswahl, Befehlsannahme, Einsatzablauf, Schnittstellen für Navigation und Speicherung |
| `FireCommand.Infrastructure` | Core, Domain, Application | ja | NavMesh-Adapter, Straßengraph-Daten, Spielstände, ScriptableObject-Daten |
| `FireCommand.Presentation` | Core, Domain, Application | ja | Kamera, Eingabe, UI, Animation, VFX, Audio |
| `FireCommand.Bootstrap` | alle | ja | Zusammenbau beim Start, keine Spiellogik |

In Phase 0 wurde nur `FireCommand.Core` angelegt. Die 19 Module der Architektur werden Namensräume innerhalb dieser Schichten und keine eigenen Assemblies.

## 5. Unity-Version
| | Unity 6.3 LTS | Unity 6.7 LTS |
|---|---|---|
| Geprüfter Patch | 6000.3.31f1 | 6000.7.1f1 |
| Erschienen | Dezember 2025 | Dezember 2026 |
| Support (Personal) | bis Dezember 2027 | zwei Jahre, also bis etwa Dezember 2028 |
| Reife | ein Jahr Fehlerbehebungen | erst wenige Wochen alt |

**Empfehlung: 6.7 LTS.** Das Projekt hat noch keinen Altbestand und läuft über acht Phasen, die voraussichtlich länger als der Support von 6.3 dauern. Risiko sind frühe Fehler. Deshalb wird die Patchversion fixiert und nur bewusst gewechselt. Unity 7 kommt nicht infrage, weil Unity 6 verbindlich ist.

## 6. Pakete
Versionen laut Unity-Handbuch für 6000.7. „Kern“ bedeutet: Die Version ist an den Editor gebunden.

| Paket | Version | Art | Begründung |
|---|---|---|---|
| `com.unity.render-pipelines.universal` | 17.7 | Kern | URP ist verbindlich |
| `com.unity.inputsystem` | 6.7 | Kern | Belegbare Eingaben |
| `com.unity.test-framework` | 1.9 | Kern | EditMode- und PlayMode-Tests |
| `com.unity.ugui` | 2.7 | Kern | HUD und Text |

Die Personennavigation nutzt die NavMesh-Schnittstelle des Editors selbst. Das Zusatzpaket `com.unity.ai.navigation` ist dafür nicht nötig.

Bewusst **nicht** vorgesehen: Netzwerk- und Multiplayer-Pakete, Entities/ECS, Addressables, Cinemachine, SQLite. Die Kamera ist einfach genug für eigenen Code. Spielstände beginnen als versioniertes JSON. Die exakten Patchversionen hält der Editor in Arbeitspaket 1.1 in `manifest.json` und `packages-lock.json` fest.

## 7. Teststrategie
- **Kern, Domain, Application:** EditMode-Tests. Sie laufen zusätzlich mit `dotnet test Tests/FireCommand.Logic.Tests` ohne Unity, auch bei jedem Pull Request.
- **Navigation, Eingabe, Szenen:** PlayMode-Tests im Editor ab Phase 1.
- **Vor jedem Meilenstein:** Windows-Build und manueller Smoke-Test.

Der Lauf ohne Unity nutzt .NET 8 statt der Unity-Laufzeit. Er ersetzt den Lauf im Unity Test Runner nicht.

## 8. Windows-Buildstrategie
1. **Phase 1:** lokaler Build am Windows-PC über ein Editor-Skript, das auch per Kommandozeile (`-batchmode`) startet. Ziel: `StandaloneWindows64`, Mono für schnelle Entwicklungsbuilds.
2. **Später:** automatischer Build über GitHub Actions mit GameCI. Dessen Container für `6000.7.1f1` mit Windows-Unterstützung (Mono) ist verfügbar. Nötig sind Unity-Lizenzdaten als GitHub-Secrets, die der Projektinhaber selbst einträgt.
3. **Release:** IL2CPP prüfen; das erfordert einen Windows-Rechner als Buildumgebung.

Builds werden nicht eingecheckt.

## 9. Assets und Lizenzen
- Maßstab: 1 Unity-Einheit = 1 Meter, Y zeigt nach oben.
- Phase 1 verwendet nur selbst erzeugte Greybox-Geometrie.
- Jedes externe Asset wird vor dem Einbinden in `ASSET_LICENSES.md` eingetragen.
- Keine echten Herstellerlogos, Wappen oder Fahrzeugdesigns ohne Erlaubnis.
- Das Übersichtsbild des Projektpakets wurde **nicht** eingecheckt. Es zeigt Logos von Unity, Windows und Claude sowie ein Fahrzeug, das einem realen Modell ähnelt, und das Repository ist öffentlich.
- Git LFS wird eingerichtet, bevor die ersten großen Binärdateien (Modelle, Texturen, Audio) hinzukommen.

## 10. Risiken
| Risiko | Gegenmaßnahme |
|---|---|
| Umfang ist für ein kleines Team sehr groß | Bis M4 nur HLF, DLK, sechs Kräfte und ein Brandeinsatz |
| Claude kann ohne Unity-Editor nichts im Spiel prüfen | Logik ohne Unity testbar halten; Szenen am Windows-PC mit Unity prüfen |
| Fehler in der jungen Version 6.7 | Patch fixieren; früh wechseln, falls Phase 1 blockiert ist |
| Fahrzeuge verhalten sich auf NavMesh unglaubwürdig | Eigener Straßengraph, Prototyp zu Beginn von Phase 3 |
| Fertige 3D-Modelle und Animationen fehlen | Greybox bis M4; Beschaffung und Budget vor M4 klären |
| Leistung bei Feuer, Rauch und großer Welt | Messung ab der ersten Testszene, danach Budgets festlegen |

## 11. Offene Entscheidungen
1. **Unity-Version (entschieden am 27.12.2026):** 6.7 LTS.
2. **Lizenz und Sichtbarkeit (entschieden am 27.12.2026):** Das Repository bleibt öffentlich, die MIT-Lizenz ist entfernt und alle Rechte sind vorbehalten. Bereits unter MIT kopierte Stände bleiben unter MIT nutzbar.
3. **Vorschläge aus Abschnitt 3** (Auftragsstatus, mittlere Maustaste, früheres Speichern).
4. **Freigabe von Phase 1 (erteilt am 27.12.2026).**

## 12. Phase 1 – Arbeitspakete
| Nr. | Arbeitspaket | Abnahmekriterien |
|---|---|---|
| 1.1 | Unity-Projekt in `Game/` anlegen, URP und Pakete einrichten | Projekt öffnet ohne Fehler; Versionen sind eingecheckt; Kern-Tests bestehen im Unity Test Runner |
| 1.2 | Greybox-Stadt nach `City_Blockout_Map.png`: Straßen, neun Baublöcke, Wache, Mehrfamilienhaus, Gewerbefläche, Hydranten | Szene lädt; Maße entsprechen 1 Einheit = 1 Meter; Orte haben stabile IDs |
| 1.3 | Kamera: verschieben, drehen, zoomen, Kartengrenzen | Alle Aktionen per Maus möglich; Kamera verlässt die Karte nicht; funktioniert auch in der Pause |
| 1.4 | Personennavigation mit einer Testfigur | Figur erreicht ein gültiges Ziel; ein unerreichbares Ziel meldet einen Fehler statt endlos zu suchen |
| 1.5 | Straßen als Datengraph, noch ohne Fahrzeuge | Test bestätigt: Von der Wache ist jeder Einsatzort erreichbar |
| 1.6 | Windows-Build und Messung | Build startet unter Windows; Bildrate der Testszene ist als Ausgangswert dokumentiert |

Nicht Teil von Phase 1: Auswahl und Befehle, Fahrzeuge, Feuer, Management.

## 13. Status bei Abschluss von Phase 0
- **Tests:** 12 von 12 Kern-Tests bestanden (`dotnet test`, .NET 8, Linux). Im Unity Test Runner noch nicht ausgeführt.
- **Build:** keiner erstellt.
- **Unity-Import:** nicht geprüft. Die `.meta`-Dateien erzeugt der Editor beim ersten Öffnen; sie werden in 1.1 eingecheckt.
- **Unabhängige Prüfung durch Codex:** steht aus.
- **Vorgeschlagener Commit:** `Phase 0: Projektfundament`; Tag nach Freigabe: `m0-projektfundament`.

### Angelegte und geänderte Dateien
- Entfernt: `LICENSE` (MIT)
- Neu: dieser Bericht, `.gitignore`, `.gitattributes`, `.github/workflows/core-tests.yml`, `Game/Assets/FireCommand/`, `Tests/FireCommand.Logic.Tests/`
- Aus dem Projektpaket übernommen: `Docs/`, `Tasks/`, `Plans/`, `Assets/` (ohne Übersichtsbild), `AGENTS.md`, `ASSET_LICENSES.md`
- Aus dem Projektpaket übernommen und angepasst: `README.md`, `CHANGELOG.md`, `Assets/ASSET_MANIFEST.md`, `Plans/Meilensteinplan.csv` (M0 auf „Zur Abnahme“)

## Quellen
- [Unity 6 Releases](https://unity.com/releases/unity-6)
- [Ankündigung Unity 6.7 LTS](https://discussions.unity.com/t/unity-6-7-lts-is-now-available/1743329)
- [Unity 6000.7.1f1](https://unity.com/releases/editor/whats-new/6000.7.1f1) und [6000.3.31f1](https://unity.com/releases/editor/whats-new/6000.3.31f1)
- [Kernpakete 6000.7](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-core.md) und [freigegebene Pakete 6000.7](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-safe.md)
- [GameCI: Lizenzaktivierung](https://github.com/game-ci/documentation/blob/main/docs/03-github/02-activation.mdx)
