# Fahrverhalten und Verkehr

Wie Fahrzeuge fahren, was der übrige Verkehr tut und wo man ihn anhält. Die Halteplätze am Einsatzort stehen in [FAHRZEUGAUFSTELLUNG.md](FAHRZEUGAUFSTELLUNG.md).

## Einsatzfahrzeuge

| Was | Regel | Ort |
|---|---|---|
| Anfahren | Je schwerer, desto träger. Der Schub baut sich auf und lässt mit dem Tempo nach. | `VehicleMotion` |
| Bremsen | Geplant wird mit 3 m/s², im Notfall höchstens 7 m/s² | `VehicleMotion` |
| Gangwechsel | Zwischen vorwärts und rückwärts steht das Fahrzeug eine halbe Sekunde | `VehicleMotion` |
| Lenken | Die Hinterachse rollt ohne seitliches Rutschen hinterher, die Front schwenkt aus | `VehicleMotion.HeadingAfter` |
| Kurven | Weiter Bogen, das Tempo richtet sich nach dem Radius | `DrivingPath` |
| Einscheren, rechts ranfahren | S-Bogen statt Knick | `DrivingPath` |
| Rangieren | Wenden und Zurücksetzen als Bögen um die Hinterachse | `DrivingPath` |
| Festgefahren | Wer 20 s lang keine 0,3 m vorankommt, setzt gerade zurück und versucht es neu | `Unblocking` |

Der Aufbau nickt beim Bremsen und neigt sich in Kurven (`BodySway`), Räder und Auswahlrahmen bleiben am Boden. Anbauteile gehören deshalb an `VehicleNode.Body`, nicht an das Fahrzeug selbst. Bremslichter und Blinker schaltet `VehicleLamps`.

## Ziviler Verkehr

`CivilTraffic` lässt Autos ohne festes Ziel durch die Stadt fahren, je nach Grafikstufe 18, 13 oder 8.

- Sie halten Abstand, warten an roten Ampeln und fahren erst in eine Kreuzung, wenn sie frei ist.
- Kommt ein Einsatzfahrzeug mit Sondersignal von hinten, fahren sie an den Rand und warten, bis es vorbei ist. Dafür dürfen sie auch über die Haltlinie.
- Kommt es ohne Sondersignal, fahren sie in ihrem Tempo weiter und lassen es hinter sich. Versperren sie ihm in einer Kreuzung den Weg, fährt es nach 8 s langsam vorbei, solange bleibt das Auto stehen.
- Vor Einsatzstellen halten sie im Umkreis von 70 m an und stauen sich. Bei rein medizinischen Notfällen bleibt die Straße offen.
- Für Menschen auf der Fahrbahn bremsen sie.

Anschlüsse für spätere Ausbauten: `MayEnter` (Ampeln), `People` (Menschen auf der Straße), `Close` (gesperrte Bereiche), `Holds` (Haltlinien, vor denen Autos anhalten, genutzt von den Ampeln vor den Wachen).

## Ampel vor der Feuerwache

`StationSignal` schaltet je Wache mit Halle eine Ampel von allein: dunkel, 2 s Gelb, Rot, bis das letzte Fahrzeug mit Sondersignal die Ausfahrt verlassen hat, 2 s später wieder dunkel. Sie wird rot, während das Tor noch öffnet. Die Haltlinien liegen 14 m neben der äußersten Ausfahrt, damit ein Löschfahrzeug ausschwenken kann. Liegt dort gleich eine Kreuzung, entfällt die Linie auf dieser Seite. Zwischen den Linien hält kein Auto am Rand. Reserve, Polizei, Klinik und der Platz des ELW haben keine eigene Ampel. Zeiten und Abstände sind Spielwerte. Masten baut `Landscape`, die Lampen gehören zu `TrafficSignals`.

## Vereinfachungen

- Die Räder der zivilen Autos drehen sich nicht.
- Berührt ein Auto länger als 1,5 s ein anderes Fahrzeug oder steht es eine Minute lang ohne Ampel und Stau, wird es an eine andere Stelle versetzt. Das gilt auch für Autos, die beim Alarm schon in der Sperrzone stehen.
- Alle Autos im Verkehr sind gleich groß.

## Prüfen

- `DrivingBehaviourTests`: Rutschen, Bremsen, Anfahren, Gangwechsel.
- `CivilTrafficTests`: freie Fahrt für Einsatzfahrzeuge, Sperrung, Ampeln, Menschen.
- `StationSignalTests`: Haltlinien, Schaltfolge, Halten und Weiterfahren.
- `Game/Tests/DrivingPreview.tscn` filmt eine Alarmfahrt, `VehiclePreview.tscn` mit `--leuchten` zeigt die Lampen. Aufruf jeweils in der Datei.
