# GAMEPLAY DESIGN

## Steuerung und Auswahl
- Linksklick: Einheit auswählen.
- Strg+Klick: Auswahl ergänzen/entfernen.
- Ziehrahmen: Einheiten im Auswahlbereich markieren.
- Rechtsklick auf begehbaren Boden: Bewegungsbefehl.
- Rechtsklick auf interaktives Ziel: kontextabhängiger Auftrag.
- Doppelklick: Kamera auf Einheit fokussieren.
- Mausrad: Zoom.
- Mittlere Maustaste: Kamera drehen/verschieben (konfigurierbar).
- Leertaste: Pause/Weiter.
- Gruppen-Hotkeys: später konfigurierbar.

## Auftragsmodell
Jeder Auftrag besitzt:
- Auftragstyp
- Ziel/Ort
- erforderliche Qualifikationen und Ausrüstung
- Status (angefordert, angenommen, unterwegs, aktiv, blockiert, abgeschlossen, abgebrochen)
- Fortschritt und Rückmeldung
- Abbruch-/Neuzuweisungsregeln

Beispiele:
- Bewegen
- Erkunden
- Person suchen/retten
- Innenangriff
- Außenangriff
- Schlauchleitung aufbauen
- Wasserentnahmestelle einrichten
- Drehleiter positionieren
- Absperren/Sichern
- Rückzug

## Gruppen und Trupps
Gruppen sind logische Zusammenfassungen von Einheiten. Ein Trupp kann als Auftragsempfänger dienen. Einzelne Mitglieder können bei Bedarf separat angewählt werden. Die UI muss Gruppenmitgliedschaft und Auftragsstatus klar anzeigen.

## KI-Unterstützung
KI führt Aufträge schrittweise aus und meldet:
- Weg blockiert
- Ausrüstung fehlt
- Ziel nicht erreichbar
- Gefahr zu hoch
- Wasser-/Ressourcenmangel
- Auftrag abgeschlossen

KI darf keine übergeordneten Ziele ohne Spielerentscheidung wechseln. Sicherheitsregeln wie Rückzug bei kritischer Gefährdung können als konfigurierbare Schutzmechanik vorgesehen werden.

## Pausierbare Echtzeit
Das Spiel ist pausierbar. Befehle können während der Pause geplant und beim Fortsetzen ausgeführt werden. Spätere Geschwindigkeitsstufen sind optional.

## Lesbarkeit
Ausgewählte Einheiten erhalten klare Kontur/Marker. Befehlswege, Zielpunkte, Gefahrenbereiche und Reichweiten sind visuell unterscheidbar. UI-Farben allein dürfen nicht die einzige Informationsquelle sein.
