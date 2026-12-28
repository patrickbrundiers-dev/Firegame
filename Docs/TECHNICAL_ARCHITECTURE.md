# TECHNICAL ARCHITECTURE

## Ziel
Modulare, testbare Singleplayer-Architektur. Keine Netzwerk- oder Multiplayer-Abhängigkeit.

## Technologie
- Godot 4.8, Ausgabe „.NET“ (Version fixiert, Wechsel nur bewusst)
- C#
- Godot-Renderer „Forward+“
- Godot-Eingabe
- Godot NavigationServer3D für Personen
- NUnit für Logik, Godot-Testszenen für Integration
- SQLite nur falls die Spielstand-/Managementanforderungen es rechtfertigen; für erste Prototypen kann versioniertes JSON ausreichend sein.

## Schichten
1. Presentation: Kamera, Animation, VFX, Audio, UI.
2. Application: Spielerbefehle, Einsatzabläufe, Use Cases.
3. Domain/Simulation: Einheitenzustände, Feuer, Wasser, Missionen, Managementregeln.
4. Infrastructure: Speichern/Laden, Konfiguration, Godot-Adapter.

## Modulgrenzen
- Core: Spielzeit, Spielzustand, Event-/Service-Komposition.
- InputSystem: Eingabegeräte und Input Actions.
- UnitSelection: Auswahl, Auswahlrahmen, Auswahlzustand.
- CommandSystem: Befehlsdefinition, Validierung, Queue und Status.
- PersonnelAI: Zustandsautomaten/Verhaltenslogik für Auftragserfüllung.
- Navigation: Weganfragen, Pfadstatus, Hindernis-/Blockade-Rückmeldung.
- VehicleSystem: Fahrzeugzustände, Besatzung, Bewegung, Interaktion.
- Dispatch: Alarmierung, Verfügbarkeit, Dispositionsregeln.
- MissionSystem: Ziele, Ereignisse, Erfolg/Niederlage, Bewertung.
- FireSimulation: Brandzellen, Intensität, Ausbreitung, Löschwirkung.
- SmokeSimulation: abstrahierte Rauchzonen und Sicht-/Gefahrenwerte.
- WaterSystem: Wasserquellen, Leitungen, Pumpen, Verbrauch.
- BuildingSystem: Gebäudestruktur, Räume/Zonen, Schäden, Zugänge.
- WorldSystem: Weltabschnitte, Spawn-/Ladegrenzen, Straßen- und POI-Daten.
- ManagementSystem: Wachen, Personal, Fahrzeuge, Ausbildung.
- EconomySystem: Budgets, Kosten, Belohnungen.
- SaveSystem: versionierte lokale Spielstände.
- UISystem: HUD und Managementoberflächen.
- AudioSystem: Funk, Warnsignale, Umgebungs- und Einsatzaudio.

## Datenfluss
Input → Command Request → Validierung → Domain Command → Simulation Tick/Events → UI/Audio/Visualisierung.

Umgesetzt in `Logic/Domain/Fire`, `Logic/Domain/Incidents` und `Logic/Application/Incidents`, Darstellung in `Game/Source/Incidents`.

Visual Effects dürfen den Simulationszustand nicht bestimmen. Ein Feuer-Partikeleffekt ist Darstellung; Brandintensität ist Domain-Zustand.

## Simulationstakt
Zentrale, kontrollierte Simulationsuhr. Kritische Simulationen laufen in definierten Intervallen und nicht abhängig von Framerate. Zufallsquellen seedbar für reproduzierbare Tests.

## Navigation
Personen- und Fahrzeugnavigation getrennt behandeln. NavMesh ist nicht automatisch ein vollständiges Fahrzeugstraßennetz. Für Fahrzeuge zunächst Straßengraph/Waypoints mit Kreuzungs- und Abbiegelogik prüfen; keine unkontrollierte NavMesh-Fahrzeuglösung. Umgesetzt in `Logic/Application/Vehicles/RoadTraffic.cs`; stehende Fahrzeuge sind Hindernisse im NavMesh der Personen. Das NavMesh ist in Kacheln von 60 m geteilt (`WalkableArea`), damit nur betroffene Ausschnitte neu berechnet werden.

## Erweiterung der Welt
| Neu | Wo ergänzen |
|---|---|
| Stadtteil | `DistrictModule` nach dem Muster von `EastDistrict.cs`, Eintrag in `City` |
| Einsatzlage | Einsatzort im Stadtteil, Eintrag in `IncidentCatalog` |
| Wache | `StationSite` im Stadtteil, Eintrag in `StationCatalog` |

Straßen zu Nachbarstadtteilen stehen in `Links` und entfallen, wenn der Nachbar fehlt. Eine neue Einsatz*art* mit eigenen Aufträgen braucht zusätzlich Regeln in `IncidentOperations` und einen Menüeintrag. IDs dürfen sich nie ändern, weil Spielstände sie enthalten.

## Persistenz
Spielstände lokal und versioniert. Save DTOs getrennt von Godot-Knoten und Ressourcen. Fehlerhafte/ältere Spielstände sicher erkennen; Migrationen dokumentieren. Autosave erst nach stabilem Save/Load-Kern. Umgesetzt als versioniertes JSON in `Logic/Infrastructure`.

## Performance
Früh Profiling auf repräsentativer Testszene. Keine vorschnelle ECS-Einführung. Objekt-Pooling für häufige VFX/temporäre Objekte, wenn Messungen es rechtfertigen. Sichtbarkeit und Simulationstakt für größere Weltbereiche später optimieren.

## Tests
Domain-Logik bevorzugt ohne Godot-Szene testbar. NUnit für Regeln; Godot-Testszenen für Integration, Navigation, UI und Szenen.
