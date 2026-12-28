# WORLD DESIGN – WACHSTUMSSTRATEGIE

## Stand 28.12.2026
Stufe 2 ist gebaut, aus Stufe 3 gibt es Dorf, Felder und Landstraße.

| Gebiet | Datei in `Logic/Domain/World` | Inhalt |
|---|---|---|
| Weststadt | `StarterDistrict` | Feuerwache 1, Wohnhäuser, Gewerbe |
| Oststadt | `EastDistrict` | Wache Ost, Rettungswache, Polizei, Hallen |
| Nordstadt | `NorthDistrict` | Fluss, Brücken, Markt, Altbau-Blöcke, Bahnhof, Hafen, Klinik, Park, Straßenbahn |
| Parksiedlung | `ParkDistrict` | geschwungene Wohnstraßen mit Wendeplätzen |
| Wiesenbrück | `VillageDistrict` | Dorf mit Gerätehaus der Freiwilligen Feuerwehr, Landstraße, Felder |

Vorbild für den Aufbau sind deutsche Mittel- und Großstädte und die Karten der Emergency-Mods Auenburg und Bieberfelde. Übernommen ist nur die Idee, etwa Blockrand mit Innenhof, Straßenbahn mit Haltestelle, Kaimauer und Stichstraße. Modelle, Texturen und Grundrisse sind eigene.

Es fehlen Bahnverkehr, Wald, Autobahn und Tageszeiten.

## Stufe 1: Kompaktes Stadtgebiet (Vertical Slice)
- eine Feuerwehrwache
- Wohngebiet mit Mehrfamilienhaus
- kleine Gewerbefläche
- Straßenkreuzungen und Zufahrten
- Hydranten-/Wasserpunkte
- klar begrenzte spielbare Fläche

## Stufe 2: Vollständige Stadt
- Innenstadt
- Einfamilienhausgebiete
- Industrie-/Gewerbegebiet
- Krankenhaus
- Bahnhof
- weitere Wache(n)
- Verkehrs- und Tageszeitvarianten

## Stufe 3: Region
- Dörfer
- Landwirtschaft
- Wald
- Landstraßen
- Autobahnabschnitt
- regionale Zuständigkeiten und längere Anfahrten

## Stufe 4: Großregion
- mehrere Städte
- mehrere Wachen und Zuständigkeitsbereiche
- Großschadenslagen
- überregionale Ressourcenkoordination

## Welttechnik
- Weltabschnitte als eigenständige Daten-/Szenenmodule.
- Gemeinsame Koordinaten- und Maßstabskonvention.
- Straßen- und POI-Daten getrennt von visueller Geometrie.
- Spätere Streamingfähigkeit berücksichtigen, aber nicht vorzeitig implementieren.
- Einsatzorte müssen über stabile IDs referenzierbar sein.

## Art Direction
Glaubwürdige mitteleuropäische Stadt, leicht stilisiert-realistische Lesbarkeit. Fahrzeuge und Einheiten müssen aus der isometrischen Kamera klar erkennbar sein. Priorität: Silhouette, Kontrast, Interaktionslesbarkeit und Performance.
