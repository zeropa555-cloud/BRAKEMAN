# BRAKEMAN: vagon çatısı taretleri + silahçı tezgahı
#  Turret_Base       çatıya cıvatalı döner tabla + kum torbaları (sabit). Kök = tabanın ortası.
#  Turret_Head_L1    tek namlulu, kalkanlı kafa          (kök = dönme ekseni; namlu +z)
#  Turret_Head_L2    çift namlu, geniş kalkan, mermi tamburu
#  Turret_Head_L3    döner çok namlulu (namlular ayrı: Turret_Spin_L3), zırh plakaları, projektör
#  Turret_Spin_L3    dönen namlu demeti (kök = namlu ekseni üstünde)
#  Turret_Kit        tüccarda satılan taret sandığı (süs)
#  Arms_Stall        silahçı tezgahı (ön +x): sergide taret, tüfek rafı, cephane, tabela
# Unity ekseni: y yukarı, z ileri.
import bpy, os, math
from mathutils import Vector

OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Turret"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\turret_preview"
for d in (OUT, PREV): os.makedirs(d, exist_ok=True)
def B(x, y, z): return Vector((-x, -z, y))
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
bpy.context.scene.cursor.location = (0, 0, 0)

def mat(name, rgb, metal=0.0, rough=0.6, emit=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    if emit > 0:
        b.inputs["Emission Color"].default_value = (*rgb, 1); b.inputs["Emission Strength"].default_value = emit
    return m

GUN = mat("TGunmetal", (0.12, 0.13, 0.14), 0.85, 0.4)
DARK = mat("TDark", (0.04, 0.04, 0.045), 0.7, 0.5)
OLIVE = mat("TOlive", (0.2, 0.23, 0.12), 0.3, 0.6)
RUST = mat("TRust", (0.35, 0.14, 0.06), 0.4, 0.8)
BRASS = mat("TBrass", (0.72, 0.52, 0.2), 0.95, 0.3)
SAND = mat("TSandbag", (0.45, 0.38, 0.25), 0.0, 0.95)
STRIPE = mat("TStripe", (0.8, 0.6, 0.12), 0.2, 0.5)
WOOD = mat("TWood", (0.3, 0.17, 0.08), 0.0, 0.6)
WOODL = mat("TWoodLight", (0.48, 0.32, 0.17), 0.0, 0.65)
CANVAS = mat("TCanvas", (0.3, 0.28, 0.18), 0.0, 0.9)
LENSG = mat("TLensGlow", (1.0, 0.92, 0.7), 0.0, 0.2, 6.0)
RED = mat("TRedPaint", (0.55, 0.07, 0.05), 0.2, 0.55)

P = []
def keep(o, m, smooth=False):
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = smooth
    P.append(o); return o

def box(c, s, m, bevel=0.0, rx=0.0, ry=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1]); bpy.ops.object.transform_apply(scale=True)
    if rx or ry:
        o.rotation_euler = (math.radians(-rx), 0, math.radians(ry)); bpy.ops.object.transform_apply(rotation=True)
    if bevel > 0:
        mod = o.modifiers.new("bv", 'BEVEL'); mod.width = bevel; mod.segments = 2
        bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="bv")
    return keep(o, m)

def cylv(x, y0, y1, z, r, m, r2=None, v=24, smooth=True):
    loc = B(x, (y0 + y1) / 2, z)
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=y1 - y0, location=loc)
    else: bpy.ops.mesh.primitive_cone_add(vertices=v, radius1=r, radius2=r2, depth=y1 - y0, location=loc)
    return keep(bpy.context.active_object, m, smooth)

def cyl(a, b, r, m, v=16, smooth=True, r2=None):
    A, Bv = B(*a), B(*b); d = Bv - A
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=d.length, location=(A + Bv) / 2)
    else: bpy.ops.mesh.primitive_cone_add(vertices=v, radius1=r, radius2=r2, depth=d.length, location=(A + Bv) / 2)
    o = bpy.context.active_object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True); return keep(o, m, smooth)

def sphere(c, r, m, sc=(1, 1, 1), seg=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=max(4, seg // 2), radius=r, location=B(*c))
    o = bpy.context.active_object; o.scale = (sc[0], sc[2], sc[1]); bpy.ops.object.transform_apply(scale=True)
    return keep(o, m, True)

def rivets(y, r, n, m=BRASS):
    for k in range(n):
        a = k / n * math.pi * 2
        sphere((math.cos(a) * r, y, math.sin(a) * r), 0.012, m, seg=8)

done = []
def finish(name, slot, pivot=(0, 0, 0)):
    global P
    bpy.ops.object.select_all(action='DESELECT')
    for o in P: o.select_set(True)
    bpy.context.view_layer.objects.active = P[0]; bpy.ops.object.join()
    ob = bpy.context.active_object; ob.name = ob.data.name = name
    bpy.context.scene.cursor.location = B(*pivot)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                             bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)
    ob.location = B(slot[0], 0, slot[1]); P = []; done.append((name, len(ob.data.polygons))); return ob

# ---------------- taban (sabit) ----------------
cylv(0, 0, 0.05, 0, 0.5, GUN, v=32)
rivets(0.055, 0.44, 12)
cylv(0, 0.05, 0.12, 0, 0.32, OLIVE, v=28)
for k in range(8):                                     # sarı-siyah uyarı şeridi
    a = k / 8 * math.pi * 2
    box((math.cos(a) * 0.32, 0.085, math.sin(a) * 0.32), (0.09, 0.07, 0.03), STRIPE if k % 2 == 0 else DARK, ry=-math.degrees(a) + 90)
cylv(0, 0.12, 0.32, 0, 0.13, GUN, v=20)                 # kolon
cylv(0, 0.3, 0.36, 0, 0.2, DARK, v=24)                  # döner yatak
for k in range(7):                                     # kum torbaları (yarım halka, arkada)
    a = math.radians(110 + k * 20)
    sphere((math.cos(a) * 0.62, 0.1, math.sin(a) * 0.62), 0.16, SAND, (1.25, 0.6, 0.75))
finish("Turret_Base", (0, 0))

HEAD_Y = 0.0   # kafanın kökü: dönme ekseni (tabanın üstüne 0.36 m'de oturur)

# ---------------- Seviye 1: tek namlu ----------------
box((0, 0.13, -0.02), (0.32, 0.22, 0.42), OLIVE, 0.02)
box((0, 0.13, 0.17), (0.12, 0.12, 0.12), GUN, 0.01)
cyl((0, 0.15, 0.2), (0, 0.15, 0.82), 0.03, GUN)
cyl((0, 0.15, 0.7), (0, 0.15, 0.85), 0.042, DARK, r2=0.036)     # namlu ağzı
cyl((0, 0.15, 0.4), (0, 0.15, 0.55), 0.045, GUN, v=8)           # soğutma bileziği
box((0, 0.2, 0.26), (0.5, 0.32, 0.03), GUN, 0.01, rx=-8)          # kalkan
box((0, 0.36, 0.26), (0.5, 0.02, 0.031), STRIPE)
box((0.15, 0.1, -0.15), (0.12, 0.12, 0.16), DARK, 0.01)          # mermi kutusu
box((0, 0.27, -0.12), (0.06, 0.04, 0.06), BRASS)
finish("Turret_Head_L1", (1.4, 0))

# ---------------- Seviye 2: çift namlu ----------------
box((0, 0.14, -0.02), (0.42, 0.26, 0.46), OLIVE, 0.025)
for s in (-1, 1):
    cyl((s * 0.09, 0.15, 0.2), (s * 0.09, 0.15, 0.86), 0.03, GUN)
    cyl((s * 0.09, 0.15, 0.74), (s * 0.09, 0.15, 0.9), 0.04, DARK, r2=0.034)
    for zz in (0.42, 0.56): cyl((s * 0.09, 0.15, zz), (s * 0.09, 0.15, zz + 0.05), 0.044, BRASS, v=8)
box((0, 0.22, 0.27), (0.66, 0.4, 0.035), GUN, 0.012, rx=-10)     # geniş kalkan
for s in (-1, 1): box((s * 0.36, 0.22, 0.19), (0.035, 0.4, 0.2), GUN, 0.01, ry=s * 25)   # yan kanatlar
box((0, 0.42, 0.27), (0.66, 0.02, 0.036), STRIPE)
cyl((0.27, 0.12, -0.12), (0.27, 0.12, 0.08), 0.12, DARK)         # mermi tamburu
cyl((0.27, 0.12, 0.08), (0.27, 0.12, 0.1), 0.125, BRASS)
for k in range(5): box((0.19 - k * 0.025, 0.2, 0.0 + k * 0.03), (0.02, 0.03, 0.03), BRASS)   # mermi şeridi
finish("Turret_Head_L2", (2.8, 0))

# ---------------- Seviye 3: döner çok namlu + zırh + projektör ----------------
box((0, 0.16, -0.04), (0.5, 0.3, 0.52), GUN, 0.03)
box((0, 0.33, -0.04), (0.44, 0.06, 0.46), OLIVE, 0.02)
cyl((0, 0.17, 0.2), (0, 0.17, 0.3), 0.11, DARK, v=20)            # namlu yatağı
box((0, 0.25, 0.32), (0.78, 0.5, 0.04), GUN, 0.015, rx=-12)       # zırh plakası
for s in (-1, 1): box((s * 0.42, 0.25, 0.22), (0.04, 0.5, 0.26), GUN, 0.012, ry=s * 28)
for k in range(9): sphere((-0.34 + k * 0.085, 0.46, 0.33), 0.012, BRASS, seg=8)
box((0, 0.48, 0.33), (0.78, 0.025, 0.045), STRIPE)
cyl((-0.3, 0.42, 0.05), (-0.3, 0.42, 0.25), 0.075, DARK)          # projektör
cyl((-0.3, 0.42, 0.25), (-0.3, 0.42, 0.26), 0.065, LENSG)
box((0.3, 0.15, -0.2), (0.16, 0.2, 0.26), OLIVE, 0.015)            # mermi kasası
for k in range(6): box((0.22 - k * 0.03, 0.2, -0.05 + k * 0.04), (0.02, 0.03, 0.03), BRASS)
finish("Turret_Head_L3", (4.4, 0))

# döner namlu demeti (eksen z, kök (0,0.17,0.3))
for k in range(6):
    a = k / 6 * math.pi * 2
    x, y = math.cos(a) * 0.055, 0.17 + math.sin(a) * 0.055
    cyl((x, y, 0.3), (x, y, 1.0), 0.019, GUN, v=10)
cyl((0, 0.17, 0.48), (0, 0.17, 0.52), 0.085, BRASS, v=20)
cyl((0, 0.17, 0.92), (0, 0.17, 0.96), 0.085, DARK, v=20)
finish("Turret_Spin_L3", (4.4, 1.2), pivot=(0, 0.17, 0.3))

# ---------------- taret sandığı (süs) ----------------
box((0, 0.25, 0), (0.9, 0.5, 0.6), WOODL, 0.015)
for s in (-1, 1): box((s * 0.46, 0.25, 0), (0.03, 0.52, 0.62), WOOD)
box((0, 0.51, 0), (0.92, 0.03, 0.62), WOOD)
box((0, 0.3, 0.305), (0.4, 0.15, 0.01), STRIPE)
cyl((0.2, 0.3, 0.31), (0.2, 0.3, 0.32), 0.05, RED, v=16)
finish("Turret_Kit", (0, 5))

# ---------------- silahçı tezgahı (ön +x) ----------------
W, L = 1.0, 2.6
box((0, 0.48, 0), (W, 0.96, L), WOOD, 0.01)
box((0.02, 0.98, 0), (W + 0.1, 0.05, L + 0.1), WOODL, 0.008)
box((W / 2 + 0.01, 0.5, 0), (0.02, 0.6, L - 0.2), CANVAS)                     # önde branda
box((W / 2 + 0.02, 0.62, 0), (0.02, 0.12, 0.8), STRIPE)
# arkada tüfek rafı
box((-W / 2 - 0.05, 1.3, 0), (0.06, 1.3, L), WOOD)
for k in range(5):
    z = -0.9 + k * 0.45
    cyl((-W / 2 + 0.02, 1.0, z), (-W / 2 + 0.02, 1.85, z + 0.05), 0.022, WOOD, v=8)
    cyl((-W / 2 + 0.03, 1.5, z + 0.03), (-W / 2 + 0.03, 1.95, z + 0.06), 0.012, GUN, v=8)
# tezgahta: sergide küçük taret maketi + mermi kutuları + el bombası sandığı
cylv(0.1, 1.0, 1.04, -0.6, 0.22, GUN, v=24)
cylv(0.1, 1.04, 1.16, -0.6, 0.07, GUN, v=16)
box((0.1, 1.24, -0.6), (0.18, 0.12, 0.22), OLIVE, 0.01)
cyl((0.1, 1.25, -0.5), (0.4, 1.25, -0.5), 0.016, GUN, v=10)
for k in range(3): box((0.05, 1.08 + k * 0.13, 0.3), (0.32, 0.12, 0.22), OLIVE, 0.008)
box((0.22, 1.12, 0.3), (0.01, 0.06, 0.12), BRASS)
box((0.0, 1.1, 0.95), (0.4, 0.2, 0.4), WOODL, 0.008)
for i in range(2):
    for j in range(2): sphere((-0.08 + i * 0.16, 1.24, 0.87 + j * 0.16), 0.055, OLIVE, (1, 1.2, 1))
# tabela: direklerde, ortası taret silueti
for s in (-1, 1): cylv(-W / 2 + 0.05, 0, 2.6, s * (L / 2 - 0.05), 0.04, WOOD, v=10)
box((-W / 2 + 0.08, 2.45, 0), (0.04, 0.4, L - 0.1), WOODL, 0.01)
box((-W / 2 + 0.11, 2.45, 0), (0.02, 0.06, 1.6), STRIPE)
cyl((-W / 2 + 0.11, 2.45, -0.2), (-W / 2 + 0.11, 2.45, 0.4), 0.05, DARK, v=8)
cylv(-W / 2 + 0.11, 2.3, 2.42, -0.2, 0.08, DARK, v=12)
finish("Arms_Stall", (2.5, 7))

# ---------------- önizleme ----------------
# L3'ün dönen namlusunu yerine koy (sadece görüntü için)
bpy.data.objects["Turret_Spin_L3"].location = bpy.data.objects["Turret_Head_L3"].location + B(0, 0.17, 0.3)
scn = bpy.context.scene
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
ld = bpy.data.lights.new("L", 'SUN'); ld.energy = 4; lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
lo.rotation_euler = (0.8, 0.2, 0.5)
def shot(fname, cam_u, look_u, lens=35):
    cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
    cam.location = B(*cam_u); cam.rotation_mode = 'QUATERNION'
    cam.rotation_quaternion = (B(*look_u) - cam.location).to_track_quat('-Z', 'Y'); cd.lens = lens; cd.clip_start = 0.01; scn.camera = cam
    scn.render.resolution_x, scn.render.resolution_y = 1400, 700
    scn.render.filepath = os.path.join(PREV, fname); bpy.ops.render.render(write_still=True)
shot("turrets.png", (1.0, 1.5, 2.6), (2.4, 0.35, 0.2), 32)
shot("arms_stall.png", (5.2, 2.0, 7.0), (2.5, 1.2, 7.0), 30)
print("BRAKEMAN turret OK", done)
