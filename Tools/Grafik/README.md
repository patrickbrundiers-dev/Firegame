# Werkzeuge für die Spielgrafik

Alle Modelle und Texturen unter `Game/Assets` entstehen aus diesen Skripten. Zum Spielen und Bauen werden sie nicht gebraucht.

Voraussetzung: Python 3.13 mit `bpy` 5.3.1, `numpy`, `scipy` und `pillow`.

| Skript | Ergebnis |
| --- | --- |
| `aufbau.py <Ausgabe> [hlf20\|lf10\|tlf\|rw\|gw\|gwl]`, `drehleiter.py <Ausgabe>` | `Fahrzeuge/*.glb` und je eine Verschattungskarte `*_schatten.png`, im Stil eines echten HLF 20 nach Fotos |
| `rettungskraft.py <Figuren-Ordner>` | `Figuren/rettungskraft_*.png`, `polizei_*.png` und die Dienstkleidung `wache_*.png` aus den Zivilpersonen |
| `rettung.py <Ausgabe> [rtw\|nef\|streifenwagen\|mtw\|elw]` | dasselbe für Rettungswagen, Notarztfahrzeug, Streifenwagen, Mannschaftswagen und Einsatzleitwagen |
| `autos.py <Ausgabe>` | `Stadt/autos.glb`, `autos_schatten.png` |
| `stadt.py <Ausgabe>` | `Stadt/pflanzen.glb`, `moebel.glb`, `laub.png`, `rauschen.png` |
| `befehle.py` | `Oberflaeche/Befehle/*.svg`, Icons der Befehlsleiste. Nach dem ersten Import `svg/scale=3` und `mipmaps/generate=true` setzen |
| `effekte.py <Ausgabe>` | `Effekte/rauch.png`, `flamme.png` |
| `spielfigur.py <Muster> <Ausgabe>`, dann `farbe.py <Muster> <Ausgabe>`, dann `rig.py <Ausgabe> <Muster>` | `Figuren/*` |

`<Muster>` ist der Ordner `gp/m` aus der hochaufgelösten Muster-Einsatzkraft. Sie liegt wegen ihrer Größe nicht im Repository.
Die Figuren brauchen außerdem die MakeHuman-Daten aus dem npm-Paket `ara3d-data` 1.4.0. Die Umgebungsvariable `ARA3D_ASSETS`
zeigt auf dessen Ordner `assets/` (mit Schrägstrich am Ende). Mit `PROBEN=8` rechnen die Verschattungskarten schneller und gröber. Die Bilder der Zivilpersonen sind im Spiel auf 1024 Pixel verkleinert.

`teile.py`, `lkw.py`, `koffer.py`, `pack.py`, `body.py` und `pose.py` sind gemeinsame Bausteine. Herkunft und Lizenzen stehen in `Docs/ASSET_LICENSES.md`.
