# Einsatztaktiken

Welche Taktiken der Feuerwehr es im Spiel gibt, woher sie kommen und was noch fehlt. Grundsatz: Ein Befehl genügt, die einzelnen Handgriffe erledigen die Trupps selbst. Angeboten wird nur, was in der Lage möglich ist. Quelltext: `Logic/Application/Incidents/IncidentOperations.Tactics.cs`, `IncidentOperations.Command.cs`, `IncidentOperations.Monitor.cs`, `SituationReport.cs` und `Logic/Application/Dispatch/ControlCenter.Command.cs`.

## Neu im Spiel

| Taktik | In Wirklichkeit | Im Spiel |
|---|---|---|
| Lagebeurteilung | Nach der Erkundung ordnet der Einsatzleiter die Gefahren und wählt zwischen Rettung, Angriff, Verteidigung und Rückzug [1, 2]. | Die Lagetafel nennt Haltung, höchstens drei Gefahren mit geschätzter Zeit und einen Vorschlag. Entscheiden muss der Spieler. |
| Rückzug | Reicht die Kraft nicht oder droht Einsturz, verlassen alle das Gebäude und halten das Feuer von außen [1, 2]. | Ein Knopf holt alle heraus. Der Löschangriff läuft von außen weiter, bis der Spieler den Innenangriff freigibt oder das Feuer aus ist. Der befohlene Rückzug zählt nicht als Notrückzug. |
| Riegelstellung | Wasser geht nicht auf das Feuer, sondern auf das, was es noch nicht erfasst hat. Eine Wasserwand in der Luft hilft wenig [1]. | Der Trupp kühlt die Wohnung oder das Auto, auf das das Feuer als Nächstes überspringt. Nasses fängt später Feuer und trocknet in etwa einer Minute. Ist es durchnässt, schwenkt der Trupp weiter. |
| Steckleiter und Schiebleiter | Steckleiter bis ins 2. OG mit zwei Trupps oder einem Trupp und einer Kraft, Schiebleiter bis ins 3. OG. Bewusstlose lassen sich darüber kaum retten [1, 3]. | Zwei bis vier Kräfte, auch ohne Atemschutz. Vier richten die Leiter doppelt so schnell auf, ins 3. OG geht es nur zu viert. Wer unter 35 % Gesundheit fällt, kann nicht mehr klettern. |
| Sprungpolster | Letztes Mittel, wenn keine Leiter hinkommt. Größe SP 16 bis 16 m Höhe, zwei Kräfte, nach etwa 30 s bereit [1, 3]. | Zwei Kräfte, 12 s Aufbau, bis ins 4. OG. Der Sprung kostet 20 % Gesundheit. Es liegt auf HLF und Drehleiter. |
| Abluftöffnung vor dem Lüfter | Erst die Öffnung nah am Brand, dann der Lüfter. Belüftet wird erst, wenn ein Trupp am Feuer ist [1, 4]. | Der Trupp öffnet auf dem Weg ein Fenster. Ohne Öffnung zieht der Rauch nur ein Drittel so schnell ab. Brennt es noch und löscht niemand innen, warnt das Spiel. |
| Wasserwerfer | Tanklöschfahrzeuge tragen einen Werfer für viel Wasser aus sicherer Entfernung (Spielannahme, nicht aus den Quellen unten). | Knopf am Tanklöschfahrzeug, 55 m Reichweite, 20 l/s. Ohne Hydrant ist der Tank nach gut drei Minuten leer. Solange ein Trupp im Gebäude ist, bleibt der Werfer zu. |

## Löschangriff über die Drehleiter

Quelltext: `IncidentOperations.Ladder.cs`.

| Schritt | In Wirklichkeit | Im Spiel |
|---|---|---|
| Aufstellen | Die Leiter braucht freie Aufstellfläche und muss jedes Fenster erreichen, an dem gearbeitet wird [11]. | Auf den Befehl „Löschangriff über Drehleiter“ (oder „Löschangriff aufbauen“ mit der Drehleiter in der Auswahl) sitzt die Besatzung auf und fährt näher heran, wenn sie nicht jeden Brandraum erreicht. |
| Wasser | Ein Löschfahrzeug versorgt die Leiter, der Schlauch liegt im Leiterpark. Mit gefülltem Schlauch wird vorsichtig bewegt [11]. | Die Leitung kommt vom nächsten Löschfahrzeug. Steht keines in Reichweite, wartet der Korb und das Spiel meldet es. |
| Reihenfolge | Menschenrettung geht vor. | Wartet eine gefundene Person am Fenster, holt der Korb sie zuerst und löscht danach. |
| Rohr im Korb | An Wohngebäuden höchstens ein C-Rohr. Das Wenderohr nur, wenn das Gebäude verloren ist [11]. | C-Rohr mit 235 l/min. Das Wenderohr mit 800 l/min öffnet erst, wenn 60 % der Wohnungen brennen oder niemand mehr hineindarf, und nur ohne Trupp im Haus. |
| Innen und außen | Nie gleichzeitig auf dieselbe Stelle, sonst verletzen Dampf und Hitze den Trupp im Haus [1]. | Die Leiter löscht von oben nach unten, die Trupps innen von unten nach oben. Wo ein Trupp arbeitet, bleibt das Rohr im Korb zu. Ist nichts frei, kühlt der Korb, was als Nächstes Feuer fängt. |

Durchfluss, Schwellen und Wirkung sind Spielwerte, die Quellen nennen dafür keine Zahlen.

## Innenangriff in jeder Wohnung

- Der Innenangriff endet erst, wenn in keiner Wohnung mehr Flammen oder Glut sind. Jeder Trupp nimmt sich eine eigene Wohnung vor, löscht sie ganz ab und geht zur nächsten. Geht die Luft aus, wechselt er die Flasche und geht wieder hinein. Nach einem Notfall wartet er auf einen neuen Befehl.
- Die Einsatztafel zählt mit, zum Beispiel „Abgelöscht: 2 von 5 Wohnungen“.
- Brennt es an mehreren Stellen, geht ein zweiter Trupp mit hinein. Vorher muss ein Sicherheitstrupp vor der Tür stehen: FwDV 7 verlangt für jeden Angriffsweg mindestens einen [5, 12]. Beide Trupps gehen durch dasselbe Treppenhaus, deshalb genügt hier einer. Fehlt ein Trupp mit Atemschutz, meldet das Spiel, dass Kräfte nachzufordern sind.

## Aufgaben im Trupp beim Aufbau

FwDV 3 verteilt die Arbeit auf Trupps: Verteiler setzen, B-Leitung und Wasserversorgung durch den Wassertrupp, C-Leitungen und Bedienung des Verteilers durch den Schlauchtrupp [13]. Wer im Trupp welchen Handgriff macht, legt sie nicht fest. Die Aufteilung unten ist deshalb eine eigene Annahme.

| Aufgabe | Erster | Zweiter |
|---|---|---|
| Erkunden | sieht am Eingang nach | sieht an der Hausecke nach |
| Verteiler | trägt und setzt ihn | zieht die B-Leitung vom Fahrzeug gleich mit und kuppelt sie an |
| Hydrant | trägt Standrohr und Schlüssel, öffnet den Hydranten | zieht die Leitung und kuppelt sie an |
| Leitungen für die Rohre | trägt einen Schlauchkorb, kuppelt am Verteiler | trägt einen Schlauchkorb, legt die Leitung zum Eingang aus |
| Rohr | führt das Strahlrohr | führt den Schlauch nach |
| Lüfter | startet ihn | hält die Tür auf |
| Sicherheitstrupp | behält die Lage im Blick | hält Leitung und Rettungstasche bereit |

Den Verteiler setzt nach FwDV 3 der Angriffstrupp. Im Spiel macht er das nur, wenn ein Gruppenführer erkundet, sonst erkundet er selbst und der Wassertrupp setzt ihn.

## Führung am Einsatzort

| Wer | In Wirklichkeit | Im Spiel |
|---|---|---|
| Gruppenführer (blaue Weste) | Führt die Gruppe eines Löschfahrzeugs. Bei bis zu zwei Gruppen braucht es keine eigene Führungseinheit [9]. | Fährt auf dem HLF der Feuerwache 1 und dem LF der Ostwache mit. Sitzt selbst ab, erkundet und führt dann vor dem Gebäude. Die Trupps bauen währenddessen schon auf. Handarbeit im Freien geht 15 % schneller, Zeiten in der Lagebeurteilung stehen in Sekunden statt „bald“. |
| Einsatzleiter mit Führungstrupp (gelbe Westen) | Ab einem Zug führt ein Einsatzleiter mit Führungseinheit und Fahrzeug [9]. | Kommt mit dem ELW 1. Der Führungstrupp richtet am Fahrzeug in 15 s die Führungsstelle ein. Dann geht Handarbeit im Freien 25 % schneller, die Lagebeurteilung warnt anderthalbmal so früh. Fährt der ELW weg, ist die Führungsstelle aufgelöst. |
| Einsatzabschnitte | Eine Einsatzstelle lässt sich in bis zu fünf Abschnitte teilen [9]. | Steht die Führungsstelle und sind mindestens vier Trupps im Löschangriff, bildet der vierte von selbst einen zweiten Abschnitt: Er hält die Riegelstellung, während die anderen angreifen. |

Führungskräfte nehmen kein Rohr vor. Schickt der Spieler sie von Hand irgendwohin, bleiben sie dort, bis er „Einsatz führen“ wählt. Die Leitstelle schlägt den ELW bei Gebäudebränden und eingeklemmten Personen vor. Die Farben der Westen folgen der bayerischen Regelung für Berufsfeuerwehren: Einsatzleiter gelb, Gruppenführer blau [10].

Für andere Teile des Spiels: `IncidentOperations.HasCommandPost` und `CommandLevel` sagen, wer gerade führt.

## Schon vorher im Spiel

Löschangriff mit Aufgabenteilung nach FwDV 3, Schnellangriff, Innenangriff mit Türkontrolle und Rauchkühlung, Außenangriff, Rauchvorhang, Sicherheitstrupp, Druckabfrage nach einem und zwei Dritteln [5], Rettung über die Drehleiter, Nachlöschen, Brandschutz und Befreiung beim Unfall, Absperrung. Die Aufstellung der Fahrzeuge steht in [FAHRZEUGAUFSTELLUNG.md](FAHRZEUGAUFSTELLUNG.md), das Feuer in [BRANDMODELL.md](BRANDMODELL.md).

## Atemschutz, Unfall, Verletzte und Wasser

Quelltext: `BreathingAir.cs`, `TechnicalRescue.cs`, `Patient.cs`, `IncidentOperations.Medical.cs`, `WaterSupply.cs`, `ControlCenter.Water.cs`.

| Thema | In Wirklichkeit | Im Spiel |
|---|---|---|
| Atemluft | Druck nach einem und zwei Dritteln der Zeit abfragen, für den Rückweg die doppelte Luftmenge einplanen [5]. | Jede Flasche hat einen Druck, der bei Anstrengung schneller fällt. Der Trupp geht rechtzeitig von selbst hinaus. |
| Trupp in Not | „Mayday“, der Sicherheitstrupp geht mit Ersatzluft vor [5]. | Der Sicherheitstrupp geht hinein und holt den Trupp heraus. Ohne ihn dauert es deutlich länger. |
| Unfallrettung | Sichern, Zugang, Versorgung, Befreiung. Bei Lebensgefahr Sofortrettung, sonst schonend [6]. | Brandschutz, dann Unterbauen, Zugang und Dachabnahme in fester Folge. Die Sofortrettung überspringt Schritte und kostet Gesundheit. |
| Viele Verletzte | Sichtung in Kategorien, Transport nach Dringlichkeit [7]. | Der erste Trupp sichtet alle: rot, gelb oder grün. Rot wird zuerst versorgt und gefahren, je Rettungswagen eine Person. |
| Lange Leitung | Druckverlust je 100 m B-Schlauch: 1,0 bar bei 800 l/min, 2,0 bei 1200 [8]. | Hydranten bis 300 m. Bis 250 m kommen 780 l/min an, darüber weniger. Ab 80 m dauert das Verlegen je Meter länger. Verstärkerpumpen gibt es nicht. |
| Pendelverkehr | Tankwagen holen Wasser, wenn keine Leitung reicht [8]. | Das Tanklöschfahrzeug speist das Löschfahrzeug am Verteiler. Ist es leer und kein Hydrant in Reichweite, füllt es am nächsten freien Hydranten und kommt zurück. Auf Knopfdruck fährt es auch sonst. |

## Pumpe, leerer Tank, Garagen und verletzte Einsatzkräfte

Quelltext: `WaterSupply.cs`, `IncidentOperations.Pump.cs`, `Garage.cs`, `PumpOperator.cs`. Anregung: Abläufe in Emergency 4, nur beobachtet, ohne übernommene Dateien.

| Thema | In Wirklichkeit | Im Spiel |
|---|---|---|
| Maschinist | Er fährt und bedient die Feuerlöschkreiselpumpe und die eingebauten Aggregate [13]. | Er steht hinten am Löschfahrzeug, sobald Wasser gebraucht wird. Bis die Pumpe läuft, vergehen 7 s. Er ist eine sichtbare Figur, aber keine auswählbare Kraft. |
| Leerer Tank | Ohne Nachschub reicht der Tank nur wenige Minuten. | Bei 25 % kommt eine Warnung. Ist er leer, reißt der Strahl ab, die Schläuche liegen flach und das Feuer wächst weiter. Ein Trupp im Gebäude geht nach 6 s hinaus. Mit Hydrant oder Tankwagen läuft das Wasser von selbst weiter. |
| Ohne Aufgabe | – | Trupps im Löschangriff warten am Fahrzeug, sobald der Aufbau fertig ist und es nichts zu tun gibt. |
| Verschlossene Garage | – | Von außen lässt sich nur kühlen. Einer schneidet das Tor in 14 s auf, ein zweiter Trupp steht mit Wasser bereit. Beim Öffnen kann eine Stichflamme kommen. „Löschangriff aufbauen“ hält die sichere Reihenfolge von selbst ein. |
| Verletzte Einsatzkraft | – | Wer ein Tor einzeln, ohne Atemschutz und bereites Rohr öffnet, kann verletzt werden. Der zweite im Trupp bringt die Person weg, der Rettungsdienst übernimmt. Sie fällt für diesen Dienst aus. |

Zeiten, die 25 % und der Ablauf an der Garage sind Spielwerte. Für das Vorgehen an Garagen ist hier keine Quelle geprüft.

## Rohre im Außenangriff

Ein Rohr bleibt an einem Raum, bis Feuer oder Glut dort aus sind, und nimmt danach einen, an dem noch niemand löscht. Bei Glut kommt zuerst der Raum dran, der am längsten schwelt. Auf Glut, die gerade Wasser bekommt, flammt nichts wieder auf. Nach einem Dacheinsturz wird alles von außen abgelöscht.

## Noch offen

| Taktik | Regel aus den Quellen | Wo sie hingehört |
|---|---|---|
| Wind | Angriff und Lüfter mit dem Wind | Wetter |

## Bewusst vereinfacht

- Zeiten sind auf die Spieldauer gekürzt: Eine Steckleiter steht zu viert nach 12 s statt nach einigen Minuten.
- Der Schaden durch den Sprung und die Grenze von 35 % Gesundheit sind Spielwerte, keine Messwerte.
- Leiter und Sprungpolster kommen immer an die Südseite, dort halten die Fahrzeuge die Fläche frei.
- Solange eine Person über das Fenster gerettet wird, bleibt das Haus geschlossen, auch wenn innen ein Trupp arbeitet.
- Die Prozentwerte für die Führung sind Spielwerte. Der Maschinist ist nur eine Figur an der Pumpe, einen Melder gibt es nicht, die Freiwillige Feuerwehr hat keinen eigenen Gruppenführer.

## Quellen

1. [Landesfeuerwehrschule Baden-Württemberg, Einsatztaktik Brandeinsatz](https://www.lfs-bw.de/fileadmin/LFS-BW/themen/lernunterlagen/f3/dokumente/F3_Einsatztaktik_Brandeinsatz.pdf)
2. [Hessische Landesfeuerwehrschule, Führungsvorgang](https://hlfs.hessen.de/sites/hlfs.hessen.de/files/2022-09/2022_Flyer_F%C3%BChrungsvorgang_final_0.pdf)
3. [Hessische Landesfeuerwehrschule, Rettungsgeräte](https://hlfs.hessen.de/sites/hlfs.hessen.de/files/2023-11/f-i_lernu_rettungsgeraete_01.00.00.pdf)
4. [Rheinland-Pfalz, Einsatzstellenbelüftung](https://bks-portal.rlp.de/system/files/og-group/dokumente/Einsatzstellenbelueftung%20Stand%20Jan-2014.pdf)
5. [FwDV 7, Atemschutz](https://lfbk.rlp.de/fileadmin/lfbk/Inhaltsdateien/fwdv-7-2011.pdf)
6. [vfdb-Merkblatt 06/01, Technisch-medizinische Rettung nach Verkehrsunfällen](https://www.vfdb.de/media/doc/merkblaetter/MB_06_01_03_2020.pdf)
7. [DocCheck, Massenanfall von Verletzten](https://flexikon.doccheck.com/de/Massenanfall_von_Verletzten)
8. [Hessische Landesfeuerwehrschule, Wasserförderung](https://hlfs.hessen.de/sites/hlfs.hessen.de/files/2022-09/FB-KA-Ma_4.5_LernU_Wasserf%C3%B6rderung_V001_1.pdf)
9. [FwDV 100, Führung und Leitung im Einsatz](https://www.lfs.sachsen.de/download/fwdv100.pdf)
10. [Bayern, Vollzug des Bayerischen Feuerwehrgesetzes, Nr. 2.10](https://www.gesetze-bayern.de/Content/Document/BayVV_2153_I_11928/True)
11. [Landesfeuerwehrschule Baden-Württemberg, Hubrettungsfahrzeuge](https://lfs-bw.de/fileadmin/LFS-BW/themen/lernunterlagen/dokumente/Hubrettungsfahrzeuge_Fachkunde_Ausbilder.pdf)
12. [Landesfeuerwehrschule Baden-Württemberg, Hinweise zum Sicherheitstrupp](https://www.lfs-bw.de/fileadmin/LFS-BW/themen/einsatzlehre/brand/dokumente/Hinweise_Sicherheitstrupp.pdf)
13. [FwDV 3, Einheiten im Lösch- und Hilfeleistungseinsatz](https://hmdis.hessen.de/sites/innen.hessen.de/files/2021-09/fwdv_3_-einheiten_im_loesch-_und_hilfeleistungseinsatz-_0.pdf)
