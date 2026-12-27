# Werkzeuge für die Spielgrafik

Alle Modelle und Texturen unter `Game/Assets` entstehen aus diesen Skripten. Zum Spielen und Bauen werden sie nicht gebraucht.

Voraussetzung: Python 3.13 mit `bpy` 5.3.1, `numpy`, `scipy` und `pillow`.

| Skript | Ergebnis |
| --- | --- |
| `hlf.py <Ausgabe>` | `Fahrzeuge/hlf20.glb` mit Verschattungskarte, nach Fotos eines echten Fahrzeugs |
| `fahrzeuge.py <Ausgabe> [lf10\|dlk\|tlf\|rw\|gw]` | `Fahrzeuge/*.glb` und je eine Verschattungskarte `*_schatten.png`, einige Minuten je Fahrzeug |
| `rettungskraft.py <Figuren-Ordner>` | `Figuren/rettungskraft_*.png` und `polizei_*.png` aus den Zivilpersonen |
| `rettung.py <Ausgabe> [rtw\|nef\|streifenwagen]` | dasselbe für Rettungswagen, Notarztfahrzeug und Streifenwagen |
| `autos.py <Ausgabe>` | `Stadt/autos.glb`, `autos_schatten.png` |
| `stadt.py <Ausgabe>` | `Stadt/pflanzen.glb`, `moebel.glb`, `laub.png`, `rauschen.png` |
| `effekte.py <Ausgabe>` | `Effekte/rauch.png`, `flamme.png` |
| `spielfigur.py <Muster> <Ausgabe>`, dann `farbe.py <Muster> <Ausgabe>`, dann `rig.py <Ausgabe> <Muster>` | `Figuren/*` |

`<Muster>` ist der Ordner `gp/m` aus der hochaufgelösten Muster-Einsatzkraft. Sie liegt wegen ihrer Größe nicht im Repository.
Die Figuren brauchen außerdem die MakeHuman-Daten aus dem npm-Paket `ara3d-data` 1.4.0. Die Umgebungsvariable `ARA3D_ASSETS`
zeigt auf dessen Ordner `assets/` (mit Schrägstrich am Ende). Mit `PROBEN=8` rechnen die Verschattungskarten schneller und gröber. Die Bilder der Zivilpersonen sind im Spiel auf 1024 Pixel verkleinert.

`teile.py`, `lkw.py`, `pack.py`, `body.py` und `pose.py` sind gemeinsame Bausteine. Herkunft und Lizenzen stehen in `Docs/ASSET_LICENSES.md`.
