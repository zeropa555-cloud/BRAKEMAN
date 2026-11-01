# VARKHUN yazısına ALEV efekti (Blender karelerinin üstüne, sonradan): yazı maskesinden yükselen 2B ateş simülasyonu.
#  - yanma cephesi soldan sağa geçerken harflerden alev patlar (front.json: cephenin ekran konumu)
#  - sonra harflerin üstünde sakin, titreyen alevler + yükselen közler + sıcak parlama
# Kullanım: python fire_post.py <kare klasörü> <çıktı klasörü> <son kare> [ignite0 ignite1]
import sys, os, json, math
import numpy as np
from PIL import Image
from scipy import ndimage

SRC, OUT, END = sys.argv[1], sys.argv[2], int(sys.argv[3])
IG0 = int(sys.argv[4]) if len(sys.argv) > 4 else 100
IG1 = int(sys.argv[5]) if len(sys.argv) > 5 else 140
os.makedirs(OUT, exist_ok=True)
front = json.load(open(os.path.join(SRC, "front.json"))) if os.path.exists(os.path.join(SRC, "front.json")) else {}
rng = np.random.default_rng(4)

first = Image.open(os.path.join(SRC, "logo_0001.png"))
W, H = first.size
SW, SH = W // 2, H // 2                     # simülasyon ızgarası (yarım çözünürlük)
yy, xx = np.mgrid[0:SH, 0:SW].astype(np.float32)
K = SW / 320.0          # 640x360 render'da ayarlandı; çözünürlük büyüyünce alev de orantılı büyüsün

# kaydırılan gürültü alanları (rüzgâr / titreme)
def noise_field(h, w, scale, seed):
    r = np.random.default_rng(seed).random((h // scale + 3, w // scale + 3)).astype(np.float32)
    return ndimage.zoom(r, scale, order=3)[:h, :w]
N1 = noise_field(SH * 3, SW, int(24 * K), 1); N2 = noise_field(SH * 3, SW, int(9 * K), 2); N3 = noise_field(SH * 3, SW, int(5 * K), 3)

# ateş renk rampası
RAMP = np.array([[0, 0, 0], [0.45, 0.04, 0.0], [0.95, 0.28, 0.02], [1.0, 0.62, 0.12], [1.0, 0.88, 0.5], [1.0, 0.97, 0.85]], np.float32)
RAMP_T = np.array([0, 0.18, 0.42, 0.68, 0.95, 1.4], np.float32)
def ramp(v):
    v = np.clip(v, 0, RAMP_T[-1])
    out = np.zeros(v.shape + (3,), np.float32)
    for c in range(3): out[..., c] = np.interp(v, RAMP_T, RAMP[:, c])
    return out

F = np.zeros((SH, SW), np.float32)
embers = []   # [x, y, vx, vy, life, max, size]  (tam çözünürlük pikseli)
last_mask = None

def load_mask(f):
    p = os.path.join(SRC, f"mask_{f:04d}.png")
    if not os.path.exists(p): return None
    m = np.asarray(Image.open(p).convert("L").resize((SW, SH), Image.BILINEAR), np.float32) / 255.0
    return m

for f in range(1, END + 1):
    beauty = np.asarray(Image.open(os.path.join(SRC, f"logo_{f:04d}.png")).convert("RGB"), np.float32) / 255.0
    m = load_mask(f)
    if m is not None: last_mask = m
    t = f / 24.0
    src = np.zeros_like(F)
    if last_mask is not None and f >= IG0:
        fu = front.get(str(f), {}).get("front_u", 1.2)
        fpx = fu * SW
        wob = (N2[(np.arange(SH) + int(t * 40 * K)) % N2.shape[0], 0] - 0.5) * 18 * K
        reveal = np.clip((fpx + wob[:, None] - xx) / (6.0 * K), 0, 1)
        lit = last_mask * reveal
        burning = f <= IG1 + 3
        band = last_mask * np.exp(-np.abs(fpx - xx) / (10.0 * K)) * (1.0 if burning else 0.0)
        # cephe geçtikten sonra alevler yavaşça sakinleşir ama hiç sönmez
        calm = 0.45 + 0.3 * math.exp(-max(0.0, f - IG1) / 14.0)
        flick = 0.55 + 0.9 * N3[(yy.astype(int) + int(t * 90 * K)) % N3.shape[0], xx.astype(int)]
        # alev en çok harflerin üst kenarından çıksın
        top = np.clip(lit - np.roll(lit, -int(round(3 * K)), axis=0), 0, 1)
        src = (lit * 0.07 + top * 0.5) * calm * flick + band * 1.1
    # ---- adveksiyon: yukarı akış + yanal dalgalanma
    for sub in range(2):
        ts = t + sub * 0.02
        dx = ((N1[(yy.astype(int) + int(ts * 55 * K)) % N1.shape[0], xx.astype(int)] - 0.5) * 3.2
              + (N2[(yy.astype(int) + int(ts * 120 * K)) % N2.shape[0], xx.astype(int)] - 0.5) * 1.6) * K
        dy = (1.45 + 0.6 * N3[(yy.astype(int) + int(ts * 70 * K)) % N3.shape[0], xx.astype(int)]) * K
        F = ndimage.map_coordinates(F, [yy + dy, xx - dx], order=1, mode='constant')
        F = F * 0.86 + src * 0.5
    F = ndimage.gaussian_filter(F, 0.6 * K)
    # sıcaklık yükseldikçe soğusun (alev ucu kızıl)
    col = ramp(F * 1.0)
    glow = ndimage.gaussian_filter(col, (8 * K, 8 * K, 0)) * 0.55
    fire = col + glow
    # harflerin üstünde alev yarı saydam kalsın: yazı okunsun
    if last_mask is not None:
        fire *= (1.0 - 0.55 * ndimage.gaussian_filter(last_mask, 1.0 * K))[..., None]
    fire_full = np.asarray(Image.fromarray(np.clip(fire * 255 / 2.5, 0, 255).astype(np.uint8)).resize((W, H), Image.BILINEAR), np.float32) / 255.0 * 2.5

    # ---- közler
    if f >= IG0 and last_mask is not None:
        ys, xs = np.nonzero(src > 0.25)
        n_new = min(len(xs), int(rng.random() < 0.6) if f > IG1 + 3 else 3)
        for i in rng.choice(len(xs), n_new, replace=False) if len(xs) else []:
            life = rng.uniform(0.7, 1.6)
            embers.append([xs[i] * 2.0 + rng.uniform(-2, 2) * K, ys[i] * 2.0, rng.uniform(-10, 10) * K, rng.uniform(-110, -55) * K, life, life, rng.uniform(0.5, 1.0)])
    em_layer = np.zeros((H, W), np.float32)
    alive = []
    for e in embers:
        e[4] -= 1 / 24
        if e[4] <= 0: continue
        e[2] += rng.normal(0, 18) * K / 24; e[0] += e[2] / 24; e[1] += e[3] / 24; e[3] *= 0.99
        x, y = int(e[0]), int(e[1])
        if 0 <= x < W and 0 <= y < H:
            a = (e[4] / e[5]) ** 0.7
            em_layer[y, x] += a * 5.0 * e[6]
        alive.append(e)
    embers = alive
    em = ndimage.gaussian_filter(em_layer, 0.9 * K) * K * K
    em_rgb = np.stack([em * 1.0, em * 0.55, em * 0.15], -1) + ndimage.gaussian_filter(np.stack([em, em * 0.4, em * 0.08], -1), (4 * K, 4 * K, 0)) * 1.2

    add = fire_full + em_rgb
    out = 1 - (1 - beauty) * (1 - np.clip(add, 0, 1)) + np.clip(add - 1, 0, None) * 0.25   # ekran karışımı + aşırı parlak taşma
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, f"final_{f:04d}.png"))
    if f % 20 == 0: print("post", f, flush=True)
print("bitti")
