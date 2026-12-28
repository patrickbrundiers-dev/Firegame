# Leitstelle, Einsatzarten, Uhrzeit und Wetter

Vorbild sind Ideen aus Mods für „Emergency“ und „911: First Responders“. Regeln, Zahlen, Texte und Modelle sind eigene.

## Wann der nächste Notruf kommt
Jeder offene Einsatz, jedes gebundene Fahrzeug, jeder brennende Raum und jede Person in Not zählt zur Belastung (`Workload`). Unter 150 Punkten kommt der nächste geplante Notruf, frühestens 30 Sekunden nach dem letzten. Darüber wartet er.

## Ungenaue Meldungen
Anrufer irren sich teilweise (`EmergencyCall`): Das Stichwort bleibt unklar, eine Person wird übersehen oder fälschlich gemeldet. Das erste Fahrzeug am Einsatzort stellt die Meldung richtig. Einzeleinsätze melden immer richtig.

## Neue Einsätze
| Einsatz | Arbeit vor Ort | Besonderheit |
|---|---|---|
| Brandmeldeanlage | prüfen, zurückstellen | in jedem fünften Fall brennt es |
| Rauchmelder | abschalten | in jedem zweiten Fall brennt es wirklich |
| Mülltonnen, Container, Stoppelfeld | löschen | springt auf Nachbarn über |
| Garagenbrand | Tor aufschneiden, löschen | nur mit bereitem Rohr öffnen, sonst Stichflamme |
| Dachstuhl | wie Gebäudebrand | beginnt im obersten Geschoss |
| Kaminbrand, Gasgeruch | kehren; absperren und messen | entzündet sich, wenn der erste Schritt zu lange dauert |
| Tür öffnen, Aufzug | öffnen, befreien | dahinter kann ein Patient sein |
| Keller unter Wasser | auspumpen | häufig bei Regen und Sturm |
| Loses Dachteil, Tier im Baum | sichern, retten | Drehleiter ist schneller |
| Ölspur, Baum auf Straße | abstreuen und aufkehren; sägen und räumen | Rüstwagen ist schneller |
| Gefahrstoff | abdichten, aufnehmen | Trupps müssen danach dekontaminiert werden |
| Person im Wasser, Person unter Last | retten, befreien | Rettungsdienst nötig |
| Auffahrunfall, Unfall auf dem Gehweg, Reisebus | Brandschutz, Fahrzeug sichern | im Bus sechs Verletzte mit Sichtung |
| Elektroauto | löschen, Akku kühlen | brennt 75 s nach dem Löschen wieder, wenn der Akku nicht gekühlt ist |
| Wildunfall | Fahrzeug sichern, Straße räumen | auf der Landstraße beim Dorf |
| Auto in Hauswand | Fahrzeug sichern, Wand abstützen | Schaden an Haus und Auto bleibt sichtbar |
| Kind im Klettergerüst | befreien | Rettungsdienst nötig |
| Ast über der Straße | absägen | Drehleiter ist schneller |
| Straße unter Wasser | Gullys öffnen, Straße räumen | häufig bei Regen und Sturm |
| Gasleitung im Bauloch | Rohr abquetschen | entzündet sich nach sechs Minuten |
| Baugerüst eingestürzt | abstützen, befreien | Rettungsdienst nötig |
| LKW-Brand | löschen | auf der Landstraße, die Plane verbrennt sichtbar |
| Waldbrand | löschen | springt auf die nächsten Bäume über |
| Brennende Lok | Oberleitung erden, löschen | kein Wasser unter Spannung |
| Vermisste Person | Gelände absuchen | mehr Trupps suchen schneller, danach Rettungsdienst |
| Person im Fluss | Boot zu Wasser lassen, retten | Boot startet am Steg |
| Auto im Wasser | tauchen, Auto herausziehen | der Fahrer zuerst |
| Unfall mit der Straßenbahn | Fahrzeug sichern, befreien | weitere Verletzte in der Bahn |
| Sportflugzeug abgestürzt | Brandschutz, sichern, befreien | auf dem Feld, Zufahrt von Norden |
| Krankentransport, weitere Notfälle | Rettungsdienst | Transport verschlechtert sich nicht |

Alle liegen in `IncidentCatalog.Technical` und `IncidentCatalog.Medical`. Arbeitsschritte sind `SiteWork`, der Befehl „Work“ arbeitet sie der Reihe nach ab. Polizeieinsätze sind vorgesehen, aber noch nicht gebaut.

## Uhrzeit und Dienstplan
Eine Stunde dauert zwei Minuten. Dienste beginnen zu verschiedenen Zeiten, der erste am frühen Abend. RTW 2 hat von 7 bis 19 Uhr Dienst, Streife 2 von 8 bis 21 Uhr (`DutyHours`). Nachts sind mehr Freiwillige zu Hause als tagsüber.

## Wetter
Klar, bewölkt, Regen, Sturm. Alle fünf Minuten kann es eine Stufe besser oder schlechter werden (`Weather`). Der Wind treibt Feuer im Gebäude nach Osten oder Westen und nimmt den Rauch mit. Regen bremst offene Feuer und macht Straßen glatt: Fahrzeuge fahren bis zu 15 % langsamer.

## Besondere Tage
Ab dem vierten Dienst ist jeder dritte Tag besonders: Hitzewelle, Volksfest, Fußballspiel, Feuerwerk oder Unwetter. Jeder verschiebt, welche Einsätze häufig sind, und bringt eigene Notfälle mit. Gezeigt wird das als Meldung, Festplatz und Feuerwerk selbst sind nicht zu sehen.

## Alarmstufe
Bei mindestens vier Einsätzen, vier brennenden Räumen, vier Verletzten oder einem Einsturz lässt sich die Alarmstufe erhöhen, sobald eine Führungskraft vor Ort führt. Dann kommen auch dienstfreie Besatzungen und alle Freiwilligen, kleine Notrufe warten. Sie endet, wenn alle Einsätze abgeschlossen sind, die beim Erhöhen liefen.

## Dekontamination
Wer mit Gefahrstoff gearbeitet hat, steigt erst nach 15 Sekunden Reinigung wieder ein. Mit dem GW-Atemschutz geht es dreimal so schnell.

## Notaufnahme
Die Klinik hat drei Plätze (`EmergencyRoom`), jeder ist nach zweieinhalb Minuten wieder frei. Die Übergabe dauert 10 Sekunden. Sind alle Plätze belegt, wartet der Rettungswagen mit Patient davor. Lebensbedrohlich Verletzte kommen sofort in den Schockraum und belegen keinen Platz. In jedem fünften Fall wird der Wagen danach 60 Sekunden desinfiziert und ist so lange in Status 6. Alle Zahlen sind Spielwerte.

## Zeugen
In 60 % der Wohnungs-, Haus- und Dachstuhlbrände aus der Leitstelle steht ein Zeuge vor dem Haus (`Incident.HasWitness`). Er winkt, bis der erkundende Trupp da ist. Die Erkundung dauert dann 5 statt 8 Sekunden. Zeugen irren sich nicht, irren können sich nur Anrufer. Die Zufallsfolge ist eine eigene, die übrigen Einsätze eines Dienstes bleiben gleich.

## Licht und Warnung an der Einsatzstelle
`SceneEquipment` wählt im Dunkeln je Einsatz das nächste stehende Löschfahrzeug oder den Rüstwagen bis 45 Meter Abstand. Dessen `LightMast` fährt aus und beleuchtet den Ort. Beides ist reine Anzeige und ändert keine Arbeitszeiten. Das gelbe Lauflicht (`RearWarning`) läuft an jedem dieser Fahrzeuge, solange es an der Einsatzstelle steht.
