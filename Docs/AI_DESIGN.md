# AI DESIGN – AUFTRAGSAUSFÜHRUNG

## Ziel
Zuverlässige, nachvollziehbare Ausführung von Spieleraufträgen durch Einsatzkräfte.

## Grundmodell
Auftragsbasierte Zustandsautomaten statt unkontrollierter autonomer Agenten. Jeder Auftrag besteht aus überprüfbaren Teilzuständen.

Beispiel Innenangriff:
1. Auftrag validieren.
2. Qualifikation/Ausrüstung prüfen.
3. Zugangspunkt wählen.
4. Zum Zugang navigieren.
5. Eintritt/Übergang in Innenbereich.
6. Zielzone erreichen.
7. Auftrag ausführen.
8. Status melden.
9. Auf Folgeauftrag warten.

## Blockaden
Die KI muss bei fehlender Ausrüstung, blockiertem Weg, unerreichbarem Ziel oder zu hoher Gefahr einen klaren Status melden. Keine Endlosschleifen; Wiederholungsversuche begrenzen und mit Spielerhinweis abbrechen.

## Gruppenverhalten
- Formation/Abstände als Komfortfunktion.
- Truppführer kann Gruppenauftrag repräsentieren.
- Einzelne Einheiten dürfen bei Bedarf aus Gruppe gelöst werden.
- Auftragsfortschritt und Abweichungen für alle Mitglieder sichtbar.

## Sicherheitslogik
Kritische Gefahrenzustände können Schutzreaktionen auslösen (Warnung/Rückzugsoption). Automatischer Rückzug darf als Gameplay-Regel konfigurierbar sein und muss transparent kommuniziert werden.

## Testbarkeit
KI-Entscheidungen über definierte Inputs testen. Zeit und Zufall kontrollierbar halten. Pfadblockaden und fehlende Ausrüstung in Tests simulieren.
