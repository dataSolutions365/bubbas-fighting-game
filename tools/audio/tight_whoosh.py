"""Cuts the rush out of whoosh_epic.wav into whoosh_big.wav: the long build-up is gone, so the loud part
lands about 0.1 s after the swing starts, at the moment the strike hits (the full take peaked 0.6 s in,
after the hit). Run from the repo root: python3 tools/audio/tight_whoosh.py  (needs numpy and ffmpeg)."""
import subprocess, wave, numpy as np
SFX = "game/Assets/Resources/Sfx/"
RATE = 44100
raw = subprocess.run(["ffmpeg", "-v", "quiet", "-i", SFX + "whoosh_epic.wav", "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"], capture_output=True, check=True).stdout
x = np.frombuffer(raw, np.float32)
a, b = int(0.53 * RATE), int(0.88 * RATE)
y = x[a:b].copy()
fade_in, fade_out = int(0.03 * RATE), int(0.16 * RATE)
y[:fade_in] *= np.linspace(0, 1, fade_in) ** 2
y[-fade_out:] *= np.linspace(1, 0, fade_out) ** 1.5
y *= 0.89 / np.abs(y).max()
with wave.open(SFX + "whoosh_big.wav", "wb") as w:
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE)
    w.writeframes((y * 32767).astype(np.int16).tobytes())
peak = np.argmax(np.abs(y)) / RATE
print(f"whoosh_big.wav {len(y) / RATE:.2f} s, loudest at {peak * 1000:.0f} ms")
