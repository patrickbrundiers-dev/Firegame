# Brandmodell für Räume

Das Spiel rechnet jede Wohnung und jeden Hallenabschnitt als einen Raum mit zwei Schichten: oben heißer Rauch, unten kühlere Luft. Es ist ein vereinfachtes Ingenieurmodell für ein Spiel und kein Werkzeug für Brandschutznachweise. Quelltext: `Logic/Domain/Fire/`.

## Was gerechnet wird

| Größe | Rechnung im Spiel |
|---|---|
| Brandleistung | Wächst quadratisch mit der Zeit (0,19 kW/s², sehr schnelle Entwicklung durch Polstermöbel) bis höchstens 5 MW je Einheit. |
| Brandstellen | Fünf je Einheit, zum Beispiel Sofa oder Bett, Teppich mit Tisch, Regal oder Schrank, Sessel mit Vorhang und das erste Zimmer nach Norden. Welche Möbel dort stehen, legt der Wohnungsplan (`Logic/Domain/World/Homes/`) fest. Das Feuer springt von einer zur nächsten über. |
| Luft | Die Öffnungen begrenzen die Leistung auf 1,5 MW je Quadratmeter Öffnung mal Wurzel der Öffnungshöhe. Hinter geschlossenen Fenstern bleiben rund 2 MW. |
| Temperatur der Rauchschicht | 6,85 · (Q² / (Öffnung · Wärmeverlust))^(1/3) in Kelvin über der Umgebung, Q in kW. |
| Durchzündung | Ab 600 °C unter der Decke brennt alles Trockene im Raum. |
| Scheiben | Platzen nach längerer Hitze oder durch den Strahl von außen. Danach bekommt das Feuer Luft und schlägt nach oben. |
| Unverbrannte Rauchgase | Sammeln sich, solange Luft fehlt. Öffnet sich die Tür oder ein Fenster, bevor sie gekühlt sind, zünden sie durch. |
| Rauchgrenze und Sicht | Folgen aus der Füllung mit Rauch und Dampf. |
| Löschen | Rund 100 Liter müssen den Vollbrand einer Einheit erreichen. Das entspricht 2,6 MJ je Liter bei knapp der Hälfte Wirkung. Nasses Material entzündet sich erst wieder, wenn es getrocknet ist. |
| Nasse Nachbarn | Unversehrtes, das von außen gekühlt wird, fängt bis zu zehnmal langsamer Feuer. 25 Liter durchnässen eine Einheit, nach rund einer Minute ist sie wieder trocken. |
| Lüfter | Zieht den Rauch mit offenem Fenster fast dreimal so schnell ab wie ohne. Einem offenen Feuer gibt er Luft. |
| Verschlossenes Tor | Lässt nur wenig Luft durch Ritzen (Öffnung 0,5). Wasser von außen kühlt mit 30 % Wirkung, löscht aber nicht. Nach dem Öffnen zünden angesammelte Rauchgase durch. |
| Rauchkühlung | Kurze Sprühstöße senken die Temperatur und nehmen den Rauchgasen die Zündfähigkeit, löschen aber nichts. |
| Strahlrohr | 235 Liter je Minute, im Schnellangriff 150. |

## So arbeitet der Trupp

In der offenen Tür hockt der Trupp unter der Rauchgrenze und gibt kurze Sprühstöße in den Rauch. Reichen drei Sekunden nicht, richtet er den Strahl von der Tür aus auf das Feuer, das mit 85 % Wirkung getroffen wird. Hinein geht er erst, wenn der Rauch unter 280 °C liegt und nichts mehr durchzündet. Dann löscht er eine Brandstelle nach der anderen und rückt dabei vor. Steigt die Temperatur drinnen über 450 °C, geht er an die Tür zurück. Ohne Rohr kehrt ein Trupp vor einem heißen Brandraum um. Mit dem Schlauch von außen trifft das Wasser zuerst, was am Fenster brennt.

## Übergreifen auf die Umgebung

Häuser, Bäume und geparkte Autos bis 14 m um den Brand nehmen Strahlung auf. Sie fällt mit dem Quadrat des Abstands. Was heiß genug ist, brennt selbst und strahlt mit; aneinandergebaute Häuser sind ausgenommen, weil dazwischen eine Brandwand steht. Bäume und Autos fangen leichter Feuer als Häuser. Wasser kühlt und hält eine Weile nass, daher wirkt die Riegelstellung schon vor dem Übergreifen. Der Schaden an der Umgebung zählt im Bericht zum Sachschaden. Quelltext: `Logic/Domain/Fire/Exposure.cs`. Die Zündzeiten sind auf die Spieldauer gekürzt und keine Messwerte.

## Bewusst vereinfacht

- Abbrand und Übergreifen auf andere Wohnungen laufen schneller als in Wirklichkeit, sonst würde ein Einsatz Stunden dauern.
- Zimmer einer Wohnung teilen sich eine Temperatur und eine Rauchschicht.
- Wind, Bauweise der Decken und Druck durch den Dampf werden nicht gerechnet.
- Der Trupp verbrüht sich nicht am Dampf. Eine Durchzündung zwingt ihn zum Rückzug, wenn er kein Wasser gibt.
- Zeiten für Atemluft, Wege und Handgriffe sind auf die Spieldauer gekürzt.
- Fahrzeugbrände im Freien nutzen das einfachere Modell ohne Raum.

## Quellen

- National Bureau of Standards, NBSIR 83-2712: Rauchschichttemperatur, größte Brandleistung einer Öffnung, Durchzündung. <https://nvlpubs.nist.gov/nistpubs/Legacy/IR/nbsir83-2712.pdf>. Die Formeln waren im eingescannten Text schlecht lesbar und sind sinngemäß übernommen.
- J. McDonough, The Science of Water Extinguishment: Wärmebindung, Wirkungsgrad 25 bis 50 %, Durchfluss. <https://www.firehouse.com/operations-training/article/12395735/the-science-of-water-extinguishment-international-innovations-john-mcdonough>
- Lernunterlage B1-401, Phänomene der extremen Brandausbreitung. <https://atemschutzunfaelle.de/download/Ausbildung/LU_B1-401_Phaenomene_der_extremen_Brandausbreitung.pdf>
- Hessische Landesfeuerwehrschule, Lehrunterlage Atemschutzeinsatz: Vorgehen an der Tür, Rauchkühlung, Schlauchreserve. <https://hlfs.hessen.de/sites/hlfs.hessen.de/files/2022-09/Lehrunterlage_Atemschutzeinsatz_Final_0.pdf>
- FSRI, Fire Attack Study Part III. <https://fsri.org/research-update/part-iii-fire-attack-study-released-full-scale-experiments>
