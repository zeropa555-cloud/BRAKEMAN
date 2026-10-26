# BRAKEMAN: menü müziği + arayüz sesleri (tamamen sentezle, özgün).
# Hava: kıyamet sonrası, yalnız ve hüzünlü ama sıcak — parmakla çalınan akustik gitar, seyrek piyano,
# arkada alçak yaylı katmanı, uzakta rüzgar ve çok uzak bir tren düdüğü. La minör, 72 BPM, 24 ölçü (~80 sn), dikişsiz döngü.
#  Çıktı (Resources/Sounds): menu_music.ogg, ui_hover.wav, ui_click.wav, ui_confirm.wav, ui_back.wav, ui_open.wav
# Çalıştırma: python music.py <çıktı klasörü>   (numpy + scipy + ffmpeg)
import sys, os, subprocess
import numpy as np
from scipy import signal

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
os.makedirs(OUT, exist_ok=True)
SR = 44100
rng = np.random.default_rng(7)

def mtof(m): return 440.0 * 2 ** ((m - 69) / 12)

# ------------------------------------------------------------------ enstrümanlar
def guitar(m, dur=3.2, vel=1.0, bright=0.5):
    """Karplus-Strong telli çalgı (2x örnekleme, gövde rezonansı)."""
    sr2 = SR * 2
    f = mtof(m)
    N = int(round(sr2 / f))
    n = int(dur * sr2)
    exc = rng.uniform(-1, 1, N)
    # mızrap yumuşaklığı: uyarımı alçak geçiren
    b, a = signal.butter(1, 1500 + 4000 * bright, fs=sr2)
    exc = signal.lfilter(b, a, exc)
    x = np.zeros(n); x[:N] = exc * vel
    g = 0.996 - 0.0025 * max(0, (m - 52)) / 24      # tiz teller daha çabuk söner
    a_coef = np.zeros(N + 2); a_coef[0] = 1; a_coef[N] = -g * 0.5; a_coef[N + 1] = -g * 0.5
    y = signal.lfilter([1.0], a_coef, x)
    y = signal.resample_poly(y, 1, 2)
    # gövde
    for fc, q, gain in ((110, 2, 0.6), (220, 3, 0.35), (420, 4, 0.2)):
        bb, aa = signal.iirpeak(fc, q, fs=SR)
        y = y + gain * signal.lfilter(bb, aa, y)
    env = np.ones_like(y); rel = int(0.05 * SR); env[-rel:] = np.linspace(1, 0, rel)
    return y * env * 0.35

def piano(m, dur=4.0, vel=1.0):
    """Toplamsal piyano: uyumsuz kısmi tonlar, frekansa göre sönüm, çekiç vuruşu, iki tel koro."""
    n = int(dur * SR); t = np.arange(n) / SR
    f0 = mtof(m); B = 0.00035
    y = np.zeros(n)
    for det in (-0.6, 0.6):                       # iki tel, hafif akortsuz (koro)
        f = f0 * 2 ** (det / 1200)
        for k in range(1, 12):
            fk = k * f * np.sqrt(1 + B * k * k)
            if fk > SR * 0.45: break
            amp = (1.0 / k ** 1.15) * (0.6 + 0.4 * vel) ** (k * 0.3)
            dec = 1.1 + 0.35 * k + f0 / 600
            y += amp * np.exp(-dec * t) * np.sin(2 * np.pi * fk * t + rng.uniform(0, 6.28))
    att = np.minimum(1, t / 0.004)
    hammer = rng.normal(0, 1, n) * np.exp(-t * 90) * 0.15
    bb, aa = signal.butter(2, [400, 3000], btype='band', fs=SR)
    y = (y * att + signal.lfilter(bb, aa, hammer)) * vel
    rel = int(0.3 * SR); y[-rel:] *= np.linspace(1, 0, rel)
    return y * 0.09

def pad(ms, dur, vol=1.0):
    """Alçak yaylı katmanı: akortsuz testere dalgaları, yumuşak süzgeç, yavaş giriş/çıkış."""
    n = int(dur * SR); t = np.arange(n) / SR
    y = np.zeros(n)
    for m in ms:
        f = mtof(m)
        for det in (-7, 0, 6):
            ff = f * 2 ** (det / 1200)
            ph = rng.uniform(0, 1)
            y += signal.sawtooth(2 * np.pi * ff * t + ph * 6.28) * (1 + 0.15 * np.sin(2 * np.pi * 0.2 * t + ph * 6))
    b, a = signal.butter(2, 900, fs=SR)
    y = signal.lfilter(b, a, y)
    a_ = int(1.6 * SR); r_ = int(1.8 * SR)
    env = np.ones(n); env[:a_] = np.linspace(0, 1, a_) ** 2; env[-r_:] *= np.linspace(1, 0, r_) ** 2
    return y * env * 0.012 * vol

def wind(dur):
    n = int(dur * SR); t = np.arange(n) / SR
    w = rng.normal(0, 1, n)
    b, a = signal.butter(2, [180, 900], btype='band', fs=SR)
    w = signal.lfilter(b, a, w)
    mod = 0.5 + 0.5 * np.sin(2 * np.pi * 0.05 * t) * np.sin(2 * np.pi * 0.013 * t + 1)
    return w * mod * 0.025

def whistle(dur=3.5):
    """Çok uzak buharlı düdük (iki ses, nefesli)."""
    n = int(dur * SR); t = np.arange(n) / SR
    y = np.zeros(n)
    for f in (466.0, 587.0):
        vib = 1 + 0.004 * np.sin(2 * np.pi * 5 * t)
        for k, amp in ((1, 1), (2, 0.25), (3, 0.08)):
            y += amp * np.sin(2 * np.pi * f * k * np.cumsum(vib) / SR)
    breath = rng.normal(0, 1, n); b, a = signal.butter(2, [400, 2000], btype='band', fs=SR)
    y += signal.lfilter(b, a, breath) * 0.8
    env = np.minimum(1, t / 0.4) * np.minimum(1, (dur - t) / 1.2)
    b, a = signal.butter(2, 1400, fs=SR)                 # uzaklık: tizler kaybolur
    return signal.lfilter(b, a, y * env) * 0.02

def reverb(x, secs=2.8, mix=0.32, seed=0):
    """Sentetik oda/salon yankısı (stereo, karartılmış kuyruk)."""
    r = np.random.default_rng(seed)
    n = int(secs * SR); t = np.arange(n) / SR
    outs = []
    for ch in range(2):
        ir = r.normal(0, 1, n) * np.exp(-t * 6.9 / secs)
        b, a = signal.butter(1, 3500, fs=SR); ir = signal.lfilter(b, a, ir)
        ir[:int(0.012 * SR)] = 0
        ir /= np.sqrt(np.sum(ir ** 2))
        outs.append(signal.fftconvolve(x[:, ch], ir)[:len(x)])
    wet = np.stack(outs, 1)
    return x * (1 - mix) + wet * mix * 1.6

def place(buf, sig, start, pan=0.0, gain=1.0):
    i = int(start * SR)
    if i >= len(buf): return
    sig = sig[: len(buf) - i]
    l = np.cos((pan + 1) * np.pi / 4); r_ = np.sin((pan + 1) * np.pi / 4)
    buf[i:i + len(sig), 0] += sig * l * gain
    buf[i:i + len(sig), 1] += sig * r_ * gain

# ------------------------------------------------------------------ beste
BPM = 72; BEAT = 60 / BPM; BAR = 4 * BEAT
CH = [  # akor sesleri (bas, 2, 3, 4, 5) — Am | Am/G | Fmaj7 | Esus4→E | Am | C | Dm7 | E
    (45, 52, 57, 60, 64), (43, 52, 57, 60, 64), (41, 48, 53, 57, 64), (40, 47, 52, 57, 62),
    (45, 52, 57, 60, 64), (48, 55, 60, 64, 67), (50, 57, 60, 65, 69), (40, 47, 52, 56, 59),
]
PADV = [(57, 60, 64), (55, 60, 64), (53, 57, 64), (52, 56, 59), (57, 60, 64), (55, 60, 64), (53, 57, 62), (52, 56, 59)]
MEL = [
    [(0, 76, 1.5), (1.5, 74, 0.5), (2, 72, 2)], [(0, 71, 1), (1, 72, 1), (2, 69, 2)],
    [(0, 72, 1.5), (1.5, 69, 0.5), (2, 65, 2)], [(0, 69, 2), (2, 68, 1), (3, 71, 1)],
    [(0, 76, 1.5), (1.5, 74, 0.5), (2, 72, 1), (3, 74, 1)], [(0, 79, 2), (2, 76, 2)],
    [(0, 77, 1.5), (1.5, 76, 0.5), (2, 74, 2)], [(0, 71, 2), (2, 68, 1), (3, 64, 1)],
]
PATTERN = [0, 2, 3, 4, 1, 3, 4, 3]   # sekizlik parmak deseni (bas, ...); 5. vuruşta ikinci bas
BARS = 24
LOOP = BARS * BAR
TAIL = 6.0
mix = np.zeros((int((LOOP + TAIL) * SR), 2))

for bar in range(BARS):
    c = bar % 8; cyc = bar // 8; t0 = bar * BAR
    ch = CH[c]
    # E sus4 → E: ölçünün ikinci yarısında G# çözülür
    for k, idx in enumerate(PATTERN):
        notes = ch
        if c == 3 and k >= 4: notes = (40, 47, 52, 56, 59)
        m = notes[idx]
        swing = rng.normal(0, 0.008)                  # insan eli: zamanlama ve vuruş gücü oynar
        vel = (0.95 if k in (0, 4) else 0.6) * rng.uniform(0.85, 1.05)
        if cyc == 0 and bar < 1: vel *= 0.8 + 0.2 * k / 8
        place(mix, guitar(m, 3.0, vel, 0.35 + 0.3 * (k in (0, 4))), t0 + k * BEAT / 2 + swing, pan=-0.25)
    if cyc >= 1:
        for (b, m, d) in MEL[c]:
            v = rng.uniform(0.7, 0.9)
            if cyc == 2: m2 = m + (12 if c in (1, 5) and b == 0 else 0)
            else: m2 = m
            place(mix, piano(m2, max(2.5, d * BEAT + 1.8), v), t0 + b * BEAT + rng.normal(0, 0.01), pan=0.3)
            if cyc == 2 and d >= 2:                   # son turda alttan üçlü eşlik
                place(mix, piano(m2 - 4 if c in (0, 4, 7) else m2 - 3, max(2.5, d * BEAT + 1.5), v * 0.5), t0 + b * BEAT + 0.02, pan=0.35)
        place(mix, pad(PADV[c], BAR + 1.8, 0.6 if cyc == 1 else 1.0), t0 - 0.4, pan=0.0)
place(mix, wind(LOOP + TAIL), 0, pan=0.0)
place(mix, whistle(3.8), 9 * BAR + 0.5, pan=0.7, gain=1.0)

mix = reverb(mix, 2.8, 0.33)
# dikişsiz döngü: kuyruğu başa katla
tail = mix[int(LOOP * SR):]
mix = mix[: int(LOOP * SR)]
mix[: len(tail)] += tail
# yumuşak sınırlayıcı + normalize
mix = np.tanh(mix / np.max(np.abs(mix)) * 1.4) / np.tanh(1.4) * 0.85
wav = os.path.join(OUT, "menu_music_tmp.wav")
from scipy.io import wavfile
wavfile.write(wav, SR, (mix * 32767).astype(np.int16))
subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", wav, "-c:a", "libvorbis", "-q:a", "5", os.path.join(OUT, "menu_music.ogg")], check=True)
os.remove(wav)

# ------------------------------------------------------------------ arayüz sesleri
def save(name, x, stereo=False):
    x = x / max(1e-6, np.max(np.abs(x))) * 0.8
    wavfile.write(os.path.join(OUT, name + ".wav"), SR, (x * 32767).astype(np.int16))

def env_exp(n, rate): return np.exp(-np.arange(n) / SR * rate)

# hover: kısa, yumuşak tahta "tık" + çok hafif metal tını
n = int(0.09 * SR); t = np.arange(n) / SR
nz = rng.normal(0, 1, n); b, a = signal.butter(2, [1800, 5000], btype='band', fs=SR)
hov = signal.lfilter(b, a, nz) * env_exp(n, 160) * 0.5 + np.sin(2 * np.pi * 1320 * t) * env_exp(n, 55) * 0.25
save("ui_hover", hov)

# click: eski şalter / kol "klak" — keskin tık + alçak gümleme + kısa metal çınlaması
n = int(0.35 * SR); t = np.arange(n) / SR
nz = rng.normal(0, 1, n)
b, a = signal.butter(2, [2000, 7000], btype='band', fs=SR)
tick = signal.lfilter(b, a, nz) * env_exp(n, 220)
thump = np.sin(2 * np.pi * (110 + 60 * env_exp(n, 40)) * t) * env_exp(n, 22) * 0.9
ring = sum(np.sin(2 * np.pi * f * t) * env_exp(n, d) * g for f, d, g in ((1180, 18, 0.18), (2750, 30, 0.1), (4100, 45, 0.05)))
tick2 = np.zeros(n); i2 = int(0.045 * SR); tick2[i2:] = tick[: n - i2] * 0.45   # kolun ikinci oturması
clk = tick + tick2 + thump + ring
save("ui_click", clk)

# back: daha yumuşak, kalın tık
n = int(0.25 * SR); t = np.arange(n) / SR
b, a = signal.butter(2, [900, 3500], btype='band', fs=SR)
bk = signal.lfilter(b, a, rng.normal(0, 1, n)) * env_exp(n, 180) + np.sin(2 * np.pi * (90 + 40 * env_exp(n, 30)) * t) * env_exp(n, 25) * 0.8
save("ui_back", bk)

# open: kısa buhar fısıltısı (panel açılınca)
n = int(0.45 * SR); t = np.arange(n) / SR
st = rng.normal(0, 1, n); out = np.zeros(n)
for i, fc in enumerate(np.linspace(900, 3200, 8)):
    seg = slice(i * n // 8, (i + 1) * n // 8 + 1)
b, a = signal.butter(2, [1200, 6000], btype='band', fs=SR)
op = signal.lfilter(b, a, st) * np.sin(np.pi * np.minimum(1, t / 0.45)) ** 1.5 * 0.6
save("ui_open", op)

# confirm (OYNA / OYUNU BAŞLAT): kalın piyano akoru + alçak gümleme + uzak düdük kuyruğu
dur = 3.2
conf = np.zeros((int(dur * SR), 2))
for m, v in ((33, 0.9), (45, 0.8), (52, 0.7), (57, 0.6), (60, 0.55), (64, 0.5)):
    place(conf, piano(m, dur, v), 0.0 + (m - 33) * 0.0025, pan=0.0)
n = len(conf); t = np.arange(n) / SR
boom = np.sin(2 * np.pi * (55 + 30 * env_exp(n, 15)) * t) * env_exp(n, 4) * 0.35
conf[:, 0] += boom; conf[:, 1] += boom
conf = reverb(conf, 2.2, 0.35, seed=3)
c = conf / np.max(np.abs(conf)) * 0.85
wavfile.write(os.path.join(OUT, "ui_confirm.wav"), SR, (c * 32767).astype(np.int16))
print("BRAKEMAN music OK:", sorted(os.listdir(OUT)))
