# BRAKEMAN intro ses bandı: müzik + ortam + efektler + seslendirme tek parça (görüntüyle birebir zamanlı).
# Kullanım: python intro_score.py <intro ses klasörü (intro_line*.wav)> <oyun Sounds klasörü> <çıktı .ogg>
# Zaman çizelgesi IntroDirector.cs ile aynı (saniye):
#   0 telsiz odası | 10 siste kasaba | 20 peron + zombiler | 30 depo (kömür, ateş 35.8) | 42 ekip
#   52 düdük + kalkış (53.2) | 62 geniş plan, sis duvarı | 69 başlık | 77 son
import sys, os, json, subprocess
import numpy as np
from scipy import signal
from scipy.io import wavfile

VO, SFX, OUTF = sys.argv[1], sys.argv[2], sys.argv[3]
SR = 44100
TOTAL = 77.0
rng = np.random.default_rng(11)
LINE_T = [1.5, 10.8, 20.8, 30.8, 42.8, 54.0, 63.0]

def mtof(m): return 440.0 * 2 ** ((m - 69) / 12)

def load(path):
    sr, x = wavfile.read(path)
    x = x.astype(np.float64)
    if x.ndim > 1: x = x.mean(1)
    x /= 32768.0
    if sr != SR: x = signal.resample_poly(x, SR, sr)
    return x

def guitar(m, dur=3.0, vel=1.0, bright=0.5):
    sr2 = SR * 2; f = mtof(m); N = int(round(sr2 / f)); n = int(dur * sr2)
    exc = rng.uniform(-1, 1, N); b, a = signal.butter(1, 1500 + 4000 * bright, fs=sr2); exc = signal.lfilter(b, a, exc)
    x = np.zeros(n); x[:N] = exc * vel
    g = 0.996 - 0.0025 * max(0, (m - 52)) / 24
    ac = np.zeros(N + 2); ac[0] = 1; ac[N] = -g * 0.5; ac[N + 1] = -g * 0.5
    y = signal.resample_poly(signal.lfilter([1.0], ac, x), 1, 2)
    for fc, q, gain in ((110, 2, 0.5), (220, 3, 0.3), (420, 4, 0.2)):
        bb, aa = signal.iirpeak(fc, q, fs=SR); y = y + gain * signal.lfilter(bb, aa, y)
    y[-2000:] *= np.linspace(1, 0, 2000)
    return y * 0.35

def piano(m, dur=4.0, vel=1.0):
    n = int(dur * SR); t = np.arange(n) / SR; f0 = mtof(m); B = 0.00035; y = np.zeros(n)
    for det in (-0.6, 0.6):
        f = f0 * 2 ** (det / 1200)
        for k in range(1, 12):
            fk = k * f * np.sqrt(1 + B * k * k)
            if fk > SR * 0.45: break
            y += (1.0 / k ** 1.15) * np.exp(-(1.1 + 0.35 * k + f0 / 600) * t) * np.sin(2 * np.pi * fk * t + rng.uniform(0, 6.28))
    hammer = signal.lfilter(*signal.butter(2, [400, 3000], btype='band', fs=SR), rng.normal(0, 1, n) * np.exp(-t * 90) * 0.15)
    y = (y * np.minimum(1, t / 0.004) + hammer) * vel
    y[-int(0.3 * SR):] *= np.linspace(1, 0, int(0.3 * SR))
    return y * 0.09

def pad(ms, dur, vol=1.0, cut=900):
    n = int(dur * SR); t = np.arange(n) / SR; y = np.zeros(n)
    for m in ms:
        for det in (-7, 0, 6):
            ph = rng.uniform(0, 1)
            y += signal.sawtooth(2 * np.pi * mtof(m) * 2 ** (det / 1200) * t + ph * 6.28) * (1 + 0.15 * np.sin(2 * np.pi * 0.2 * t + ph * 6))
    y = signal.lfilter(*signal.butter(2, cut, fs=SR), y)
    a_ = int(min(2.5, dur / 3) * SR); r_ = int(min(2.5, dur / 3) * SR)
    env = np.ones(n); env[:a_] = np.linspace(0, 1, a_) ** 2; env[-r_:] *= np.linspace(1, 0, r_) ** 2
    return y * env * 0.012 * vol

def drone(dur, notes=(33, 40), vol=1.0):
    n = int(dur * SR); t = np.arange(n) / SR; y = np.zeros(n)
    for m in notes:
        f = mtof(m)
        y += np.sin(2 * np.pi * f * t) + 0.3 * np.sin(2 * np.pi * 2 * f * t + 1) + 0.1 * signal.sawtooth(2 * np.pi * f * 1.003 * t)
    y *= 0.6 + 0.4 * np.sin(2 * np.pi * 0.07 * t)
    a_ = int(3 * SR); env = np.ones(n); env[:a_] = np.linspace(0, 1, a_); env[-a_:] *= np.linspace(1, 0, a_)
    return signal.lfilter(*signal.butter(2, 400, fs=SR), y * env) * 0.05 * vol

def noise_band(dur, lo, hi, vol):
    n = int(dur * SR)
    return signal.lfilter(*signal.butter(2, [lo, hi], btype='band', fs=SR), rng.normal(0, 1, n)) * vol

def reverb(x, secs=2.8, mix=0.3, seed=0):
    r = np.random.default_rng(seed); n = int(secs * SR); t = np.arange(n) / SR
    outs = []
    for ch in range(2):
        ir = r.normal(0, 1, n) * np.exp(-t * 6.9 / secs); ir = signal.lfilter(*signal.butter(1, 3500, fs=SR), ir)
        ir[:int(0.012 * SR)] = 0; ir /= np.sqrt(np.sum(ir ** 2))
        outs.append(signal.fftconvolve(x[:, ch], ir)[:len(x)])
    return x * (1 - mix) + np.stack(outs, 1) * mix * 1.6

N = int(TOTAL * SR)
music = np.zeros((N, 2)); amb = np.zeros((N, 2)); vo = np.zeros((N, 2))

def place(buf, sig, start, pan=0.0, gain=1.0):
    i = int(start * SR)
    if i >= len(buf) or i + len(sig) <= 0: return
    if i < 0: sig = sig[-i:]; i = 0
    sig = sig[: len(buf) - i]
    l = np.cos((pan + 1) * np.pi / 4); r_ = np.sin((pan + 1) * np.pi / 4)
    buf[i:i + len(sig), 0] += sig * l * gain; buf[i:i + len(sig), 1] += sig * r_ * gain

def fade(sig, a, r):
    sig = sig.copy(); ai = int(a * SR); ri = int(r * SR)
    if ai: sig[:ai] *= np.linspace(0, 1, ai)
    if ri: sig[-ri:] *= np.linspace(1, 0, ri)
    return sig

def loop_to(x, dur):
    n = int(dur * SR); reps = int(np.ceil(n / len(x))) + 1
    return np.tile(x, reps)[:n]

S = {k: load(os.path.join(SFX, k + ".wav")) for k in ["horn", "train_loop", "shovel", "steam_vent", "creature_growl", "creature_screech", "wind_loop", "lever"]}

# ---------------- seslendirme
meta = json.load(open(os.path.join(VO, "intro_lines.json"), encoding="utf-8"))
for i, m in enumerate(meta):
    place(vo, load(os.path.join(VO, m["clip"] + ".wav")), LINE_T[i], pan=0.0, gain=1.0)

# ---------------- 0-10 telsiz odası: alçak dron, saat tıkırtısı, telsiz cızırtısı
place(music, drone(12, (33, 40), 0.8), 0.0)
for k in range(10):
    tick = noise_band(0.03, 2500, 6000, 0.25) * np.exp(-np.arange(int(0.03 * SR)) / SR * 150)
    place(amb, tick, 0.6 + k * 1.0, pan=0.4, gain=0.35)
place(amb, fade(noise_band(10.5, 900, 5000, 0.02), 1.0, 1.5), 0.0, pan=-0.2)

# ---------------- 10-30 sis: rüzgar, seyrek piyano, gerilim
wind = fade(loop_to(S["wind_loop"], 22), 2.5, 2.0)
place(amb, wind, 9.0, pan=-0.3, gain=0.35); place(amb, wind[::-1], 9.0, pan=0.3, gain=0.25)
place(music, drone(21, (33, 40, 45), 1.0), 9.5)
for t, m in ((11.0, 57), (14.0, 52), (17.0, 60), (20.5, 59), (23.5, 56), (26.0, 53)):
    place(music, piano(m, 5.0, 0.65), t, pan=0.2)
sw = noise_band(5.0, 60, 400, 0.4) * np.linspace(0, 1, int(5 * SR)) ** 2                # gerilim kabarması
place(music, sw, 23.0, gain=0.5)
place(amb, S["creature_growl"] * 1.0, 27.6, pan=0.35, gain=0.9)
place(amb, signal.resample_poly(S["creature_screech"], 5, 4), 28.6, pan=-0.5, gain=0.35)

# ---------------- 30-42 depo: metal, kürek, ateşin harlaması, gitar teması girer
place(amb, fade(noise_band(12.0, 120, 900, 0.015), 1.0, 1.0), 30.0, gain=1.0)              # iç mekân uğultusu
place(amb, S["lever"], 31.2, pan=-0.3, gain=0.5)
place(amb, S["shovel"], 33.3, pan=0.2, gain=0.9); place(amb, S["shovel"], 34.5, pan=0.15, gain=0.8)
whoosh = signal.resample_poly(S["steam_vent"], 3, 2)                                         # alçak, kalın harlama
t_ = np.arange(int(1.6 * SR)) / SR
boom = np.sin(2 * np.pi * (48 + 30 * np.exp(-t_ * 6)) * t_) * np.exp(-t_ * 2.5) * 0.5
place(amb, whoosh * 0.6, 35.6, gain=0.8); place(amb, boom, 35.8, gain=1.0)
CH = [(45, 52, 57, 60, 64), (41, 48, 53, 57, 64), (48, 55, 60, 64, 67), (40, 47, 52, 56, 59)]
PAT = [0, 2, 3, 4, 1, 3, 4, 3]
BAR = 3.333
for b in range(6):                                                                          # 36.2 → 56
    ch = CH[b % 4]; t0 = 36.2 + b * BAR
    for k, idx in enumerate(PAT):
        vel = (0.85 if k in (0, 4) else 0.55) * rng.uniform(0.85, 1.05) * (0.5 + 0.1 * b if b < 5 else 1.0)
        place(music, guitar(ch[idx], 3.0, vel, 0.4), t0 + k * BAR / 8 + rng.normal(0, 0.008), pan=-0.25)
place(music, pad((57, 60, 64), 10.0, 0.6), 44.0); place(music, pad((53, 57, 64), 6.0, 0.7), 50.5)

# ---------------- 52-62 düdük, kalkış, çuf çuf hızlanır; piyano melodisi
place(amb, S["horn"], 52.6, pan=0.1, gain=1.0)
chuff = np.zeros(int(24 * SR)); pos = 0.0; t = 0.0
base = S["train_loop"]
while t < 23.5:
    v = min(9.0, 0.55 * t)                                       # IntroDirector ile aynı ivme
    rate = 0.45 + 0.65 * (v / 9.0)
    seg = signal.resample(base, int(len(base) / rate)) if rate != 1 else base
    i = int(t * SR); seg = seg[: max(0, len(chuff) - i)]
    chuff[i:i + len(seg)] += seg * (0.4 + 0.6 * min(1, t / 3))
    t += len(seg) / SR
place(amb, fade(chuff, 0.5, 4.0), 53.2, pan=0.0, gain=0.75)
for k in range(4): place(music, guitar([45, 41, 48, 40][k], 3.5, 0.8, 0.3), 56.2 + k * BAR, pan=-0.25)
MEL = [(54.6, 76, 1.5), (56.2, 74, 0.6), (56.8, 72, 2.2), (59.8, 71, 1.0), (60.8, 72, 1.2), (62.0, 69, 3.0),
       (64.6, 76, 1.2), (65.8, 79, 2.0), (67.8, 76, 1.5)]
for t0, m, d in MEL: place(music, piano(m, max(3.0, d + 2.0), 0.75), t0, pan=0.25)
place(music, pad((57, 60, 64), 8.0, 1.0, 1200), 55.0); place(music, pad((55, 60, 64), 8.0, 1.1, 1300), 61.5)

# ---------------- 69-77 başlık: kalın akor + uzak düdük yankısı
for m, v in ((33, 0.9), (45, 0.8), (52, 0.7), (57, 0.65), (60, 0.6), (64, 0.55), (69, 0.4)):
    place(music, piano(m, 7.0, v), 69.4 + (m - 33) * 0.003, pan=0.0)
place(music, pad((45, 52, 57, 60), 7.5, 1.4, 1100), 69.2)
far = signal.lfilter(*signal.butter(2, 900, fs=SR), signal.resample_poly(S["horn"], 6, 5))
place(amb, far * 0.35, 70.5, pan=-0.6)

# ---------------- miks: müziği konuşmanın altında kıs, yankı, sınırlayıcı
duck = np.ones(N)
for i, m in enumerate(meta):
    a = int((LINE_T[i] - 0.3) * SR); b = int((LINE_T[i] + m["len"] + 0.3) * SR)
    duck[max(0, a):min(N, b)] = 0.55
duck = signal.lfilter(*signal.butter(1, 2.0, fs=SR), duck)
music = reverb(music, 3.0, 0.32, 1) * duck[:, None]
amb = reverb(amb, 2.2, 0.2, 2)
mix = music * 1.9 + amb * 1.5 + vo * 1.0
end = int(74.5 * SR); mix[end:] *= np.linspace(1, 0, N - end)[:, None]
mix = np.tanh(mix / np.max(np.abs(mix)) * 1.3) / np.tanh(1.3) * 0.9
tmp = OUTF + ".wav"
wavfile.write(tmp, SR, (mix * 32767).astype(np.int16))
subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", tmp, "-c:a", "libvorbis", "-q:a", "6", OUTF], check=True)
os.remove(tmp)
print("BRAKEMAN intro score OK", OUTF, round(len(mix) / SR, 1), "sn")
