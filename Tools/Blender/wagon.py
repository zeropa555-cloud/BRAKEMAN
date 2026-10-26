# BRAKEMAN: yolcu vagonu — yeni gövde (WagonShell.fbx) + yolcu sırası (WagonSeat.fbx).
# Ölçüler oyundaki çarpışma kutularıyla birebir: 12 m vagon, zemin üstü y=1.2, duvar 1.2..3.8,
# dış yüz x=±1.5, iç yüz x=±1.35, yan kapı z=0'da 1.1 m, uç kapılar 1.1 m, çatı üstü ~3.95 (yürünür).
# Pencere boşlukları sütun düzenine göre (z: ±[1.05..2.2], ±[2.7..3.85], ±[4.35..5.5], y 2.2..3.15);
# kırılan camlar ve sürgülü kapılar Unity'de kalmaya devam eder.
# Koordinatlar UNITY ekseninde: x=sağ, y=yukarı, z=ileri. Kök = vagon merkezi, y=0 (ray seviyesi).
import bpy, bmesh, math, os, random
from mathutils import Vector

OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Wagon"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\wagon_preview"
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREV, exist_ok=True)
random.seed(21)

def B(x, y, z): return Vector((-x, -z, y))

for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
bpy.context.scene.cursor.location = (0, 0, 0)

def mat(name, rgb, metal=0.0, rough=0.6, emit=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if emit > 0:
        b.inputs["Emission Color"].default_value = (*rgb, 1)
        b.inputs["Emission Strength"].default_value = emit
    return m

PAINT   = mat("WagonPaint",    (0.07, 0.15, 0.12), 0.25, 0.5)    # koyu yeşil alt gövde
CREAMO  = mat("WagonCreamOut", (0.50, 0.44, 0.32), 0.05, 0.6)    # üst kuşak (dış)
STRIPE  = mat("WagonStripe",   (0.70, 0.55, 0.20), 0.2, 0.5)     # rol rengi (Unity'de vagon tipine göre değişir)
TRIM    = mat("WagonTrim",     (0.06, 0.06, 0.065), 0.7, 0.5)    # siyah demir
BRASS   = mat("Brass",         (0.62, 0.43, 0.14), 0.95, 0.3)
ROOF    = mat("WagonRoof",     (0.07, 0.07, 0.08), 0.3, 0.75)
WOOD    = mat("WagonWood",     (0.24, 0.13, 0.06), 0.0, 0.55)
WOODD   = mat("WagonWoodDark", (0.12, 0.065, 0.03), 0.0, 0.6)
CREAM   = mat("WagonCream",    (0.55, 0.49, 0.37), 0.0, 0.7)     # iç tavan / üst duvar
FLOOR   = mat("WagonFloor",    (0.17, 0.10, 0.05), 0.0, 0.8)
FLOOR2  = mat("WagonFloorAlt", (0.13, 0.075, 0.04), 0.0, 0.85)
CARPET  = mat("WagonCarpet",   (0.30, 0.06, 0.05), 0.0, 0.95)
GLOW    = mat("WagonGlow",     (1.0, 0.72, 0.4), 0.0, 0.4, emit=6.0)
LEATHER = mat("Leather",       (0.26, 0.12, 0.06), 0.0, 0.55)
LEATH2  = mat("LeatherDark",   (0.12, 0.06, 0.04), 0.0, 0.6)
NET     = mat("RackNet",       (0.05, 0.045, 0.04), 0.2, 0.8)
POSTER  = mat("WagonPoster",   (0.42, 0.33, 0.2), 0.0, 0.9)
SEATL   = mat("SeatLeather",   (0.10, 0.20, 0.13), 0.0, 0.45)    # sıra minderi
IRON    = mat("CastIron",      (0.09, 0.09, 0.1), 0.7, 0.45)

P = []
def keep(o, m, smooth=False, bev=0.0):
    o.data.materials.clear(); o.data.materials.append(m)
    if bev > 0:
        mod = o.modifiers.new("bev", 'BEVEL'); mod.width = bev; mod.segments = 1; mod.limit_method = 'ANGLE'
    for p in o.data.polygons: p.use_smooth = smooth
    P.append(o)
    return o

def box(c, size, m, bev=0.004, rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (size[0], size[2], size[1])
    if rot: o.rotation_euler = rot
    bpy.ops.object.transform_apply(rotation=True, scale=True)
    return keep(o, m, False, bev)

def bx(x0, x1, y0, y1, z0, z1, m, bev=0.004):
    """Aralıklarla kutu (Unity ekseninde)."""
    return box(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)), m, bev)

def sx(s, a, b):
    return (min(s * a, s * b), max(s * a, s * b))

def cyl(p0, p1, r, m, verts=10):
    a, b = B(*p0), B(*p1)
    d = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=d.length, location=(a + b) / 2)
    o = bpy.context.active_object
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m, True)

def sphere(c, r, m, seg=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=seg // 2, radius=r, location=B(*c))
    return keep(bpy.context.active_object, m, True)

def prism(pts, z0, z1, m, name="Prism"):
    """x-y düzleminde çokgen profil, z0..z1 boyunca uzatılır (Unity ekseni)."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    r0 = [bm.verts.new(B(x, y, z0)) for x, y in pts]
    r1 = [bm.verts.new(B(x, y, z1)) for x, y in pts]
    caps = [bm.faces.new(r0), bm.faces.new(list(reversed(r1)))]
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new([r0[i], r0[j], r1[j], r1[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=caps)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    return keep(o, m)

def join_export(objs, name, fname):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
        o.select_set(False)
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    ob = bpy.context.active_object
    ob.name = ob.data.name = name
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, fname), use_selection=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             mesh_smooth_type='FACE', add_leaf_bones=False)
    return ob

# =====================================================================
# 1) YOLCU SIRASI — kök: sıranın ayak izinin ortası, zemin seviyesi.
#    Koridor -x yönünde, duvar +x tarafında (x=+0.30). Minder üstü y=0.50.
# =====================================================================
P = []
side_prof = [(-0.31, 0.00), (-0.23, 0.00), (-0.21, 0.33), (0.17, 0.33), (0.20, 0.00), (0.28, 0.00),
             (0.29, 0.98), (0.22, 0.98), (0.19, 0.64), (-0.24, 0.64), (-0.30, 0.60), (-0.27, 0.50),
             (-0.23, 0.52), (-0.24, 0.42), (-0.27, 0.36)]
for zc in (-0.66, 0.66):
    prism(side_prof, zc - 0.02, zc + 0.02, IRON, "SeatEnd")                     # dökme demir yan ayak
    bx(-0.28, 0.20, 0.64, 0.675, zc - 0.04, zc + 0.04, WOOD, bev=0.012)        # kolçak
    sphere((-0.285, 0.655, zc), 0.035, WOODD, seg=10)                           # kolçak ucu topuz
bx(-0.27, 0.26, 0.33, 0.40, -0.64, 0.64, WOOD, bev=0.006)                       # oturak tablası
bx(-0.285, -0.25, 0.17, 0.40, -0.64, 0.64, WOODD, bev=0.004)                    # ön etek
bx(-0.29, 0.25, 0.40, 0.50, -0.62, 0.62, SEATL, bev=0.03)                       # minder
for zi in (-0.42, -0.14, 0.14, 0.42):                                            # kapitone düğmeler
    for xi in (-0.15, 0.08):
        sphere((xi, 0.502, zi), 0.011, LEATH2, seg=8)
bx(0.25, 0.30, 0.33, 1.00, -0.64, 0.64, WOOD, bev=0.006)                        # sırtlık tahtası
box((0.215, 0.74, 0), (0.07, 0.46, 1.22), SEATL, bev=0.025, rot=(0, math.radians(-8), 0))  # sırt minderi
for zi in (-0.42, -0.14, 0.14, 0.42):
    for yi in (0.62, 0.84):
        sphere((0.18 + (yi - 0.74) * 0.14, yi, zi), 0.011, LEATH2, seg=8)
cyl((0.275, 1.0, -0.66), (0.275, 1.0, 0.66), 0.028, WOODD, verts=12)             # üst tutamak
bx(-0.288, -0.284, 0.27, 0.31, -0.07, 0.07, BRASS, bev=0.0)                     # pirinç numara levhası
bx(-0.20, 0.17, 0.05, 0.07, -0.60, 0.60, IRON, bev=0.0)                         # alt bağlantı demiri
seat = join_export(P, "WagonSeat", "WagonSeat.fbx")

# sıra önizlemesi
scn = bpy.context.scene
def clear_cams():
    for ob in list(scn.objects):
        if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
def sun(pos, e):
    ld = bpy.data.lights.new("L", 'SUN'); ld.energy = e
    lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
    lo.rotation_mode = 'QUATERNION'; lo.rotation_quaternion = (B(0, 0, 0) - B(*pos)).to_track_quat('-Z', 'Y')
def point(pos, e, col=(1.0, 0.75, 0.45)):
    ld = bpy.data.lights.new("P", 'POINT'); ld.energy = e; ld.color = col
    lo = bpy.data.objects.new("P", ld); scn.collection.objects.link(lo); lo.location = B(*pos)
def shot(campos, target, lens, fname):
    for ob in list(scn.objects):
        if ob.type == 'CAMERA': bpy.data.objects.remove(ob, do_unlink=True)
    cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
    cam.location = B(*campos)
    cam.rotation_mode = 'QUATERNION'; cam.rotation_quaternion = (B(*target) - cam.location).to_track_quat('-Z', 'Y')
    cd.lens = lens; cd.clip_start = 0.02; scn.camera = cam
    scn.render.filepath = os.path.join(PREV, fname)
    bpy.ops.render.render(write_still=True)

scn.world = scn.world or bpy.data.worlds.new("W")
scn.world.use_nodes = True
bg = scn.world.node_tree.nodes.get("Background")
if bg: bg.inputs[0].default_value = (0.32, 0.33, 0.36, 1); bg.inputs[1].default_value = 0.8
scn.render.resolution_x, scn.render.resolution_y = 1280, 720
clear_cams()
sun((-2.0, 2.5, 1.0), 4.0); sun((1.5, 1.0, -1.0), 1.5)
shot((-1.9, 1.1, 1.3), (0, 0.5, 0), 40, "wagon_seat.png")

# =====================================================================
# 2) VAGON GÖVDESİ
# =====================================================================
P = []
F, WT = 1.2, 3.8           # zemin üstü, duvar üstü
XO, XI = 1.5, 1.35         # dış / iç yüz
HZ, ZI = 6.0, 5.85         # uç dış / iç yüz
SILL, HEAD, DTOP = F + 1.0, F + 1.95, F + 2.15
DH = 0.55                  # kapı yarı genişliği
PIERS = [0.8, 2.45, 4.1, 5.75]                       # sütun merkezleri (pozitif yarı)
WINS = [(1.05, 2.2), (2.7, 3.85), (4.35, 5.5)]       # pencere boşlukları (pozitif yarı)
def roofY(x): return 3.80 + 0.13 * (1 - (x / 1.62) ** 2)
def ceilY(x): return 3.76 + 0.09 * (1 - (x / 1.35) ** 2)

def arch(fn, w, th, z0, z1, m, n=18, name="Arch"):
    xs = [-w + 2 * w * i / n for i in range(n + 1)]
    pts = [(x, fn(x)) for x in xs] + [(x, fn(x) - th) for x in reversed(xs)]
    return prism(pts, z0, z1, m, name)

for s in (-1, 1):
    # --- dış kaplama (alt yeşil, üst krem), kapı boşluğu kesik ---
    for za, zb in ((-HZ, -DH), (DH, HZ)):
        bx(*sx(s, 1.45, XO), F, SILL, za, zb, PAINT, bev=0.0)
        bx(*sx(s, 1.45, XO), HEAD, WT, za, zb, CREAMO, bev=0.0)
    bx(*sx(s, 1.45, XO), DTOP, WT, -DH, DH, CREAMO, bev=0.0)
    for zc in PIERS:
        for k in (-1, 1):
            bx(*sx(s, 1.45, XO), SILL, HEAD, k * zc - 0.25, k * zc + 0.25, CREAMO, bev=0.0)
    # --- iç kaplama: alt ahşap lambri, üst krem ---
    for za, zb in ((-ZI, -DH), (DH, ZI)):
        bx(*sx(s, XI, 1.38), F, SILL, za, zb, WOOD, bev=0.0)
        bx(*sx(s, XI, 1.38), HEAD, WT, za, zb, CREAM, bev=0.0)
        bx(*sx(s, 1.335, XI), F, F + 0.11, za, zb, WOODD, bev=0.003)          # süpürgelik
        bx(*sx(s, 1.335, XI), SILL - 0.06, SILL - 0.01, za, zb, WOODD, bev=0.003)  # bel kuşağı
        bx(*sx(s, 1.32, XI), WT - 0.08, WT, za, zb, WOODD, bev=0.004)          # tavan pervazı
    bx(*sx(s, XI, 1.38), DTOP, WT, -DH, DH, CREAM, bev=0.0)
    for zc in PIERS:
        for k in (-1, 1):
            bx(*sx(s, XI, 1.38), SILL, HEAD, k * zc - 0.25, k * zc + 0.25, CREAM, bev=0.0)
            bx(*sx(s, 1.338, XI), F + 0.11, SILL - 0.06, k * zc - 0.03, k * zc + 0.03, WOODD, bev=0.002)  # lambri dikmeleri
    for zc in (1.9, 3.55, 5.2):                                                 # ara dikmeler (panel görüntüsü)
        for k in (-1, 1):
            bx(*sx(s, 1.338, XI), F + 0.11, SILL - 0.06, k * zc - 0.025, k * zc + 0.025, WOODD, bev=0.002)
    # --- pencereler: içten dışa kasa, iç pervaz rafı, dış siyah çerçeve ---
    for za, zb in WINS:
        for k in (-1, 1):
            z0, z1 = sorted((k * za, k * zb))
            bx(*sx(s, 1.36, 1.49), SILL - 0.02, SILL + 0.015, z0, z1, WOODD, bev=0.0)
            bx(*sx(s, 1.36, 1.49), HEAD - 0.015, HEAD + 0.02, z0, z1, WOODD, bev=0.0)
            bx(*sx(s, 1.36, 1.49), SILL, HEAD, z0 - 0.02, z0 + 0.015, WOODD, bev=0.0)
            bx(*sx(s, 1.36, 1.49), SILL, HEAD, z1 - 0.015, z1 + 0.02, WOODD, bev=0.0)
            bx(*sx(s, 1.26, XI), SILL - 0.03, SILL + 0.01, z0 - 0.04, z1 + 0.04, WOOD, bev=0.006)   # iç pervaz rafı
            bx(*sx(s, XO, 1.515), SILL - 0.05, SILL, z0 - 0.05, z1 + 0.05, TRIM, bev=0.002)          # dış denizlik
            bx(*sx(s, XO, 1.512), HEAD, HEAD + 0.04, z0 - 0.04, z1 + 0.04, TRIM, bev=0.002)
            bx(*sx(s, XO, 1.512), SILL, HEAD, z0 - 0.04, z0, TRIM, bev=0.0)
            bx(*sx(s, XO, 1.512), SILL, HEAD, z1, z1 + 0.04, TRIM, bev=0.0)
    # --- dış süsler ---
    bx(*sx(s, XO, 1.52), 3.40, 3.60, -HZ, HZ, STRIPE, bev=0.003)              # rol rengi kuşak
    bx(*sx(s, XO, 1.518), 3.36, 3.39, -HZ, HZ, BRASS, bev=0.0)
    bx(*sx(s, XO, 1.518), 3.61, 3.64, -HZ, HZ, BRASS, bev=0.0)
    bx(*sx(s, XO, 1.52), F, F + 0.07, -HZ, HZ, TRIM, bev=0.002)                # alt kuşak
    for zc in PIERS + [1.9, 3.55, 5.2]:                                        # alt panel çıtaları
        for k in (-1, 1):
            if abs(zc) > 5.9: continue
            bx(*sx(s, XO, 1.512), F + 0.07, SILL - 0.05, k * zc - 0.02, k * zc + 0.02, TRIM, bev=0.0)
    for k in range(40):                                                        # perçinler
        z = -5.85 + k * 0.3
        if abs(z) < DH + 0.05: continue
        cyl((s * 1.52, F + 0.035, z), (s * 1.53, F + 0.035, z), 0.009, BRASS, verts=6)
    bx(*sx(s, 1.5, 1.55), 0.92, 1.17, -HZ, HZ, TRIM, bev=0.004)                # şasi kirişi
    # kapı: kasa + tutamak çubukları + numara levhası
    for k in (-1, 1):
        bx(*sx(s, 1.36, 1.5), F, DTOP, *sorted((k * (DH - 0.015), k * (DH + 0.02))), WOODD, bev=0.0)
        bx(*sx(s, XO, 1.515), F, DTOP + 0.04, k * (DH + 0.04) - 0.02, k * (DH + 0.04) + 0.02, TRIM, bev=0.0)
        cyl((s * 1.58, 1.45, k * 0.7), (s * 1.58, 2.75, k * 0.7), 0.016, BRASS)
        for y in (1.5, 2.7):
            cyl((s * 1.5, y, k * 0.7), (s * 1.58, y, k * 0.7), 0.01, BRASS, verts=6)
    bx(*sx(s, 1.36, 1.5), DTOP - 0.02, DTOP + 0.015, -DH, DH, WOODD, bev=0.0)
    bx(*sx(s, XO, 1.515), DTOP, DTOP + 0.05, -DH - 0.06, DH + 0.06, TRIM, bev=0.0)
    bx(*sx(s, 1.35, 1.5), F - 0.005, F + 0.008, -DH, DH, IRON, bev=0.0)        # eşik sacı
    bx(*sx(s, XO, 1.512), 3.0, 3.12, 4.7, 5.1, BRASS, bev=0.002)               # vagon no levhası
    # oluk + çatı kenarı
    bx(*sx(s, 1.60, 1.65), 3.76, 3.80, -HZ - 0.08, HZ + 0.08, TRIM, bev=0.003)

# --- uç duvarlar ---
for e in (-1, 1):
    zo0, zo1 = sorted((e * (HZ - 0.05), e * HZ))
    zi0, zi1 = sorted((e * ZI, e * (ZI + 0.03)))
    zs0, zs1 = sorted((e * (ZI - 0.015), e * ZI))
    for a, b in ((-XO, -DH), (DH, XO)):
        bx(a, b, F, WT, zo0, zo1, PAINT, bev=0.0)
        bx(max(a, -XI), min(b, XI), F, SILL, zi0, zi1, WOOD, bev=0.0)
        bx(max(a, -XI), min(b, XI), SILL, WT, zi0, zi1, CREAM, bev=0.0)
        bx(max(a, -XI), min(b, XI), F, F + 0.11, zs0, zs1, WOODD, bev=0.002)
        bx(max(a, -XI), min(b, XI), SILL - 0.06, SILL - 0.01, zs0, zs1, WOODD, bev=0.002)
    bx(-DH, DH, DTOP, WT, zo0, zo1, PAINT, bev=0.0)
    bx(-DH, DH, DTOP, WT, zi0, zi1, CREAM, bev=0.0)
    gz0, gz1 = sorted((e * ZI, e * HZ))
    gxs = [1.5 - 3.0 * i / 16 for i in range(17)]
    prism([(-1.5, 3.75), (1.5, 3.75)] + [(x, roofY(x) - 0.05) for x in gxs], gz0, gz1, PAINT, "Gable")
    # kapı kasası (iç/dış)
    for k in (-1, 1):
        bx(*sorted((k * (DH - 0.015), k * (DH + 0.02))), F, DTOP, *sorted((e * ZI, e * HZ)), WOODD, bev=0.0)
        bx(k * (DH + 0.04) - 0.025, k * (DH + 0.04) + 0.025, F, DTOP + 0.05, *sorted((e * HZ, e * (HZ + 0.015))), TRIM, bev=0.0)
        cyl((k * 0.78, 1.5, e * 6.06), (k * 0.78, 3.0, e * 6.06), 0.016, BRASS)          # uç tutamaklar
        for y in (1.55, 2.95):
            cyl((k * 0.78, y, e * HZ), (k * 0.78, y, e * 6.06), 0.01, BRASS, verts=6)
        bx(k * XO - 0.04, k * XO + 0.04, 0.92, WT, e * HZ - 0.04, e * HZ + 0.04, TRIM, bev=0.006)  # köşe dikmeleri
    bx(-DH, DH, DTOP - 0.02, DTOP + 0.015, *sorted((e * ZI, e * HZ)), WOODD, bev=0.0)
    bx(-DH - 0.07, DH + 0.07, DTOP, DTOP + 0.06, *sorted((e * HZ, e * (HZ + 0.015))), TRIM, bev=0.0)
    bx(-DH, DH, F - 0.005, F + 0.008, *sorted((e * ZI, e * HZ)), IRON, bev=0.0)
    bx(-XO, XO, F, F + 0.07, *sorted((e * HZ, e * (HZ + 0.02))), TRIM, bev=0.002)
    bx(-XO, XO, 0.92, 1.17, *sorted((e * (HZ - 0.06), e * (HZ + 0.03))), TRIM, bev=0.004)   # tampon kirişi
    # uç fener (sağ üst köşe)
    cyl((1.05, 3.25, e * HZ), (1.05, 3.25, e * 6.12), 0.012, TRIM, verts=6)
    bx(0.98, 1.12, 3.06, 3.24, *sorted((e * 6.08, e * 6.2)), TRIM, bev=0.006)
    bx(1.0, 1.10, 3.08, 3.2, *sorted((e * 6.07, e * 6.21)), GLOW, bev=0.0)

# iç uç süsleri: ön duvarda saat, arkada harita panosu
zc = ZI - 0.02
cyl((0, 3.56, zc), (0, 3.56, zc - 0.05), 0.14, BRASS, verts=24)
cyl((0, 3.56, zc - 0.05), (0, 3.56, zc - 0.055), 0.12, CREAM, verts=24)
box((0.0, 3.6, zc - 0.058), (0.012, 0.08, 0.004), TRIM, bev=0.0)
box((0.03, 3.56, zc - 0.059), (0.06, 0.01, 0.004), TRIM, bev=0.0, rot=(0, math.radians(30), 0))
bx(0.75, 1.25, 2.35, 3.0, -ZI + 0.005, -ZI + 0.04, WOODD, bev=0.006)
bx(0.79, 1.21, 2.39, 2.96, -ZI + 0.04, -ZI + 0.045, POSTER, bev=0.0)
for k in range(5):
    y = 2.48 + k * 0.1
    bx(0.83, 0.83 + 0.15 + random.random() * 0.2, y, y + 0.012, -ZI + 0.045, -ZI + 0.048, WOODD, bev=0.0)

# --- zemin ---
bx(-XO, XO, 0.90, 1.17, -HZ, HZ, TRIM, bev=0.0)
n = 15
for i in range(n):
    x0 = -XI + 2 * XI * i / n
    bx(x0 + 0.003, x0 + 2 * XI / n - 0.003, 1.17, F, -ZI, ZI, FLOOR if i % 2 else FLOOR2, bev=0.0)
bx(-0.42, 0.42, F, F + 0.006, -5.6, 5.6, CARPET, bev=0.0)
for s in (-1, 1):
    bx(s * 0.42 - 0.02, s * 0.42 + 0.02, F, F + 0.008, -5.6, 5.6, BRASS, bev=0.0)

# --- çatı (hafif kamburlu) + ortadan yürüyüş tahtası (çarpışma üstü 3.95) ---
arch(roofY, 1.62, 0.05, -HZ - 0.08, HZ + 0.08, ROOF, name="Roof")
for k in range(13):
    z = -HZ + k * 1.0
    arch(lambda x: roofY(x) + 0.012, 1.62, 0.02, z - 0.02, z + 0.02, ROOF, name="RoofSeam")
for k in range(21):
    z = -5.8 + k * 0.58
    bx(-0.34, 0.34, 3.90, 3.93, z - 0.04, z + 0.04, WOODD, bev=0.0)
for x in (-0.19, 0.0, 0.19):
    bx(x - 0.085, x + 0.085, 3.93, 3.96, -HZ, HZ, WOOD, bev=0.003)
for x in (-0.85, 0.85):                                                         # havalandırmalar
    for z in (-4.5, -1.5, 1.5, 4.5):
        y0 = roofY(x) - 0.02
        cyl((x, y0, z), (x, y0 + 0.11, z), 0.07, TRIM, verts=12)
        cyl((x, y0 + 0.11, z), (x, y0 + 0.14, z), 0.11, TRIM, verts=12)

# --- iç tavan + kaburgalar ---
arch(ceilY, XI, 0.02, -ZI, ZI, CREAM, name="Ceiling")
for k in range(10):
    z = -5.4 + k * 1.2
    arch(lambda x: ceilY(x) - 0.018, XI, 0.03, z - 0.03, z + 0.03, WOODD, name="CeilRib")

# --- bagaj rafları ---
for s in (-1, 1):
    for za, zb in ((-5.7, -0.85), (0.85, 5.7)):
        for zr in [za + (zb - za) * i / 4 for i in range(5)]:
            cyl((s * XI, 3.40, zr), (s * 1.02, 3.40, zr), 0.012, BRASS, verts=8)
            cyl((s * XI, 3.18, zr), (s * 1.12, 3.40, zr), 0.01, BRASS, verts=8)
        cyl((s * 1.02, 3.40, za), (s * 1.02, 3.40, zb), 0.012, BRASS, verts=8)
        cyl((s * 1.03, 3.47, za), (s * 1.03, 3.47, zb), 0.011, BRASS, verts=8)
        cyl((s * 1.31, 3.40, za), (s * 1.31, 3.40, zb), 0.01, BRASS, verts=8)
        bx(*sx(s, 1.03, 1.32), 3.395, 3.405, za, zb, NET, bev=0.0)
        for zr in (za, zb):
            cyl((s * 1.03, 3.40, zr), (s * 1.03, 3.47, zr), 0.01, BRASS, verts=6)
    # raftaki bavullar
    for i in range(7):
        z = random.choice((-1, 1)) * (1.2 + random.random() * 4.2)
        h = 0.14 + random.random() * 0.16
        l = 0.32 + random.random() * 0.3
        sm = LEATHER if random.random() < 0.6 else LEATH2
        bx(*sx(s, 1.06, 1.29), 3.405, 3.405 + h, z - l / 2, z + l / 2, sm, bev=0.02)
        bx(*sx(s, 1.055, 1.295), 3.405, 3.405 + h + 0.004, z - 0.02, z + 0.02, TRIM, bev=0.0)
        bx(*sx(s, 1.03, 1.06), 3.405 + h * 0.4, 3.405 + h * 0.6, z - 0.06, z + 0.06, LEATH2, bev=0.0)

# --- tutunma boruları + askılar ---
for s in (-1, 1):
    cyl((s * 0.55, 3.62, -5.6), (s * 0.55, 3.62, 5.6), 0.015, BRASS)
    for z in (-5.2, -2.6, 0.0, 2.6, 5.2):
        cyl((s * 0.55, 3.62, z), (s * 0.55, ceilY(0.55), z), 0.01, BRASS, verts=6)
    for k in range(14):
        z = -5.0 + k * 0.77
        if abs(z) < 0.3: continue
        bx(s * 0.55 - 0.012, s * 0.55 + 0.012, 3.42, 3.62, z - 0.003, z + 0.003, LEATH2, bev=0.0)
        bpy.ops.mesh.primitive_torus_add(major_radius=0.045, minor_radius=0.008, major_segments=12, minor_segments=6,
                                         location=B(s * 0.55, 3.38, z), rotation=(0, 0, 0))
        tor = bpy.context.active_object
        tor.rotation_euler = (math.radians(90), 0, math.radians(90))
        bpy.ops.object.transform_apply(rotation=True)
        keep(tor, LEATH2, True)

# --- tavan lambaları (z -3.6 / 0 / 3.6) ---
LAMPS = (-3.6, 0.0, 3.6)
for z in LAMPS:
    cyl((0, 3.85, z), (0, 3.83, z), 0.08, BRASS, verts=16)
    cyl((0, 3.83, z), (0, 3.66, z), 0.008, BRASS, verts=6)
    bpy.ops.mesh.primitive_cone_add(vertices=16, radius1=0.15, radius2=0.04, depth=0.07, location=B(0, 3.63, z))
    keep(bpy.context.active_object, BRASS, True)
    sphere((0, 3.55, z), 0.075, GLOW, seg=14)

shell = join_export(P, "WagonShell", "WagonShell.fbx")

# =====================================================================
# 3) ÖNİZLEME: dış + iç (sıralar yerinde)
# =====================================================================
for bz in (-4.6, -2.4, 2.0, 4.2):
    for s in (-1, 1):
        d = seat.copy(); scn.collection.objects.link(d)
        d.location = B(s * 1.05, F, bz)
        d.rotation_euler = (0, 0, 0 if s > 0 else math.pi)
clear_cams()
sun((5.0, 6.0, 4.0), 3.5); sun((-3.0, 2.0, -4.0), 1.0)
shot((6.2, 3.4, 9.0), (0, 2.4, 1.5), 32, "wagon_ext.png")
clear_cams()
for z in LAMPS: point((0, 3.4, z), 60)
bg.inputs[1].default_value = 0.15
shot((0.35, 2.75, -5.6), (-0.1, 2.3, 3.0), 22, "wagon_int.png")
shot((-0.9, 2.3, 1.2), (1.2, 1.9, 3.6), 24, "wagon_int2.png")
print("BRAKEMAN wagon OK", len(shell.data.polygons), len(seat.data.polygons))
