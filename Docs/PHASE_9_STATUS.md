# TRUPPFÜHRUNG, FAHRZEUGHALLE, RESERVE UND POLIZEI – STATUS

Stand: 27.12.2026, Fassung 1.4.0-rc1, zur Abnahme. Anlass war die Rückmeldung nach dem ersten Spielen: Die Führung der Trupps war zu umständlich, Wasserversorgung und Verteiler fehlten.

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

## Testbericht
| Prüfung | Ergebnis |
|---|---|
| Logik, `dotnet test Tests/FireCommand.Logic.Tests` | 187 bestanden. Darin 16 ganze Dienste, in denen Fahrzeuge je Dienst unter 0,5 s ineinander oder quer fahren dürfen |
| Navigation, Bedienung, Fahrzeuge (`Game/Tests`) | 10, 20 und 20 bestanden |
| Einsatz, Leitstelle, Wache, Stadt | 21, 34, 21 und 35 bestanden |
| Menüs, Einstellungen, Speichern, Beenden | 35 bestanden |

## Bekannte Einschränkungen
- Beim gleichzeitigen Wenden am Nordende können sich HLF und DLK kurz an den Ecken berühren (unter 0,5 s je Dienst).
- Das Absperrband steht nur auf der Seite der Schaulustigen und ist kein Hindernis für Laufwege.
- Die Polizei hat außer dem Absperren noch keine Aufgabe.
- Die Einschränkungen aus [Phase 8](PHASE_8_STATUS.md) gelten weiter. Das Spiel läuft inzwischen auf dem Windows-PC des Projektinhabers.
