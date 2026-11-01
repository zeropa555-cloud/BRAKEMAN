# BRAKEMAN logo sesi (6.25 sn animasyon + yankı kuyruğu): uğultu, parça başına "vuşş" + metal tıngırtı,
# logo tamamlanınca derin gong + bum, ışık süzülürken parıltı (yükselen çan sesleri).
# Zamanlama logo_anim.py ile aynı: parça r → başlar 10 + r*3.4. kare, 26 kare sürer (24 fps).
import sys, numpy as np
from scipy import signal
from scipy.io import wavfile
OUT = sys.argv[1]
SR = 44100; DUR = 9.4
N = int(SR * DUR); t = np.arange(N) / SR
rng = np.random.default_rng(9)
mix = np.zeros((N, 2))

def place(x, at, gain=1.0, pan=0.0):
    i = int(at * SR); n = min(len(x), N - i)
    if n <= 0: return
    l = np.cos((pan + 1) * np.pi / 4); r = np.sin((pan + 1) * np.pi / 4)
    mix[i:i + n, 0] += x[:n] * gain * l * 1.41; mix[i:i + n, 1] += x[:n] * gain * r * 1.41

def env(n, a, d):
    e = np.ones(n); A = int(a * SR); e[:A] = np.linspace(0, 1, A) if A > 0 else 1
    return e * np.exp(-np.maximum(0, np.arange(n) / SR - a) / d)

# 1) alttan gelen uğultu (0.2 → 4 sn kabarır)
n = int(4.6 * SR); tt = np.arange(n) / SR
drone = (np.sin(2 * np.pi * 41 * tt) + 0.6 * np.sin(2 * np.pi * 61.5 * tt + 1) + 0.3 * np.sin(2 * np.pi * 82 * tt)) \
        * (0.5 + 0.5 * np.sin(2 * np.pi * 0.3 * tt))
noise = signal.lfilter(*signal.butter(2, 180, fs=SR), rng.normal(0, 1, n)) * 2.5
drone = (drone * 0.5 + noise) * np.clip(tt / 3.2, 0, 1) ** 2 * np.clip((4.6 - tt) / 0.6, 0, 1)
place(drone, 0.2, 0.28)

# 2) parça başına vuşş + tıngırtı
order_angles = np.linspace(-0.8, 0.8, 18)
for r in range(18):
    st = (10 + r * 3.4) / 24; land = st + 26 * 0.55 / 24
    n = int(0.55 * SR); tt = np.arange(n) / SR
    wh = rng.normal(0, 1, n)
    f0 = 600 + 1800 * (tt / tt[-1])                                    # yükselen hava sesi
    b, a = signal.butter(2, [400, 3500], btype='band', fs=SR); wh = signal.lfilter(b, a, wh)
    wh *= np.sin(np.pi * tt / tt[-1]) ** 2
    place(wh, st, 0.10, pan=float(order_angles[r % 18]))
    n = int(0.9 * SR); tt = np.arange(n) / SR
    base = rng.uniform(900, 1500)
    tink = sum(np.sin(2 * np.pi * base * k * tt + rng.uniform(0, 6)) * np.exp(-tt * (9 + 4 * k)) / k for k in (1, 2.76, 5.4, 8.93))
    place(tink * env(n, 0.002, 0.5), land, 0.06, pan=float(order_angles[r % 18]) * 0.7)

# 3) tamamlanınca: bum + gong (≈ 3.9 sn)
done = 3.9
n = int(3.5 * SR); tt = np.arange(n) / SR
boom = np.sin(2 * np.pi * (52 * np.exp(-tt * 3) + 34) * tt) * np.exp(-tt * 2.4)
boom += signal.lfilter(*signal.butter(2, 120, fs=SR), rng.normal(0, 1, n)) * np.exp(-tt * 6) * 3
place(boom, done, 0.75)
gong = np.zeros(n)
for k, (m, d) in enumerate([(1, 2.8), (2.32, 2.2), (3.01, 1.8), (4.17, 1.2), (5.43, 0.9), (6.8, 0.6)]):
    gong += np.sin(2 * np.pi * 98 * m * tt + k) * np.exp(-tt / d) / (1 + k * 0.6)
gong *= (1 + 0.08 * np.sin(2 * np.pi * 4.5 * tt))
place(gong * env(n, 0.01, 10), done + 0.02, 0.22)

# 4) ışık süzülmesi: yükselen parıltı (3.6 → 5.3 sn)
for i in range(14):
    at = 3.6 + i * 0.12
    n = int(1.6 * SR); tt = np.arange(n) / SR
    f = 1400 * 2 ** (i / 9)
    bell = (np.sin(2 * np.pi * f * tt) + 0.4 * np.sin(2 * np.pi * f * 2.01 * tt) + 0.2 * np.sin(2 * np.pi * f * 3.02 * tt)) * np.exp(-tt * 3)
    place(bell * env(n, 0.004, 0.6), at, 0.035 * np.sin(np.pi * (i + 1) / 15), pan=-0.7 + 1.4 * i / 13)

# 5) VARKHUN alev alır (4.17 → 5.83 sn soldan sağa), sonra çıtırdayarak yanmaya devam eder
ig0, ig1 = 100 / 24, 140 / 24
n = int((DUR - ig0) * SR); tt = np.arange(n) / SR
roar = signal.lfilter(*signal.butter(2, [120, 2600], btype='band', fs=SR), rng.normal(0, 1, n))
lfo = 0.75 + 0.25 * signal.lfilter(*signal.butter(1, 3, fs=SR), rng.normal(0, 1, n)) * 6
swell = np.clip(tt / 0.25, 0, 1) * (0.55 + 0.45 * np.exp(-np.maximum(0, tt - (ig1 - ig0)) / 1.2))
roar *= lfo * swell * np.clip((DUR - ig0 - tt) / 1.0, 0, 1)
pan_l = np.clip(-1 + 2 * tt / (ig1 - ig0), -1, 1)                       # alev soldan sağa yürür
place(roar * (1 - pan_l) / 2, ig0, 0.22, pan=-0.8); place(roar * (1 + pan_l) / 2, ig0, 0.22, pan=0.8)
whoomp = np.sin(2 * np.pi * (70 * np.exp(-tt * 6) + 40) * tt) * np.exp(-tt * 5)
place(whoomp[:int(1.2 * SR)], ig0 - 0.02, 0.4)
crk = np.zeros(n)
for _ in range(int((DUR - ig0) * 26)):
    i = rng.integers(0, n - 2000); L = rng.integers(60, 400)
    crk[i:i + L] += rng.normal(0, 1, L) * np.exp(-np.arange(L) / (L / 4)) * rng.uniform(0.3, 1.0)
crk = signal.lfilter(*signal.butter(2, 1500, btype='high', fs=SR), crk) * np.clip(tt / 0.4, 0, 1) * np.clip((DUR - ig0 - tt) / 1.0, 0, 1)
place(crk, ig0, 0.09, pan=0.15)

# yankı (büyük salon)
def reverb(x, secs=3.2, mix_=0.35, seed=2):
    r = np.random.default_rng(seed); n = int(secs * SR); tt = np.arange(n) / SR
    out = np.zeros_like(x)
    for ch in range(2):
        ir = r.normal(0, 1, n) * np.exp(-tt * 6.9 / secs)
        ir = signal.lfilter(*signal.butter(1, 4500, fs=SR), ir); ir[:int(0.02 * SR)] = 0; ir /= np.sqrt(np.sum(ir ** 2))
        out[:, ch] = signal.fftconvolve(x[:, ch], ir)[:len(x)]
    return x * (1 - mix_) + out * mix_
mix = reverb(mix)
mix *= np.clip((DUR - t) / 1.2, 0, 1)[:, None]                      # sonda yumuşak sönüş
mix = np.tanh(mix * 1.4) / np.tanh(1.4)
mix = mix / np.max(np.abs(mix)) * 0.9
wavfile.write(OUT, SR, (mix * 32767).astype(np.int16))
print("ok", DUR)
