# BRAKEMAN: lokomotif kabini — ocak (fırın), gaz kolu, makas kolu, buhar valfi ve kabin eşyaları.
# Her parça ayrı FBX (Art/Models/Cab). Koordinatlar UNITY ekseninde: x=sağ, y=yukarı, z=ileri.
#   Firebox      : kök = alt orta, ön yüz -z (ateşçinin baktığı taraf). 1.3 x 1.2 x 0.7
#   LeverBase    : gaz kolu ayağı + dişli yay (kol x ekseninde döner), kök = zemin, mil y=0.9
#   SwitchBase   : makas kolu ayağı (kol z ekseninde döner), kök = zemin, mil y=0.9
#   LeverHandle  : kol (kök = mil), +y yönünde 0.75
#   ValveWheel   : buhar valfi el çarkı (ekseni y), ValvePipe: boru + gövde
#   CabProps     : kabin eşyaları, lokomotif yerel koordinatlarında (kök 0,0,0)
import bpy, bmesh, math, os, random
from mathutils import Vector

OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Cab"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\cab_preview"
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREV, exist_ok=True)
random.seed(3)

def B(x, y, z): return Vector((-x, -z, y))

for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
bpy.context.scene.cursor.location = (0, 0, 0)

def mat(name, rgb, metal=0.0, rough=0.6, emit=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = 4.0
    return m

IRON  = mat("CastIron", (0.06, 0.06, 0.065), 0.7, 0.55)
STEEL = mat("Steel", (0.32, 0.31, 0.30), 0.9, 0.35)
BRASS = mat("Brass", (0.62, 0.43, 0.14), 0.95, 0.3)
RED   = mat("RedPaint", (0.45, 0.05, 0.03), 0.2, 0.45)
GLOW  = mat("FireGlow", (1.0, 0.45, 0.1), 0.0, 0.5, emit=(1.0, 0.35, 0.05))
FACE  = mat("GaugeFace", (0.85, 0.82, 0.72), 0.0, 0.4)
GLASS = mat("Glass", (0.5, 0.65, 0.7), 0.0, 0.05)
WOOD  = mat("Wood", (0.20, 0.09, 0.035), 0.0, 0.5)
GREEN = mat("SwitchGreen", (0.07, 0.22, 0.10), 0.3, 0.45)
WHITE = mat("WhitePaint", (0.8, 0.8, 0.76), 0.0, 0.5)
LAMP  = mat("LanternGlow", (1.0, 0.8, 0.45), 0.0, 0.3, emit=(1.0, 0.7, 0.35))
RUST  = mat("Rust", (0.24, 0.10, 0.045), 0.3, 0.85)
LEATH = mat("Leather", (0.16, 0.08, 0.04), 0.0, 0.7)

P = []
def keep(o, m, smooth=False, bev=0.0, seg=2):
    o.data.materials.clear(); o.data.materials.append(m)
    if bev > 0:
        mod = o.modifiers.new("bev", 'BEVEL'); mod.width = bev; mod.segments = seg; mod.limit_method = 'ANGLE'
    for p in o.data.polygons: p.use_smooth = smooth
    P.append(o)
    return o

def box(c, size, m, bev=0.006, rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (size[0], size[2], size[1])
    if rot: o.rotation_euler = rot
    bpy.ops.object.transform_apply(rotation=True, scale=True)
    return keep(o, m, False, bev)

def cyl(p0, p1, r, m, verts=16, r2=None):
    a, b = B(*p0), B(*p1)
    d = b - a
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=d.length, location=(a + b) / 2)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=d.length, location=(a + b) / 2)
    o = bpy.context.active_object
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m, True)

def sphere(c, r, m, seg=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=seg // 2, radius=r, location=B(*c))
    return keep(bpy.context.active_object, m, True)

def torus(c, R, r, m, axis='y', seg=32):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=seg, minor_segments=8, location=B(*c))
    o = bpy.context.active_object
    if axis == 'z': o.rotation_euler = (math.radians(90), 0, 0)
    if axis == 'x': o.rotation_euler = (0, math.radians(90), 0)
    bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m, True)

def rivets(p0, p1, n, m=STEEL, r=0.009, normal=(0, 0, -1)):
    for k in range(n):
        t = k / max(1, n - 1)
        c = Vector(p0).lerp(Vector(p1), t)
        nv = Vector(normal)
        sphere(tuple(c + nv * 0.004), r, m, seg=8)

def finish(name):
    global P
    bpy.ops.object.select_all(action='DESELECT')
    for o in P:
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
    for o in P: o.select_set(True)
    bpy.context.view_layer.objects.active = P[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = o.data.name = name
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             mesh_smooth_type='FACE', add_leaf_bones=False)
    o.hide_set(True); o.hide_render = True
    P = []
    return o

DONE = {}

# =====================================================================  OCAK (FIREBOX)
W, H, D = 1.3, 1.2, 0.7
fz = -D / 2                                                   # ön yüz
box((0, H / 2, 0.02), (W - 0.04, H - 0.04, D - 0.04), IRON, bev=0.03)
box((0, H - 0.03, 0.0), (W, 0.06, D), IRON, bev=0.01)          # üst kapak
box((0, 0.04, 0.0), (W + 0.04, 0.08, D + 0.04), IRON, bev=0.01)  # taban kaidesi
# ön plaka çerçevesi + perçinler
box((0, H / 2, fz - 0.005), (W - 0.06, H - 0.12, 0.02), IRON, bev=0.008)
for y in (0.1, H - 0.1):
    rivets((-W / 2 + 0.08, y, fz - 0.015), (W / 2 - 0.08, y, fz - 0.015), 11)
for x in (-W / 2 + 0.06, W / 2 - 0.06):
    rivets((x, 0.15, fz - 0.015), (x, H - 0.15, fz - 0.015), 8)
# ateş ağzı: içeride parlayan alev, önünde ızgaralı kapak
dy, dw, dh = 0.56, 0.52, 0.36
box((0, dy, fz - 0.022), (dw - 0.04, dh - 0.04, 0.006), GLOW, bev=0.0)   # ön plakanın önünde: ızgara arasından görünür
box((0, dy, fz + 0.03), (dw - 0.02, dh - 0.02, 0.02), mat("FireDeep", (0.6, 0.12, 0.02), 0.0, 0.6, emit=(0.8, 0.15, 0.02)), bev=0.0)
HINGE = (-dw / 2 - 0.045, dy, fz - 0.03)
for y in (dy - 0.12, dy + 0.12):                               # menteşeler (sol, gövdede)
    cyl((-dw / 2 - 0.045, y - 0.04, fz - 0.03), (-dw / 2 - 0.045, y + 0.04, fz - 0.03), 0.018, STEEL)
# --- kapak (ayrı obje: menteşeden açılır) ---
n0 = len(P)
for s in (-1, 1):
    box((s * dw / 2, dy, fz - 0.035), (0.05, dh + 0.05, 0.03), IRON, bev=0.006)
for s in (-1, 1):
    box((0, dy + s * dh / 2, fz - 0.035), (dw + 0.05, 0.05, 0.03), IRON, bev=0.006)
for k in range(4):                                             # ızgara çubukları
    y = dy - dh / 2 + (k + 1) * dh / 5
    box((0, y, fz - 0.04), (dw - 0.02, 0.026, 0.02), IRON, bev=0.004)
for y in (dy - 0.12, dy + 0.12):                               # menteşe kolları
    box((-dw / 2 - 0.02, y, fz - 0.03), (0.05, 0.03, 0.012), STEEL, bev=0.0)
box((dw / 2 + 0.03, dy, fz - 0.05), (0.03, 0.12, 0.03), STEEL)    # mandal
sphere((dw / 2 + 0.03, dy + 0.07, fz - 0.07), 0.024, BRASS)
DOOR = P[n0:]
del P[n0:]
# kül çekmecesi
box((0, 0.17, fz - 0.03), (0.8, 0.14, 0.04), IRON, bev=0.008)
cyl((-0.12, 0.17, fz - 0.07), (0.12, 0.17, fz - 0.07), 0.012, BRASS)
for x in (-0.12, 0.12): cyl((x, 0.17, fz - 0.05), (x, 0.17, fz - 0.075), 0.01, BRASS)
# üstte basınç saatleri (pirinç çerçeve, beyaz kadran, kırmızı ibre)
NEEDLES = {}
for x, nname in ((-0.32, "NeedleFuel"), (0.32, "NeedlePressure")):
    c = (x, H + 0.13, fz + 0.08)
    cyl((x, H, fz + 0.12), (x, H + 0.08, fz + 0.12), 0.018, BRASS)
    cyl((x, H + 0.13, fz + 0.1), (x, H + 0.13, fz + 0.06), 0.11, BRASS, verts=28)
    cyl((x, H + 0.13, fz + 0.059), (x, H + 0.13, fz + 0.055), 0.095, FACE, verts=28)
    for k in range(9):                                         # çentikler
        a = math.radians(-135 + k * 33.75)
        box((x + math.sin(a) * 0.08, H + 0.13 + math.cos(a) * 0.08, fz + 0.053), (0.006, 0.016, 0.003), IRON, bev=0.0,
            rot=(0, -a, 0))
    # ibre: ayrı obje, kökü kadran merkezinde, yukarı bakar (Unity'de z ekseninde döner)
    n0 = len(P)
    box((x, H + 0.13 + 0.035, fz + 0.05), (0.008, 0.075, 0.004), RED, bev=0.0)
    box((x, H + 0.13 - 0.012, fz + 0.05), (0.012, 0.024, 0.004), RED, bev=0.0)
    sphere((x, H + 0.13, fz + 0.048), 0.01, BRASS, seg=8)
    NEEDLES[nname] = (P[n0:], (x, H + 0.13, fz + 0.05))
    del P[n0:]
    # kadran yazısı yerine renk bandı: ilk kadran turuncu (ateş), ikinci kırmızı uç (aşırı basınç)
    for k in range(6):
        a = math.radians(-135 + 270 * (k + 0.5) / 6)
        hot = (k >= 5) if nname == "NeedlePressure" else (k >= 3)
        if hot:
            box((x + math.sin(a) * 0.067, H + 0.13 + math.cos(a) * 0.067, fz + 0.054), (0.03, 0.01, 0.002),
                RED if nname == "NeedlePressure" else mat("FireGlow", (1.0, 0.45, 0.1)), bev=0.0, rot=(0, -a, 0))
# su göstergesi camı (sağ)
cyl((0.5, 0.62, fz - 0.05), (0.5, 1.0, fz - 0.05), 0.014, GLASS)
cyl((0.5, 0.75, fz - 0.05), (0.5, 0.62, fz - 0.05), 0.0125, mat("Water", (0.15, 0.35, 0.5), 0.0, 0.1))
for y in (0.6, 1.02):
    box((0.5, y, fz - 0.04), (0.05, 0.04, 0.05), BRASS, bev=0.004)
# borular: üstten kabin tavanına, arkaya kıvrılıp duvara
for x in (-0.15, 0.15):
    cyl((x, H, 0.15), (x, 2.25, 0.15), 0.035, STEEL)
    cyl((x, 2.25, 0.15), (x, 2.25, 0.4), 0.035, STEEL)
    for y in (H + 0.3, 1.9):
        cyl((x, y - 0.02, 0.15), (x, y + 0.02, 0.15), 0.05, BRASS)
cyl((-0.15, 1.7, 0.15), (0.15, 1.7, 0.15), 0.02, STEEL)
box((0, 0.95, fz - 0.016), (0.3, 0.07, 0.01), BRASS, bev=0.002)   # isim levhası
# gövde + kapak: aynı FBX'te iki obje; kapağın kökü menteşede
def join_parts(parts, name, origin):
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = o.data.name = name
    bpy.context.scene.cursor.location = origin
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.context.scene.cursor.location = (0, 0, 0)
    return o
body = join_parts(P, "Firebox", (0, 0, 0)); P = []
door = join_parts(DOOR, "FireDoor", B(*HINGE))
needle_objs = [join_parts(parts, nm, B(*piv)) for nm, (parts, piv) in NEEDLES.items()]
bpy.ops.object.select_all(action='DESELECT')
body.select_set(True); door.select_set(True)
for o in needle_objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Firebox.fbx"), use_selection=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         mesh_smooth_type='FACE', add_leaf_bones=False)
for o in [body, door] + needle_objs: o.hide_set(True); o.hide_render = True
for o in needle_objs: DONE[o.name] = o
DONE["Firebox"] = body
DONE["FireDoor"] = door

# =====================================================================  GAZ KOLU AYAĞI (kol x ekseninde döner)
def lever_base(name, paint, plane):
    # gövde: dökme demir, aşağı genişleyen
    cyl((0, 0, 0), (0, 0.06, 0), 0.2, IRON, verts=24)
    cyl((0, 0.06, 0), (0, 0.82, 0), 0.11, paint, verts=20, r2=0.07)
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        sphere((math.cos(a) * 0.15, 0.06, math.sin(a) * 0.15), 0.018, STEEL, seg=8)
    cyl((0, 0.82, 0), (0, 0.88, 0), 0.08, BRASS, verts=20)
    # yay (diş yayı): mil etrafında 0.32 yarıçap, -40..+40 derece
    R = 0.32
    def pt(a, r):
        a = math.radians(a)
        if plane == 'yz': return (0, 0.9 + math.cos(a) * r, math.sin(a) * r)
        return (-math.sin(a) * r, 0.9 + math.cos(a) * r, 0)
    steps = 16
    # yayı daha basit ve sağlam yap: iki yanda kavisli şerit (küçük kutularla)
    for s in (-1, 1):
        for k in range(steps):
            a = -42 + 84 * (k + 0.5) / steps
            p = Vector(pt(a, R))
            if plane == 'yz':
                p.x += 0.03 * s
                bpy.ops.mesh.primitive_cube_add(size=1, location=B(*p))
                o = bpy.context.active_object
                o.scale = (0.014, 84 / steps * math.pi / 180 * R + 0.004, 0.035)   # Blender: x, y(=-z), z(=y)
                o.rotation_euler = (math.radians(a), 0, 0)
            else:
                p.z += 0.03 * s
                bpy.ops.mesh.primitive_cube_add(size=1, location=B(*p))
                o = bpy.context.active_object
                o.scale = (84 / steps * math.pi / 180 * R + 0.004, 0.014, 0.035)
                o.rotation_euler = (0, math.radians(a), 0)
            bpy.ops.object.transform_apply(rotation=True, scale=True)
            keep(o, BRASS)
    # çentikler (kademeler): 35, 11.7, -11.7, -35 derece; fren kırmızı
    for k, a in enumerate((35, 11.67, -11.67, -35)):
        p = pt(a, R + 0.03)
        sphere(p, 0.022, RED if k == 0 else STEEL, seg=10)
    # yayı mile bağlayan iki kol
    for a in (-42, 42):
        p = pt(a, R)
        cyl((0, 0.9, 0), p, 0.012, IRON)
    cyl((-0.06, 0.9, 0), (0.06, 0.9, 0), 0.03, STEEL) if plane == 'yz' else cyl((0, 0.9, -0.06), (0, 0.9, 0.06), 0.03, STEEL)

lever_base("LeverBase", RED, 'yz')
DONE["LeverBase"] = finish("LeverBase")

# makas kolu: yeşil, ahşap travers üstünde, yanında kırmızı-beyaz işaret diski
lever_base("SwitchBase", GREEN, 'xy')
box((0, -0.0, 0), (0.7, 0.04, 0.34), WOOD, bev=0.01)
for x in (-0.28, 0.28): sphere((x, 0.025, 0.12), 0.015, STEEL, seg=8); sphere((x, 0.025, -0.12), 0.015, STEEL, seg=8)
cyl((0.3, 0.02, 0), (0.3, 0.55, 0), 0.015, IRON)
cyl((0.3, 0.6, -0.012), (0.3, 0.6, 0.012), 0.09, RED, verts=24)
cyl((0.3, 0.6, -0.014), (0.3, 0.6, 0.014), 0.045, WHITE, verts=20)
DONE["SwitchBase"] = finish("SwitchBase")

# =====================================================================  KOL (kök = mil)
cyl((-0.035, 0, 0), (0.035, 0, 0), 0.04, STEEL, verts=16)           # göbek
cyl((0, 0, 0), (0, 0.62, 0), 0.018, STEEL, r2=0.014)               # şaft
cyl((0, 0.2, -0.03), (0, 0.6, -0.03), 0.006, STEEL)                # mandal çubuğu
box((0, 0.6, -0.03), (0.02, 0.04, 0.03), STEEL, bev=0.003)
cyl((0, 0.6, 0), (0, 0.76, 0), 0.03, WOOD, verts=16)               # ahşap tutamak
sphere((0, 0.77, 0), 0.032, BRASS, seg=12)
DONE["LeverHandle"] = finish("LeverHandle")

# =====================================================================  BUHAR VALFİ
torus((0, 0, 0), 0.2, 0.022, RED, axis='y')
cyl((0, -0.03, 0), (0, 0.03, 0), 0.04, BRASS)
for k in range(5):
    a = k * math.tau / 5
    cyl((0, 0, 0), (math.cos(a) * 0.19, 0, math.sin(a) * 0.19), 0.012, RED)
cyl((0.2, 0.0, 0), (0.2, -0.08, 0), 0.016, WOOD)
DONE["ValveWheel"] = finish("ValveWheel")

cyl((0, 0, 0.02), (0, 0, 0.14), 0.012, STEEL)                    # mil
cyl((0, 0, 0.1), (0, 0, 0.22), 0.07, BRASS, verts=20)            # valf gövdesi
cyl((0, 0, 0.16), (0, 1.15, 0.16), 0.04, STEEL)                  # yukarı boru
cyl((0, 0, 0.16), (0, -0.35, 0.16), 0.04, STEEL)                 # aşağı boru
for y in (0.55, 1.0, -0.25):
    cyl((0, y - 0.02, 0.16), (0, y + 0.02, 0.16), 0.06, BRASS)
DONE["ValvePipe"] = finish("ValvePipe")

# =====================================================================  KABİN EŞYALARI (lokomotif yerel koordinatı, zemin y=1.2)
F = 1.2
# tabure (sağ arka)
for k in range(3):
    a = k * math.tau / 3
    cyl((1.25 + math.cos(a) * 0.15, F, -6.2 + math.sin(a) * 0.15), (1.25 + math.cos(a) * 0.05, F + 0.5, -6.2 + math.sin(a) * 0.05), 0.018, WOOD)
cyl((1.25, F + 0.5, -6.2), (1.25, F + 0.55, -6.2), 0.17, WOOD, verts=20)
torus((1.25, F + 0.2, -6.2), 0.1, 0.008, IRON, axis='y', seg=16)
# alet sandığı (sağ, tabure yanında)
box((1.33, F + 0.14, -5.45), (0.36, 0.28, 0.6), RED, bev=0.01)
box((1.33, F + 0.29, -5.45), (0.37, 0.03, 0.61), IRON, bev=0.005)
cyl((1.33, F + 0.33, -5.6), (1.33, F + 0.33, -5.3), 0.01, STEEL)
box((1.15, F + 0.17, -5.45), (0.01, 0.06, 0.08), BRASS, bev=0.0)
box((1.3, F + 0.31, -5.2), (0.05, 0.02, 0.25), STEEL, bev=0.002)             # üstte İngiliz anahtarı
# fener (sağ duvarda askıda, kendi ışığı Unity'de)
box((1.67, F + 1.75, -4.6), (0.04, 0.04, 0.2), IRON, bev=0.004)
cyl((1.55, F + 1.75, -4.6), (1.67, F + 1.75, -4.6), 0.008, IRON)
cyl((1.55, F + 1.68, -4.6), (1.55, F + 1.75, -4.6), 0.006, IRON)
cyl((1.55, F + 1.38, -4.6), (1.55, F + 1.44, -4.6), 0.07, IRON, verts=16)
cyl((1.55, F + 1.44, -4.6), (1.55, F + 1.6, -4.6), 0.055, LAMP, verts=16)
for k in range(4):
    a = k * math.pi / 2
    cyl((1.55 + math.cos(a) * 0.058, F + 1.44, -4.6 + math.sin(a) * 0.058), (1.55 + math.cos(a) * 0.058, F + 1.6, -4.6 + math.sin(a) * 0.058), 0.005, IRON)
cyl((1.55, F + 1.6, -4.6), (1.55, F + 1.66, -4.6), 0.07, IRON, verts=16, r2=0.02)
torus((1.55, F + 1.69, -4.6), 0.025, 0.005, IRON, axis='z', seg=12)
# yağdanlık (ocak sağında yerde)
cyl((0.85, F, -2.55), (0.85, F + 0.14, -2.55), 0.08, BRASS, verts=20, r2=0.05)
cyl((0.85, F + 0.14, -2.55), (0.85, F + 0.2, -2.55), 0.02, BRASS)
cyl((0.82, F + 0.1, -2.55), (0.62, F + 0.22, -2.55), 0.01, BRASS, r2=0.004)
torus((0.92, F + 0.17, -2.55), 0.05, 0.007, BRASS, axis='z', seg=12)
# ocak aletleri: maşa + ateş küreği (sol tarafta duvara yaslı)
cyl((-1.57, F, -3.05), (-1.65, F + 1.3, -3.05), 0.012, STEEL)
box((-1.56, F + 0.03, -3.05), (0.16, 0.05, 0.02), STEEL, bev=0.0)
cyl((-1.57, F, -3.35), (-1.65, F + 1.25, -3.35), 0.012, STEEL)
box((-1.56, F + 0.06, -3.35), (0.18, 0.02, 0.22), IRON, bev=0.003)
cyl((-1.65, F + 1.25, -3.05), (-1.65, F + 1.25, -3.35), 0.006, STEEL)
# su kovası (sol, kömürlüğün önünde değil: ocak sol yanı)
cyl((-0.95, F, -3.7), (-0.95, F + 0.3, -3.7), 0.12, mat("BucketIron", (0.11, 0.095, 0.085), 0.65, 0.55), verts=20, r2=0.15)
torus((-0.95, F + 0.3, -3.7), 0.15, 0.01, RUST, axis='y', seg=20)
cyl((-0.95, F + 0.27, -3.7), (-0.95, F + 0.275, -3.7), 0.14, mat("Water", (0.15, 0.35, 0.5), 0.0, 0.1), verts=20)
# duvar saati / takvim yerine: el yazısı rota levhası (sağ duvar)
box((1.69, F + 1.3, -3.8), (0.02, 0.35, 0.5), WOOD, bev=0.004)
box((1.676, F + 1.3, -3.8), (0.005, 0.28, 0.42), FACE, bev=0.0)
for k in range(4):
    box((1.672, F + 1.4 - k * 0.06, -3.8), (0.004, 0.012, 0.3 - (k % 2) * 0.08), IRON, bev=0.0)
DONE["CabProps"] = finish("CabProps")

# =====================================================================  ÖNİZLEME
scn = bpy.context.scene
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
for pos, e in (((2.0, 3.0, -2.0), 4.0), ((-1.5, 1.0, -1.0), 1.5)):
    ld = bpy.data.lights.new("L", 'SUN'); ld.energy = e
    lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
    lo.rotation_mode = 'QUATERNION'; lo.rotation_quaternion = (B(0, 0, 0) - B(*pos)).to_track_quat('-Z', 'Y')
scn.world = scn.world or bpy.data.worlds.new("W")
scn.world.use_nodes = True
bg = scn.world.node_tree.nodes.get("Background")
if bg: bg.inputs[0].default_value = (0.32, 0.33, 0.36, 1); bg.inputs[1].default_value = 0.8
scn.render.resolution_x, scn.render.resolution_y = 1280, 720

def shot(objs, fname, cam_u, look_u, lens=45):
    for o in DONE.values(): o.hide_render = True
    for n in objs: DONE[n].hide_render = False
    cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
    cam.location = B(*cam_u)
    cam.rotation_mode = 'QUATERNION'; cam.rotation_quaternion = (B(*look_u) - cam.location).to_track_quat('-Z', 'Y')
    cd.lens = lens; scn.camera = cam
    scn.render.filepath = os.path.join(PREV, fname)
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)

door.rotation_euler = (0, 0, math.radians(-100))   # açık kapak önizlemesi (Blender z ekseni = Unity y)
shot(["Firebox", "FireDoor", "NeedleFuel", "NeedlePressure"], "firebox_open.png", (1.2, 1.6, -2.4), (0, 0.8, 0), 40)
door.rotation_euler = (0, 0, 0)
shot(["Firebox", "FireDoor", "NeedleFuel", "NeedlePressure"], "firebox.png", (1.2, 1.6, -2.4), (0, 0.8, 0), 40)
# kollar yan yana: gaz kolu solda, makas kolu sağda (geçici kaydırma)
DONE["SwitchBase"].location = B(1.0, 0, 0)
shot(["LeverBase", "SwitchBase"], "levers.png", (0.5, 1.4, -2.4), (0.5, 0.75, 0), 40)
DONE["SwitchBase"].location = B(0, 0, 0)
shot(["CabProps"], "cabprops.png", (-0.2, 3.0, -7.4), (0.6, 1.5, -4.2), 30)
print("BRAKEMAN cab OK", {k: len(v.data.polygons) for k, v in DONE.items()})
