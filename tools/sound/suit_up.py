"""Makes app/content/scenes/suit/sounds/suit_up.wav: the parts fly in and lock, the helmet closes, the suit powers up.
Everything is calculated, no recordings. The times are the pictures of the clip "up" (24 per second) on which each part locks.
Usage: python tools/sound/suit_up.py   (needs numpy and scipy)"""
import os
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve
from scipy.io import wavfile

RATE = 48000
FPS = 24.0
rng = np.random.default_rng(26)
out = np.zeros(int(RATE * 5.0))


def band(x, low, high):
    return sosfilt(butter(2, [low, high], "band", fs=RATE, output="sos"), x)


def put(x, at, gain):
    i = int(at * RATE)
    n = min(len(x), len(out) - i)
    out[i:i + n] += gain * x[:n]


def lock(size):
    """Metal on metal: a click, a body of uneven tones that die away, a soft thump. size 0 small paw part .. 1 helmet."""
    t = np.arange(int(RATE * (0.25 + 0.45 * size))) / RATE
    base = 1500.0 * 2 ** (-1.5 * size) * rng.uniform(0.92, 1.08)
    x = np.zeros_like(t)
    for ratio in (1.0, 1.47, 2.09, 2.56, 3.39, 4.08, 5.21, 6.63):
        f = base * ratio * rng.uniform(0.98, 1.02)
        if f < 15000:
            x += ratio ** -0.6 * np.exp(-t / ((0.03 + 0.075 * size) / ratio ** 0.45)) * np.sin(2 * np.pi * f * t + rng.uniform(0, 6.28))
    x += 1.6 * band(rng.standard_normal(len(t)), 1800, 9000) * np.exp(-t / 0.006)
    # The latch: a second, smaller click right after it.
    k = int(RATE * (0.035 + 0.03 * size))
    x[k:] += 0.8 * band(rng.standard_normal(len(t) - k), 2500, 11000) * np.exp(-t[:-k] / 0.005)
    drop = 150 - 60 * size
    x += (0.7 + 1.6 * size) * np.sin(2 * np.pi * (drop * t + 22 * 0.03 * (1 - np.exp(-t / 0.03)))) * np.exp(-t / (0.035 + 0.05 * size))
    return x / np.abs(x).max()


def whir(seconds, low, high):
    """A small motor: gliding up and stopping."""
    t = np.arange(int(RATE * seconds)) / RATE
    u = t / seconds
    f = low + (high - low) * np.sin(np.pi * np.minimum(u * 0.62, 0.5)) * (1 + 0.012 * np.sin(2 * np.pi * 31 * t))
    p = 2 * np.pi * np.cumsum(f) / RATE
    x = np.sin(p) + 0.5 * np.sin(2 * p) + 0.34 * np.sin(3 * p + 1) + 0.2 * np.sin(5 * p) + 0.25 * np.sin(0.5 * p)
    x += 0.5 * band(rng.standard_normal(len(t)), 2500, 7000)
    return x * np.minimum(1, t / 0.03) * np.minimum(1, (seconds - t) / 0.04) / 2.4


def rush(seconds):
    """Air past a part that flies in: grows until it lands."""
    n = int(RATE * seconds)
    u = np.arange(n) / n
    return band(rng.standard_normal(n), 500, 3200) * u ** 2.5 * np.minimum(1, (1 - u) * 25)


# picture, size of the part
LOCKS = [(15, .05), (17, .1), (20, .05), (22, .12), (24, .3), (28, .35), (30, .3), (33, .55), (36, .5), (39, .45), (42, .6),
         (45, .3), (48, .4), (51, .45), (54, .6), (57, .7), (73, 1.0)]
before = 8 / FPS
for picture, size in LOCKS:
    at = picture / FPS
    put(lock(size), at, 0.36 + 0.5 * size)
    put(rush(min(0.3, at)), at - min(0.3, at), 0.22 + 0.25 * size)
    if at - before > 0.07 or size > 0.4:
        long = min(0.34, max(0.12, at - before + 0.05))
        put(whir(long, 210 + 260 * (1 - size), 420 + 620 * (1 - size)), at - long, 0.085)
    before = at

# The helmet hangs in the air for a moment, comes down, and hisses as it closes.
put(whir(0.5, 180, 520), 60 / FPS, 0.10)
n = int(RATE * 0.42)
t = np.arange(n) / RATE
put(band(rng.standard_normal(n), 3000, 12000) * np.minimum(1, t / 0.01) * np.exp(-t / 0.11), 73.6 / FPS, 0.34)

# Power: the lights come on at 76, full at 80. A tone that climbs, and a chord that rings out.
n = int(RATE * 1.75)
t = np.arange(n) / RATE
climb = 1 - np.exp(-t / 0.16)
power = np.zeros(n)
for f, a in ((55, .6), (110, .8), (164.8, .6), (220, .7), (329.6, .55), (440, .42), (659.3, .3), (880, .16), (1318.5, .08)):
    for apart in (0.997, 1.003):
        power += a * np.sin(2 * np.pi * np.cumsum(f * apart * (0.35 + 0.65 * climb)) / RATE + rng.uniform(0, 6.28))
power *= np.minimum(1, t / 0.08) * np.exp(-np.maximum(0, t - 0.3) / 0.42)
power += 1.2 * band(rng.standard_normal(n), 900, 5000) * np.minimum(1, t / 0.14) * np.exp(-np.maximum(0, t - 0.14) / 0.09)
put(power / np.abs(power).max(), 75.5 / FPS, 0.62)

# A small room around it, so that it does not sound dry.
t = np.arange(int(RATE * 0.5)) / RATE
room = band(rng.standard_normal(len(t)), 300, 6000) * np.exp(-t / 0.09)
room /= np.sqrt((room ** 2).sum())
out = out + 0.16 * fftconvolve(out, room)[:len(out)]
out = sosfilt(butter(2, 45, "high", fs=RATE, output="sos"), out)
out = np.tanh(1.25 * out / np.abs(out).max())
out *= np.minimum(1, (len(out) - np.arange(len(out))) / (0.25 * RATE))
out *= 0.89 / np.abs(out).max()
path = os.path.join(os.path.dirname(__file__), "..", "..", "app", "content", "scenes", "suit", "sounds", "suit_up.wav")
wavfile.write(path, RATE, (out * 32767).astype(np.int16))
print(f"{len(out) / RATE:.2f} s, peak {20 * np.log10(np.abs(out).max()):.1f} dB, average {20 * np.log10(np.sqrt((out ** 2).mean())):.1f} dB")
