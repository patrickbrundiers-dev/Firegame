# TRUPPFÜHRUNG UND FAHRZEUGHALLE – STATUS

Stand: 27.12.2026, Fassung 1.2.0-rc1, zur Abnahme. Anlass war die Rückmeldung nach dem ersten Spielen: Die Führung der Trupps war zu umständlich, Wasserversorgung und Verteiler fehlten.

![Löschangriff](Images/phase-9-loeschangriff.png)
![Verteiler](Images/phase-9-verteiler.png)
![Halle](Images/phase-9-halle.png)
![Ausfahrt](Images/phase-9-ausfahrt.png)

*Bilder aus dem laufenden Spiel, aufgenommen ohne Grafikkarte.*

## Umfang
| Bereich | Stand |
|---|---|
| Löschangriff | Ein Befehl genügt. Der Angriffstrupp erkundet, rettet und löscht innen, der Wassertrupp stellt die Wasserversorgung her, der Schlauchtrupp verlegt die Leitungen und löscht außen. Bei weniger Trupps übernimmt einer mehrere Aufgaben |
| Verteiler | Er steht vor dem Gebäude, versorgt vom Löschfahrzeug und mit höchstens drei Rohren. Alle Leitungen sind sichtbar |
| Atemluft | Ein Trupp mit wenig Luft zieht sich zurück und wird abgelöst |
| Einzelbefehle | Bleiben möglich. Wer einen eigenen Auftrag bekommt, verlässt den gemeinsamen Löschangriff |
| Fahrzeughalle | Die Fahrzeuge der Feuerwehr stehen hinter den Toren. Jedes Tor öffnet einzeln, das Fahrzeug fährt erst, wenn der Weg frei ist |

Die Grundregel bleibt: Der Spieler entscheidet, ob und wo ein Löschangriff beginnt. Die Trupps führen ihn aus.

## Testbericht
| Prüfung | Ergebnis |
|---|---|
| Logik, `dotnet test Tests/FireCommand.Logic.Tests` | 181 bestanden |
| Navigation, Bedienung, Fahrzeuge (`Game/Tests`) | 7, 20 und 20 bestanden |
| Einsatz, Leitstelle, Wache, Stadt | 21, 21, 21 und 35 bestanden |
| Menüs, Einstellungen, Speichern, Beenden | 35 bestanden |

## Bekannte Einschränkungen
- Rettungswagen und Notarzt stehen weiter im Freien vor der Klinik.
- Die Einschränkungen aus [Phase 8](PHASE_8_STATUS.md) gelten weiter. Das Spiel läuft inzwischen auf dem Windows-PC des Projektinhabers.
