# PHASE 8 – STATUS

Stand: 27.12.2026, Fassung 1.1.0-rc1, abgenommen.

![Notruf in der Leitstelle](Images/phase-8-notruf.png)
![Klinik mit Rettungswagen](Images/phase-8-klinik.png)
![Rettungsdienst](Images/phase-8-rettungsdienst.png)
![Eingestürztes Haus](Images/phase-8-ruine.png)
![Ausgebrannte Autos](Images/phase-8-autowracks.png)

*Bilder aus dem laufenden Spiel, aufgenommen ohne Grafikkarte.*

## Umfang
| Bereich | Stand |
|---|---|
| Dienst | Ein Dienst enthält zwei bis sechs Notrufe, je nach Erfahrung und Zahl der Wachen. Einsätze können gleichzeitig laufen. Die Auswertung kommt am Ende des Dienstes |
| Leitstelle | Notruf annehmen, Fahrzeuge nach Vorschlag oder eigener Wahl alarmieren, später nachalarmieren. Alarmierte Fahrzeuge rücken selbstständig aus |
| Rettungsdienst | Zwei Rettungswagen und ein Notarzteinsatzfahrzeug an der Klinik. Versorgen, auf die Trage legen, zur Klinik fahren. Sechs medizinische Notfälle, dazu Gerettete aus Bränden und Unfällen |
| Schäden an Häusern | Rußfahnen und verkohlte Fenster wachsen mit dem Brand. Bei großem Schaden warnt das Spiel, danach stürzt das Dach ein. Betreten ist dann gesperrt |
| Schäden an Autos | Ruß, geplatzte Reifen und Wracks nach dem Brand, verformte Front beim Unfall |
| Schäden an Einsatzfahrzeugen | Wer näher als 13 m am Feuer steht, nimmt Hitzeschaden. Das Spiel warnt, bei 90 % fällt das Fahrzeug aus. Der Schaden zählt danach in der Werkstatt |

## Testbericht
| Prüfung | Ergebnis |
|---|---|
| Logik, `dotnet test Tests/FireCommand.Logic.Tests` | 167 bestanden |
| Navigation, Bedienung, Fahrzeuge (`Game/Tests`) | 7, 20 und 18 bestanden |
| Einsatz, Leitstelle, Wache, Stadt | 19, 21, 21 und 35 bestanden |
| Menüs, Einstellungen, Speichern, Beenden | 35 bestanden |
| Windows | GitHub Actions installiert das Spiel ohne Bildausgabe, startet einen Einsatz, beendet es und entfernt es wieder. Ergebnis im Pull Request |

## Bekannte Einschränkungen
- Bildrate, Bedienung und Geräusche sind auf einem echten PC noch nicht geprüft.
- Das Installationsprogramm ist nicht signiert. Windows warnt deshalb beim ersten Start.
- Ein laufender Dienst lässt sich nicht speichern.
- Die Rettungskräfte stellt die Klinik, sie lassen sich nicht einstellen oder ausbilden.
- Beschädigte Häuser stehen im nächsten Dienst wieder unversehrt da.
- Polizei, Verkehr, Tag und Nacht sowie Wetter fehlten in dieser Phase, sie kamen später dazu (siehe CHANGELOG).
- Die unabhängige Prüfung durch Codex steht aus.

## Backup
Der vollständige Projektverlauf liegt als Git-Bündel im Projektordner unter `phase-8/FireCommand-Quellstand-1.1.0-rc1.bundle`.
