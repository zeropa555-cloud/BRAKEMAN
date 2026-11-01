# BRAKEMAN açılış sahnesi (intro) setleri. town.py'nin mimari/eşya yardımcılarını kullanır.
#   Intro_Depot     : tuğla lokomotif deposu (ray boyunca 28 m, iki ucu açık, büyük kemerli kapılar, çatı feneri,
#                     tezgah, alet rafı, kömür yığını, variller, zincirli vinç, asma lambalar). Ray şeridi |x|<1.8 boş.
#   Intro_RadioRoom : telsiz odası köşesi — masa, lambalı eski radyo (parlayan kadran), mikrofon, kulaklık, harita,
#                     gaz lambası, kahve fincanı, sandalye, sisli pencere
#   Intro_Signal    : demir ray sinyali (kırmızı lamba, merdiven)
#   Intro_Platform  : küçük terk edilmiş durak: beton peron, saçak, bank, tabela, valizler
# Koordinatlar Unity ekseninde (x sağ, y yukarı, z ileri = ray boyunca). Kök = zemin.
import bpy, os, math, random

TOOLS = os.path.dirname(os.path.abspath(globals().get("__file__", r"D:\indirilenler\BRAKEMAN_Assets\tools\intro.py")))
OUT_INTRO = globals().get("OUT_DIR", r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Intro")
os.makedirs(OUT_INTRO, exist_ok=True)
g = dict(globals()); g["LIB_ONLY"] = True; g["OUT_DIR"] = OUT_INTRO; g["PREV_DIR"] = OUT_INTRO
src = open(globals().get("TOWN_PY", os.path.join(TOOLS, "town.py")), encoding="utf-8").read()
try:
    exec(src, g)
except SystemExit:
    pass
globals().update({k: v for k, v in g.items() if not k.startswith("__")})
OUT = OUT_INTRO
random.seed(21)

# ===================================================================== DEPO
def depot():
    W, L, H = 10.0, 28.0, 6.2
    hx, hz = W / 2, L / 2
    # zemin: ray şeridinin iki yanı (ray Unity'deki yol karolarından gelir)
    for s in (-1, 1):
        box((s * (1.8 + (hx - 1.8) / 2), 0.04, 0), (hx - 1.8, 0.08, L), CONC)
    # yan duvarlar: tuğla, sıra sıra yüksek pencereler (bazıları kırık / tahtalı)
    for s in (-1, 1):
        x = s * (hx - T / 2)
        wins = [(-hz + 3 + k * 4.4, 1.6, 1.8, 4.6) for k in range(6)]
        wall_x(x, -hz, hz, H, BRICK, wins)
        for k, (zc, w, y0, y1) in enumerate(wins):
            box((x, y1 + 0.1, zc), (T + 0.1, 0.2, w + 0.3), STONE)            # lento
            box((x + s * 0.12, y0 - 0.05, zc), (0.15, 0.1, w + 0.2), STONE)    # denizlik
            box((x, (y0 + y1) / 2, zc), (0.04, y1 - y0, w), GLASS)
            for j in range(1, 3): box((x - s * 0.02, y0 + j * (y1 - y0) / 3, zc), (0.05, 0.05, w), IRON)
            box((x - s * 0.02, (y0 + y1) / 2, zc), (0.05, y1 - y0, 0.05), IRON)
            if k in (1, 4):
                for yy in (2.4, 3.2, 4.0): box((x + s * 0.13, yy, zc), (0.04, 0.2, w + 0.3), WOODG)
        for k in range(7): box((x + s * 0.12, H / 2, -hz + 0.8 + k * 4.4), (0.22, H, 0.45), BRICKD)   # payandalar
    # uç duvarlar: büyük kemerli kapı boşlukları (5 m genişlik, 6 m yükseklik)
    DW, DH = 5.2, 5.4
    for s in (-1, 1):
        z = s * (hz - T / 2)
        for side in (-1, 1):
            box((side * (DW / 2 + (hx - DW / 2) / 2), H / 2, z), (hx - DW / 2, H, T), BRICK)
        box((0, (DH + H) / 2, z), (DW, H - DH, T), BRICK)
        for k in range(7):                                           # kemer taşları
            a = math.pi * k / 6
            box((math.cos(a) * (DW / 2 - 0.1), DH - 0.4 + math.sin(a) * 0.55, z + s * 0.05), (0.5, 0.4, T + 0.1), STONE)
        gable(-hx, hx, H, 2.4, z, T, BRICK)
        box((0, H + 1.0, z + s * 0.12), (1.4, 1.0, 0.05), WOODD)         # alınlık tabelası
        cylv(0, H + 1.0, H + 1.0, z + s * 0.16, 0.001, IRON)
    # açık kanatlar (ön uç: dışa açılmış ahşap kapılar)
    for side in (-1, 1):
        box((side * (DW / 2 + 0.05), DH / 2 - 0.1, hz + 1.3), (0.12, DH - 0.2, 2.6), WOODD)
        for yy in (1.0, 3.2): box((side * (DW / 2 + 0.12), yy, hz + 1.3), (0.04, 0.15, 2.5), IRON)
    # çatı: iki eğim + çatı feneri (havalandırma) + mahya
    e = 0.5; yr = H + 2.4
    for s in (-1, 1):
        slab((s * (hx + e), H - 0.15, -hz - e), (s * 1.3, yr - 0.45, -hz - e), (s * 1.3, yr - 0.45, hz + e), (s * (hx + e), H - 0.15, hz + e), 0.15, SLATE)
    box((0, yr - 0.1, 0), (2.8, 0.8, L - 2), WOODG)                         # fener gövdesi
    for s in (-1, 1): box((s * 1.41, yr - 0.1, 0), (0.04, 0.5, L - 2.4), GLASS)
    slab((-1.8, yr + 0.3, -hz + 0.6), (0, yr + 0.85, -hz + 0.6), (0, yr + 0.85, hz - 0.6), (-1.8, yr + 0.3, hz - 0.6), 0.1, SLATE)
    slab((1.8, yr + 0.3, -hz + 0.6), (1.8, yr + 0.3, hz - 0.6), (0, yr + 0.85, hz - 0.6), (0, yr + 0.85, -hz + 0.6), 0.1, SLATE)
    for k in range(8):                                                       # demir makaslar (çatı kirişleri)
        z = -hz + 1.8 + k * 3.5
        cyl((-hx + 0.3, H - 0.2, z), (0, yr - 0.6, z), 0.06, IRON, 6)
        cyl((hx - 0.3, H - 0.2, z), (0, yr - 0.6, z), 0.06, IRON, 6)
        cyl((-hx + 0.3, H - 0.2, z), (hx - 0.3, H - 0.2, z), 0.05, IRON, 6)
    # bacadan çıkış davlumbazı (lokomotif bacasının üstü, depo önünden 8 m içeride)
    cylv(0, H + 0.5, yr + 2.2, hz - 9.2, 0.45, IRON, r2=0.35, v=12)
    cylv(0, H - 0.6, H + 0.5, hz - 9.2, 0.9, IRON, r2=0.45, v=12)
    # iç donanım (ray şeridinden uzak, yanlarda)
    box((-hx + 0.6, 0.5, -6), (0.8, 0.9, 3.5), WOODD); box((-hx + 0.6, 0.97, -6), (0.85, 0.05, 3.6), IRON)   # tezgah
    for k in range(3): box((-hx + 0.45, 1.25, -7 + k * 0.6), (0.2, 0.3, 0.25), random.choice([RED, BLUE, RUST]))
    box((-hx + 0.25, 2.0, -6), (0.05, 1.2, 3.4), WOODG)                       # alet panosu
    for k in range(9): cyl((-hx + 0.3, 1.5, -7.5 + k * 0.38), (-hx + 0.3, 2.3, -7.5 + k * 0.38), 0.02, CHROME, 5)
    for i in range(16):                                                       # kömür yığını
        sphere((hx - 1.2 + random.uniform(-0.6, 0.4), random.uniform(0.1, 0.9), -hz + 3 + random.uniform(-1.5, 1.5)), random.uniform(0.4, 0.8), COAL, (1, 0.6, 1))
    for k in range(4): barrel(hx - 0.6 - (k % 2) * 0.65, 4 + (k // 2) * 0.65, random.choice([RUST, BLUE, RUST]))
    barrel(hx - 0.7, 6.0, RUST, True)
    for k in range(3): crate_stack(-hx + 0.7, 4 + k * 0.7, 1 + k % 2)
    # zincirli vinç
    box((0, H - 0.3, -2), (W - 0.6, 0.3, 0.3), IRON)
    cyl((0.0, H - 0.45, -2), (0.0, 3.2, -2), 0.025, IRON, 5)
    box((0, 3.1, -2), (0.3, 0.25, 0.2), YEL)
    # asma lambalar (Unity'de ışıklar eklenir)
    for k in range(5): lamp_hang(-2.6 if k % 2 else 2.6, H - 0.2, -hz + 3 + k * 5.5)
    # dışarıda su kulesi borusu (su kolonu)
    cylv(-3.4, 0, 3.6, hz + 4.5, 0.18, IRON, v=10); cyl((-3.4, 3.4, hz + 4.5), (-2.0, 3.4, hz + 4.5), 0.12, IRON, 8)
    cyl((-2.0, 3.4, hz + 4.5), (-2.0, 2.6, hz + 4.5), 0.1, IRON, 8)

# ===================================================================== TELSİZ ODASI
def radio_room():
    W, L, H = 4.0, 3.6, 2.8
    hx, hz = W / 2, L / 2
    box((0, 0.03, 0), (W, 0.06, L), FLOORW)
    wall_x(hx - T / 2, -hz, hz, H, PLASTB, [(0.2, 1.2, 1.0, 2.1)])             # arka duvar: pencere
    window_x(hx - T / 2, 0.2, 1.2, WOODD, False, 1)
    box((hx + 0.6, 1.5, 0.2), (0.05, 2, 3), mat("TFogWindow", (0.55, 0.58, 0.6)))   # pencerenin dışı: sis
    for s in (-1, 1): wall_z(s * (hz - T / 2), -hx, hx - T, H, PLASTB)
    box((0, H + 0.05, 0), (W, 0.1, L), WOODD)
    # masa
    table(hx - T - 0.66, 0.0, 1.3, 2.1, 0.78, WOODD, rz=False)    # derin masa: radyo, mikrofon, lamba, fincan hepsi üstünde
    # radyo: ahşap kasa, hoparlör ızgarası, parlayan kadran, düğmeler
    rx, rz_ = hx - 0.85, -0.15; ry = 0.06 + 0.78
    box((rx, ry + 0.24, rz_), (0.35, 0.48, 0.62), WOODD, 0.02)
    box((rx - 0.18, ry + 0.33, rz_ + 0.12), (0.02, 0.22, 0.3), mat("TGrille", (0.2, 0.14, 0.08)))
    for k in range(5): box((rx - 0.195, ry + 0.24 + k * 0.045, rz_ + 0.12), (0.01, 0.01, 0.28), BRASS)
    box((rx - 0.18, ry + 0.13, rz_ - 0.12), (0.02, 0.1, 0.22), mat("TDialGlow", (1.0, 0.7, 0.3), 0, 0.5, 5.0))   # kadran
    cyl((rx - 0.2, ry + 0.13, rz_ - 0.12), (rx - 0.21, ry + 0.16, rz_ - 0.1), 0.004, RED, 4)                  # ibre
    for k in range(3): cyl((rx - 0.18, ry + 0.05, rz_ - 0.2 + k * 0.1), (rx - 0.22, ry + 0.05, rz_ - 0.2 + k * 0.1), 0.025, BLACK, 10)
    for k in range(3): cylv(rx + 0.05 + k * 0.08, ry + 0.48, ry + 0.56, rz_ + 0.22, 0.025, mat("TTubeGlow", (1.0, 0.5, 0.2), 0, 0.5, 3.0), v=8)   # lambalar
    # mikrofon
    cylv(rx - 0.4, ry, ry + 0.02, rz_ + 0.5, 0.07, BLACK, v=12)
    cyl((rx - 0.4, ry + 0.02, rz_ + 0.5), (rx - 0.45, ry + 0.28, rz_ + 0.45), 0.012, CHROME, 6)
    sphere((rx - 0.47, ry + 0.32, rz_ + 0.43), 0.045, CHROME, (1, 1.4, 1))
    # kulaklık, kağıtlar, harita, gaz lambası, fincan
    cyl((rx - 0.3, ry + 0.02, rz_ - 0.55), (rx - 0.3, ry + 0.02, rz_ - 0.35), 0.035, BLACK, 10)
    for k in range(4): box((rx - 0.45 + k * 0.03, ry + 0.005 + k * 0.002, rz_ + 0.05 + k * 0.04), (0.21, 0.004, 0.3), PAPER)
    box((hx - T - 0.01, 1.7, -1.05), (0.02, 0.7, 0.9), mat("TMap", (0.75, 0.68, 0.5)))
    for (y, z) in ((1.85, -1.2), (1.6, -0.9), (1.75, -0.8)): sphere((hx - T - 0.03, y, z), 0.015, RED)
    cylv(rx - 0.1, ry, ry + 0.03, rz_ - 0.75, 0.06, BRASS, v=12)
    cylv(rx - 0.1, ry + 0.03, ry + 0.18, rz_ - 0.75, 0.045, mat("TLampGlass", (1.0, 0.8, 0.5), 0, 0.3, 2.5), v=10)
    cylv(rx - 0.1, ry + 0.18, ry + 0.22, rz_ - 0.75, 0.035, BRASS, v=10)
    cylv(rx - 0.35, ry, ry + 0.08, rz_ + 0.75, 0.04, WHITE, v=10)
    chair(hx - 2.0, 0.0, 1, WOODD)

# ===================================================================== SİNYAL
def rail_signal():
    cylv(0, 0, 0.4, 0, 0.25, CONC, v=8)
    cylv(0, 0.4, 5.2, 0, 0.09, IRON, v=8)
    box((0, 4.6, 0), (0.25, 1.2, 0.5), BLACK, 0.02)
    sphere((-0.14, 4.95, 0), 0.11, mat("TSignalRed", (1, 0.08, 0.05), 0, 0.4, 6.0))
    sphere((-0.14, 4.55, 0), 0.11, mat("TSignalOff", (0.15, 0.25, 0.15)))
    for k in (4.95, 4.55): box((-0.2, k + 0.12, 0), (0.12, 0.03, 0.3), BLACK)
    for k in range(9): box((0.18, 0.6 + k * 0.45, 0), (0.04, 0.04, 0.35), IRON)
    for s in (-1, 1): cyl((0.18, 0.4, s * 0.17), (0.18, 4.3, s * 0.17), 0.015, IRON, 4)

# ===================================================================== PERON
def platform():
    L = 36.0
    box((0, 0.5, 0), (4.0, 1.0, L), CONC)
    box((-1.9, 1.02, 0), (0.25, 0.04, L), YEL)                                # kenar çizgisi
    for k in range(7):
        z = -L / 2 + 3 + k * 5
        cylv(0.9, 1.0, 4.3, z, 0.08, IRON, v=8)
    slab((-0.6, 4.4, -L / 2 + 1), (2.4, 4.0, -L / 2 + 1), (2.4, 4.0, L / 2 - 6), (-0.6, 4.4, L / 2 - 6), 0.08, TIN)
    for k in range(2):                                                          # bank
        z = -6 + k * 9
        box((1.2, 1.45, z), (0.45, 0.05, 1.8), WOOD); box((1.42, 1.75, z), (0.05, 0.4, 1.8), WOOD)
        for s in (-1, 1): box((1.2, 1.22, z + s * 0.8), (0.45, 0.44, 0.06), IRON)
    box((0.9, 3.2, 4), (0.08, 0.8, 3.0), mat("TSignBoard", (0.1, 0.2, 0.35)))  # durak tabelası
    box((0.85, 3.2, 4), (0.02, 0.6, 2.7), WHITE)
    for (z, c) in ((-2.5, RED), (-2.0, WOODD), (8.5, GREEN)):     # terk edilmiş valizler
        box((0.5, 1.22, z), (0.45, 0.4, 0.2), c, 0.02); box((0.5, 1.47, z), (0.15, 0.05, 0.04), BLACK)
    for i in range(10): box((random.uniform(-1.5, 1.5), 1.02, random.uniform(-L / 2, L / 2)), (random.uniform(0.1, 0.3), 0.02, random.uniform(0.1, 0.3)), random.choice([PAPER, WOODG]))

ITEMS_I = [("Intro_Depot", depot, (0, 0)), ("Intro_RadioRoom", radio_room, (20, 0)),
           ("Intro_Signal", rail_signal, (26, 0)), ("Intro_Platform", platform, (32, 0))]
for name, fn, slot in ITEMS_I:
    at()
    fn()
    finish(name, slot)

if globals().get("SHOTS", True):
    scn = bpy.context.scene
    if globals().get("ENGINE"):
        scn.render.engine = ENGINE
        if ENGINE == "BLENDER_WORKBENCH":
            scn.display.shading.color_type = "MATERIAL"; scn.display.shading.light = "STUDIO"
            scn.display.shading.show_shadows = True; scn.display.shading.show_cavity = True
    for ob in list(scn.objects):
        if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
    ld = bpy.data.lights.new("L", 'SUN'); ld.energy = 3.5; lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
    lo.rotation_euler = (0.9, 0.3, 0.8)
    def shot(fname, cam_u, look_u, lens=30):
        cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
        cam.location = B(*cam_u); cam.rotation_mode = 'QUATERNION'
        cam.rotation_quaternion = (B(*look_u) - cam.location).to_track_quat('-Z', 'Y'); cd.lens = lens; cd.clip_start = 0.05; scn.camera = cam
        scn.render.resolution_x, scn.render.resolution_y = 1200, 650
        scn.render.filepath = os.path.join(OUT, fname); bpy.ops.render.render(write_still=True)
    shot("i_depot_out.png", (-9, 5, 26), (0, 3, 0), 22)
    shot("i_depot_in.png", (2.5, 1.8, 12), (-1, 2.0, -8), 18)
    shot("i_radio.png", (20 + 0.2, 1.35, 0.6), (20 + 1.2, 0.95, -0.15), 24)
    shot("i_platform.png", (26 - 6, 4, -14), (32, 1.5, 0), 22)
print("BRAKEMAN intro OK", done[-4:])
