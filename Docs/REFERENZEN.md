# REFERENZEN

## Bieberfelde
[bieberfelde.de](https://bieberfelde.de/), vom Projektinhaber am 27.12.2026 als Anmerkung genannt. Das Team Bieberfelde entwickelt seit über zehn Jahren Modifikationen für die Spielreihe „Emergency“.

Als Orientierung für FIRE COMMAND verstanden:
- fiktive deutsche Stadt mit eigenem Landkreis
- realistische Einsatzszenarien und detaillierte Fahrzeuge
- wachsende Spielwelt

**Grenze:** Laut Website ist Bieberfelde eine eingetragene Marke, alle Rechte sind vorbehalten. Name, Wappen, Fahrzeugdesigns, Karten und Modelle werden nicht übernommen, solange keine schriftliche Erlaubnis des Teams vorliegt.

## Bieberfelde RetroFitting v1.0.3
[Download-Seite auf EM-Hub](https://em-hub.de/filebase/file/61-bieberfelde-retrofitting-v1-0-3-final/), vom Projektinhaber am 27.12.2026 genannt. Modifikation für „Emergency 4“ von Team-RetroFitting auf Grundlage von BFEMP. Ausgewertet wurde zuerst nur die Beschreibung der Seite.

| Merkmal der Mod | Möglicher Platz in FIRE COMMAND |
|---|---|
| Spieler disponiert als Leitstelle eingehende Notrufe | Phase 4: Alarmierung |
| Eigene Ausrückezeiten | Phase 4, abhängig von der Personalverfügbarkeit in Phase 5 |
| Eigenes Fahrzeugkonzept und Sonderfahrzeuge | Phase 3 mit HLF und DLK, weitere ab Phase 6 |
| Mehrere Wachen mit Alarmtönen | Phase 5 und 6, eigene Töne |
| Über 100 Fahrzeuge und Einheiten | Nicht für den ersten Release (Nicht-Ziel im `MASTER_GDD`) |
| Polizei | Bisher nicht im Konzept |
| Mehrspieler für 2 bis 4 Personen | Ausgeschlossen, das Spiel ist verbindlich Einzelspieler |

Diese Zuordnung ist ein Vorschlag und ändert den Umfang nicht. Die Seite verweist auf eine eigene „TRF-Lizenz“, deren Text nicht geprüft wurde. Modelle, Texturen, Töne und Skripte der Mod werden deshalb nicht übernommen.


## Bieberfelde als Vorbild (27.12.2026)
Der Projektinhaber wünscht sich die Mod als Vorbild für das ganze Spiel. Angesehen wurden dafür mit Erlaubnis Handbuch, Fahrzeugliste und Ordnerstruktur der Fassung 1.0.2 auf dem PC des Projektinhabers, gespielt wurde sie nicht. Kopiert wurde nichts, das Handbuch untersagt die Verwendung ohne Erlaubnis.

| Idee | Umsetzung in FIRE COMMAND |
|---|---|
| Funkstatus und Rufnamen | Phase 7, eigene Rufnamen ohne Ortsnamen |
| Sammelbefehl zum Abbauen und Aufsitzen | Phase 7 |
| Status 6 in der Werkstatt | Phase 7 |
| Leitstelle mit laufend neuen, auch gleichzeitigen Einsätzen | Phase 8 |
| Rettungsdienst mit Sichtung und Transport | Phase 8, eigene Fahrzeugentwürfe |
| Polizei, Hubschrauber, Sonderfahrzeuge | Ausbau, Umfang noch offen |
| Tag, Nacht, Wetter, Verkehr | Ausbau, Umfang noch offen |

Die Reihenfolge „erst fertigstellen, dann Ausbau“ hat der Projektinhaber am 27.12.2026 gewählt.

## Emergency 4 zweite Runde (28.12.2026)
Grundlage: eine gemeinsame Spielrunde mit dem Projektinhaber und eine Online-Suche. Übernommen sind nur Abläufe, keine Skripte, Texte, Modelle oder Klänge.

| Beobachtung | Quelle | Bei uns |
|---|---|---|
| Lichtmast erst nach dem Start des Stromerzeugers | Spielrunde | `LightMast`, ohne eigenen Befehl |
| Löschfahrzeug mit Heckwarnsystem | [Bieberfelde RetroFitting](https://em-hub.de/filebase/file/61-bieberfelde-retrofitting-v1-0-3-final/) | `RearWarning` |
| Taste springt zwischen Einsätzen | Spielrunde | Tab |
| Nummerierte Gruppen | [Handbuch zu Emergency 2013](https://www.mogelpower.de/manuals/Emergency_2013_Manual.pdf), einem Nachfolger | Strg und 1 bis 9 |
| Begrenzte Betten, Desinfektion | Auswertung beider Mods | `EmergencyRoom` |
| Winkende Zeugen | Auswertung beider Mods, [Forum zur Auenburg-Mod](https://em-hub.de/forum/thread/978-auenburg-multiplayer-modifikation/?pageNo=4) | `Witness` |

Bewusst nicht übernommen: Einsätze, die offen bleiben, weil ein Zeuge übersehen wurde. Im Forum hat ein Spieler genau danach gefragt. Spieler von Emergency 4 bemängeln außerdem [hängenbleibende Fahrzeuge und zu viel Kleinarbeit](https://vaporlens.app/app/757210/emergency_4_deluxe).

Die Ampel vor der Wache (`StationSignal`) kam dazu, sobald es zivilen Verkehr gab.

Noch offen: Wärmebild als Ansicht, Polizei.

## Brände unter der Oberleitung (28.12.2026)
Quelle: [Fachempfehlung Bahnerden im Gleisbereich der DB](https://www.feuerwehrverband.de/app/uploads/2026/08/DFV-AGBF-FE_Bahnerden_Gleisbereich_DB_Aug_26.pdf) von DFV und AGBF, August 2026.

- Erden ist Aufgabe des Bahnbetreibers. Eine Feuerwehr darf es nur mit Vereinbarung und ausgebildeten Kräften selbst tun.
- Löschen unter Spannung ist mit den Mindestabständen nach DIN VDE 0132 möglich. Unter 1,50 m Abstand oder bei beschädigter Leitung muss geerdet sein.

Vereinfacht im Spiel: Ein ausgebildeter Trupp erdet selbst, und vorher gibt es kein Wasser. Dadurch entfällt die Wartezeit auf die Bahn, die Reihenfolge bleibt erkennbar.
