"""Volcano Rush - makes the narrator's voice for the intro and end cinematics.

A male "anime narrator" voice (epic, a bit theatrical): Microsoft neural text-to-speech
(en-US-ChristopherNeural, through the edge-tts package, needs Internet), then studio effects
written here with numpy/scipy:
  - warmer voice: high-pass 75 Hz, +3 dB of bass around 160 Hz, +2.5 dB of presence at 3.2 kHz;
  - compressor (even loudness), then every line set to the same loudness;
  - stereo hall reverb (longer and bigger for the shouts);
  - shouts ("VOLCANO... RUSH!", "VICTORY!") : doubled voice + echo repeats, like an anime title.

Output: Assets/Resources/narrator/<key>.ogg (stereo 44.1 kHz, Vorbis), loaded by Narrator.cs.

Usage (from the project folder):
  pip install edge-tts numpy scipy        (ffmpeg must be in the PATH)
  python Tools/make_narrator.py [--cache DIR] [--only key1,key2]

Each line is a list of segments (text, style, pause after in seconds). The styles:
  story = calm and slow, hype = energetic, shout = slow and loud, with a big echo.
"""
import argparse
import asyncio
import os
import subprocess
import sys
import tempfile

import numpy as np
from scipy.signal import butter, fftconvolve, lfilter, sosfilt

VOICE = "en-US-ChristopherNeural"
SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Assets", "Resources", "narrator")

# rate and pitch given to the text-to-speech, reverb (wet part, decay seconds), echo (repeats)
STYLES = {
    "story": dict(rate="-10%", pitch="-12Hz", wet=0.16, decay=1.5, echo=0),
    "hype": dict(rate="+2%", pitch="-8Hz", wet=0.18, decay=1.6, echo=0),
    "shout": dict(rate="-18%", pitch="-14Hz", wet=0.30, decay=2.8, echo=3),
}

S, H, X = "story", "hype", "shout"

HEROES = [("knight", "The Knight", "Brave... and unbreakable!"),
          ("witch", "The Witch", "Wise... and mysterious!"),
          ("jester", "The Jester", "Clever... and unpredictable!"),
          ("werewolf", "The Werewolf", "Wild... and fast!")]

LINES = {
    # ---------- intro ----------
    "open1": [("Far away... in the middle of a burning sea...", S, 0)],
    "open2": [("lies an island, where a giant sleeps.", S, 0)],
    "open3": [("Nobody remembers the last time it woke up...", S, 0)],
    "village1": [("There once was a peaceful little village.", S, 0)],
    "village2": [("Its people lived happily, at the foot of the sleeping giant.", S, 0)],
    "wake": [("But one morning...", S, 0.35), ("the mountain woke up!", H, 0)],
    "erupt": [("Fire and lava poured out of the volcano!", H, 0)],
    "flee1": [("The villagers ran for their lives.", H, 0.25), ("The village was doomed...", S, 0)],
    "flee2": [("unless someone dared to climb the volcano!", S, 0)],
    "together1": [("Four heroes joined forces...", S, 0)],
    "together2": [("and set off to stop the volcano!", H, 0)],
    "title": [("Volcano...", X, 0.18), ("RUSH!", X, 0)],
    # ---------- end: victory ----------
    "seal": [("United, the heroes sealed the fire inside the mountain!", H, 0)],
    "saved": [("The village was saved!", H, 0.2), ("Everyone celebrated!", H, 0)],
    "together": [("Together...", S, 0.2), ("one victory!", H, 0)],
    "winner_is": [("And the winner is...", S, 0)],
    "victory": [("VICTORY!", X, 0.45), ("The island is safe...", S, 0.3), ("for now.", S, 0)],
    # ---------- end: defeat ----------
    "timeup": [("Time is up!", H, 0.2), ("The volcano erupts!", H, 0)],
    "lava": [("The lava rushed down the mountain... and reached the village.", S, 0)],
    "lost": [("The heroes could not stop the volcano this time...", S, 0)],
    "defeat": [("Defeat...", X, 0.5), ("But true heroes never give up.", S, 0.25), ("Try again!", H, 0)],
}
for key, name, words in HEROES:
    LINES["hero_" + key] = [(name + "!", H, 0.25), (words, S, 0)]
    LINES["reach_" + key] = [(name + " has reached the top of the volcano!", H, 0)]
    LINES["name_" + key] = [(name.upper() + "!", X, 0)]          # after "winner_is", with the WINNER card
    LINES["fallen_" + key] = [(name + " has fallen...", S, 0.3), ("and the volcano woke up in anger!", H, 0)]


# ---------------------------------------------------------------- text-to-speech
async def tts(text, style, path):
    import edge_tts
    st = STYLES[style]
    await edge_tts.Communicate(text, VOICE, rate=st["rate"], pitch=st["pitch"]).save(path)


def decode(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         check=True, capture_output=True).stdout
    return np.frombuffer(raw, dtype=np.float32).astype(np.float64)


def trim(x, db=-42.0, pad=0.03):
    env = np.abs(x)
    thr = 10 ** (db / 20) * env.max()
    idx = np.where(env > thr)[0]
    if len(idx) == 0:
        return x
    a = max(0, idx[0] - int(pad * SR))
    b = min(len(x), idx[-1] + int(pad * 2 * SR))
    return x[a:b]


# ---------------------------------------------------------------- effects
def biquad_shelf_low(f0, gain_db):
    a = 10 ** (gain_db / 40)
    w = 2 * np.pi * f0 / SR
    cw, sw = np.cos(w), np.sin(w)
    alpha = sw / 2 * np.sqrt(2)
    b0 = a * ((a + 1) - (a - 1) * cw + 2 * np.sqrt(a) * alpha)
    b1 = 2 * a * ((a - 1) - (a + 1) * cw)
    b2 = a * ((a + 1) - (a - 1) * cw - 2 * np.sqrt(a) * alpha)
    a0 = (a + 1) + (a - 1) * cw + 2 * np.sqrt(a) * alpha
    a1 = -2 * ((a - 1) + (a + 1) * cw)
    a2 = (a + 1) + (a - 1) * cw - 2 * np.sqrt(a) * alpha
    return np.array([b0, b1, b2]) / a0, np.array([1, a1 / a0, a2 / a0])


def biquad_peak(f0, gain_db, q):
    a = 10 ** (gain_db / 40)
    w = 2 * np.pi * f0 / SR
    alpha = np.sin(w) / (2 * q)
    b = np.array([1 + alpha * a, -2 * np.cos(w), 1 - alpha * a])
    den = np.array([1 + alpha / a, -2 * np.cos(w), 1 - alpha / a])
    return b / den[0], den / den[0]


def eq(x):
    x = sosfilt(butter(2, 75, "highpass", fs=SR, output="sos"), x)
    b, a = biquad_shelf_low(160, 3.0)
    x = lfilter(b, a, x)
    b, a = biquad_peak(3200, 2.5, 1.0)
    x = lfilter(b, a, x)
    b, a = biquad_peak(6500, -2.0, 2.0)    # softer "s"
    return lfilter(b, a, x)


def compress(x, thr_db=-22.0, ratio=3.0, attack=0.004, release=0.09):
    env = np.abs(x)
    ka, kr = np.exp(-1 / (attack * SR)), np.exp(-1 / (release * SR))
    out = np.empty_like(env)
    e = 0.0
    for i, v in enumerate(env):            # simple peak follower
        k = ka if v > e else kr
        e = k * e + (1 - k) * v
        out[i] = e
    lvl = 20 * np.log10(np.maximum(out, 1e-6))
    over = np.maximum(lvl - thr_db, 0)
    gain = 10 ** (-over * (1 - 1 / ratio) / 20)
    return x * gain


def impulse(decay, seed, size=1.0):
    rng = np.random.default_rng(seed)
    n = int(SR * decay)
    t = np.arange(n) / SR
    ir = rng.standard_normal(n) * np.exp(-6.9 * t / decay)       # -60 dB at "decay"
    ir = sosfilt(butter(1, 3500 / size, "lowpass", fs=SR, output="sos"), ir)   # darker tail
    pre = int(0.022 * SR * size)                                  # pre-delay
    ir = np.concatenate([np.zeros(pre), ir])
    for d, g in [(0.011, 0.5), (0.019, 0.35), (0.029, 0.25), (0.041, 0.18)]:   # early reflections
        k = int(d * SR * size)
        if k < len(ir):
            ir[k] += g * (1 if rng.random() > 0.5 else -1)
    return ir / np.sqrt(np.sum(ir ** 2))


def reverb(x, wet, decay, size=1.0):
    left = fftconvolve(x, impulse(decay, 1, size))
    right = fftconvolve(x, impulse(decay, 2, size))
    n = len(left)
    dry = np.concatenate([x, np.zeros(n - len(x))])
    return np.stack([dry + wet * left, dry + wet * right], axis=1)


def double(x):
    """Thicker, bigger voice: two quiet copies 17 and 29 ms later."""
    y = x.copy()
    for d, g in [(0.017, 0.32), (0.029, 0.22)]:
        k = int(d * SR)
        y[k:] += g * x[:-k]
    return y


def echo(st, repeats, delay=0.24, fb=0.42):
    n = len(st) + int(delay * SR * repeats)
    y = np.zeros((n, 2))
    y[:len(st)] += st
    for r in range(1, repeats + 1):
        k = int(delay * SR * r)
        g = fb ** r
        # repeats bounce left and right
        y[k:k + len(st), 0] += st[:, 0] * g * (1.0 if r % 2 else 0.6)
        y[k:k + len(st), 1] += st[:, 1] * g * (0.6 if r % 2 else 1.0)
    return y


def rms_db(x):
    loud = x[np.abs(x) > 0.02 * np.abs(x).max()]
    return 20 * np.log10(np.sqrt(np.mean(loud ** 2)) + 1e-9)


def limit(st, ceiling_db=-3.5):   # Vorbis adds up to +2.5 dB of overshoot
    peak = np.abs(st).max()
    c = 10 ** (ceiling_db / 20)
    if peak > c:
        # soft knee: tanh only above 70 % of the ceiling
        k = 0.7 * c
        a = np.abs(st)
        over = a > k
        st = st.copy()
        st[over] = np.sign(st[over]) * (k + (c - k) * np.tanh((a[over] - k) / (c - k)))
    return st


# ---------------------------------------------------------------- one line
def build(key, segs, cache):
    parts = []
    for i, (text, style, pause) in enumerate(segs):
        st = STYLES[style]
        mp3 = os.path.join(cache, f"{key}_{i}_{style}_{st['rate']}_{st['pitch']}.mp3")
        if not os.path.exists(mp3):
            asyncio.run(tts(text, style, mp3))
        x = trim(decode(mp3))
        x = eq(x)
        x = compress(x)
        x = x / (10 ** (rms_db(x) / 20)) * 10 ** (-19 / 20)   # every segment at the same loudness
        if style == "shout":
            x = double(x) * 1.25
        y = reverb(x, st["wet"], st["decay"], size=1.6 if style == "shout" else 1.0)
        if st["echo"]:
            y = echo(y, st["echo"])
        parts.append((y, len(x), pause))
    # put the segments one after the other: each starts after the dry voice of the previous one
    # plus the pause (reverb and echo tails overlap the next words, like in a real hall)
    starts, pos = [], 0
    for y, dry_len, pause in parts:
        starts.append(pos)
        pos += dry_len + int(pause * SR)
    total = max(s + len(y) for s, (y, _, _) in zip(starts, parts))
    mix = np.zeros((total, 2))
    for s, (y, _, _) in zip(starts, parts):
        mix[s:s + len(y)] += y
    mix = trim_tail(mix)
    mix = limit(mix * 0.9)
    fade = int(0.08 * SR)
    mix[-fade:] *= np.linspace(1, 0, fade)[:, None]
    return mix, pos / SR


def trim_tail(st, db=-60.0):
    a = np.abs(st).max(axis=1)
    idx = np.where(a > 10 ** (db / 20) * a.max())[0]
    return st[:idx[-1] + 1] if len(idx) else st


def save_ogg(st, path):
    with tempfile.NamedTemporaryFile(suffix=".f32", delete=False) as f:
        f.write(st.astype(np.float32).tobytes())
        raw = f.name
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", raw,
                    "-c:a", "libvorbis", "-q:a", "6", path], check=True)
    os.remove(raw)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--cache", default=os.path.join(tempfile.gettempdir(), "volcano_narrator"))
    ap.add_argument("--only", default="")
    a = ap.parse_args()
    os.makedirs(a.cache, exist_ok=True)
    os.makedirs(OUT, exist_ok=True)
    keys = [k for k in LINES if not a.only or k in a.only.split(",")]
    for key in keys:
        mix, speech = build(key, LINES[key], a.cache)
        save_ogg(mix, os.path.join(OUT, key + ".ogg"))
        print(f"{key:18s} speech {speech:4.1f} s   with tail {len(mix) / SR:4.1f} s")


if __name__ == "__main__":
    sys.exit(main())
