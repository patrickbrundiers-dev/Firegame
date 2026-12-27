"""Erzeugt alle Geräusche des Spiels rein rechnerisch, ohne fremde Aufnahmen.

Aufruf: python3 klang.py Zielordner
Braucht numpy und ffmpeg mit libvorbis.
"""
import subprocess
import sys
from pathlib import Path

import numpy as np

RATE = 44100
zufall = np.random.default_rng(112)


def zeit(sekunden):
    return np.arange(int(sekunden * RATE)) / RATE


def rauschen(sekunden, tief, hoch, neigung=0.0):
    """Rauschen in einem Frequenzband. Es schließt nahtlos an sich selbst an, weil es im Spektrum entsteht."""
    n = int(sekunden * RATE)
    f = np.fft.rfftfreq(n, 1 / RATE)
    spektrum = zufall.normal(size=f.size) + 1j * zufall.normal(size=f.size)
    kante = 1 / (1 + (tief / np.maximum(f, 1)) ** 4) / (1 + (f / hoch) ** 4)
    spektrum *= kante * np.maximum(f, 20) ** neigung
    spektrum[0] = 0
    ton = np.fft.irfft(spektrum, n)
    return ton / np.abs(ton).max()


def huelle(t, anstieg, abfall):
    return np.minimum(t / anstieg, 1) * np.exp(-t / abfall)


def ring(ziel, stelle, klang):
    """Legt einen kurzen Klang in eine Schleife, am Ende läuft er vorn weiter."""
    plaetze = (stelle + np.arange(klang.size)) % ziel.size
    np.add.at(ziel, plaetze, klang)


def langsam(sekunden, hoch):
    """Langsame Schwankung zwischen 0 und 1, ebenfalls ohne Naht."""
    welle = rauschen(sekunden, 0.01, hoch)
    return (welle - welle.min()) / (welle.max() - welle.min())


def motor():
    # Vierzylinder-Diesel: Zündimpulse mit leicht ungleicher Stärke, dazu mechanisches Rauschen.
    dauer, zuendungen = 2.0, 56
    ton = np.zeros(int(dauer * RATE))
    t = zeit(0.09)
    for i in range(zuendungen):
        staerke = (1, 0.82, 0.93, 0.78)[i % 4] * (1 + 0.05 * zufall.normal())
        impuls = np.sin(2 * np.pi * 62 * t) * np.exp(-t / 0.022) + 0.45 * np.sin(2 * np.pi * 138 * t) * np.exp(-t / 0.012)
        klopfen = 0.10 * zufall.normal(size=t.size) * np.exp(-t / 0.004)
        ring(ton, int(i * ton.size / zuendungen), staerke * (impuls + klopfen))
    return ton + 0.10 * rauschen(dauer, 180, 1400, -0.4)


def martinhorn():
    # Zwei Töne im Quartabstand, wie sie die Norm für Einsatzfahrzeuge beschreibt.
    folge = [(435, 0.72), (580, 0.72)] * 2
    teile = []
    for grundton, dauer in folge:
        t = zeit(dauer)
        phase = 2 * np.pi * grundton * (t + 0.0006 * np.sin(2 * np.pi * 6 * t) / 6)
        klang = sum(np.sin(k * phase + k) * a for k, a in enumerate((1, 0.75, 0.55, 0.42, 0.28, 0.18, 0.10), 1))
        rand = np.minimum(np.minimum(t / 0.02, (dauer - t) / 0.03), 1).clip(0, 1)
        teile.append(klang * rand)
    ton = np.concatenate(teile)
    return ton + 0.05 * rauschen(ton.size / RATE, 800, 5000)


def feuer():
    dauer = 11.0
    ton = 0.55 * rauschen(dauer, 45, 260, -0.5) * (0.45 + 0.55 * langsam(dauer, 3))
    ton += 0.10 * rauschen(dauer, 500, 3500) * (0.3 + 0.7 * langsam(dauer, 5))
    for _ in range(260):
        laenge = zufall.uniform(0.002, 0.018)
        t = zeit(laenge * 6)
        knacken = zufall.normal(size=t.size) * np.exp(-t / laenge)
        ring(ton, zufall.integers(ton.size), knacken * zufall.pareto(2.6) * 0.09)
    return np.tanh(ton * 1.4)


def wasser():
    dauer = 5.0
    ton = rauschen(dauer, 350, 5200, -0.25) * (0.8 + 0.2 * langsam(dauer, 9))
    return ton + 0.5 * rauschen(dauer, 90, 420, -0.3) * (0.7 + 0.3 * langsam(dauer, 6))


def rettungsgeraet():
    # Aggregat mit fester Drehzahl, ganze Schwingungen in der Schleife.
    t = zeit(2.0)
    ton = sum(np.sin(2 * np.pi * 95 * k * t + k * k) / k ** 0.8 for k in range(1, 12))
    ton *= 1 + 0.25 * np.sin(2 * np.pi * 23.5 * t)
    return ton + 1.2 * rauschen(2.0, 300, 2600)


def tor():
    t = zeit(2.0)
    ton = np.sin(2 * np.pi * 100 * t) + 0.5 * np.sin(2 * np.pi * 200 * t) + 0.25 * np.sin(2 * np.pi * 417 * t)
    ton += 0.5 * rauschen(2.0, 200, 1800)
    for i in range(10):
        s = zeit(0.06)
        ring(ton, int(i * ton.size / 10), 1.3 * np.sin(2 * np.pi * 310 * s) * np.exp(-s / 0.012))
    return ton


def stadt():
    dauer = 24.0
    ton = 0.30 * rauschen(dauer, 60, 380, -0.6) * (0.5 + 0.5 * langsam(dauer, 0.25))
    ton += 0.05 * rauschen(dauer, 700, 3200, -0.4) * langsam(dauer, 0.4)
    for _ in range(11):
        beginn = zufall.integers(ton.size)
        hoehe, laut = zufall.uniform(2600, 4300), zufall.uniform(0.012, 0.035)
        for i in range(zufall.integers(2, 6)):
            t = zeit(zufall.uniform(0.07, 0.13))
            weite = zufall.uniform(-900, 900)
            ruf = np.sin(2 * np.pi * (hoehe * t + weite * t * t / (2 * t[-1]))) * np.sin(np.pi * t / t[-1]) ** 2
            ring(ton, beginn + int(i * 0.17 * RATE), ruf * laut)
    return ton


def glocke(toene, abstand, abfall, dauer, obertoene=(1, 0.35, 0.12)):
    t = zeit(dauer)
    ton = np.zeros(t.size)
    for i, f in enumerate(toene):
        s = t - i * abstand
        an = s >= 0
        klang = sum(a * np.sin(2 * np.pi * f * k * s) * np.exp(-s * k / abfall) for k, a in enumerate(obertoene, 1))
        ton[an] += (klang * np.minimum(np.maximum(s, 0) / 0.006, 1))[an]
    return ton * np.minimum((dauer - t) / 0.05, 1)


def funk():
    # Kurzes Rauschen der Sprechtaste mit Quittungston.
    t = zeit(0.26)
    an = (np.minimum(t / 0.004, 1) * np.minimum((0.26 - t) / 0.03, 1)).clip(0, 1)
    ton = 0.35 * rauschen(0.26, 600, 2800) * np.exp(-t / 0.07)
    return (ton + 0.5 * np.sin(2 * np.pi * 1240 * t) * ((t > 0.06) & (t < 0.17))) * an


def tuer():
    t = zeit(0.4)
    schlag = np.sin(2 * np.pi * 88 * t) * np.exp(-t / 0.05) + 0.5 * zufall.normal(size=t.size) * np.exp(-t / 0.012)
    schloss = 0.35 * zufall.normal(size=t.size) * np.where(t > 0.05, np.exp(-np.maximum(t - 0.05, 0) / 0.006), 0)
    return schlag + schloss


def klick():
    t = zeit(0.05)
    return np.sin(2 * np.pi * 950 * t) * np.exp(-t / 0.007) * np.minimum(t / 0.001, 1)


def notruf():
    # Telefon der Leitstelle: zweimal kurz klingeln.
    t = zeit(1.5)
    an = ((t < 0.42) | ((t > 0.62) & (t < 1.04))) * np.minimum(1, 8 * np.exp(-((t % 0.62) / 0.3)))
    ton = np.sin(2 * np.pi * 940 * t) * (np.sin(2 * np.pi * 22 * t) > 0) + 0.8 * np.sin(2 * np.pi * 1180 * t) * (np.sin(2 * np.pi * 22 * t) <= 0)
    return np.convolve(ton * an, np.ones(24) / 24, "same")


KLAENGE = {
    # Name: (Klang, Spitzenpegel)
    "motor": (motor, 0.80),
    "martinhorn": (martinhorn, 0.60),
    "feuer": (feuer, 0.80),
    "wasser": (wasser, 0.70),
    "rettungsgeraet": (rettungsgeraet, 0.60),
    "tor": (tor, 0.50),
    "stadt": (stadt, 0.60),
    "tuer": (tuer, 0.70),
    "klick": (klick, 0.35),
    "funk": (funk, 0.40),
    "alarm": (lambda: glocke((523.3, 659.3, 784.0, 659.3, 784.0), 0.42, 0.7, 3.4), 0.70),
    "notruf": (notruf, 0.45),
    "warnung": (lambda: glocke((880, 660), 0.16, 0.18, 0.75, (1, 0.6, 0.4)), 0.50),
    "abgelehnt": (lambda: glocke((220, 185), 0.11, 0.09, 0.4, (1, 0.5, 0.35)), 0.50),
    "erfolg": (lambda: glocke((523.3, 659.3, 784.0, 1046.5), 0.13, 0.5, 1.8), 0.50),
    "verlust": (lambda: glocke((392, 329.6, 261.6), 0.32, 0.6, 2.2), 0.50),
}


def main():
    ziel = Path(sys.argv[1])
    ziel.mkdir(parents=True, exist_ok=True)
    for name, (klang, pegel) in KLAENGE.items():
        ton = klang()
        ton = ton / np.abs(ton).max() * pegel
        daten = (ton * 32767).astype("<i2").tobytes()
        subprocess.run(
            ["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", str(RATE), "-ac", "1", "-i", "-",
             "-c:a", "libvorbis", "-q:a", "4", str(ziel / f"{name}.ogg")],
            input=daten, check=True)
        lautheit = 20 * np.log10(np.sqrt(np.mean(ton ** 2)))
        sprung = abs(ton[0] - ton[-1])
        print(f"{name:15} {ton.size / RATE:5.2f} s  {lautheit:6.1f} dB  Naht {sprung:.3f}")


if __name__ == "__main__":
    main()
