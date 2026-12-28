# MASTER GAME DESIGN DOCUMENT – FIRE COMMAND V2.0

## 1. High Concept
FIRE COMMAND ist ein eigenständiges 3D-Echtzeitstrategiespiel, in dem Spieler eine Feuerwehr taktisch führen und langfristig aufbauen. Während Einsätzen steuern sie Einsatzkräfte und Fahrzeuge direkt, erteilen Aufträge und reagieren auf dynamische Gefahren. Zwischen Einsätzen verwalten sie Personal, Fahrzeuge, Wachen, Ausbildung und Finanzen.

## 2. Design-Pfeiler
1. **Taktische Kontrolle:** Direkte Auswahl und Befehle für einzelne Kräfte und Gruppen.
2. **Glaubwürdige Konsequenzen:** Feuer, Rauch, Wasser, Zeit, Ausrüstung und Personalzustand beeinflussen den Einsatz.
3. **Zugängliche Komplexität:** Realistische Grundlogik ohne unnötige Mikromanagement-Pflicht.
4. **Langfristiger Aufbau:** Personal, Fahrzeuge und Infrastruktur wachsen mit dem Einsatzgebiet.
5. **Lesbarkeit:** Der Spieler erkennt Gefahren, Aufträge, Zustände und Prioritäten auf einen Blick.

## 3. Zielplattform und Zielgruppe
- Windows 10/11 x64, zunächst nur PC.
- Spieler mit Interesse an Echtzeitstrategie, Simulation, Feuerwehr und Management.
- Einzelspieler, lokale Speicherung, keine Online-Pflicht.

## 4. Kern-Spielschleife
1. Einsatzmeldung erhalten.
2. Lage und Dringlichkeit bewerten.
3. Fahrzeuge und Personal alarmieren.
4. Anfahrt und Aufstellung organisieren.
5. Lage erkunden und Einsatzabschnitte bilden.
6. Trupps und Fahrzeuge gezielt einsetzen.
7. Menschen retten, Gefahren begrenzen und Einsatz bewältigen.
8. Nachbesprechung, Bewertung und Ressourcenfolgen.
9. Personal ausbilden, Fahrzeuge warten und Wache ausbauen.
10. Größere und komplexere Einsatzgebiete freischalten.

## 5. Spielmodi
- Kampagne: strukturierter Fortschritt und Lernkurve.
- Freies Spiel: konfigurierbare Einsätze und Managementziele.
- Szenarien: handgefertigte besondere Einsatzlagen.
Kein Multiplayer und kein Koop.

## 6. Welt und Maßstab
Die erste spielbare Welt ist ein kompaktes, zusammenhängendes Stadtgebiet. Es enthält Wohnbebauung, Straßen, Feuerwehrwache, kleine Gewerbefläche und mindestens einen Einsatzort. Später kommen Stadtteile, Dörfer, Wald, Autobahn, Industrie und weitere Wachen hinzu.

Die Welt ist modular aufgebaut, aber die erste Version muss nicht die gesamte Region simulieren. Streaming/Chunking ist erst einzuführen, wenn Weltgröße und Profiling es rechtfertigen.

## 7. Einsatzarten
Erste Priorität:
- Wohnungs-/Gebäudebrand
- Fahrzeugbrand
- Verkehrsunfall mit technischer Hilfeleistung

Spätere Erweiterungen:
- Dachstuhl-/Industriebrand
- Wald- und Flächenbrand
- Unwetter und Sturmschäden
- Gefahrgut
- Hochwasser
- größere Schadenslagen

## 8. Einheiten und Fahrzeuge
Erster Vertical Slice:
- HLF 20 als Hauptfahrzeug
- DLK als zweites Fahrzeug
- sechs Einsatzkräfte als erste steuerbare Gruppe

Spätere Fahrzeugfamilien:
LF, TLF, ELW, RW, GW-G, RTW und weitere regionale Varianten. Fahrzeugdaten (Besatzung, Geschwindigkeit, Kapazität, Geräte, Rollen) sind datengetrieben.

## 9. Personal
Jede Einsatzkraft besitzt mindestens:
- Identität/Name (generiert oder konfigurierbar)
- Qualifikationen
- Gesundheits-/Belastungszustand
- aktuelle Aufgabe und Status
- Erfahrung als späteres Progressionsmerkmal

Qualifikationen begrenzen oder verbessern die Ausführung bestimmter Aufträge. Verletzungen und Ausfälle sind verständlich und fair darzustellen.

## 10. Feuer- und Gefahrenmodell
Für den ersten Release wird eine abstrahierte, taktisch nachvollziehbare Simulation verwendet. Feuerzustände, Intensität, Brennmaterial, Sauerstoff-/Umgebungsbedingungen und benachbarte Brandzellen bestimmen Ausbreitung. Rauch beeinträchtigt Sicht und kann Personal gefährden. Löschmittel reduzieren Brandintensität abhängig von geeignetem Angriff und Wasserverfügbarkeit.

Keine Behauptung wissenschaftlich exakter Brandsimulation. Simulation und visuelle Effekte bleiben getrennt.

## 11. Erfolg und Bewertung
Bewertet werden unter anderem:
- gerettete Personen und Schutz von Menschenleben
- Begrenzung von Sach- und Umweltschäden
- sichere Einsatzdurchführung
- angemessene Ressourcenwahl
- Zeit und Einsatzorganisation

Keine Bewertung soll riskantes Verhalten belohnen, nur um Zeit zu sparen.

## 12. Benutzeroberfläche
- 3D-Hauptansicht
- Einsatz-/Alarmleiste
- Einheiten- und Gruppenleiste
- Kontextbefehle
- Minimap/Übersichtskarte
- Fahrzeug- und Personalpanel
- Managementbildschirme
- Einsatznachbesprechung

## 13. Nicht-Ziele für den ersten Release
- Multiplayer/Koop
- vollständige Deutschlandkarte
- wissenschaftliche CFD-/Rauchsimulation
- voll begehbare Innenräume aller Gebäude
- riesige Fahrzeugflotte
- Modding-Plattform
- Online-Dienste oder Live-Service
