# BRAKEMAN: YENİ YAĞMA NOKTASI TİPLERİ (her seferde rastgele). town.py'nin yardımcılarını kullanır.
# Koordinatlar Unity ekseninde: x = raydan uzaklaşan yön (kapı -x, raya bakar), y = yukarı, z = ray boyunca.
# Girilebilen yapılarda ORTA ŞERİT |z| < 2.3 boş (sandıklar ve pusu Unity'de buraya konur).
#
#  YANAN KÖY:        Burnt_House (8x8), Burnt_Barn (10x12), Burnt_Ruin (dekor), Prop_BurntTree, Prop_BurntCart, Prop_Embers
#  ASKERÎ TREN ENKAZI: Wreck_Boxcar (yük vagonu 3.6x12), Wreck_CommandCar (komuta vagonu 3.6x14), Wreck_Flatcar (açık, 10x12),
#                    Wreck_Tender (devrik kömür tenderi, açık 8x8), Wreck_Loco (yan yatmış lokomotif, dekor), Prop_RailTwist
#  SAHRA HASTANESİ:  Hosp_Tent (büyük çadır 8x12), Hosp_TentSmall (ikmal çadırı 6x6), Hosp_Ambulance, Prop_RedCrossFlag,
#                    Prop_Stretchers, Prop_MedCrates
import bpy, os, math, random

TOOLS = os.path.dirname(os.path.abspath(globals().get("__file__", r"D:\Egitim\GitHub\BRAKEMAN\Tools\Blender\sites.py")))
OUT_SITES = globals().get("OUT_DIR", r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Town")
PREV_SITES = globals().get("PREV_DIR", r"D:\indirilenler\BRAKEMAN_Assets\sites_preview")
for d in (OUT_SITES, PREV_SITES): os.makedirs(d, exist_ok=True)
g = dict(globals()); g["LIB_ONLY"] = True; g["OUT_DIR"] = OUT_SITES; g["PREV_DIR"] = PREV_SITES
src = open(globals().get("TOWN_PY", os.path.join(TOOLS, "town.py")), encoding="utf-8").read()
try:
    exec(src, g)
except SystemExit:
    pass
globals().update({k: v for k, v in g.items() if not k.startswith("__")})
OUT = OUT_SITES
random.seed(33)

# yeni malzemeler (builder'daki TownMatDefs ile eşleşir)
CHAR = mat("TCharred", (0.06, 0.055, 0.05), 0.0, 0.9)
ASH = mat("TAsh", (0.3, 0.29, 0.27), 0.0, 0.95)
EMBER = mat("TEmber", (1.0, 0.35, 0.08), 0.0, 0.6, 6.0)
CANVAS = mat("TCanvas", (0.66, 0.63, 0.52), 0.0, 0.9)
CANVO = mat("TCanvasOlive", (0.36, 0.38, 0.24), 0.0, 0.9)

# ===================================================================== yardımcılar
def ruin_x(x, z0, z1, H, m, opens=(), t=T, lo=0.9):
    """Yıkık ön/arka duvar: 0.7 m'lik parçalar, rastgele yükseklik (yanmış tepe), boşluklar atlanır."""
    z = z0
    while z < z1 - 0.01:
        w = min(0.7, z1 - z); zc = z + w / 2
        if not any(abs(zc - oc) < ow / 2 + 0.05 for oc, ow in opens):
            h = H * random.uniform(lo, 1.0) if random.random() < 0.7 else H * random.uniform(0.35, lo)
            box((x, h / 2, zc), (t, h, w), m)
            if random.random() < 0.5: box((x, h + 0.02, zc), (t + 0.02, 0.05, w * 0.8), CHAR)   # is kenarı
        z += w

def ruin_z(z, x0, x1, H, m, opens=(), t=T, lo=0.9):
    x = x0
    while x < x1 - 0.01:
        w = min(0.7, x1 - x); xc = x + w / 2
        if not any(abs(xc - oc) < ow / 2 + 0.05 for oc, ow in opens):
            h = H * random.uniform(lo, 1.0) if random.random() < 0.7 else H * random.uniform(0.35, lo)
            box((xc, h / 2, z), (w, h, t), m)
            if random.random() < 0.5: box((xc, h + 0.02, z), (w * 0.8, 0.05, t + 0.02), CHAR)
        x += w

def soot(hx, hz, H):
    """Duvarların iç yüzüne is lekeleri."""
    for s in (-1, 1):
        for k in range(4):
            box((random.uniform(-hx + 1, hx - 1), random.uniform(1.0, H - 0.4), s * (hz - T - 0.012)), (random.uniform(0.8, 1.8), random.uniform(0.6, 1.4), 0.01), CHAR)

def ember_pile(x, z, r=0.6):
    for i in range(7):
        a = random.uniform(0, 6.28); d = random.uniform(0, r)
        box((x + math.cos(a) * d, F + 0.06, z + math.sin(a) * d), (random.uniform(0.15, 0.35), 0.1, random.uniform(0.15, 0.35)), EMBER if i % 2 == 0 else CHAR)
    for i in range(4):
        a = random.uniform(0, 6.28)
        cyl((x + math.cos(a) * r, F + 0.05, z + math.sin(a) * r), (x - math.cos(a) * r * 0.3, F + 0.35, z - math.sin(a) * r * 0.3), 0.06, CHAR, 6)

def beam(a, b, r=0.09, m=None): cyl(a, b, r, m or CHAR, 6, False)

def fallen_beams(hx, hz, H, n=5):
    """Çökmüş çatı kirişleri (yan şeritlerde, orta şerit boş)."""
    for i in range(n):
        s = random.choice([-1, 1]); z0 = s * random.uniform(2.6, hz - 0.4)
        x0 = random.uniform(-hx + 0.6, hx - 0.6)
        beam((x0, H * random.uniform(0.6, 1.0), z0), (x0 + random.uniform(-1.5, 1.5), F + 0.08, s * random.uniform(2.5, hz - 0.3)))

def mil_crate(x, z, y=F, s=(0.9, 0.55, 0.6), m=None):
    m = m or OLIVE
    box((x, y + s[1] / 2, z), s, m, 0.01)
    box((x - s[0] / 2 - 0.005, y + s[1] / 2, z), (0.01, s[1] * 0.35, s[2] * 0.6), YEL)   # şablon yazı
    for k in (-1, 1): box((x + k * s[0] * 0.35, y + s[1] / 2, z), (0.04, s[1] + 0.01, s[2] + 0.01), WOODD)

def red_cross_x(x, y, z, size, outside=-1):
    """x sabit düzlemde (kapı tarafı) beyaz zemin + kırmızı haç."""
    box((x, y, z), (0.02, size, size), WHITE)
    box((x + outside * 0.012, y, z), (0.02, size * 0.7, size * 0.22), RED)
    box((x + outside * 0.012, y, z), (0.02, size * 0.22, size * 0.7), RED)

def red_cross_z(x, y, z, size, outside=1):
    box((x, y, z), (size, size, 0.02), WHITE)
    box((x, y, z + outside * 0.012), (size * 0.7, size * 0.22, 0.02), RED)
    box((x, y, z + outside * 0.012), (size * 0.22, size * 0.7, 0.02), RED)

def wheel_set(x, z, y=0.42, r=0.42, gauge=0.75, m=IRON):
    for s in (-1, 1): cyl((x + s * gauge, y, z), (x + s * (gauge + 0.12), y, z), r, m, 14)
    cyl((x - gauge, y, z), (x + gauge, y, z), 0.06, IRON, 6)

# ===================================================================== YANAN KÖY
def burnt_house():
    D, L, H = 8.0, 8.0, 2.9
    hx, hz = D / 2, L / 2
    box((0, 0.03, 0), (D - 0.05, 0.06, L - 0.05), ASH)
    ruin_x(-hx + T / 2, -hz, hz, H, STONED, [(0, DOORW + 0.2)], lo=0.75)
    ruin_x(hx - T / 2, -hz, hz, H, STONED, [(-1.8, 1.1)], lo=0.6)
    for s in (-1, 1): ruin_z(s * (hz - T / 2), -hx + T, hx - T, H, STONED, [(0.5, 1.1)], lo=0.55)
    box((0, 0.2, 0), (D + 0.06, 0.4, L + 0.06), STONE)                               # taş taban
    for s in (-1, 1): box((-hx + T / 2 - 0.02, DOORH / 2, s * (DOORW / 2 + 0.13)), (T + 0.08, DOORH, 0.1), CHAR)   # yanık pervaz
    box((-hx + T / 2 - 0.02, DOORH + 0.03, 0), (T + 0.08, 0.1, DOORW + 0.36), CHAR)
    soot(hx, hz, H)
    for k in range(-2, 3): beam((-hx, H, k * 1.6), (hx, H + random.uniform(-0.3, 0.2), k * 1.6 + random.uniform(-0.3, 0.3)), 0.1)   # kalan kirişler
    beam((0, H + 0.9, -hz), (0, H + 0.6, hz * 0.3), 0.11)                               # mahya kirişi (yarısı)
    fallen_beams(hx, hz, H, 6)
    for s in (-1, 1):                                                                  # yıkılmış çatı kiremit yığını
        slab((-hx + 0.4, F + 0.9, s * (hz - 0.3)), (hx - 0.6, F + 0.9, s * (hz - 0.3)), (hx - 0.6, F + 0.1, s * 2.6), (-hx + 0.4, F + 0.1, s * 2.6), 0.1, TILE if s < 0 else CHAR)
    # yanık eşya
    box((1.9, F + 0.22, hz - 0.8), (2.0, 0.1, 0.95), IRON)                              # yatak demiri
    for sx in (-1, 1):
        for sz in (-1, 1): box((1.9 + sx * 0.96, F + 0.12, hz - 0.8 + sz * 0.44), (0.05, 0.24, 0.05), IRON)
    stove(1.6, -hz + 1.2, 1.8)
    box((-1.2, F + 0.35, -hz + 0.9), (1.3, 0.06, 0.75), CHAR)                           # devrik masa
    ember_pile(-2.4, hz - 1.2, 0.5); ember_pile(2.6, -2.8, 0.45)
    debris(hx, hz, 10)

def burnt_barn():
    D, L, H = 10.0, 12.0, 3.6
    hx, hz = D / 2, L / 2
    box((0, 0.03, 0), (D - 0.05, 0.06, L - 0.05), ASH)
    ruin_x(-hx + T / 2, -hz, hz, H, CHAR, [(0, DOORW + 0.6)], lo=0.5)
    ruin_x(hx - T / 2, -hz, hz, H, WOODG, [], lo=0.4)
    for s in (-1, 1): ruin_z(s * (hz - T / 2), -hx + T, hx - T, H, CHAR, [], lo=0.35)
    box((0, 0.2, 0), (D + 0.06, 0.4, L + 0.06), STONED)
    for k in range(-2, 3):                                                             # ayakta kalan direkler
        for s in (-1, 1): box((k * 2.0, H / 2, s * (hz - 0.4)), (0.22, H * random.uniform(0.5, 1.0), 0.22), CHAR)
    for s in (-1, 1):                                                                  # düşmüş saç levhalar
        for k in range(3):
            x0 = -hx + 1 + k * 2.8
            slab((x0, F + random.uniform(0.3, 1.2), s * (hz - 0.4)), (x0 + 2.2, F + random.uniform(0.2, 1.0), s * (hz - 0.4)),
                 (x0 + 2.2, F + 0.05, s * 2.6), (x0, F + 0.05, s * 2.6), 0.03, TIN if k != 1 else RUST)
    fallen_beams(hx, hz, H, 7)
    for s in (-1, 1): hay(-3.0, s * (hz - 1.2)); box((-3.0, F + 0.5, s * (hz - 1.2)), (1.02, 0.02, 0.52), CHAR)
    ember_pile(3.2, 3.6, 0.7); ember_pile(-3.4, -4.0, 0.6)
    debris(hx, hz, 12)

def burnt_ruin():
    D, L, H = 6.0, 7.0, 2.6
    hx, hz = D / 2, L / 2
    box((0, 0.03, 0), (D, 0.06, L), ASH)
    ruin_x(-hx + T / 2, -hz, hz, H, BRICKD, [(1.0, 1.4)], lo=0.4)
    ruin_x(hx - T / 2, -hz, hz, H, BRICKD, [], lo=0.5)
    for s in (-1, 1): ruin_z(s * (hz - T / 2), -hx + T, hx - T, H, BRICKD, [], lo=0.3)
    box((1.2, 2.2, -hz + 1), (0.7, 4.4, 0.7), BRICKD)                                 # baca ayakta
    fallen_beams(hx, hz, H, 4)
    ember_pile(0, 0, 0.8)

def p_burnt_tree():
    cylv(0, 0, 4.2, 0, 0.26, CHAR, r2=0.1, v=8)
    for i in range(5):
        a = random.uniform(0, 6.28); y = random.uniform(1.8, 3.8); l = random.uniform(0.8, 1.6)
        cyl((0, y, 0), (math.cos(a) * l, y + random.uniform(0.3, 0.9), math.sin(a) * l), 0.06, CHAR, 5, False)

def p_burnt_cart():
    box((0, 0.5, 0), (1.5, 0.1, 2.4), CHAR)
    for s in (-1, 1): box((s * 0.72, 0.75, 0), (0.06, 0.4, 2.4), CHAR)
    cyl((-0.85, 0.5, 0.7), (-0.75, 0.5, 0.7), 0.5, CHAR, 10)
    box((0.75, 0.18, 0.7), (0.12, 0.36, 0.9), CHAR)                                    # kırık tekerlek
    cyl((0, 0.45, -1.2), (0.2, 0.15, -2.6), 0.05, CHAR, 5)
    ember_pile(0.1, 0.2, 0.4)

def p_embers():
    ember_pile(0, 0, 0.9)
    for i in range(3): beam((random.uniform(-1, 1), 0.1, random.uniform(-1, 1)), (random.uniform(-1, 1), 0.5, random.uniform(-1, 1)), 0.08)

# ===================================================================== ASKERÎ TREN ENKAZI
def car_shell(D, L, H, wall, wins_z=(), door_w=2.4, back_hole=None, roofm=None):
    """Raydan çıkmış vagon gövdesi (yerde): tahta/sac duvar, kemerli tavan, -x ortada kapı."""
    hx, hz = D / 2, L / 2
    box((0, 0.03, 0), (D, 0.06, L), WOODD)
    box((0, -0.12, 0), (D + 0.2, 0.3, L + 0.3), IRON)                                  # şasi
    wall_x(-hx + 0.06, -hz, hz, H, wall, [(0, door_w, 0, H - 0.4)] + [(z, 0.9, 1.2, 2.0) for z in wins_z], t=0.12)
    wall_x(hx - 0.06, -hz, hz, H, wall, ([back_hole] if back_hole else []) + [(z, 0.9, 1.2, 2.0) for z in wins_z], t=0.12)
    for s in (-1, 1): wall_z(s * (hz - 0.06), -hx + 0.12, hx - 0.12, H, wall, [], t=0.12)
    for z in wins_z:
        for x in (-hx + 0.06, hx - 0.06): box((x, 1.6, z), (0.03, 0.8, 0.9), GLASS)
    # kemerli çatı: 5 dilim
    rm = roofm or wall
    for i in range(5):
        a0, a1 = -1.0 + i * 0.4, -1.0 + (i + 1) * 0.4
        x0, x1 = math.sin(a0) * hx * 1.05, math.sin(a1) * hx * 1.05
        y0, y1 = H + math.cos(a0) * 0.5 - 0.27, H + math.cos(a1) * 0.5 - 0.27
        slab((x0, y0, -hz - 0.1), (x0, y0, hz + 0.1), (x1, y1, hz + 0.1), (x1, y1, -hz - 0.1), 0.06, rm)
    for s in (-1, 1):                                                                   # uç alınlıkları
        poly([(-hx, H, s * (hz - 0.06)), (hx, H, s * (hz - 0.06)), (0, H + 0.24, s * (hz - 0.06))], [(0, 1, 2)], wall)
    # dış sac nervürler + tampon
    for k in range(int(L / 1.5) + 1):
        z = -hz + k * 1.5
        if abs(z) < door_w / 2 + 0.1: continue
        box((-hx - 0.02, H / 2, z), (0.05, H, 0.07), IRON)
    for s in (-1, 1):
        for xx in (-0.7, 0.7): cyl((xx, 0.55, s * (hz + 0.15)), (xx, 0.55, s * (hz + 0.45)), 0.12, IRON, 8)
    return hx, hz

def wreck_boxcar():
    hx, hz = car_shell(3.6, 12.0, 2.9, OLIVE, back_hole=(3.2, 1.6, 0.4, 2.2))
    box((-hx - 0.12, 1.25, -2.6), (0.06, 2.5, 2.4), OLIVE)                             # sürgülü kapı (açık, dışta)
    box((-hx - 0.12, 2.55, -1.0), (0.08, 0.08, 5.2), IRON)                             # kapı rayı
    for s in (-1, 1): red_cross_x(-hx - 0.08, 1.6, s * 4.2, 0.0001, -1) if False else box((-hx - 0.07, 1.6, s * 4.2), (0.02, 0.7, 1.2), YEL)   # şablon
    for s in (-1, 1):                                                                   # içeride mühimmat sandıkları (uçlarda)
        for k in range(3):
            mil_crate(-0.8 + k * 0.85, s * (hz - 0.6), F, (0.8, 0.5, 0.6))
            mil_crate(-0.8 + k * 0.85, s * (hz - 0.6), F + 0.5, (0.8, 0.5, 0.6))
        mil_crate(0.6, s * (hz - 1.6), F, (1.2, 0.6, 0.8))
        barrel(-1.0, s * (hz - 1.9), OLIVE, k == 2)
    box((0.9, F + 0.3, -3.2), (1.4, 0.04, 0.8), CANVO)                                 # yırtık branda
    # bojiler yanda devrilmiş
    for s in (-1, 1):
        box((hx + 1.6, 0.35, s * 3.5), (0.8, 0.5, 2.2), IRON)
        for dz in (-0.7, 0.7): cyl((hx + 1.2, 0.42, s * 3.5 + dz), (hx + 2.0, 0.42, s * 3.5 + dz), 0.06, IRON, 6); cylv(hx + 1.2, 0.0, 0.1, s * 3.5 + dz, 0.42, IRON, v=14)
    debris(hx, hz, 6)

def wreck_command():
    hx, hz = car_shell(3.6, 14.0, 2.8, GREEN, wins_z=(-5.4, -3.8, 3.8, 5.4), roofm=TIN)
    # iç: harita masası, telsiz, koltuklar (uçlarda), dolaplar
    table(0.8, 4.6, 1.6, 0.9); box((0.8, F + 0.79, 4.6), (1.3, 0.01, 0.7), PAPER)
    box((1.4, F + 0.9, -4.6), (0.5, 0.35, 0.4), OLIVE); box((1.2, F + 1.0, -4.6), (0.05, 0.12, 0.25), BRASS)   # telsiz
    table(1.3, -4.6, 0.8, 1.4)
    for s in (-1, 1):
        for k in range(2): chair(-0.6, s * (3.5 + k * 1.2), 1 if s > 0 else 3, WOODD)
        cabinet(hx - 0.4, s * (hz - 0.6), 1.2, 1.8, 0.5, False, OLIVE)
    rug(0, 0, 1.0, 4.0, RUG)
    box((hx - 0.12, 1.9, 0), (0.02, 0.8, 1.2), PAPER)                                  # duvar haritası
    box((-hx - 0.07, 2.2, 0), (0.02, 0.4, 2.8), WHITE)                                  # isim panosu
    debris(hx, hz, 8)

def wreck_flatcar():
    # açık yapı (zone 10x12): yerdeki sandık şeridi x < 2.2 boş; yatık vagon arkada
    x0 = 3.8
    slab((x0 - 1.3, 0.3, -6), (x0 - 1.3, 0.3, 6), (x0 + 1.3, 1.3, 6), (x0 + 1.3, 1.3, -6), 0.25, WOODD)   # eğik platform
    box((x0 + 1.1, 0.6, 0), (0.25, 1.2, 12.0), IRON)
    for z in (-4.5, 4.5): wheel_set(x0 + 0.4, z, 0.42)
    # üstünde brandalı yük (tank / top) + kayan sandıklar
    box((x0, 1.5, -2.0), (1.8, 1.0, 4.0), CANVO, 0.1)
    cyl((x0, 1.9, 0.2), (x0, 1.9, 3.6), 0.12, OLIVE, 10)
    for i in range(6): mil_crate(random.uniform(1.0, 2.2), random.uniform(-5.5, 5.5) if i % 2 else random.choice([-1, 1]) * random.uniform(3, 5.5), F, (0.9, 0.55, 0.6))
    for i in range(3): box((random.uniform(-3, 0), F + 0.03, random.choice([-1, 1]) * random.uniform(3, 5)), (0.8, 0.05, 0.6), CANVO)

def wreck_tender():
    # devrik kömür tenderi + dökülmüş kömür (açık, zone 8x8)
    x0 = 2.6
    box((x0, 1.2, 0), (2.2, 2.4, 6.5), BLACK, 0.04)
    box((x0 - 1.15, 1.2, 0), (0.06, 2.0, 6.0), RUST)
    for z in (-2.2, 2.2): wheel_set(x0 + 1.2, z, 0.9, 0.42, 0.0)
    for i in range(18):
        box((random.uniform(-1.5, x0 - 1.2), F + 0.1, random.uniform(-3.5, 3.5)), (random.uniform(0.3, 0.9), random.uniform(0.1, 0.4), random.uniform(0.3, 0.9)), COAL)
    slab((x0 - 1.2, 1.3, -3), (x0 - 1.2, 1.3, 3), (-0.4, F + 0.1, 3), (-0.4, F + 0.1, -3), 0.3, COAL)

def wreck_loco():
    # yan yatmış lokomotif (dekor): kazan yatay (z boyunca), tekerlekler havada (+x tarafı)
    cyl((0, 1.0, -4.2), (0, 1.0, 3.0), 1.0, BLACK, 18)
    cylv(0, 0.0, 2.0, -4.25, 1.05, IRON, v=18) if False else cyl((0, 1.0, -4.35), (0, 1.0, -4.1), 1.05, IRON, 18)
    box((0, 1.4, 4.6), (2.8, 2.6, 3.2), BLACK, 0.05)                                    # kabin (yan)
    box((-1.42, 1.6, 4.6), (0.04, 0.9, 1.0), GLASS)
    cyl((-0.9, 1.0, -3.4), (-2.4, 1.2, -3.6), 0.28, BLACK, 10)                          # baca (yana uzanır)
    for k in range(3): cylv(1.25, 1.0, 1.25, -2.4 + k * 1.8, 0.7, RED, v=16); cylv(1.25, 1.25, 1.3, -2.4 + k * 1.8, 0.18, IRON, v=8)
    box((1.25, 1.2, -0.6), (0.1, 0.12, 4.2), IRON)                                      # biyel
    box((0, 0.5, -5.0), (2.0, 1.0, 0.4), RED)                                           # tampon kirişi
    for i in range(10): box((random.uniform(-3, 2), F + 0.1, random.uniform(-6, 7)), (random.uniform(0.2, 0.7), random.uniform(0.1, 0.3), random.uniform(0.2, 0.7)), COAL if i % 2 else RUST)

def p_rail_twist():
    for i in range(7): box((random.uniform(-1.5, 1.5), 0.08, -3 + i * 1.0), (2.4, 0.16, 0.25), WOODD)  # dağınık traversler
    for s in (-1, 1):
        pts = [(s * 0.75, 0.15, -3.5), (s * 0.9, 0.2, -1.0), (s * 1.6 + 0.6, 0.6, 1.0), (s * 2.6 + 1.2, 1.4, 2.8)]
        for a, b in zip(pts, pts[1:]): cyl(a, b, 0.08, RUST, 6, False)

# ===================================================================== SAHRA HASTANESİ
def tent(D, L, H, ridge, m, door_w=2.0, side_wins=False):
    hx, hz = D / 2, L / 2
    box((0, 0.03, 0), (D, 0.06, L), CANVO)                                              # zemin brandası
    t = 0.06
    wall_x(-hx + t / 2, -hz, hz, H, m, [(0, door_w, 0, H)], t=t)
    wall_x(hx - t / 2, -hz, hz, H, m, [], t=t)
    for s in (-1, 1): wall_z(s * (hz - t / 2), -hx + t, hx - t, H, m, [(x, 1.0, 1.0, 1.6) for x in ([-hx / 2, hx / 2] if side_wins else [])], t=t)
    e = 0.3
    for s in (-1, 1):
        slab((s * (hx + e), H - 0.15, -hz - e), (0, H + ridge, -hz - e), (0, H + ridge, hz + e), (s * (hx + e), H - 0.15, hz + e), 0.05, m)
        poly([(-hx, H, s * (hz - t / 2)), (hx, H, s * (hz - t / 2)), (0, H + ridge - 0.05, s * (hz - t / 2))], [(0, 1, 2)], m)
    for s in (-1, 1): cylv(0, 0, H + ridge, s * (hz - 0.1), 0.06, WOODD, v=8)           # direkler
    cyl((0, H + ridge - 0.08, -hz), (0, H + ridge - 0.08, hz), 0.05, WOODD, 6)
    for s in (-1, 1):                                                                    # toplanmış kapı kanatları + gergi ipleri
        cyl((-hx - 0.05, 0.3, s * (door_w / 2 + 0.2)), (-hx - 0.05, H, s * (door_w / 2 + 0.2)), 0.12, m, 8)
        for zz in (-hz, hz):
            cyl((s * (hx + e), H - 0.15, zz), (s * (hx + 1.6), 0.0, zz), 0.012, PAPER, 4)
            cylv(s * (hx + 1.6), 0.0, 0.3, zz, 0.03, WOODD, v=6)
    return hx, hz

def cot(x, z, along_x=True):
    w, l = (1.9, 0.75) if along_x else (0.75, 1.9)
    box((x, F + 0.45, z), (w, 0.05, l), CANVO)
    box((x + (-0.55 if along_x else 0), F + 0.52, z + (0 if along_x else -0.55)), (0.35 if along_x else 0.55, 0.08, 0.55 if along_x else 0.35), BED, 0.02)
    box((x + (0.3 if along_x else 0), F + 0.49, z + (0 if along_x else 0.3)), (1.1 if along_x else 0.72, 0.03, 0.72 if along_x else 1.1), BED)
    for sx in (-1, 1):
        for sz in (-1, 1): box((x + sx * (w / 2 - 0.05), F + 0.22, z + sz * (l / 2 - 0.05)), (0.04, 0.45, 0.04), IRON)

def iv_stand(x, z):
    cylv(x, F, F + 1.8, z, 0.015, CHROME, v=6)
    for a in range(3): cyl((x, F + 0.02, z), (x + math.cos(a * 2.09) * 0.25, F + 0.02, z + math.sin(a * 2.09) * 0.25), 0.015, CHROME, 4)
    box((x + 0.08, F + 1.65, z), (0.1, 0.18, 0.05), BOTTLE)

def med_crate(x, z, y=F, s=0.6):
    box((x, y + s / 2, z), (s, s, s * 0.8), WHITE, 0.01)
    red_cross_x(x - s / 2 - 0.012, y + s / 2, z, s * 0.6)

def hosp_tent():
    D, L, H = 8.0, 12.0, 2.3
    hx, hz = tent(D, L, H, 1.5, CANVAS, 2.2, True)
    for s in (-1, 1):
        for k in range(3): cot(-1.8 + k * 2.1, s * (hz - 0.9), True); iv_stand(-1.0 + k * 2.1, s * (hz - 1.6))
        cot(-1.8, s * 3.0, True)
    cabinet(hx - 0.4, -3.4, 1.2, 1.6, 0.45, True, WHITE); cabinet(hx - 0.4, 3.4, 1.2, 1.6, 0.45, True, WHITE)
    table(hx - 0.8, 0, 0.7, 1.4, 0.8, WOODL, True)  # arka duvardaki ameliyat masası şeritte değil (x arka)
    lamp_hang(0, H + 1.3, -2.5); lamp_hang(0, H + 1.3, 2.5)
    for s in (-1, 1):                                                                    # dışta kızıl haç
        red_cross_x(-hx - 0.04, H + 0.6, s * 3.6, 1.0) if False else None
    red_cross_x(-hx - 0.04, 1.6, -3.4, 1.0); red_cross_x(-hx - 0.04, 1.6, 3.4, 1.0)
    red_cross_z(0, H + 0.6, -hz - 0.05, 1.1, -1); red_cross_z(0, H + 0.6, hz + 0.05, 1.1, 1)
    for i in range(4): box((random.uniform(-3, 3), F + 0.012, random.choice([-1, 1]) * random.uniform(2.5, 5)), (0.3, 0.012, 0.2), random.choice([BED, PAPER, RED]))

def hosp_tent_small():
    D, L, H = 6.0, 6.0, 2.1
    hx, hz = tent(D, L, H, 1.2, CANVO, 1.8)
    for s in (-1, 1):
        shelf(0.4, s * (hz - 0.45), 2.6, 1.7, 0.45, False, WOODL)
        med_crate(-1.6, s * (hz - 0.6)); med_crate(-1.6, s * (hz - 0.6), F + 0.6, 0.5)
    for s in (-1, 1): mil_crate(hx - 0.7, s * 2.6, F, (0.8, 0.5, 0.6), OLIVE)
    lamp_hang(0, H + 1.0, 0)

def hosp_ambulance():
    box((0, 0.75, -1.5), (2.0, 1.1, 1.8), WHITE, 0.08)                                  # kabin
    box((0, 1.55, -1.3), (1.9, 0.6, 1.4), WHITE, 0.08)
    box((-0.99, 1.55, -1.3), (0.03, 0.4, 1.0), GLASS); box((0, 1.55, -2.2), (1.6, 0.45, 0.03), GLASS)
    box((0, 1.4, 1.4), (2.2, 2.2, 3.8), WHITE, 0.06)                                    # kasa
    red_cross_x(-1.115, 1.6, 1.4, 1.1); red_cross_x(1.115, 1.6, 1.4, 1.1, 1)
    red_cross_z(0, 2.52, 1.4, 1.0) if False else box((0, 2.52, 1.4), (1.2, 0.02, 1.2), RED)
    box((0, 0.3, 0), (1.8, 0.25, 6.4), BLACK)
    for z in (-1.7, 2.3):
        for s in (-1, 1): cyl((s * 0.95, 0.42, z), (s * 1.1, 0.42, z), 0.42, BLACK, 12)
    box((0, 0.6, -2.45), (1.7, 0.3, 0.06), CHROME)
    box((0.8, 2.6, -1.0), (0.2, 0.15, 0.2), RED)                                         # tepe lambası

def p_redcross_flag():
    cylv(0, 0, 6.0, 0, 0.05, IRON, v=8)
    box((0, 5.3, 0.85), (0.02, 1.0, 1.6), WHITE)
    box((-0.012, 5.3, 0.85), (0.02, 0.22, 1.0), RED); box((-0.012, 5.3, 0.85), (0.02, 0.8, 0.28), RED)
    box((0.012, 5.3, 0.85), (0.02, 0.22, 1.0), RED); box((0.012, 5.3, 0.85), (0.02, 0.8, 0.28), RED)

def p_stretchers():
    for k, z in enumerate((-0.6, 0.6)):
        for s in (-1, 1): cyl((-1.1, 0.15, z + s * 0.28), (1.1, 0.15, z + s * 0.28), 0.025, WOODL, 6)
        box((0, 0.16, z), (1.8, 0.02, 0.55), CANVO)
        if k == 0: box((0.2, 0.22, z), (1.2, 0.1, 0.5), BED, 0.03)

def p_med_crates():
    med_crate(0, 0); med_crate(0.05, 0, F + 0.6, 0.5); med_crate(0.7, 0.5, F, 0.55); mil_crate(-0.8, 0.4, F, (0.9, 0.5, 0.6))

# ===================================================================== ÜRET
ITEMS = [
    ("Burnt_House", burnt_house, (0, 0)), ("Burnt_Barn", burnt_barn, (12, 0)), ("Burnt_Ruin", burnt_ruin, (25, 0)),
    ("Prop_BurntTree", p_burnt_tree, (33, 0)), ("Prop_BurntCart", p_burnt_cart, (38, 0)), ("Prop_Embers", p_embers, (43, 0)),
    ("Wreck_Boxcar", wreck_boxcar, (0, 20)), ("Wreck_CommandCar", wreck_command, (10, 20)), ("Wreck_Flatcar", wreck_flatcar, (19, 20)),
    ("Wreck_Tender", wreck_tender, (31, 20)), ("Wreck_Loco", wreck_loco, (41, 20)), ("Prop_RailTwist", p_rail_twist, (50, 20)),
    ("Hosp_Tent", hosp_tent, (0, 40)), ("Hosp_TentSmall", hosp_tent_small, (12, 40)), ("Hosp_Ambulance", hosp_ambulance, (22, 40)),
    ("Prop_RedCrossFlag", p_redcross_flag, (29, 40)), ("Prop_Stretchers", p_stretchers, (34, 40)), ("Prop_MedCrates", p_med_crates, (39, 40)),
]
for name, fn, slot in ITEMS:
    at(); fn(); finish(name, slot)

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
    scn.render.resolution_x, scn.render.resolution_y = 1400, 760
    scn.render.filepath = os.path.join(PREV_SITES, fname); bpy.ops.render.render(write_still=True)
if globals().get("SHOTS", True):
    shot("burnt.png", (-12, 13, -6), (22, 0, 0), 22)
    shot("wreck.png", (-12, 13, 14), (25, 0, 20), 20)
    shot("hosp.png", (-12, 12, 34), (20, 0, 40), 22)
    shot("in_tent.png", (-4.6, 1.7, 40), (3, 1.0, 40), 16)
    shot("in_boxcar.png", (-3.2, 1.6, 20), (1.5, 1.0, 20), 16)
print("BRAKEMAN sites OK", done)
