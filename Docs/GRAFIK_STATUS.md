# GRAFIK – STATUS

Stand: 27.12.2026, zur Abnahme. Patrick hat diese Arbeit nach Phase 6 vor den Release gezogen.

![Wohnungsbrand mit Drehleiter](Images/grafik-wohnhaus.png)
![Trupp beim Löschen](Images/grafik-trupp-nah.png)
![Wache](Images/grafik-wache-nah.png)
![Verkehrsunfall](Images/grafik-unfall.png)
![Oststadt](Images/grafik-oststadt.png)

*Bilder aus dem laufenden Spiel, aufgenommen ohne Grafikkarte. Die angezeigte Bildrate ist deshalb nicht aussagekräftig.*

## Umfang
| Bereich | Stand |
|---|---|
| Einsatzkräfte | Bestätigtes Muster von 1,15 Mio. auf rund 14.000 Dreiecke vereinfacht. Haltungen: stehen, laufen, löschen, Schlauch halten, knien, Gerät einsetzen. Atemschutz nur bei Kräften mit Lehrgang, die Maske nur bei der Arbeit |
| Fahrzeuge | HLF 20, LF 10 und DLK 23/12, je rund 11.000 bis 16.000 Dreiecke. Leiter, Korb und Stützen bewegen sich wie bisher |
| Gebäude | Eigene Hülle für jede Gebäudeart. Flammen schlagen aus den gebauten Fenstern |
| Umgebung | Gehwege, Zebrastreifen, Parkplätze, Höfe, Bäume, Laternen, Autos und Wald außerhalb der Karte |
| Effekte | Feuerschein, Funken, Ruß, Rauch, Wasserstrahl, Sprühnebel, Blaulicht |

Spielregeln, Klickflächen und Laufwege richten sich weiter nach einfachen Quadern. Neu im Weg stehen nur die geparkten Autos in den Einfahrten.

## Aufwand für den Rechner
Gemessen im Übersichtsbild der ganzen Stadt ohne laufenden Einsatz: rund 1.100 Zeichenaufrufe, 420.000 Dreiecke und 105 MB Grafikspeicher. Eine Bildrate auf einem echten PC wurde noch nicht gemessen.

## Bekannte Grenzen
- Räder drehen sich beim Fahren nicht, Türen und Tore öffnen sich nicht.
- Ein- und Aussteigen, Klettern und Tragen haben keine eigene Bewegung.
- Personen können durch Bäume, Laternen und Bänke laufen.
- Die Bedienoberfläche ist unverändert, sie gehört zu Phase 7.
- Kontrollbilder für die Modelle: `Game/Tests/FigurePreview.tscn`, `VehiclePreview.tscn` und `CityPreview.tscn`.

## Tests
Siehe Pull Request und GitHub Actions. Nicht geprüft: Aussehen und Bildrate auf einem echten Windows-PC.
