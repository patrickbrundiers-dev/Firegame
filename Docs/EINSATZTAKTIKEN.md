# Einsatztaktiken

Welche Taktiken der Feuerwehr es im Spiel gibt, woher sie kommen und was noch fehlt. Grundsatz: Ein Befehl genügt, die einzelnen Handgriffe erledigen die Trupps selbst. Angeboten wird nur, was in der Lage möglich ist. Quelltext: `Logic/Application/Incidents/IncidentOperations.Tactics.cs` und `SituationReport.cs`.

## Neu im Spiel

| Taktik | In Wirklichkeit | Im Spiel |
|---|---|---|
| Lagebeurteilung | Nach der Erkundung ordnet der Einsatzleiter die Gefahren und wählt zwischen Rettung, Angriff, Verteidigung und Rückzug [1, 2]. | Die Lagetafel nennt Haltung, höchstens drei Gefahren mit geschätzter Zeit und einen Vorschlag. Entscheiden muss der Spieler. |
| Rückzug | Reicht die Kraft nicht oder droht Einsturz, verlassen alle das Gebäude und halten das Feuer von außen [1, 2]. | Ein Knopf holt alle heraus. Der Löschangriff läuft von außen weiter, bis der Spieler den Innenangriff freigibt oder das Feuer aus ist. Der befohlene Rückzug zählt nicht als Notrückzug. |
| Riegelstellung | Wasser geht nicht auf das Feuer, sondern auf das, was es noch nicht erfasst hat. Eine Wasserwand in der Luft hilft wenig [1]. | Der Trupp kühlt die Wohnung oder das Auto, auf das das Feuer als Nächstes überspringt. Nasses fängt später Feuer und trocknet in etwa einer Minute. Ist es durchnässt, schwenkt der Trupp weiter. |
| Steckleiter und Schiebleiter | Steckleiter bis ins 2. OG mit zwei Trupps oder einem Trupp und einer Kraft, Schiebleiter bis ins 3. OG. Bewusstlose lassen sich darüber kaum retten [1, 3]. | Zwei bis vier Kräfte, auch ohne Atemschutz. Vier richten die Leiter doppelt so schnell auf, ins 3. OG geht es nur zu viert. Wer unter 35 % Gesundheit fällt, kann nicht mehr klettern. |
| Sprungpolster | Letztes Mittel, wenn keine Leiter hinkommt. Größe SP 16 bis 16 m Höhe, zwei Kräfte, nach etwa 30 s bereit [1, 3]. | Zwei Kräfte, 12 s Aufbau, bis ins 4. OG. Der Sprung kostet 20 % Gesundheit. Es liegt auf HLF und Drehleiter. |
| Abluftöffnung vor dem Lüfter | Erst die Öffnung nah am Brand, dann der Lüfter. Belüftet wird erst, wenn ein Trupp am Feuer ist [1, 4]. | Der Trupp öffnet auf dem Weg ein Fenster. Ohne Öffnung zieht der Rauch nur ein Drittel so schnell ab. Brennt es noch und löscht niemand innen, warnt das Spiel. |

## Schon vorher im Spiel

Löschangriff mit Aufgabenteilung nach FwDV 3, Schnellangriff, Innenangriff mit Türkontrolle und Rauchkühlung, Außenangriff, Rauchvorhang, Sicherheitstrupp, Druckabfrage nach einem und zwei Dritteln [5], Rettung über die Drehleiter, Nachlöschen, Brandschutz und Befreiung beim Unfall, Absperrung. Die Aufstellung der Fahrzeuge steht in [FAHRZEUGAUFSTELLUNG.md](FAHRZEUGAUFSTELLUNG.md), das Feuer in [BRANDMODELL.md](BRANDMODELL.md).

## Noch offen

| Taktik | Regel aus den Quellen | Wo sie hingehört |
|---|---|---|
| Notfall eines Atemschutztrupps | „Mayday“, der Sicherheitstrupp geht mit Ersatzluft vor. Für den Rückweg gilt die doppelte Luftmenge [5]. | Atemschutz |
| Unfallrettung in Phasen | Sichern, Zugang, Versorgung, Befreiung. Bei Lebensgefahr Sofortrettung, sonst schonende Rettung [6]. | Technische Rettung |
| Viele Verletzte | Patientenablage, Sichtung in Kategorien, Halteplatz für Rettungswagen [7]. | Neue Einsatzarten |
| Wasser über lange Wege | Druckverlust je 100 m B-Schlauch: 0,3 bar bei 400 l/min, 1,0 bei 800, 2,0 bei 1200. Danach Verstärkerpumpe oder Pendelverkehr [8]. | Dorf und Gebiete ohne Hydranten |
| Wind | Angriff und Lüfter mit dem Wind | Wetter |

## Bewusst vereinfacht

- Zeiten sind auf die Spieldauer gekürzt: Eine Steckleiter steht zu viert nach 12 s statt nach einigen Minuten.
- Der Schaden durch den Sprung und die Grenze von 35 % Gesundheit sind Spielwerte, keine Messwerte.
- Leiter und Sprungpolster kommen immer an die Südseite, dort halten die Fahrzeuge die Fläche frei.
- Solange eine Person über das Fenster gerettet wird, bleibt das Haus geschlossen, auch wenn innen ein Trupp arbeitet.

## Quellen

1. [Landesfeuerwehrschule Baden-Württemberg, Einsatztaktik Brandeinsatz](https://www.lfs-bw.de/fileadmin/LFS-BW/themen/lernunterlagen/f3/dokumente/F3_Einsatztaktik_Brandeinsatz.pdf)
2. [Hessische Landesfeuerwehrschule, Führungsvorgang](https://hlfs.hessen.de/sites/hlfs.hessen.de/files/2022-09/2022_Flyer_F%C3%BChrungsvorgang_final_0.pdf)
3. [Hessische Landesfeuerwehrschule, Rettungsgeräte](https://hlfs.hessen.de/sites/hlfs.hessen.de/files/2023-11/f-i_lernu_rettungsgeraete_01.00.00.pdf)
4. [Rheinland-Pfalz, Einsatzstellenbelüftung](https://bks-portal.rlp.de/system/files/og-group/dokumente/Einsatzstellenbelueftung%20Stand%20Jan-2014.pdf)
5. [FwDV 7, Atemschutz](https://lfbk.rlp.de/fileadmin/lfbk/Inhaltsdateien/fwdv-7-2011.pdf)
6. [vfdb-Merkblatt 06/01, Technisch-medizinische Rettung nach Verkehrsunfällen](https://www.vfdb.de/media/doc/merkblaetter/MB_06_01_03_2020.pdf)
7. [DocCheck, Massenanfall von Verletzten](https://flexikon.doccheck.com/de/Massenanfall_von_Verletzten)
8. [Hessische Landesfeuerwehrschule, Wasserförderung](https://hlfs.hessen.de/sites/hlfs.hessen.de/files/2022-09/FB-KA-Ma_4.5_LernU_Wasserf%C3%B6rderung_V001_1.pdf)
