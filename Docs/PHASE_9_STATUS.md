# TRUPPFÜHRUNG, FAHRZEUGHALLE, RESERVE UND POLIZEI – STATUS

Stand: 27.12.2026, Fassung 1.6.0-rc1, zur Abnahme. Anlass war die Rückmeldung nach dem ersten Spielen: Die Führung der Trupps war zu umständlich, Wasserversorgung und Verteiler fehlten.

![Innenangriff im Vollbrand](Images/phase-9-innenangriff.png)
![Trupp am Brandherd](Images/phase-9-innenangriff-nah.png)
![Person am Fenster vor der Drehleiter](Images/phase-9-fenster.png)
![Schnellangriff im geöffneten Haus](Images/phase-9-schnellangriff.png)
![Nachlöschen](Images/phase-9-nachloeschen.png)
![Fahrzeuge auf der Wiese](Images/phase-9-wiese.png)
![Löschangriff](Images/phase-9-loeschangriff.png)
![Verteiler](Images/phase-9-verteiler.png)
![Halle](Images/phase-9-halle.png)
![Ausfahrt](Images/phase-9-ausfahrt.png)
![Rettungsdienst](Images/phase-9-rettungshalle.png)
![Reservehalle](Images/phase-9-reservehalle.png)
![Polizeiwache](Images/phase-9-polizeiwache.png)
![Absperrung](Images/phase-9-absperrung.png)

*Bilder aus dem laufenden Spiel, aufgenommen ohne Grafikkarte.*

## Umfang
| Bereich | Stand |
|---|---|
| Löschangriff | Ein Befehl genügt. Der Angriffstrupp erkundet, rettet und löscht innen, der Wassertrupp stellt die Wasserversorgung her, der Schlauchtrupp verlegt die Leitungen und löscht außen. Bei weniger Trupps übernimmt einer mehrere Aufgaben |
| Innenansicht | Das Haus öffnet sich, solange Trupps darin arbeiten. Gezeigt wird das Geschoss des ausgewählten Trupps |
| Brandverlauf | Hitze, Rauchschicht, Luft, Durchzündung und Wasserwirkung je Raum, siehe [Brandmodell](BRANDMODELL.md) |
| Vermisste | Liegen im Raum und stehen nur an einem Fenster, wenn die Drehleiter bis dorthin reicht |
| Sicherheitstrupp | Der Wassertrupp steht nach der Wasserversorgung mit Atemschutz bereit und beschleunigt einen Notrückzug |
| Abweichen vom Ablauf | Bei Lebensgefahr geht der Trupp sofort vor. Die Schwelle hängt von der Erfahrung ab. Fehlt der Sicherheitstrupp, meldet das Spiel es |
| Schnellangriff | Ein Trupp mit höchstens 50 m Leitung direkt vom Fahrzeug, mit weniger Wasser und nur aus dem Tank |
| Nachlöschen | Glutnester werden gesucht und abgelöscht, der Lüfter treibt den Rauch hinaus |
| Gelände | Fahrzeuge planen ihren Weg neben der Straße mit Wendekreis und Rückwärtsfahrt um Hindernisse herum |
| Verteiler | Er steht vor dem Gebäude, versorgt vom Löschfahrzeug und mit höchstens drei Rohren. Gebaut nach dem Vorbild B-CBC, zur Lesbarkeit um ein Fünftel vergrößert, ebenso die Schläuche |
| Leitungen | Sie laufen vom Pumpenabgang über den Verteiler bis in die Hände des Trupps, liegen in Bögen und sind ohne Wasser flach |
| Laufwege | Einsatzkräfte weichen Stehenden und Entgegenkommenden aus |
| Verkehr | Wenden in drei Zügen, rückwärts einparken im Bogen, Vorfahrt für Einsatzfahrten, Abstand auch in Kurven |
| Atemluft | Ein Trupp mit wenig Luft zieht sich zurück und wird abgelöst |
| Einzelbefehle | Bleiben möglich. Wer einen eigenen Auftrag bekommt, verlässt den gemeinsamen Löschangriff |
| Fahrzeughalle | Die Fahrzeuge der Feuerwehr und des Rettungsdienstes stehen hinter den Toren. Jedes Tor öffnet einzeln, das Fahrzeug fährt erst, wenn der Weg frei ist |
| Reserve | TLF 4000, Rüstwagen und GW-Atemschutz ohne eigene Besatzung. Ein Trupp der Wache wechselt beim Alarm herüber, zuerst der von der Drehleiter. Den Unterhalt trägt die Stadt, deshalb fehlen sie in der Verwaltung |
| Polizei | Zwei Streifen, vom Spieler alarmiert. Vor Ort sperren sie selbst ab |
| Schaulustige | Kommen nach 90 Sekunden und verlangsamen Versorgung, Befreiung und Brandschutz um ein Viertel, bis abgesperrt ist |

Die Grundregel bleibt: Der Spieler entscheidet, ob und wo ein Löschangriff beginnt. Die Trupps führen ihn aus.

## Quellen zum Ablauf
- [FwDV 3, Einheiten im Lösch- und Hilfeleistungseinsatz](https://hmdis.hessen.de/sites/innen.hessen.de/files/2021-09/fwdv_3_-einheiten_im_loesch-_und_hilfeleistungseinsatz-_0.pdf)
- [FwDV 7, Atemschutz](https://lfbk.rlp.de/fileadmin/lfbk/Inhaltsdateien/fwdv-7-2011.pdf)
- [IdF NRW, Brandbekämpfung zur Menschenrettung](https://www.idf.nrw.de/service/downloads/pdf/2019/fachempfehlung_brandbekaempfung_zur_menschenrettung.pdf)
- [Landesfeuerwehrschule Baden-Württemberg, Einsatztaktik Brandeinsatz](https://www.lfs-bw.de/fileadmin/LFS-BW/themen/lernunterlagen/f3/dokumente/F3_Einsatztaktik_Brandeinsatz.pdf)

Vereinfacht (Stand dieser Phase, inzwischen gibt es Gruppenführer, siehe EINSATZTAKTIKEN.md): Gruppenführer, Maschinist und Melder gibt es nicht als Figuren. Der Angriffstrupp erkundet selbst, die zweite Leitung liegt draußen, weil der Schlauchtrupp keinen Atemschutz trägt.

## Testbericht
| Prüfung | Ergebnis |
|---|---|
| Logik, `dotnet test Tests/FireCommand.Logic.Tests` | 216 bestanden. Darin 16 ganze Dienste, in denen Fahrzeuge je Dienst unter 0,5 s ineinander oder quer fahren dürfen |
| Navigation, Bedienung, Fahrzeuge (`Game/Tests`) | 10, 20 und 23 bestanden |
| Einsatz, Leitstelle, Wache, Stadt | 25, 34, 21 und 35 bestanden |
| Menüs, Einstellungen, Speichern, Beenden | 35 bestanden |

## Bekannte Einschränkungen
- Wer 40 Sekunden mit dem Löschangriff wartet, schneidet beim Wohnungsbrand deutlich schlechter ab als in 1.4.0, weil der vorgeschriebene Ablauf Zeit kostet.
- Räume und Möbel in der Innenansicht sind angenommen und in allen Häusern ähnlich.
- Von oben gesehen ist der Rauch lichter dargestellt, als er wäre, damit Trupp und Feuer erkennbar bleiben.
- Zimmer einer Wohnung teilen sich Temperatur und Rauch. Weitere Vereinfachungen stehen im [Brandmodell](BRANDMODELL.md).
- Beim gleichzeitigen Wenden am Nordende können sich HLF und DLK kurz an den Ecken berühren (unter 0,5 s je Dienst).
- Das Absperrband steht nur auf der Seite der Schaulustigen und ist kein Hindernis für Laufwege.
- Die Polizei hat außer dem Absperren noch keine Aufgabe.
- Die Einschränkungen aus [Phase 8](PHASE_8_STATUS.md) gelten weiter. Das Spiel läuft inzwischen auf dem Windows-PC des Projektinhabers.
