"""Тема «Тринадцатого часа»: три петли (меню, кабинет, Лондон). Собственная композиция, синтез кодом, без чужих записей.

Запуск:  python tools/music/make_music.py <папка для .wav>
Затем:   ffmpeg -i theme_menu.wav -c:a libvorbis -q:a 4 theme_menu.ogg
"""
import sys
import wave

import numpy as np

RATE = 44100
BEAT = 1.0          # 60 ударов в минуту: доля = секунда
BARS = 16           # по 4 доли: петля 64 с
LENGTH = int(RATE * BEAT * 4 * BARS)


def hz(note):
    """'D4', 'Bb2', 'C#5' -> частота."""
    name, octave = note[:-1], int(note[-1])
    step = {"C": 0, "C#": 1, "D": 2, "Eb": 3, "E": 4, "F": 5, "F#": 6, "G": 7, "Ab": 8, "A": 9, "Bb": 10, "B": 11}[name]
    return 440.0 * 2 ** ((step + (octave - 4) * 12 - 9) / 12)


def add(mix, at, sound, pan=0.0):
    """Положить звук с доли at; хвост за концом петли переносится в начало, поэтому стыка не слышно."""
    index = (int(at * BEAT * RATE) + np.arange(len(sound))) % LENGTH
    np.add.at(mix[0], index, sound * (1 - pan) * 0.5)
    np.add.at(mix[1], index, sound * (1 + pan) * 0.5)


def piano(note, volume, seconds=5.0):
    t = np.arange(int(seconds * RATE)) / RATE
    f = hz(note)
    out = np.zeros_like(t)
    for k, level in enumerate([1.0, 0.45, 0.22, 0.11, 0.06, 0.03], start=1):
        stretched = f * k * np.sqrt(1 + 0.0004 * k * k)
        out += level * np.sin(2 * np.pi * stretched * t) * np.exp(-t * (0.75 + 0.55 * k))
        out += level * 0.4 * np.sin(2 * np.pi * stretched * 1.0015 * t) * np.exp(-t * (0.5 + 0.4 * k))
    hammer = np.random.default_rng(int(f)).normal(0, 1, len(t)) * np.exp(-t * 160) * 0.12
    out = (out + np.convolve(hammer, np.ones(12) / 12, "same")) * np.minimum(1, t / 0.006)
    out *= np.minimum(1, (seconds - t) / 0.6)
    return out * volume


def strings(note, volume, seconds):
    t = np.arange(int(seconds * RATE)) / RATE
    f = hz(note)
    out = np.zeros_like(t)
    for detune, phase in ((0.996, 0.3), (1.0, 1.7), (1.0045, 4.1)):
        vibrato = 0.0035 * np.sin(2 * np.pi * 4.6 * t + phase) * np.minimum(1, t / 2.0)
        angle = 2 * np.pi * np.cumsum(f * detune * (1 + vibrato)) / RATE
        for k in range(1, 8):
            out += np.sin(k * angle + phase * k) / k ** 1.9
    swell = np.minimum(1, t / 1.8) * np.minimum(1, (seconds - t) / 2.2)
    return out * swell ** 1.5 * volume / 3


def chime(note, volume, seconds=6.0):
    t = np.arange(int(seconds * RATE)) / RATE
    f = hz(note)
    out = sum(level * np.sin(2 * np.pi * f * ratio * t) * np.exp(-t * decay)
              for ratio, level, decay in ((1.0, 1.0, 0.9), (2.76, 0.5, 1.6), (5.4, 0.22, 2.8), (8.9, 0.1, 4.5)))
    return out * np.minimum(1, t / 0.004) * np.minimum(1, (seconds - t) / 0.5) * volume


def room(mix):
    """Простая гулкая комната: несколько задержек с затуханием, тоже по кругу."""
    wet = np.zeros_like(mix)
    for side in (0, 1):
        for delay, gain in ((0.113, 0.30), (0.197, 0.24), (0.311, 0.19), (0.467, 0.14), (0.689, 0.10), (1.013, 0.07), (1.499, 0.045)):
            wet[side] += np.roll(mix[1 - side], int((delay + side * 0.013) * RATE)) * gain
    soft = np.fft.irfft(np.fft.rfft(wet) / (1 + (np.fft.rfftfreq(LENGTH, 1 / RATE) / 2600.0) ** 2), LENGTH)
    return mix + soft


# Незавершённый мотив: поднимается к квинте и зависает на второй ступени, в тонику не возвращается.
MOTIF = [(0.0, "D5", 1.0), (1.0, "F5", 0.8), (2.0, "A5", 0.9), (3.5, "E5", 0.75)]
CHORDS = [("D2", "A2", "F3"), ("Bb1", "F2", "D3"), ("G1", "D2", "Bb2"), ("A1", "E2", "D3")]  # последний без разрешения


def motif(mix, beat, volume, shift=0, notes=4, pan=0.12):
    for at, note, force in MOTIF[:notes]:
        name, octave = note[:-1], int(note[-1])
        add(mix, beat + at, piano(f"{name}{octave + shift}", volume * force), pan)


def pad(mix, volume, upper=False):
    for i in range(BARS // 4 * 2):
        chord = CHORDS[i % 4]
        for j, note in enumerate(chord):
            add(mix, i * 8, strings(note, volume * (1.0, 0.7, 0.5)[j], 9.6), (-0.3, 0.1, 0.35)[j])
        if upper and i % 2 == 1:
            add(mix, i * 8 + 2, strings("A4" if i % 4 == 1 else "Bb4", volume * 0.16, 6.0), 0.4)


def theme_menu():
    mix = np.zeros((2, LENGTH))
    pad(mix, 0.17, upper=True)
    for bar in (0, 4, 8, 12):
        motif(mix, bar * 4 + 2, 0.22)
    for at, note in ((10, "A4"), (14, "F4"), (26, "D4"), (30, "E4"), (42, "A4"), (45, "G4"), (58, "C#5"), (61, "E4")):
        add(mix, at, piano(note, 0.12), -0.2)
    for i in range(8):
        add(mix, i * 8, piano(CHORDS[i % 4][0].replace("1", "2"), 0.13, 7.0), -0.1)
    for at, note in ((21, "A6"), (53, "E6")):
        add(mix, at, chime(note, 0.025), 0.6)
    return room(mix)


def theme_office():
    mix = np.zeros((2, LENGTH))
    pad(mix, 0.055)
    motif(mix, 4, 0.15, shift=-1, notes=3)
    motif(mix, 24, 0.11, shift=-1, notes=2, pan=-0.2)
    motif(mix, 40, 0.14, shift=-1)
    for at, note in ((14, "A3"), (33, "F3"), (55, "E3")):
        add(mix, at, piano(note, 0.1, 7.0), -0.15)
    add(mix, 50, chime("D6", 0.012), -0.5)
    return room(mix)


def theme_london():
    mix = np.zeros((2, LENGTH))
    pad(mix, 0.13, upper=True)
    motif(mix, 18, 0.1, shift=-1, notes=3, pan=-0.3)
    motif(mix, 46, 0.12, notes=4, pan=0.3)
    for at, note in ((7, "A2"), (37, "D3")):
        add(mix, at, piano(note, 0.11, 7.0))
    for at, note, side in ((11, "F6", 0.7), (31, "A5", -0.6), (60, "E6", 0.5)):
        add(mix, at, chime(note, 0.018), side)
    return room(mix)


if __name__ == "__main__":
    for name, make in (("theme_menu", theme_menu), ("theme_office", theme_office), ("theme_london", theme_london)):
        mix = make()
        peak = np.abs(mix).max()
        assert np.isfinite(peak) and peak > 0
        mix *= 0.6 / peak
        seam = np.abs(mix[:, 0] - mix[:, -1]).max()
        assert seam < 0.02, f"{name}: щелчок на стыке петли {seam}"
        with wave.open(f"{sys.argv[1]}/{name}.wav", "wb") as out:
            out.setnchannels(2)
            out.setsampwidth(2)
            out.setframerate(RATE)
            out.writeframes((mix.T * 32767).astype("<i2").tobytes())
        print(name, f"peak 0.6, rms {np.sqrt((mix ** 2).mean()):.3f}, seam {seam:.4f}")
