# Makes crisp punch/kick hits from the creator's hit cuts (Sfx/Picked/hit_*.wav), which were mostly bass
# (55-85% of their energy under 200 Hz, so they came across as thuds, the creator: "the punching noises sound
# like thuds instead of actual hits"). For each one:
#   - high-pass at 170 Hz (two passes of a 2nd-order filter), so the low thump is gone;
#   - a +5 dB lift above 2.5 kHz, so the slap of skin comes forward;
#   - a short "crack" on the very front: 12 ms of noise band-limited to about 2-6 kHz (heavier hits get a
#     little body back at 220 Hz so they still feel big);
#   - a short tail (fades out by 0.22 s, heavy 0.3 s), peak at -1 dBFS.
# Writes Sfx/Picked/crisp_hit_00..07.wav and crisp_heavy_00..01.wav next to the originals (which stay).
#   python tools/audio/crisp_hits.py game/Assets/Resources/Sfx/Picked
import sys, os, wave, numpy as np

folder = sys.argv[1]
rng = np.random.default_rng(7)


def load(p):
    w = wave.open(p)
    n, sw, ch, sr = w.getnframes(), w.getsampwidth(), w.getnchannels(), w.getframerate()
    d = np.frombuffer(w.readframes(n), dtype={2: np.int16, 4: np.int32}[sw]).astype(float)
    d = d.reshape(-1, ch).mean(1) / (2 ** (8 * sw - 1))
    return d, sr


def biquad(x, b, a):
    y = np.zeros_like(x); x1 = x2 = y1 = y2 = 0.0
    for i, v in enumerate(x):
        o = b[0] * v + b[1] * x1 + b[2] * x2 - a[1] * y1 - a[2] * y2
        x2, x1, y2, y1 = x1, v, y1, o
        y[i] = o
    return y


def hp(x, sr, f, q=0.707):
    w = 2 * np.pi * f / sr; al = np.sin(w) / (2 * q); c = np.cos(w)
    b = np.array([(1 + c) / 2, -(1 + c), (1 + c) / 2]); a = np.array([1 + al, -2 * c, 1 - al])
    return biquad(x, b / a[0], a / a[0])


def lp(x, sr, f, q=0.707):
    w = 2 * np.pi * f / sr; al = np.sin(w) / (2 * q); c = np.cos(w)
    b = np.array([(1 - c) / 2, 1 - c, (1 - c) / 2]); a = np.array([1 + al, -2 * c, 1 - al])
    return biquad(x, b / a[0], a / a[0])


def high_shelf(x, sr, f, gain_db):
    A = 10 ** (gain_db / 40); w = 2 * np.pi * f / sr; c = np.cos(w); al = np.sin(w) / 2 * np.sqrt(2)
    b = np.array([A * ((A + 1) + (A - 1) * c + 2 * np.sqrt(A) * al), -2 * A * ((A - 1) + (A + 1) * c), A * ((A + 1) + (A - 1) * c - 2 * np.sqrt(A) * al)])
    a = np.array([(A + 1) - (A - 1) * c + 2 * np.sqrt(A) * al, 2 * ((A - 1) - (A + 1) * c), (A + 1) - (A - 1) * c - 2 * np.sqrt(A) * al])
    return biquad(x, b / a[0], a / a[0])


def save(p, x, sr):
    x = np.clip(x, -1, 1)
    w = wave.open(p, 'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
    w.writeframes((x * 32767).astype(np.int16).tobytes()); w.close()


def crisp(src, dst, heavy):
    x, sr = load(src)
    start = int(np.argmax(np.abs(x) > 0.05 * np.abs(x).max()))  # trim silence before the hit
    x = x[max(0, start - int(0.002 * sr)):]
    body = lp(x, sr, 260) * (0.2 if heavy else 0.0)              # heavy hits keep a little weight
    y = hp(hp(x, sr, 170), sr, 170)
    y = high_shelf(y, sr, 2500, 5.0) + body
    n = int(0.012 * sr)                                           # the crack at the front
    crack = hp(lp(rng.standard_normal(n), sr, 6000), sr, 2000) * np.exp(-np.linspace(0, 6, n))
    crack *= 0.5 * np.abs(y[: int(0.03 * sr)]).max() / (np.abs(crack).max() + 1e-9)
    y[:n] += crack
    end = int((0.30 if heavy else 0.22) * sr)
    y = y[:end]
    fade = int(0.06 * sr)
    y[-fade:] *= np.linspace(1, 0, fade) ** 2
    y *= 10 ** (-1 / 20) / (np.abs(y).max() + 1e-9)
    save(dst, y, sr)
    S = np.abs(np.fft.rfft(y)) ** 2; f = np.fft.rfftfreq(len(y), 1 / sr)
    print(f"{os.path.basename(dst)}: under 200 Hz {S[f < 200].sum() / S.sum():.0%}, over 2 kHz {S[f > 2000].sum() / S.sum():.0%}")


for i in range(8):
    crisp(os.path.join(folder, f"hit_{i:02d}.wav"), os.path.join(folder, f"crisp_hit_{i:02d}.wav"), False)
for i in range(2):
    crisp(os.path.join(folder, f"hit_heavy_{i:02d}.wav"), os.path.join(folder, f"crisp_heavy_{i:02d}.wav"), True)
