# GRAFIK – STATUS

Stand: 27.12.2026, abgenommen. Patrick hat diese Arbeit nach Phase 6 vor den Release gezogen und nach der ersten Fassung um Nachbesserung gebeten, vor allem um realistischere Feuerwehrautos.

![Fahrzeuge an der Wache](Images/grafik-fahrzeuge.png)
![Ausrücken](Images/grafik-ausruecken.png)
![Aussteigen](Images/grafik-aussteigen.png)
![Rettung](Images/grafik-rettung.png)
![Wohnungsbrand mit Drehleiter](Images/grafik-wohnhaus.png)
![Trupp beim Löschen](Images/grafik-trupp-nah.png)
![Verkehrsunfall](Images/grafik-unfall.png)
![Oststadt](Images/grafik-oststadt.png)

*Bilder aus dem laufenden Spiel, aufgenommen ohne Grafikkarte. Die angezeigte Bildrate ist deshalb nicht aussagekräftig.*

## Umfang
| Bereich | Stand |
|---|---|
| Einsatzkräfte | Bestätigtes Muster von 1,15 Mio. auf rund 14.000 Dreiecke vereinfacht. Haltungen: stehen, laufen, löschen, Schlauch halten, knien, Gerät einsetzen. Atemschutz nur bei Kräften mit Lehrgang, die Maske nur bei der Arbeit |
| Fahrzeuge | HLF 20, LF 10 und DLK 23/12, je 39.000 bis 45.000 Dreiecke samt Rädern und Innenraum. Türen, Räder, Lenkung, Leiter, Korb und Stützen bewegen sich |
| Autos | Limousine, Kombi und Kleinwagen, je rund 14.000 Dreiecke |
| Gebäude | Eigene Hülle für jede Gebäudeart. Flammen schlagen aus den gebauten Fenstern. Jedes Tor der Wachen öffnet für sein Fahrzeug |
| Umgebung | Gehwege, Zebrastreifen, Parkplätze, Höfe, Bäume, Laternen, Autos und Wald außerhalb der Karte |
| Effekte | Feuerschein, Funken, Ruß, Rauch, Wasserstrahl, Sprühnebel, Blaulicht |

Spielregeln, Klickflächen und Laufwege richten sich weiter nach einfachen Quadern. Neu im Weg stehen die geparkten Autos in den Einfahrten, Baumstämme, Laternen, Schilder, Bänke und Mülleimer. Ein- und Aussteigen, Tragen und Tore sind reine Darstellung und ändern den Ablauf nicht.

## Aufwand für den Rechner
Gemessen an drei Ansichten der Wache ohne laufenden Einsatz: rund 770 bis 1.700 Zeichenaufrufe, 700.000 bis 1,1 Mio. Dreiecke und 121 MB (OpenGL) bis 306 MB (Vulkan) Grafikspeicher. Eine Bildrate auf einem echten PC wurde noch nicht gemessen.

## Bekannte Grenzen
- Die Fahrzeuge parken vor der Halle, nicht darin.
- Rollläden bleiben geschlossen, Geräte werden nicht sichtbar entnommen.
- Bewegliche Türen gibt es nur rechts, dort steigt die Besatzung ein und aus.
- Personen können durch Büsche laufen.
- Die Bedienoberfläche auf diesen Bildern ist älter, den neuen Stand zeigt [PHASE_7_STATUS.md](PHASE_7_STATUS.md).
- Kontrollbilder für die Modelle: `Game/Tests/FigurePreview.tscn`, `VehiclePreview.tscn` und `CityPreview.tscn`.

## Tests
Siehe Pull Request und GitHub Actions. Nicht geprüft: Aussehen und Bildrate auf einem echten Windows-PC.
