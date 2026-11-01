# BRAKEMAN oyun içi TELSİZ anonsları: Piper (en-us-lessac-medium, introdaki "Son Durak" telsizcisi) + telsiz işleme.
# Kullanım: python radio_voice.py <piper ses klasörü> <çıktı klasörü>   → radio_<anahtar>.wav (+ ffmpeg ile .ogg)
import sys, os, subprocess
import numpy as np
from scipy import signal
from scipy.io import wavfile

VDIR, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
SR = 44100
rng = np.random.default_rng(11)

# anahtar, İngilizce (ses), Türkçe (altyazı — RadioChatter.cs ile aynı)
LINES = [
    ("start", "Train, this is the Last Stop. We read you. Keep that engine moving... and bring everyone home."),
    ("fog150", "Fog is a hundred and fifty meters behind you. Don't slow down."),
    ("fog80", "Eighty meters. It's gaining on you. More coal, more speed!"),
    ("fog40", "It's right behind you! Full throttle, now!"),
    ("caught", "It has the last car! Everyone forward, get out of there!"),
    ("loot", "Settlement ahead. Grab what you can... and don't let the train out of your sight."),
    ("junction_loot", "Switch thrown. You're leaving the main line. Slow down."),
    ("junction_main", "Staying on the main line. Good. Keep going."),
    ("derail", "Wrong track! Brace yourselves!"),
    ("debris_ahead", "Debris on the tracks ahead! Brake, brake!"),
    ("debris", "The line is blocked. Get out there and clear it. Quickly."),
    ("tunnel", "Entering the tunnel. Lights on... they come from above."),
    ("giant", "Something big is following you. Everyone, to the rear car!"),
    ("storm", "Storm's rolling in. Hold on to something... and watch the lightning."),
    ("surge", "The fog is surging! Whatever you've got, give it everything!"),
    ("leak", "You've got a steam leak in the cab. Wrap that pipe before the pressure's gone."),
    ("fire", "Fire on board! Get the sand, put it out!"),
    ("wagon_lost", "We lost a car... God help them."),
    ("overheat", "Your boiler's overheating! Ease off the coal!"),
    ("lurkers", "Careful in those houses. Something's breathing in there."),
    ("safe", "You made it to a safe zone. The fog can't reach you here. Rest while you can."),
    ("win", "Train... we see you. Welcome to the Last Stop. You made it."),
    ("lose", "Train, do you copy? ... Train? ... Come in..."),
]

def tts(text, path):
    subprocess.run(["python3", "-m", "piper", "-m", os.path.join(VDIR, "en-us-lessac-medium.onnx"), "-f", path,
                    "--length-scale", "1.07", "--sentence-silence", "0.35", "--noise-scale", "0.6", "--noise-w", "0.75"],
                   input=text.encode(), check=True, capture_output=True)
    sr, x = wavfile.read(path)
    x = x.astype(np.float64) / 32768
    return signal.resample_poly(x, SR, sr)

def band(x, lo, hi, order=4):
    return signal.lfilter(*signal.butter(order, [lo, hi], btype='band', fs=SR), x)

def squelch(sec, level):
    n = int(sec * SR)
    return band(rng.normal(0, 1, n), 900, 6000, 2) * level * np.linspace(1, 0.6, n)

def click():
    n = int(0.03 * SR); t = np.arange(n) / SR
    return np.sin(2 * np.pi * 1700 * t) * np.exp(-t * 160) * 0.35

def radio(x):
    x = band(x, 320, 3200)
    x = np.tanh(x * 4.0) * 0.6
    n = len(x); t = np.arange(n) / SR
    am = 1 - 0.1 * (0.5 + 0.5 * np.sin(2 * np.pi * 0.6 * t + 1))
    for _ in range(max(1, n // (SR * 2))):          # ara sıra kısa kopma
        s = rng.integers(int(0.4 * SR), max(int(0.5 * SR), n - int(0.4 * SR))); L = int(rng.uniform(0.03, 0.08) * SR)
        am[s:s + L] *= 0.25
    x = x * am
    st = band(rng.normal(0, 1, n), 800, 6000, 2)
    crackle = (rng.random(n) < 0.0008) * rng.normal(0, 1, n) * 3
    x = x + st * 0.03 + crackle * 0.05
    # bas-konuş: tık + kısa hışırtı, sonunda bırakma tıkı + hışırtı kuyruğu
    return np.concatenate([click(), squelch(0.18, 0.06), x, squelch(0.12, 0.05), click() * 0.7, squelch(0.25, 0.03)])

for key, en in LINES:
    tmp = os.path.join(OUT, f"_tmp_{key}.wav")
    y = radio(tts(en, tmp))
    os.remove(tmp)
    y = y / np.max(np.abs(y)) * 0.8
    path = os.path.join(OUT, f"radio_{key}.wav")
    wavfile.write(path, SR, (y * 32767).astype(np.int16))
    print(key, f"{len(y) / SR:.2f}s")
