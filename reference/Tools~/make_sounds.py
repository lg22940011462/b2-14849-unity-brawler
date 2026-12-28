"""Synthesise every sound of the game into Assets/Audio. Standard library only.

    python Tools~/make_sounds.py

All sounds are generated from sine waves and filtered noise with fixed seeds,
so running the script again reproduces the same files.
"""
import math
import os
import random
import struct
import wave

RATE = 22050
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Audio")


def samples(seconds):
    return [i / RATE for i in range(int(seconds * RATE))]


def noise(seconds, seed, low=0.0, high=1.0):
    """White noise through a one-pole low pass (high) minus a slower one (low)."""
    rng = random.Random(seed)
    slow = fast = 0.0
    out = []
    for _ in samples(seconds):
        x = rng.uniform(-1, 1)
        fast += high * (x - fast)
        slow += low * (x - slow)
        out.append(fast - slow)
    return out


def sweep(seconds, start, end, shape=math.sin):
    phase, out = 0.0, []
    for t in samples(seconds):
        phase += 2 * math.pi * (start + (end - start) * t / seconds) / RATE
        out.append(shape(phase))
    return out


def square(phase):
    return 0.6 if math.sin(phase) >= 0 else -0.6


def envelope(signal, attack=0.003, decay=6.0):
    length = len(signal) / RATE
    out = []
    for i, value in enumerate(signal):
        t = i / RATE
        gain = min(1.0, t / attack) if attack > 0 else 1.0
        gain *= math.exp(-decay * t) * min(1.0, (length - t) / 0.01)
        out.append(value * gain)
    return out


def mix(*layers):
    """Each layer is (signal, volume, delay in seconds)."""
    length = max(len(s) + int(d * RATE) for s, _, d in layers)
    out = [0.0] * length
    for signal, volume, delay in layers:
        start = int(delay * RATE)
        for i, value in enumerate(signal):
            out[start + i] += value * volume
    return out


def save(name, signal, peak=0.8):
    top = max(abs(v) for v in signal) or 1.0
    frames = b"".join(struct.pack("<h", int(v / top * peak * 32767)) for v in signal)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes(frames)


def rain(seconds=4.0):
    body = noise(seconds, 1, low=0.02, high=0.35)
    rng = random.Random(2)
    for _ in range(260):
        at = rng.randrange(len(body) - 600)
        freq, gain = rng.uniform(900, 3200), rng.uniform(0.05, 0.3)
        for i in range(500):
            body[at + i] += gain * math.sin(2 * math.pi * freq * i / RATE) * math.exp(-i / 90)
    # cross-fade the tail into the head so the loop has no click
    fade = int(0.4 * RATE)
    for i in range(fade):
        k = i / fade
        body[i] = body[i] * k + body[len(body) - fade + i] * (1 - k)
    return body[:-fade]


def jingle(notes, step, length, shape=math.sin):
    return mix(*[(envelope(sweep(length, f, f, shape), 0.01, 4.0), 1.0, i * step) for i, f in enumerate(notes)])


def main():
    os.makedirs(OUT, exist_ok=True)
    save("rain", rain(), 0.5)
    save("swing", envelope(noise(0.16, 3, low=0.08, high=0.3), 0.05, 14), 0.45)
    save("dodge", envelope(noise(0.3, 4, low=0.03, high=0.18), 0.08, 9), 0.55)
    save("hit_light", mix((envelope(sweep(0.12, 230, 90), 0.001, 30), 1.0, 0),
                          (envelope(noise(0.07, 5, low=0.1, high=0.8), 0.001, 55), 0.8, 0)))
    save("hit_heavy", mix((envelope(sweep(0.25, 160, 45), 0.001, 14), 1.0, 0),
                          (envelope(noise(0.14, 6, low=0.05, high=0.6), 0.001, 28), 0.9, 0)), 0.95)
    save("knockdown", mix((envelope(sweep(0.4, 110, 38), 0.002, 9), 1.0, 0),
                          (envelope(noise(0.3, 7, low=0.01, high=0.2), 0.002, 12), 0.9, 0.06),
                          (envelope(sweep(0.2, 80, 40), 0.002, 18), 0.6, 0.17)), 0.95)
    save("throw", mix((envelope(noise(0.2, 8, low=0.05, high=0.25), 0.04, 12), 0.7, 0),
                      (envelope(sweep(0.3, 130, 42), 0.002, 12), 1.0, 0.12)), 0.95)
    save("hurt", mix((envelope(sweep(0.18, 320, 140, square), 0.002, 18), 0.5, 0),
                     (envelope(noise(0.1, 9, low=0.08, high=0.5), 0.001, 35), 0.9, 0)))
    save("enemy_swing", envelope(sweep(0.14, 180, 420, square), 0.02, 16), 0.3)
    save("warning", mix(*[(envelope(sweep(0.12, 880, 880, square), 0.005, 6), 1.0, i * 0.13) for i in range(3)]), 0.55)
    save("charge", mix((envelope(noise(0.45, 10, low=0.02, high=0.15), 0.05, 4), 1.0, 0),
                       (envelope(sweep(0.45, 70, 190), 0.03, 4), 0.8, 0)), 0.85)
    save("ko", mix((envelope(sweep(0.5, 260, 60, square), 0.005, 6), 0.4, 0),
                   (envelope(noise(0.3, 11, low=0.02, high=0.3), 0.002, 12), 0.8, 0)))
    save("ui", envelope(sweep(0.08, 660, 990), 0.002, 30), 0.4)
    save("clear", jingle([523, 659, 784], 0.1, 0.35), 0.5)
    save("victory", jingle([392, 523, 659, 784, 1047], 0.16, 0.6), 0.6)
    save("defeat", jingle([330, 277, 220, 165], 0.24, 0.6, square), 0.4)
    print("sounds written to Assets/Audio")


if __name__ == "__main__":
    main()
