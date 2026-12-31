"""Composes the music and makes every sound of the game from scratch.
Run:  python Art/make_sounds.py      (needs numpy, scipy and ffmpeg)
Nothing is recorded or borrowed: it is all calculated here."""
import os, subprocess, sys, wave
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Game', 'Assets', 'Resources', 'Sound')
rng = np.random.default_rng(7)

def secs(d): return np.arange(int(d * SR)) / SR
def hz(m): return 440 * 2 ** ((m - 69) / 12)
def noise(n): return rng.uniform(-1, 1, n)
def filt(x, kind, f, order=2): return sosfilt(butter(order, np.array(f) / (SR / 2), kind, output='sos'), x)
def low(x, f, o=2): return filt(x, 'low', f, o)
def high(x, f, o=2): return filt(x, 'high', f, o)
def band(x, a, b, o=2): return filt(x, 'band', [a, b], o)
def fade(x, a=0.003, r=0.01):
    n, m = max(1, int(a * SR)), max(1, int(r * SR)); x = x.copy(); x[:n] *= np.linspace(0, 1, n); x[-m:] *= np.linspace(1, 0, m); return x
def sweep(f0, f1, d, curve=1.0):
    t = np.linspace(0, 1, int(d * SR)) ** curve
    return np.cumsum(f0 * (f1 / f0) ** t) / SR * 2 * np.pi
def saw(ph, n=12): return sum(np.sin(k * ph) / k for k in range(1, n + 1)) * 0.6
def norm(x, peak=0.85): return x / (np.max(np.abs(x)) + 1e-9) * peak

# ---------------------------------------------------------------- instruments

def bass(m, d):
    t = secs(d + 0.12); f = hz(m)
    x = sum(np.sin(2 * np.pi * f * k * t) * np.exp(-t * (2.6 + 1.9 * k)) / k ** 1.1 for k in range(1, 9))
    x += np.sin(2 * np.pi * f * 0.5 * t) * 0.25 * np.exp(-t * 4) + low(noise(len(t)), 900) * np.exp(-t * 90) * 0.7
    return fade(x, 0.002, 0.1) * 0.5
def mallet(m, d=0.6):
    t = secs(d); f = hz(m)
    return fade(np.sin(2 * np.pi * f * t) * np.exp(-t * 7) + 0.35 * np.sin(2 * np.pi * f * 3.93 * t) * np.exp(-t * 18) + 0.12 * np.sin(2 * np.pi * f * 9.6 * t) * np.exp(-t * 45), 0.001) * 0.4
def pizz(m, d=0.4):
    t = secs(d); f = hz(m)
    x = sum(np.sin(2 * np.pi * f * k * (1 + 0.0015 * k) * t + k) * np.exp(-t * (7 + 3.2 * k)) / k for k in range(1, 12))
    return fade(x + low(noise(len(t)), 2500) * np.exp(-t * 160) * 0.35, 0.001) * 0.34
def reed(m, d):
    """A cheeky clarinet."""
    t = secs(d + 0.05); f = hz(m)
    vib = 1 + 0.005 * np.sin(2 * np.pi * 5.4 * t) * np.clip(t * 4 - 0.5, 0, 1)
    ph = np.cumsum(f * vib * (1 - 0.03 * np.exp(-t * 45))) / SR * 2 * np.pi
    x = np.sin(ph) + 0.42 * np.sin(3 * ph) + 0.2 * np.sin(5 * ph) + 0.09 * np.sin(7 * ph) + 0.1 * np.sin(2 * ph)
    env = np.minimum(t / 0.028, 1) * (0.72 + 0.28 * np.exp(-t * 5))
    return fade((x + band(noise(len(t)), 1500, 5000) * 0.05) * env, 0.005, 0.05) * 0.25
def strings(m, d, bright=1800):
    t = secs(d + 0.08); f = hz(m)
    x = sum(saw(2 * np.pi * f * dt * t + p, 14) for dt, p in ((1, 0), (1.004, 1), (0.996, 2)))
    return fade(low(x, bright) * np.minimum(t / 0.018, 1), 0.004, 0.08) * 0.16
def pad(m, d):
    t = secs(d + 0.6); f = hz(m)
    x = sum(saw(2 * np.pi * f * dt * t + p, 9) for dt, p in ((1, 0), (1.006, 1.3), (0.994, 2.1), (2.003, 0.4)))
    return low(x, 1500) * np.minimum(t / 0.35, 1) * np.clip((d + 0.6 - t) / 0.6, 0, 1) * 0.085
def bell(m, d=1.1):
    t = secs(d); f = hz(m)
    return fade(np.sin(2 * np.pi * f * t + 1.6 * np.exp(-t * 6) * np.sin(2 * np.pi * f * 3.01 * t)) * np.exp(-t * 4.2), 0.001) * 0.2
def kick(): t = secs(0.26); return fade(np.sin(sweep(135, 44, 0.26, 0.4)) * np.exp(-t * 13) + noise(len(t)) * np.exp(-t * 350) * 0.25, 0.001) * 0.85
def snare(): t = secs(0.2); return fade(band(noise(len(t)), 900, 7000) * np.exp(-t * 22) * 0.8 + np.sin(sweep(230, 165, 0.2)) * np.exp(-t * 26) * 0.5, 0.001) * 0.5
def snap(): t = secs(0.14); return fade(band(noise(len(t)), 1300, 3600) * (np.exp(-t * 60) + 0.5 * np.exp(-np.abs(t - 0.012) * 400)), 0.001) * 0.95
def hat(d=0.06): t = secs(d); return fade(high(noise(len(t)), 7000) * np.exp(-t * 60 * 0.06 / d), 0.001) * 0.2
def shaker(): t = secs(0.08); return fade(high(noise(len(t)), 5000) * np.sin(np.pi * t / 0.08) ** 2, 0.004) * 0.14

# ---------------------------------------------------------------- music: 32 bars, a swinging getaway in D minor

BPM, BARS = 138, 32
BEAT = 60 / BPM
LENGTH = int(round(BARS * 4 * BEAT * SR))

class Track:
    def __init__(s): s.x = np.zeros((LENGTH + SR * 4, 2))
    def add(s, bar, beat, sound, gain=1.0, pan=0.0):
        whole = np.floor(beat); part = beat - whole
        part = {0.5: 0.62, 0.25: 0.31, 0.75: 0.81}.get(round(part, 2), part)        # swing
        i = int((bar * 4 + whole + part) * BEAT * SR)
        s.x[i:i + len(sound), 0] += sound * gain * np.sqrt((1 - pan) / 2) * 1.414
        s.x[i:i + len(sound), 1] += sound * gain * np.sqrt((1 + pan) / 2) * 1.414
    def done(s, room=0.2, length=1.1):
        t = secs(length); dry = s.x; wet = np.zeros_like(dry)
        for c in (0, 1):
            tail = low(noise(len(t)), 5200) * np.exp(-t * 6.0 / length); tail[:int(0.012 * SR)] = 0
            wet[:, c] = fftconvolve(dry[:, c], tail / np.sqrt(np.sum(tail ** 2)))[:len(dry)]
        x = dry + wet * room
        x[:SR * 4] += x[LENGTH:]                # what rings on past the end belongs to the start: a seamless loop
        return x[:LENGTH]

# Chord of each bar: bass note, then the notes above it.
Dm, Gm, A7, Bb, F, C, E0 = (38, (62, 65, 69)), (43, (62, 67, 70)), (45, (61, 64, 67)), (46, (62, 65, 70)), (41, (60, 65, 69)), (36, (60, 64, 67)), (40, (62, 67, 70))
SONG = [Dm, Dm, Bb, A7, Dm, Gm, A7, Dm] + [Dm, Dm, Bb, A7, Dm, Gm, A7, Dm] + [Gm, C, F, Bb, Gm, E0, A7, A7] + [Dm, C, Bb, A7, Dm, Gm, A7, Dm]
# Tunes: (bar, beat, length, note)
A1 = [(0, 0, .5, 74), (0, .5, .5, 77), (0, 1, .5, 81), (0, 1.5, .5, 80), (0, 2, .5, 79), (0, 2.5, .5, 77), (0, 3, .8, 74),
      (1, .5, .5, 72), (1, 1, .5, 74), (1, 1.5, 1, 69), (1, 3, .5, 69), (1, 3.5, .5, 72),
      (2, 0, .5, 74), (2, .5, .5, 77), (2, 1, .5, 82), (2, 1.5, .5, 81), (2, 2, .5, 79), (2, 2.5, .5, 77), (2, 3, .8, 74),
      (3, .5, .5, 76), (3, 1, .5, 73), (3, 1.5, 1, 69), (3, 3, .5, 73), (3, 3.5, .5, 76),
      (4, 0, .5, 77), (4, .5, .5, 76), (4, 1, .5, 77), (4, 1.5, .5, 81), (4, 2.5, .5, 81), (4, 3, .8, 77),
      (5, 0, .5, 79), (5, .5, .5, 77), (5, 1, .5, 79), (5, 1.5, .5, 82), (5, 2.5, .5, 82), (5, 3, .8, 79),
      (6, 0, .5, 81), (6, .5, .5, 79), (6, 1, .5, 76), (6, 1.5, .5, 73), (6, 2, .5, 76), (6, 2.5, .5, 73), (6, 3, .5, 69), (6, 3.5, .5, 73),
      (7, 0, 1, 74), (7, 1.5, .5, 81), (7, 2, .6, 74)]
B1 = [(0, 0, 1.4, 82), (0, 1.5, .5, 81), (0, 2, 1, 79), (0, 3, 1, 74), (1, 0, 1.4, 79), (1, 1.5, .5, 77), (1, 2, 1, 76), (1, 3, 1, 72),
      (2, 0, 1.4, 81), (2, 1.5, .5, 79), (2, 2, 1, 77), (2, 3, 1, 72), (3, 0, 1.4, 77), (3, 1.5, .5, 76), (3, 2, 1.6, 74),
      (4, 0, .9, 74), (4, 1, .9, 79), (4, 2, .9, 82), (4, 3, .9, 86), (5, 0, 1.4, 85), (5, 1.5, .5, 82), (5, 2, 1.6, 79),
      (6, 0, .5, 81), (6, .5, .5, 82), (6, 1, .5, 81), (6, 1.5, .5, 79), (6, 2, .5, 76), (6, 2.5, .5, 73), (6, 3, .9, 76), (7, 0, 2, 81), (7, 2.5, .5, 69), (7, 3, .5, 73), (7, 3.5, .5, 76)]

def main_layer():
    t = Track()
    for bar, (root, chord) in enumerate(SONG):
        nxt = SONG[(bar + 1) % BARS][0]
        walk = [root, root + 12 if bar % 2 else chord[0] - 12, chord[2] - 24, nxt + (1 if nxt < root else -1)]
        for b, m in enumerate(walk): t.add(bar, b, bass(m, BEAT * 0.8), 0.95)
        if bar % 4 == 3: t.add(bar, 3.5, bass(nxt + 7, BEAT * 0.3), 0.6)
        for b in (1, 3): t.add(bar, b, snap(), 0.55, 0.15)
        for b in (0, 1, 1.5, 2, 3, 3.5): t.add(bar, b, hat(0.07 if b % 1 == 0 else 0.05), 0.65 if b % 1 else 0.9, -0.3)
        for b in ((1.5, 3.5) if bar % 2 else (0.5, 2.5)):
            for k, m in enumerate(chord): t.add(bar, b, pizz(m), 0.42, -0.35 + k * 0.1)
    for start, voice, gain, pan in ((0, mallet, 0.95, 0.2), (8, reed, 0.85, 0.05), (24, reed, 0.8, 0.05)):
        for bar, b, d, m in A1: t.add(start + bar, b, voice(m, d * BEAT) if voice is reed else voice(m), gain, pan)
    for bar, b, d, m in A1:
        if b % 1 == 0: t.add(24 + bar, b, mallet(m + 12), 0.4, 0.35)
        if bar % 2: t.add(8 + bar, b, mallet(m - 12), 0.45, 0.35)
    for bar, b, d, m in B1: t.add(16 + bar, b, reed(m - 12, d * BEAT), 0.95, 0.05); t.add(16 + bar, b, mallet(m), 0.45, 0.3)
    return t.done(0.22)

def chase_layer():
    t = Track()
    for bar, (root, chord) in enumerate(SONG):
        for b in range(4): t.add(bar, b, kick(), 0.8)
        for b in (1, 3): t.add(bar, b, snare(), 0.8, 0.05)
        if bar % 4 == 3:
            for b in (2.5, 3.5): t.add(bar, b, snare(), 0.55, 0.2)
        for b in np.arange(0, 4, 0.5): t.add(bar, b, shaker(), 1.0, 0.35); t.add(bar, b, strings(root + 12 + (0, 0, 1, 0, 0, 0, 3, 1)[int(b * 2)], BEAT * 0.3, 1300), 0.95, -0.2)
        t.add(bar, 0, strings(chord[1], BEAT * 0.45, 2600), 0.6, 0.3); t.add(bar, 1.5, strings(chord[2], BEAT * 0.45, 2600), 0.6, 0.3)
    return t.done(0.16)

def glide_layer():
    t = Track()
    for bar, (root, chord) in enumerate(SONG):
        for k, m in enumerate((root + 12,) + chord + (chord[0] + 12,)): t.add(bar, 0, pad(m, 4 * BEAT), 0.95, -0.6 + k * 0.3)
        notes = [chord[0] + 12, chord[1] + 12, chord[2] + 12, chord[0] + 24, chord[2] + 12, chord[1] + 12, chord[2] + 12, chord[1] + 24]
        for i, m in enumerate(notes): t.add(bar, i * 0.5, bell(m), 0.62, 0.5 * (-1) ** i)
        t.add(bar, 2, high(kick(), 60), 0.25)
    return t.done(0.45, 2.2)

# ---------------------------------------------------------------- sounds

def formant(x, *fs): return sum(band(x, f * 0.86, f * 1.16) * g for f, g in fs)
def laugh(count, base, drop):
    """The cloud: a big, airy 'heh heh heh'."""
    out = np.zeros(int(SR * (0.17 * count + 0.35)))
    for i in range(count):
        d = 0.15 + (0.12 if i == count - 1 else 0); t = secs(d); f = base * drop ** i
        ph = np.cumsum(f * (1.18 - 0.3 * t / d)) / SR * 2 * np.pi
        v = saw(ph, 40) + noise(len(t)) * 0.5
        v = formant(v, (560, 1.0), (980, 0.8), (2300, 0.35)) + low(v, 260) * 0.7
        v = v * np.sin(np.pi * np.clip(t / d, 0, 1) ** 0.6); k = int(i * 0.17 * SR); out[k:k + len(v)] += v
    return out
def grumble(d):
    t = secs(d); wob = 1 + 0.16 * np.sin(2 * np.pi * 9 * t) + 0.1 * np.sin(2 * np.pi * 13.7 * t)
    v = saw(np.cumsum(66 * wob * (1.25 - 0.4 * t / d)) / SR * 2 * np.pi, 40) + noise(len(t)) * 0.7
    return (formant(v, (330, 1.0), (760, 0.6)) + low(v, 170) * 1.3) * np.sin(np.pi * t / d) ** 0.7
def squeak(f0, f1, f2, d):
    """The bolt's little voice."""
    h = d / 2; ph = np.concatenate([sweep(f0, f1, h), sweep(f1, f2, h) + sweep(f0, f1, h)[-1]]); t = np.arange(len(ph)) / SR
    return (np.sin(ph + 0.35 * np.sin(2 * np.pi * 31 * t)) + 0.3 * np.sin(2 * ph) + 0.12 * np.sin(3 * ph)) * np.sin(np.pi * t / d) ** 0.6
def join(*parts):
    """(start in seconds, sound, loudness) laid over each other."""
    out = np.zeros(max(int(s * SR) + len(x) for s, x, g in parts))
    for s, x, g in parts: i = int(s * SR); out[i:i + len(x)] += x * g
    return out
def wind(d, a, b, shape): x = band(noise(int(d * SR)), a, b); t = np.linspace(0, 1, len(x)); return x * shape(t)
def loop(x, over=0.25): n = int(over * SR); y = x[:-n].copy(); r = np.linspace(0, 1, n); y[:n] = y[:n] * np.sqrt(r) + x[-n:] * np.sqrt(1 - r); return y

def sounds():
    t3 = secs(0.3); up = lambda t: np.sin(np.pi * t) ** 1.5
    hum = lambda: (lambda t: low(saw(2 * np.pi * 110 * t, 30) * (0.62 + 0.38 * np.sign(np.sin(2 * np.pi * 27 * t))) + 0.4 * saw(2 * np.pi * 221 * t, 14) * (0.5 + 0.5 * np.sin(2 * np.pi * 8 * t)), 4200))(secs(1.0))
    s = {
        'step1': (join((0, low(noise(2600), 900) * np.exp(-np.arange(2600) / 420), 1), (0, np.sin(sweep(150, 80, 0.06)) * np.exp(-secs(0.06) * 60), 0.8)), 0.5),
        'step2': (join((0, low(noise(2600), 1200) * np.exp(-np.arange(2600) / 380), 1), (0, np.sin(sweep(180, 95, 0.06)) * np.exp(-secs(0.06) * 60), 0.7)), 0.5),
        'lane': (wind(0.17, 500, 2600, up), 0.5),
        'jump': (join((0, wind(0.24, 350, 1900, lambda t: (1 - t) ** 1.2), 0.8), (0, np.sin(sweep(260, 620, 0.17)) * np.exp(-secs(0.17) * 14), 0.6)), 0.6),
        'land': (join((0, np.sin(sweep(170, 60, 0.13)) * np.exp(-secs(0.13) * 28), 1), (0, low(noise(5000), 1500) * np.exp(-np.arange(5000) / 800), 0.7)), 0.7),
        'slide': (wind(0.5, 900, 5200, lambda t: np.minimum(t * 12, 1) * (1 - t) ** 1.1), 0.5),
        'spark': (join((0, bell(88, 0.4), 1), (0.035, bell(95, 0.4), 0.8)), 0.55),
        'near': (join((0, wind(0.32, 1200, 6500, lambda t: np.exp(-((t - 0.32) * 5) ** 2)), 0.8), (0.05, bell(81, 0.5), 0.9), (0.11, bell(86, 0.6), 0.9)), 0.7),
        'perfect': (join(*[(i * 0.065, bell(m, 0.8), 1) for i, m in enumerate((74, 78, 81, 86))]), 0.75),
        'full': (join((0, np.sin(sweep(180, 1100, 0.42, 1.4)) * np.linspace(0, 1, int(0.42 * SR)) ** 1.5, 0.35), (0.40, bell(86, 1.2), 1), (0.40, bell(81, 1.2), 0.8), (0.40, bell(74, 1.2), 0.8), (0.52, squeak(900, 1500, 1250, 0.24), 0.22)), 0.85),
        'glide': (join((0, wind(1.15, 250, 2400, lambda t: np.minimum(t * 7, 1) * (1 - t) ** 1.3), 1), (0, np.sin(sweep(150, 900, 0.5, 0.7)) * np.exp(-secs(0.5) * 6), 0.4), (0.12, squeak(650, 1700, 1400, 0.6), 0.28)), 0.9),
        'ring': (join((0, bell(83, 0.9), 1), (0.05, bell(90, 0.9), 0.8), (0, wind(0.2, 1500, 6000, lambda t: (1 - t) ** 2), 0.2)), 0.7),
        'stumble': (join((0, np.sin(sweep(210, 62, 0.2)) * np.exp(-secs(0.2) * 16), 1), (0, band(noise(7000), 300, 2500) * np.exp(-np.arange(7000) / 1300), 0.8), (0.07, squeak(1100, 760, 900, 0.2), 0.25)), 0.85),
        'grumble': (grumble(0.95), 0.85),
        'crash': (join((0, np.sin(sweep(150, 38, 0.4, 0.5)) * np.exp(-secs(0.4) * 9), 1.1), (0, band(noise(16000), 250, 4200) * np.exp(-np.arange(16000) / 2600), 0.9), (0.09, mallet(50, 0.4), 0.5), (0.16, mallet(45, 0.4), 0.5)), 0.95),
        'fall': (np.sin(sweep(1250, 210, 0.95, 1.2) + 0.5 * np.sin(2 * np.pi * 7 * secs(0.95))) * np.linspace(1, 0.15, int(0.95 * SR)), 0.5),
        'snatch': (join((0, wind(0.28, 300, 3000, lambda t: t ** 2), 0.9), (0.26, np.sin(sweep(300, 900, 0.09)) * np.exp(-secs(0.09) * 20), 0.9), (0.3, squeak(1300, 1900, 700, 0.42), 0.35)), 0.8),
        'gloat': (laugh(5, 128, 0.955), 0.9),
        'best': (join(*[(i * 0.11, join((0, reed(m, 0.11 if i < 4 else 0.55), 1), (0, bell(m + 12, 0.9), 0.8)), 1) for i, m in enumerate((69, 74, 78, 81, 86))]), 0.8),
        'click': (join((0, mallet(84, 0.12), 1), (0, noise(300) * np.exp(-np.arange(300) / 40), 0.2)), 0.5),
        'start': (join((0, wind(0.5, 400, 3500, lambda t: np.sin(np.pi * t)), 0.7), (0.0, mallet(74, 0.4), 0.8), (0.09, mallet(81, 0.4), 0.8), (0.18, mallet(86, 0.5), 0.9)), 0.7),
    }
    out = {k: fade(norm(x, p), 0.001, 0.02) for k, (x, p) in s.items()}
    out['hum'] = norm(hum(), 0.5)
    w = band(noise(int(3.25 * SR)), 260, 1300, 1); w *= 0.8 + 0.2 * np.sin(2 * np.pi * np.arange(len(w)) / SR / 1.5)
    out['wind'] = norm(loop(w), 0.6)
    return out

def save(name, x, music=False):
    x = np.clip(x, -1, 1); data = (x * 32767).astype('<i2')
    path = os.path.join(OUT, name + '.wav')
    with wave.open(path, 'wb') as f: f.setnchannels(2 if music else 1); f.setsampwidth(2); f.setframerate(SR); f.writeframes(data.tobytes())
    if music:
        subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', path, '-c:a', 'libvorbis', '-q:a', '6', '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact', path[:-4] + '.ogg'], check=True)
        os.remove(path)

def thunder():
    """A strike close by: a dry tearing crack, then a short roll."""
    d = 1.3; t = secs(d); n = len(t); own = np.random.default_rng(77); hiss = own.uniform(-1, 1, n)
    tear = high(hiss, 1600) * np.exp(-t * 26) * (0.55 + 0.45 * np.sign(np.sin(2 * np.pi * 61 * t + 3 * np.sin(2 * np.pi * 23 * t))))
    snap_ = band(own.uniform(-1, 1, n), 500, 5200) * np.exp(-t * 60)
    roll = low(own.uniform(-1, 1, n), 210) * np.exp(-t * 3.6) * (0.6 + 0.4 * np.sin(2 * np.pi * 6.5 * t + 1.1) ** 2) * np.minimum(t * 30, 1)
    boom = np.sin(sweep(95, 34, d, 0.35)) * np.exp(-t * 7)
    return fade(norm(tear * 0.9 + snap_ * 1.1 + roll * 5.0 + boom * 0.9, 0.9), 0.001, 0.15)

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    if sys.argv[1:] == ['thunder']: save('thunder', thunder()); sys.exit()
    layers = {'music': main_layer(), 'music-chase': chase_layer(), 'music-glide': glide_layer()}
    # One loudness for all three, so they mix well: together they must not clip.
    for name, target in (('music', 0.115), ('music-chase', 0.095), ('music-glide', 0.085)):
        x = layers[name]; x = x * target / np.sqrt(np.mean(x ** 2)); x = np.tanh(x * 1.15) / 1.15
        layers[name] = x; print(name, 'seconds %.2f peak %.2f loudness %.3f' % (len(x) / SR, np.abs(x).max(), np.sqrt(np.mean(x ** 2))))
        save(name, x, True)
    print('all layers together peak %.2f' % np.abs(sum(layers.values())).max())
    for name, x in sounds().items(): save(name, x)
    save('thunder', thunder())
    print(len(os.listdir(OUT)), 'files,', sum(os.path.getsize(os.path.join(OUT, f)) for f in os.listdir(OUT)) // 1024, 'KB')
