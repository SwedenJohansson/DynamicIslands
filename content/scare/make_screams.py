"""Makes the four screams of the scare picture areas (DynamicIslands/scare/<id>.wav): two seconds each, mono, 22 kHz.

Nothing is recorded or downloaded: a voice is built from its overtones (their strength follows the shape of an open
throat), made hoarse by a fast flutter, with breath and a short echo of a stone room on top.

    python make_screams.py [out folder] [names]     CHECK=1 also draws <id>_check.png (loudness and tones over time)
"""
import os
import sys
import wave

import numpy as np

RATE = 22050
SECONDS = 2.0
N = int(RATE * SECONDS)
T = np.arange(N) / RATE


def curve(*points):
    """A smooth line through (second, value) points."""
    x, y = zip(*points)
    line = np.interp(T, x, y)
    k = np.hanning(int(RATE * 0.03) | 1)
    pad = len(k) // 2
    return np.convolve(np.pad(line, pad, mode="edge"), k / k.sum(), mode="valid")


def wander(rng, hz):
    """Slow random movement, about -1..1, changing roughly hz times a second."""
    n = max(4, int(SECONDS * hz) + 3)
    return np.interp(T, np.linspace(0, SECONDS, n), np.clip(rng.normal(0, 0.5, n), -1, 1))


def throat(freq, formants):
    """How strongly an open throat lets a tone through: a peak at each (hertz, width, strength)."""
    out = np.full_like(freq, 0.02)
    for f, w, s in formants:
        out += s / (1.0 + ((freq - f) / w) ** 2)
    return out


def voice(rng, pitch, formants, rough=0.5, rough_hz=70, jitter=0.012, sub=0.0, tilt=0.55):
    """One screaming voice; sub mixes in the half tones of a voice that breaks."""
    f0 = pitch * (1 + jitter * wander(rng, 60) + jitter * wander(rng, 18))
    phase = 2 * np.pi * np.cumsum(f0) / RATE
    out = np.zeros(N)
    step = 0.5 if sub > 0 else 1.0
    for k in np.arange(step, 60, step):
        f = k * f0
        if f.min() > RATE * 0.47:
            break
        level = throat(f, formants) / max(k, 1.0) ** tilt * np.clip((RATE * 0.47 - f) / 800, 0, 1)
        if k % 1:
            level = level * sub
        out += level * np.sin(k * phase + rng.uniform(0, 6.28))
    flutter = np.sin(2 * np.pi * np.cumsum(rough_hz * (1 + 0.25 * wander(rng, 25))) / RATE)
    return out / np.abs(out).max() * (1 - rough * (0.5 + 0.5 * flutter))


def breath(rng, low, high):
    """Air: noise between two pitches."""
    spec = np.fft.rfft(rng.normal(0, 1, N))
    f = np.fft.rfftfreq(N, 1 / RATE)
    spec *= 1 / (1 + (low / np.maximum(f, 1)) ** 4) / (1 + (f / high) ** 4)
    out = np.fft.irfft(spec, N)
    return out / np.abs(out).max()


def room(rng, dry, seconds, wet):
    """The echo of a stone room."""
    n = int(RATE * seconds)
    tail = rng.normal(0, 1, n) * np.exp(-5 * np.arange(n) / n)
    tail[: int(RATE * 0.012)] = 0
    size = 1 << int(np.ceil(np.log2(N + n)))
    echo = np.fft.irfft(np.fft.rfft(dry, size) * np.fft.rfft(tail, size), size)[:N]
    return dry + wet * echo / np.abs(echo).max() * np.abs(dry).max()


def finish(x, drive):
    """Hoarse and even in loudness, no click at either end, silent at exactly two seconds."""
    x = np.tanh(drive * x / np.abs(x).max())
    x *= np.clip(T / 0.008, 0, 1) * np.clip((SECONDS - T) / 0.35, 0, 1) ** 1.5
    return x / np.abs(x).max() * 0.89


def mask():
    """A woman's shriek: up at once, held, breaking at the end."""
    rng = np.random.default_rng(11)
    pitch = curve((0, 620), (0.1, 1120), (0.5, 1190), (1.2, 1080), (1.6, 900), (2, 560)) * (1 + 0.02 * np.sin(2 * np.pi * 7.5 * T))
    x = voice(rng, pitch, [(1150, 260, 1), (2300, 420, 0.8), (3500, 600, 0.6), (4800, 900, 0.3)], rough=0.55, rough_hz=72, sub=0.35)
    x = x * curve((0, 0.9), (0.08, 1), (1.3, 0.9), (2, 0.35)) + 0.22 * breath(rng, 1800, 7000) * curve((0, 1), (0.3, 0.6), (2, 0.5))
    return finish(room(rng, x, 0.7, 0.30), 2.2)


def spirit():
    """Three voices out of tune with each other, more air than voice, sliding upwards."""
    rng = np.random.default_rng(23)
    x = np.zeros(N)
    for start, top, level in ((390, 640, 0.8), (520, 905, 1.0), (700, 1330, 0.7)):
        pitch = curve((0, start), (0.25, top * 0.86), (1.1, top), (1.6, top * 1.04), (2, top * 0.7))
        x += level * voice(rng, pitch, [(800, 260, 1), (1700, 380, 0.8), (2900, 500, 0.6), (4200, 900, 0.35)], rough=0.65, rough_hz=48, jitter=0.02)
    x = x / np.abs(x).max() * 0.8 + 0.55 * breath(rng, 1100, 6000) * curve((0, 1), (0.4, 0.7), (1.4, 0.9), (2, 0.5))
    return finish(room(rng, x, 0.9, 0.45), 2.0)


def demon():
    """A deep roar with a thin shriek inside it."""
    rng = np.random.default_rng(37)
    pitch = curve((0, 140), (0.12, 265), (0.7, 240), (1.4, 170), (2, 85))
    x = voice(rng, pitch, [(620, 200, 1), (1150, 260, 0.9), (2500, 500, 0.5), (3600, 700, 0.25)], rough=0.75, rough_hz=34, jitter=0.03, sub=0.9, tilt=0.35)
    shriek = voice(rng, pitch * 3.76, [(1100, 300, 1), (2600, 500, 0.7), (4000, 700, 0.4)], rough=0.7, rough_hz=58, jitter=0.02)
    x = x + 0.38 * shriek * curve((0, 1), (0.8, 0.9), (1.6, 0.3), (2, 0)) + 0.25 * breath(rng, 500, 4500)
    return finish(room(rng, x, 0.8, 0.35), 3.4)


def ghost():
    """A wail that climbs, trembles and sinks away."""
    rng = np.random.default_rng(53)
    pitch = curve((0, 560), (0.15, 880), (0.9, 1340), (1.25, 1300), (2, 620)) * (1 + 0.035 * np.sin(2 * np.pi * 5.6 * T))
    x = voice(rng, pitch, [(1000, 300, 1), (1500, 300, 0.8), (3000, 500, 0.45), (4100, 700, 0.25)], rough=0.4, rough_hz=88)
    low = voice(rng, pitch * 0.749, [(900, 300, 1), (1800, 400, 0.6), (3100, 600, 0.3)], rough=0.45, rough_hz=61)
    x = (x + 0.45 * low) * curve((0, 0.85), (0.1, 1), (1.4, 0.9), (2, 0.3)) + 0.2 * breath(rng, 1500, 6000)
    return finish(room(rng, x, 1.2, 0.6), 1.9)


def check(x, path):
    """A picture of the sound: loudness on top, tones (0 to 8 kHz) over time below."""
    from PIL import Image
    win, hop = 1024, 80
    frames = np.stack([x[i:i + win] * np.hanning(win) for i in range(0, N - win, hop)], 1)
    spec = 20 * np.log10(np.abs(np.fft.rfft(frames, axis=0)) + 1e-4)[: int(8000 / RATE * win)][::-1]
    img = np.clip((spec + 25) / 65, 0, 1)
    loud = np.zeros((90, img.shape[1]))
    for c in range(img.shape[1]):
        h = int(89 * np.sqrt(np.mean(x[c * hop:c * hop + win] ** 2)) / 0.6)
        loud[89 - min(h, 89):, c] = 1
    Image.fromarray((np.vstack([loud, img]) * 255).astype(np.uint8)).save(path)


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "DynamicIslands", "scare")
    makers = {"mask": mask, "spirit": spirit, "demon": demon, "ghost": ghost}
    for name in sys.argv[2:] or makers:
        x = makers[name]()
        with wave.open(os.path.join(out, name + ".wav"), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes((x * 32767).astype("<i2").tobytes())
        rms = 20 * np.log10(np.sqrt(np.mean(x ** 2)))
        f = np.fft.rfftfreq(N, 1 / RATE)
        p = np.abs(np.fft.rfft(x)) ** 2
        print("%-7s %.2f s  peak %.2f  loudness %.1f dB  middle tone %d Hz" % (name, N / RATE, np.abs(x).max(), rms, f[np.searchsorted(np.cumsum(p), p.sum() / 2)]))
        if os.environ.get("CHECK"):
            check(x, os.path.join(out, name + "_check.png"))
