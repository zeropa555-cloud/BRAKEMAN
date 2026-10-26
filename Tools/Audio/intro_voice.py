# BRAKEMAN intro seslendirmesi: Piper (yapay sinir ağı TTS, robotik değil) + işleme.
#   Anlatıcı: en-us-ryan-high (yavaş, sıcak, hafif yankı)   Telsiz: en-us-lessac-medium (bant geçiren, cızırtı, kopmalar)
# Kullanım: python intro_voice.py <piper ses klasörü> <çıktı klasörü>
import sys, os, json, subprocess, wave
import numpy as np
from scipy import signal
from scipy.io import wavfile

VDIR, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
SR = 44100
rng = np.random.default_rng(3)

LINES = [
    ("radio", "If anyone can hear this... this is the Last Stop. Repeat... this is the Last Stop. We are still here.",
     "...bunu duyan varsa... burası Son Durak. Tekrarlıyorum... burası Son Durak. Hâlâ buradayız."),
    ("narr", "It rose from the mines that autumn. A gray fog. Slow... patient. It never stopped.",
     "O sonbahar madenlerden yükseldi. Gri bir sis. Ağır... sabırlı. Hiç durmadı."),
    ("narr", "Whatever it touched, it kept. The dogs came back first. Then... the people.",
     "Neye dokunduysa onu aldı. Önce köpekler geri döndü. Sonra... insanlar."),
    ("narr", "The roads are gone. The rails are all we have left. That, and one old engine that still remembers how to run.",
     "Yollar artık yok. Elimizde sadece raylar kaldı. Bir de hâlâ koşmayı hatırlayan yaşlı bir lokomotif."),
    ("narr", "An engineer. A stoker. A switchman. A rifleman. And someone to keep us fed.",
     "Bir makinist. Bir ateşçi. Bir makasçı. Bir nişancı. Ve bizi doyuracak biri."),
    ("radio", "The fog is moving south. Do not stop for long. And whatever happens... do not let the fire die.",
     "...sis güneye ilerliyor. Uzun süre durmayın. Ve ne olursa olsun... ateşin sönmesine izin vermeyin."),
    ("narr", "Keep the fire burning. And don't look back.",
     "Ateşi canlı tutun. Ve arkanıza bakmayın."),
]

def tts(model, text, length, path):
    subprocess.run(["python3", "-m", "piper", "-m", os.path.join(VDIR, model), "-f", path,
                    "--length-scale", str(length), "--sentence-silence", "0.45", "--noise-scale", "0.6", "--noise-w", "0.75"],
                   input=text.encode(), check=True, capture_output=True)
    sr, x = wavfile.read(path)
    x = x.astype(np.float64) / 32768
    return signal.resample_poly(x, SR, sr)

def reverb(x, secs, mix, seed=1):
    r = np.random.default_rng(seed); n = int(secs * SR); t = np.arange(n) / SR
    ir = r.normal(0, 1, n) * np.exp(-t * 6.9 / secs); b, a = signal.butter(1, 2500, fs=SR); ir = signal.lfilter(b, a, ir)
    ir[:int(0.015 * SR)] = 0; ir /= np.sqrt(np.sum(ir ** 2))
    wet = signal.fftconvolve(x, ir)[:len(x) + n]
    wet = np.pad(wet, (0, len(x) + n - len(wet)))
    y = np.zeros(len(x) + n); y[:len(x)] += x * (1 - mix); y += wet * mix
    return y

def narrator(x):
    # sıcaklık: hafif alçak raf yükseltme, tizleri yumuşat, küçük oda yankısı
    b, a = signal.butter(2, 7500, fs=SR); x = signal.lfilter(b, a, x)
    lo = signal.lfilter(*signal.butter(2, 220, fs=SR), x); x = x + 0.35 * lo
    x = np.tanh(x * 1.6) / np.tanh(1.6)
    x = np.concatenate([np.zeros(int(0.15 * SR)), x])
    return reverb(x, 1.6, 0.14)

def radio(x):
    b, a = signal.butter(4, [320, 3200], btype='band', fs=SR); x = signal.lfilter(b, a, x)
    x = np.tanh(x * 4.0) * 0.6                                   # aşırı yüklenmiş eski hoparlör
    n = len(x); t = np.arange(n) / SR
    am = 1 - 0.12 * (0.5 + 0.5 * np.sin(2 * np.pi * 0.7 * t + 1)) # sinyal gidip gelir
    for _ in range(4):                                            # kısa kopmalar
        s = rng.integers(int(0.5 * SR), max(int(0.6 * SR), n - int(0.5 * SR))); L = int(rng.uniform(0.04, 0.12) * SR)
        am[s:s + L] *= 0.15
    x = x * am
    st = rng.normal(0, 1, n); st = signal.lfilter(*signal.butter(2, [800, 6000], btype='band', fs=SR), st)
    crackle = (rng.random(n) < 0.0009) * rng.normal(0, 1, n) * 3
    x = x + st * 0.035 + crackle * 0.05
    pad = int(0.35 * SR)
    stp = signal.lfilter(*signal.butter(2, [800, 6000], btype='band', fs=SR), rng.normal(0, 1, pad)) * 0.05
    return np.concatenate([stp, x, stp[::-1]])

meta = []
for i, (who, en, tr) in enumerate(LINES):
    tmp = os.path.join(OUT, f"_tmp{i}.wav")
    if who == "radio": y = radio(tts("en-us-lessac-medium.onnx", en, 1.1, tmp))
    else: y = narrator(tts("en-us-ryan-high.onnx", en, 1.18, tmp))
    os.remove(tmp)
    y = y / np.max(np.abs(y)) * 0.85
    name = f"intro_line{i + 1}"
    wavfile.write(os.path.join(OUT, name + ".wav"), SR, (y * 32767).astype(np.int16))
    meta.append({"clip": name, "who": who, "en": en, "tr": tr, "len": round(len(y) / SR, 2)})
    print(name, who, round(len(y) / SR, 2))
json.dump(meta, open(os.path.join(OUT, "intro_lines.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
