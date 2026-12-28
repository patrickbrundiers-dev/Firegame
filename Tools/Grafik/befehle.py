"""Zeichnet die Icons der Befehlsleiste als SVG nach Game/Assets/Oberflaeche/Befehle.

Aufruf aus dem Hauptverzeichnis: python3 Tools/Grafik/befehle.py
Danach Godot einmal mit --import starten. Alle Formen sind selbst gezeichnet.
"""
from pathlib import Path

ZIEL = Path(__file__).resolve().parents[2] / "Game/Assets/Oberflaeche/Befehle"

WEISS, BLAU, FEUER, ROT = "#f2f5f8", "#5cc3ff", "#ff9436", "#ff5c4d"
GRUEN, GELB, GRAU, DUNKEL = "#73e680", "#ffc94d", "#94a1b2", "#1c232d"


def linie(d, farbe=WEISS, breite=3):
    return f'<path d="{d}" fill="none" stroke="{farbe}" stroke-width="{breite}" stroke-linecap="round" stroke-linejoin="round"/>'


def flaeche(d, farbe=WEISS):
    return f'<path d="{d}" fill="{farbe}"/>'


def kreis(x, y, r, farbe=WEISS):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{farbe}"/>'


def ring(x, y, r, farbe=WEISS, breite=3):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="none" stroke="{farbe}" stroke-width="{breite}"/>'


def setze(inhalt, x, y, mass=1.0, drehung=0):
    drehen = f" rotate({drehung})" if drehung else ""
    return f'<g transform="translate({x} {y}) scale({mass}){drehen}">{inhalt}</g>'


# Bausteine, die in mehreren Icons vorkommen. Flamme, Tropfen, Person und Blitz sind 24 hoch.
FLAMME = flaeche("M13 0c1 6 8 8 8 15a9 9 0 0 1-18 0c0-4 2-6 4-9 0 3 1 4 3 5 2-3 1-7 3-11z", FEUER) \
    + flaeche("M12 13c1 3 4 4 4 7a4 4 0 0 1-8 0c0-3 3-4 4-7z", GELB)
TROPFEN = flaeche("M12 1c4 6 8 9 8 14a8 8 0 0 1-16 0c0-5 4-8 8-14z", BLAU)
BLITZ = flaeche("M15 0L4 14h7l-3 10 12-14h-7z", GELB)


def person(farbe=WEISS):
    return kreis(12, 5, 4.5, farbe) + flaeche("M4 24v-7a6 6 0 0 1 6-6h4a6 6 0 0 1 6 6v7z", farbe)


def fahrzeug(farbe=WEISS):
    """28 breit, 17 hoch, Fahrtrichtung rechts."""
    return flaeche("M0 1h17v12H0z M18.500 4h5l4.500 4.500V13h-9.500z", farbe) \
        + kreis(6, 13.5, 3.8, DUNKEL) + kreis(21, 13.5, 3.8, DUNKEL) + kreis(6, 13.5, 2.4, farbe) + kreis(21, 13.5, 2.4, farbe)


def leiterangriff():
    """Korb an der Leiter mit Strahl auf eine Flamme."""
    return setze(leiter(36), 21, 12, 0.95, 40) + linie("M19 5v11h10V5M19 10h10") + linie("M31 8h8M31 12l7 4", BLAU) + setze(FLAMME, 32, 13, 0.62)


def haus(farbe=WEISS, breite=3):
    """30 breit, 28 hoch."""
    return linie("M1 14L15 2l14 12M5 11v16h20V11", farbe, breite)


def leiter(laenge, farbe=GELB):
    """Senkrechte Leiter, 9 breit."""
    sprossen = "".join(f"M0 {y}h9" for y in range(5, laenge - 1, 6))
    return linie(f"M0 0v{laenge}M9 0v{laenge}{sprossen}", farbe, 2.5)


def rohr():
    """Strahlrohr, Mündung nach rechts oben."""
    return linie("M0 12L9 5", WEISS, 5) + linie("M-1 5l5 8", WEISS, 3)


def pfeil(d, spitze, farbe=GRUEN):
    return linie(d + spitze, farbe, 4)


WELLEN = linie("M3 37c4-4 7-4 10.500 0s7 4 10.500 0 7-4 10.500 0 7 4 10.500 0", BLAU) \
    + linie("M3 45c4-4 7-4 10.500 0s7 4 10.500 0 7-4 10.500 0 7 4 10.500 0", BLAU)
HAKEN = linie("M0 6l5 5L15 0", GRUEN, 4)

ICONS = {
    # Auswahl
    "auswahl-kraefte": setze(person(), 6, 5, 1.5),
    "auswahl-fahrzeuge": setze(fahrzeug(), 3, 12, 1.5),

    # Mauszeiger: was der Rechtsklick auslöst
    "maus-gehen": setze(person(), 0, 10, 1.25) + pfeil("M30 26h14", "M37 18l8 8-8 8"),
    "maus-fahren": setze(fahrzeug(), 3, 4, 1.4) + pfeil("M7 38h32", "M32 31l8 7-8 7"),
    "maus-einsteigen": flaeche("M27 6h20v34H27z") + flaeche("M31 11h12v10H31z", DUNKEL) + setze(person(GELB), -2, 3, 0.95) + pfeil("M4 37h17", "M15 30l7 7-7 7"),
    "maus-hydrant": flaeche("M14 16a10 10 0 0 1 20 0v24H14z M8 22h32v9H8z M10 40h28v6H10z", ROT) + flaeche("M21 2h6v6h-6z", ROT) + kreis(24, 26.500, 4.5),
    "maus-menue": linie("M18 11h25M18 24h25M18 37h25", WEISS, 5) + kreis(7, 11, 4, FEUER) + kreis(7, 24, 4, GELB) + kreis(7, 37, 4, BLAU),
    "maus-nicht-moeglich": ring(24, 24, 18, ROT, 6) + linie("M12 12l24 24", ROT, 6),

    # Brand
    "loeschangriff": setze(FLAMME, 22, 1, 1.05) + setze(rohr(), 5, 31)
        + linie("M18 32L27 25M19 36l11-4M20 40h13", BLAU),
    "schnellangriff": setze(rohr(), 5, 31) + linie("M18 32l10-8M20 37l14-5M20 42h15", BLAU) + setze(BLITZ, 23, 0, 0.95),
    "innenangriff": setze(haus(), 13, 5, 1.12) + setze(FLAMME, 25, 20, 0.7) + pfeil("M2 33h17", "M13 26l7 7-7 7", BLAU),
    "aussenangriff": setze(haus(), 16, 1, 1.05) + setze(FLAMME, 23, 11, 0.7) + setze(rohr(), 3, 34, 0.9)
        + linie("M15 34l7-6M17 39l9-5M18 44l14-6", BLAU),
    "feuer-loeschen": setze(FLAMME, 1, 2, 1.35) + setze(TROPFEN, 24, 21, 1.05),
    "tor-oeffnen": linie("M3 45V7h31v38") + flaeche("M7 12h23v33H7z", GRAU) + linie("M7 20h23M7 28h23M7 36h23", DUNKEL, 2)
        + linie("M12 45V24h13", FEUER, 3) + kreis(33, 27, 8.5) + kreis(33, 27, 3, DUNKEL) + linie("M35 27h10M45 21v12", GELB, 5)
        + linie("M24 18l-5-6M27 15l-2-8M21 22l-7-2", GELB, 2.5),
    "riegelstellung": setze(FLAMME, 0, 15, 0.95) + setze(haus(), 28, 19, 0.65)
        + linie("M24 45V8M24 8c-4-5-8-4-9-1M24 8c4-5 8-4 9-1M24 16c-3-3-5-3-6-1M24 16c3-3 5-3 6-1", BLAU),
    "sicherheitstrupp": setze(person(), 0, 12, 1.05) + setze(person(), 19, 12, 1.05)
        + flaeche("M35 1l11 4v8c0 7-5 11-11 13-6-2-11-6-11-13V5z", DUNKEL)
        + flaeche("M35 3.500l9 3v7c0 5-4 9-9 11-5-2-9-6-9-11v-7z", GRUEN) + linie("M31 13l3 4 6-7", DUNKEL, 3),
    "luefter": ring(24, 20, 17) + "".join(setze(flaeche("M0 0c-7-3-8-11-2-14 6 1 6 9 2 14z", BLAU), 24, 20, 1, w) for w in (0, 120, 240))
        + kreis(24, 20, 3) + linie("M15 36l-4 9M33 36l4 9M8 45h32"),
    "glutnester": flaeche("M3 44l5-10 8-4 7 4 8-3 8 5 6 8z", GRAU) + "".join(kreis(x, y, 2.8, FEUER) for x, y in ((12, 38), (22, 40), (33, 38)))
        + setze(TROPFEN, 12, 2, 1.0),
    "trupp-in-not": setze(person(FEUER), 2, 13, 1.35) + linie("M39 5v17", ROT, 6) + kreis(39, 32, 3.6, ROT),
    "brandschutz": flaeche("M14 19a9 9 0 0 1 18 0v26H14z", ROT) + linie("M23 10V5M17 5h12M29 7c8 0 11 4 11 13")
        + flaeche("M37 20h6l3 8H34z") + flaeche("M18 26h10v10H18z"),

    # Menschen retten
    "person-retten": linie("M20 45V4h24v41") + setze(person(GELB), 21, 14, 0.95) + pfeil("M18 26H3", "M10 18l-8 8 8 8"),
    "steckleiter-retten": setze(leiter(44), 7, 2) + setze(person(), 21, 3, 0.95) + pfeil("M32 31v12", "M25 37l7 7 7-7"),
    "sprungpolster": setze(person(), 13, 0, 0.9) + linie("M8 9v12M40 9v12", GRAU) + flaeche("M4 33c8 6 32 6 40 0v13H4z", FEUER)
        + linie("M4 40h40", DUNKEL, 2),
    "drehleiter-loeschen": leiterangriff(),
    "drehleiter-loeschen-beenden": leiterangriff() + linie("M33 33l12 12M45 33L33 45", ROT, 5),
    "drehleiter-retten": setze(leiter(34), 14, 11, 0.95, 22) + linie("M21 8v13h22V8M21 15h22") + setze(person(GELB), 24.500, 1, 0.6)
        + pfeil("M36 28v14", "M29 36l7 7 7-7"),
    "befreien": linie("M24 45v-9M17 45h14", WEISS, 4) + flaeche("M18 27h12v11H18z") + linie("M20 27L8 17l4-13M28 27l12-10-4-13", GELB, 5)
        + linie("M18 11h-1M31 11h-1", WEISS, 3),
    "sofortrettung": setze(person(ROT), 0, 8, 1.45) + setze(BLITZ, 24, 0, 1.0) + pfeil("M31 36h13", "M38 29l7 7-7 7"),

    # Erkunden und führen
    "erkunden": ring(20, 20, 15, WEISS, 4) + linie("M31 31l13 13", WEISS, 6) + setze(FLAMME, 11.5, 10, 0.72),
    "fuehren": flaeche("M4 18h10L34 6v32L14 27H4z") + linie("M12 28l3 14h6l-3-13") + linie("M40 15c3 4 3 10 0 14", GELB, 4),
    "absperren": flaeche("M2 13h44v12H2z") + flaeche("M8 13h8l-6 12H2z M24 13h8l-6 12h-8z M40 13h6v3l-4 9h-8z", ROT)
        + linie("M9 27v18M39 27v18M4 45h10M34 45h10"),

    # Rettungsdienst
    "sichten": linie("M9 7h30v38H9z") + flaeche("M17 3h14v8H17z") + kreis(17, 19, 3.4, ROT) + kreis(17, 28, 3.4, GELB) + kreis(17, 37, 3.4, GRUEN)
        + linie("M25 19h8M25 28h8M25 37h8"),
    "versorgen": linie("M17 13V6h14v7") + flaeche("M4 13h40v31H4z") + flaeche("M20 18h8v6.500h6.500v8H28V39h-8v-6.500h-6.500v-8H20z", "#1f9d55"),
    "in-rettungswagen": kreis(9, 22, 4.5, GELB) + linie("M16 25h14", GELB, 7) + linie("M3 32h32M9 32l12 11M29 32L17 43")
        + pfeil("M26 10h18", "M37 3l7 7-7 7"),

    # Fahrzeuge
    "zum-einsatzort": setze(fahrzeug(), 1, 25, 1.25) + flaeche("M36 1a9 9 0 0 1 9 9c0 6-9 15-9 15s-9-9-9-15a9 9 0 0 1 9-9z", ROT) + kreis(36, 10, 3.5),
    "nah-heranfahren": setze(haus(), 25, 16, 0.75) + setze(fahrzeug(), 0, 25, 0.9) + pfeil("M4 12h15", "M13 5l7 7-7 7"),
    "zur-wache": linie("M4 20L24 6l20 14v25H4z") + linie("M13 45V27h22v18", ROT) + linie("M13 33h22M13 39h22", ROT, 2.5)
        + linie("M24 14v4", GELB, 4),
    "absitzen": flaeche("M1 6h20v34H1z") + flaeche("M5 11h12v10H5z", DUNKEL) + setze(person(GELB), 22, 4, 0.95) + pfeil("M34 31v11", "M27 36l7 7 7-7"),
    "drehleiter": setze(fahrzeug(), 2, 26, 1.2) + setze(leiter(32), 37, 3, 0.85, 55),
    "wasserwerfer": setze(fahrzeug(), 1, 26, 1.2) + linie("M11 25v-6l11-6", WEISS, 5) + linie("M27 10c8-4 14-2 18 6M28 14c6-2 10 0 13 7M27 5c8-4 15-3 19 1", BLAU),
    "pendelverkehr": setze(fahrzeug(), 7, 14, 1.2) + setze(TROPFEN, 12.5, 14.5, 0.6)
        + linie("M4 14C9 2 34 0 42 9M43 2v8h-8M44 39c-6 9-29 9-37 1M6 47v-8h8", GRUEN),
    "abbrechen": linie("M11 11l26 26M37 11L11 37", ROT, 7),

    # Technische Hilfe
    "arbeit-anlage": flaeche("M20 5a13 13 0 0 1 13 13v11l4 6H3l4-6V18A13 13 0 0 1 20 5z") + kreis(20, 39, 4) + setze(HAKEN, 30, 5),
    "arbeit-rauchmelder": flaeche("M5 14h38v6l-6 9H11l-6-9z") + kreis(24, 22, 3, ROT) + linie("M16 36c3 3 3 6 0 9M32 36c3 3 3 6 0 9", GRAU)
        + linie("M7 43L41 5", DUNKEL, 8) + linie("M7 43L41 5", ROT, 4),
    "arbeit-tuer": linie("M10 45V4h26v41M3 45h42") + flaeche("M12 5l16 7v35l-16-3z", GELB) + kreis(24, 28, 2.4, DUNKEL),
    "arbeit-oel-streuen": flaeche("M4 38c0-6 9-5 13-8s12 0 16 1 11 2 11 8-10 6-19 6S4 45 4 38z", GRAU) + flaeche("M7 4l16-2 5 15-12 5z", GELB)
        + "".join(kreis(x, y, 2, WEISS) for x, y in ((30, 17), (34, 23), (27, 24), (37, 29), (30, 31), (21, 28))),
    "arbeit-kehren": linie("M39 3L22 25", GELB, 4) + flaeche("M15 21l13 10-6 13-19-3z") + linie("M12 32l-4 8M18 34l-3 8", DUNKEL, 2)
        + "".join(kreis(x, y, 2, GRAU) for x, y in ((31, 43), (37, 40), (42, 44))),
    "arbeit-baum": flaeche("M1 29h20v14H1z", "#b98352") + flaeche("M27 29h20v14H27z", "#b98352") + linie("M7 36h8M33 36h8", DUNKEL, 2)
        + flaeche("M5 5h14v13H5z", FEUER) + flaeche("M19 9h24l3 3-3 4H19z") + linie("M24 21v3M24 28v3M24 35v3M24 42v3", GELB, 2.5),
    "arbeit-strasse": flaeche("M15 4h18l13 41H2z", GRAU) + linie("M24 8v6M24 20v8M24 35v8", WEISS, 3.500)
        + kreis(37, 12, 10.5, DUNKEL) + setze(HAKEN, 29.5, 7),
    "arbeit-gas": linie("M3 36h42", WEISS, 9) + flaeche("M17 27h14v17H17z", GELB) + linie("M24 27V13M12 11h24", ROT, 5),
    "arbeit-messen": flaeche("M11 3h26v42H11z") + flaeche("M15 8h18v13H15z", DUNKEL) + linie("M19 17l4-5 3 3 4-4", GRUEN, 2.5)
        + kreis(18, 29, 2.6, ROT) + kreis(24, 29, 2.6, GELB) + kreis(30, 29, 2.6, GRUEN) + linie("M18 38h12", DUNKEL, 3),
    "arbeit-pumpen": WELLEN + flaeche("M7 16h18v14H7z", ROT) + linie("M16 16V7h22v14") + setze(TROPFEN, 32, 20, 0.5),
    "arbeit-aufzug": linie("M7 4h34v41H7zM24 4v41") + setze(person(GELB), 9, 19, 0.6) + pfeil("M32.500 36V14", "M28 19l4.500-5 4.500 5"),
    "arbeit-schornstein": flaeche("M11 21h26v24H11z", "#c9674f") + linie("M11 29h26M11 37h26M20 21v8M28 29v8M20 37v8", DUNKEL, 2)
        + linie("M24 1v11", WEISS, 3) + linie("M13 14h22M15 9l18 9M33 9l-18 9", GELB, 2.5),
    "arbeit-dachteil": linie("M3 31L24 12l21 19", "#d9785c", 6) + linie("M10 34v11h28V34") + flaeche("M28 1l13 6-4 9-13-6z", GELB)
        + linie("M35 13l8 25", GRUEN, 2.5),
    "arbeit-tier": flaeche("M8 5l8 7h16l8-7v21c0 10-7 17-16 17S8 36 8 26z", FEUER) + kreis(17.5, 24, 2.8, DUNKEL) + kreis(30.5, 24, 2.8, DUNKEL)
        + flaeche("M21 30h6l-3 4z", DUNKEL) + linie("M2 27l8 2M2 35l8-2M46 27l-8 2M46 35l-8-2", WEISS, 2),
    "arbeit-fahrzeug": flaeche("M3 21l6-1 6-10h16l7 10 7 2v12H3z") + flaeche("M17 13h12l4 7H13z", DUNKEL) + kreis(13, 34, 6, DUNKEL) + kreis(35, 34, 6, DUNKEL)
        + kreis(13, 34, 4) + kreis(35, 34, 4) + flaeche("M19 43l8-10v10z M48 43h-7l7-9z", GELB),
    "arbeit-leck": flaeche("M8 5h28v40H8z", BLAU) + linie("M8 14h28M8 36h28", DUNKEL, 2.5) + setze(linie("M-8 0h16M0-8v16", WEISS, 6), 28, 25)
        + setze(TROPFEN, 36, 30, 0.5),
    "arbeit-gefahrstoff": flaeche("M24 1l23 23-23 23L1 24z", FEUER) + flaeche("M24 6l18 18-18 18L6 24z", DUNKEL)
        + linie("M24 14v12", FEUER, 5) + kreis(24, 33, 3, FEUER),
    "arbeit-akku": flaeche("M4 14h36v24H4zM40 21h5v10h-5z", GRAU) + flaeche("M8 18h13v16H8z", FEUER) + setze(TROPFEN, 25, 14, 0.75),
    "arbeit-stuetzen": flaeche("M29 3h15v42H29z", "#c9674f") + linie("M29 15h15M29 28h15M36 3v12M40 15v13M35 28v17", DUNKEL, 2) + linie("M4 44L27 10M12 44L27 26M2 45h26", GELB, 4),
    "arbeit-kind": linie("M4 45V8h40v37M4 20h40M4 33h40M17 8v37M31 8v37", BLAU, 3.5) + setze(person(GELB), 14, 14, 0.62),
    "arbeit-ast": linie("M8 46V2", "#b98352", 7) + linie("M9 14l17 6 16-4M26 20l9 10", "#b98352", 5) + kreis(41, 13, 6, GRUEN) + kreis(37, 31, 6, GRUEN)
        + linie("M15 7l8 21", ROT, 3.5),
    "arbeit-gully": flaeche("M6 22h36v22H6z", GRAU) + linie("M13 26v14M20 26v14M28 26v14M35 26v14", DUNKEL, 3) + pfeil("M24 2v15", "M17 11l7 7 7-7"),
    "arbeit-gasleitung": linie("M1 33h46", GELB, 9) + flaeche("M17 24h14v18H17z", GRAU) + linie("M24 24V9M14 8h20", ROT, 5),
    "arbeit-erden": linie("M2 8h44", GRAU, 4) + linie("M14 8v25M6 34h16M9 39.500h10M12 45h4", GRUEN, 3.5) + flaeche("M34 12L24 29h8l-4 16 15-21h-9l5-12z", GELB),
    "arbeit-suchen": setze(person(GELB), 1, 14, 0.85) + ring(32, 20, 11, WEISS, 5) + linie("M39 29l7 11", WEISS, 6),
    "arbeit-boot": WELLEN + flaeche("M3 19h42l-7 13H10z", ROT) + linie("M7 23h34", WEISS, 2.5) + flaeche("M39 9h6v10h-6z", GRAU) + setze(person(GELB), 14, 0, 0.55),
    "arbeit-taucher": WELLEN + flaeche("M6 9h30v14c0 5-9 6-11 0h-8c-2 6-11 5-11 0z", BLAU) + linie("M42 4v20c0 6-6 7-11 7", GELB, 4),
    "arbeit-winde": flaeche("M2 27l5-1 5-7h13l6 7 5 1v9H2z") + kreis(10, 37, 5, DUNKEL) + kreis(28, 37, 5, DUNKEL) + linie("M36 30L46 12", GELB, 3) + pfeil("M30 13L43 3", "M34 3h9v8"),
    "arbeit-wasserrettung": WELLEN + setze(person(GELB), 3, 11, 0.95) + ring(35, 18, 8, ROT, 5) + linie("M35 7.500v5M35 23.500v5M24.500 18h5M40.500 18h5", WEISS, 5),
}


def main():
    ZIEL.mkdir(parents=True, exist_ok=True)
    for name, inhalt in ICONS.items():
        (ZIEL / f"{name}.svg").write_text(
            f'<svg xmlns="http://www.w3.org/2000/svg" width="48" height="48" viewBox="0 0 48 48">{inhalt}</svg>\n', encoding="utf-8")
    print(f"{len(ICONS)} Icons nach {ZIEL}")


if __name__ == "__main__":
    main()
