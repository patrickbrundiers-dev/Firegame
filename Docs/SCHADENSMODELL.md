# Schadensmodell

Schäden zeigt nur die Darstellung. Was brennt, wie heiß ein Fahrzeug wird und wann ein Dach einstürzt, entscheidet die Logik, siehe [BRANDMODELL.md](BRANDMODELL.md).

## Verkehrsunfälle

`CrashDamage` verformt das Netz eines Fahrzeugs. Ein Aufprall (`Impact`) hat eine Mitte, eine Richtung und eine Reichweite. Lange Kanten in diesem Bereich werden geteilt, danach schiebt eine glatte Kurve das Blech ein und scharfe Falten legen sich darüber.

| Was | Umsetzung |
|---|---|
| Karosserie | Front, Fahrerseite oder Heck eingedrückt, Haube aufgestellt |
| Räder | bleiben rund, stehen schief. Bei harten Treffern reißt das Rad vorn links ab und liegt daneben |
| Leuchten | brechen im getroffenen Bereich heraus |
| Scheiben | Shader `glasbruch`: Risse um den Aufprall, in der Mitte zerkrümelt |
| Lack | Shader `kratzer`: blankes Blech und Schmutz, stärker nahe am Aufprall |
| Fahrbahn | `CrashScene`: Glaskrümel, abgerissene Teile (die größeren erkennt man auch aus der normalen Kamerahöhe), Kühlwasser, Öl, Bremsspuren |

- Verkehrsunfall: Der erste Wagen ist dem zweiten in die Fahrerseite gefahren.
- Auffahrunfall: Heck des vorderen und Front des hinteren Wagens sind beschädigt.
- Unfall auf dem Gehweg: Das Auto ist von der Fahrbahn abgekommen und steht mit Warnblinker quer auf dem Gehweg. Davor liegt ein umgefahrenes Verkehrszeichen, daneben liegen der angefahrene Fußgänger und der Fahrer. Brennt das Auto, geht der Warnblinker aus.
- Reisebus: vordere Ecke eingedrückt, Seite zerkratzt, Scheiben gesplittert.

## Hitze und Feuer

| Was | Umsetzung |
|---|---|
| Fahrzeuge | Ruß wächst fleckig, an seinem Rand wirft der Lack Blasen. Ab 30 % Hitzeschaden springen die Scheiben, ab 65 % fallen sie heraus |
| Fenster | Nach dem Platzen bleiben Zacken im Rahmen, Splitter liegen am Boden |
| Dach | Über ausgebrannten Räumen im obersten Geschoss brennt es durch. Die Ränder glühen, solange es brennt |
| Einsturz | Verkohlte Sparren und Trümmer statt des Dachs |

## Schaulustige

Sie stehen auf dem Gehweg, bei Parkbuchten dahinter, mindestens 13 Meter von der Einsatzstelle entfernt. Außerorts sind es zwei Leute am Straßenrand. Das Absperrband reicht über den Gehweg. Gibt es in 55 Metern Umkreis keinen Platz, kommt niemand ins Bild.

## Grenzen

- Schäden am Unfallort stehen fest, es gibt keine Kollisionen im laufenden Verkehr.
- Einsatzfahrzeuge bekommen Hitzeschäden, aber keine Dellen.
- Der Bus liegt neben der Fahrbahn. Bis auf den Unfall auf dem Gehweg gilt das für alle Unfallstellen.
- Spuren und Teile einer Unfallstelle sind ein gemeinsames Netz, das spart Zeichenaufrufe.
