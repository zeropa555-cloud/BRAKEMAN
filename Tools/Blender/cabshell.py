# BRAKEMAN: lokomotif sürücü kabini — duvarlar, pencereler, kemerli çatı, arka kapı boşluğu, ön gözlük pencereleri.
# Eskisinden geniş: iç genişlik ~3.4 m (duvar merkezleri x = ±1.75). Lokomotif yerel koordinatı (kök 0,0,0).
# Koordinatlar UNITY ekseninde: x=sağ, y=yukarı, z=ileri. Zemin y=1.2, kabin z: -6.925 (arka) .. -2.075 (ön).
import bpy, bmesh, math, os, random
from mathutils import Vector

OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Cab"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\cab_preview"
os.makedirs(OUT, exist_ok=True); os.makedirs(PREV, exist_ok=True)
random.seed(5)

def B(x, y, z): return Vector((-x, -z, y))

for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
bpy.context.scene.cursor.location = (0, 0, 0)

def mat(name, rgb, metal=0.0, rough=0.6):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    return m

PAINT = mat("CabPaint", (0.08, 0.14, 0.10), 0.3, 0.5)       # dış: koyu lokomotif yeşili
LINE  = mat("Brass", (0.62, 0.43, 0.14), 0.95, 0.3)
RED   = mat("RedPaint", (0.45, 0.05, 0.03), 0.2, 0.45)
WOOD  = mat("CabWood", (0.16, 0.085, 0.04), 0.0, 0.7)        # iç lambri
WOOD2 = mat("CabWoodDark", (0.09, 0.05, 0.025), 0.0, 0.75)
CREAM = mat("CabCream", (0.32, 0.28, 0.2), 0.0, 0.8)         # iç üst duvar (isli krem)
IRON  = mat("CastIron", (0.06, 0.06, 0.065), 0.7, 0.55)
STEEL = mat("Steel", (0.32, 0.31, 0.30), 0.9, 0.35)
FLOOR = mat("CabFloor", (0.12, 0.075, 0.04), 0.0, 0.8)
PLATE = mat("FloorPlate", (0.14, 0.14, 0.15), 0.8, 0.5)

P = []
def keep(o, m, bev=0.0):
    o.data.materials.clear(); o.data.materials.append(m)
    if bev > 0:
        mod = o.modifiers.new("bev", 'BEVEL'); mod.width = bev; mod.segments = 1; mod.limit_method = 'ANGLE'
    P.append(o); return o

def box(c, size, m, bev=0.004, rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (size[0], size[2], size[1])
    if rot: o.rotation_euler = rot
    bpy.ops.object.transform_apply(rotation=True, scale=True)
    return keep(o, m, bev)

def cyl(p0, p1, r, m, verts=12):
    a, b = B(*p0), B(*p1); d = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=d.length, location=(a + b) / 2)
    o = bpy.context.active_object
    o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True)
    for p in o.data.polygons: p.use_smooth = True
    return keep(o, m)

def rivet(c, m=STEEL, r=0.012):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=8, ring_count=4, radius=r, location=B(*c))
    return keep(bpy.context.active_object, m)

F = 1.2
ZR, ZF = -6.925, -2.075
ZC, ZL = (ZR + ZF) / 2, (ZF - ZR)
XW = 1.75                     # duvar merkezi
TOP = F + 2.75                # duvar üstü (3.95)
SILL, LINTEL = F + 1.05, F + 2.15
WINS = (-6.05, -4.5, -2.95)   # yan pencere merkezleri (z)
WW = 1.05                     # pencere genişliği

# ------------------------------------------------------------------ zemin: ahşap döşeme + ocak önünde sac
z = ZR + 0.1
k = 0
while z < ZF - 0.05:
    box((0, F + 0.012, z + 0.07), (XW * 2 - 0.12, 0.024, 0.135), FLOOR if k % 3 else WOOD2, bev=0.003)
    z += 0.145; k += 1
box((0, F + 0.03, ZF - 0.55), (2.0, 0.01, 0.9), PLATE, bev=0.0)
for x in (-0.9, -0.3, 0.3, 0.9):
    for zz in (ZF - 0.2, ZF - 0.9):
        rivet((x, F + 0.035, zz))

# ------------------------------------------------------------------ yan duvarlar (dış sac + iç lambri/krem)
for s in (-1, 1):
    xo, xi = s * (XW + 0.025), s * (XW - 0.025)
    # alt bant (pencere altı): dış sac, iç dikey lambri
    box((xo, (F + SILL) / 2, ZC), (0.05, SILL - F, ZL), PAINT, bev=0.006)
    zz = ZR + 0.08
    while zz < ZF - 0.05:
        box((xi, (F + SILL) / 2, zz + 0.06), (0.05, SILL - F - 0.02, 0.115), WOOD if random.random() > 0.25 else WOOD2, bev=0.004)
        zz += 0.125
    # üst bant (pencere üstü)
    box((xo, (LINTEL + TOP) / 2, ZC), (0.05, TOP - LINTEL, ZL), PAINT, bev=0.006)
    box((xi, (LINTEL + TOP) / 2, ZC), (0.05, TOP - LINTEL, ZL), CREAM, bev=0.006)
    # pencereler arası dikmeler (+ uçlar)
    edges = [ZR + 0.05]
    for c in WINS: edges += [c - WW / 2, c + WW / 2]
    edges.append(ZF - 0.05)
    for i in range(0, len(edges), 2):
        z0, z1 = edges[i], edges[i + 1]
        if z1 - z0 < 0.02: continue
        box((xo, (SILL + LINTEL) / 2, (z0 + z1) / 2), (0.05, LINTEL - SILL, z1 - z0), PAINT, bev=0.006)
        box((xi, (SILL + LINTEL) / 2, (z0 + z1) / 2), (0.05, LINTEL - SILL, z1 - z0), CREAM, bev=0.006)
    # pencere çerçeveleri (pirinç iç kenar, demir dış), pervaz, ortadan kayar cam yok (açık pencere)
    for c in WINS:
        for zz in (c - WW / 2, c + WW / 2):
            box((s * XW, (SILL + LINTEL) / 2, zz), (0.12, LINTEL - SILL, 0.05), IRON, bev=0.005)
        for yy in (SILL, LINTEL):
            box((s * XW, yy, c), (0.12, 0.05, WW + 0.05), IRON, bev=0.005)
        box((s * (XW - 0.07), SILL + 0.01, c), (0.1, 0.03, WW), WOOD2, bev=0.004)      # iç pervaz
        box((s * (XW + 0.06), SILL - 0.04, c), (0.04, 0.03, WW + 0.15), LINE, bev=0.0)  # dış pirinç şerit
        # yarı açık sürgülü cam çerçevesi (camsız, sadece kasa): pencerenin arka yarısında
        box((s * (XW - 0.02), (SILL + LINTEL) / 2, c - WW * 0.25), (0.03, LINTEL - SILL - 0.08, 0.04), WOOD2, bev=0.0)
    # dış süsleme: pirinç çizgi + kırmızı etek + perçin sıraları + tutamak
    box((s * (XW + 0.055), F + 0.12, ZC), (0.02, 0.24, ZL), RED, bev=0.0)
    box((s * (XW + 0.06), TOP - 0.12, ZC), (0.015, 0.03, ZL), LINE, bev=0.0)
    for zz in [ZR + 0.15 + i * 0.3 for i in range(int((ZL - 0.2) / 0.3) + 1)]:
        rivet((s * (XW + 0.052), SILL - 0.18, zz))
        rivet((s * (XW + 0.052), TOP - 0.25, zz))
    for zz in (ZR + 0.25, ZF - 0.25):                                                # dış tutamaklar
        cyl((s * (XW + 0.1), F + 0.4, zz), (s * (XW + 0.1), F + 1.6, zz), 0.016, LINE)
        for yy in (F + 0.45, F + 1.55): cyl((s * (XW + 0.03), yy, zz), (s * (XW + 0.1), yy, zz), 0.01, LINE)
    # kabin numara levhası
    box((s * (XW + 0.06), F + 0.62, ZC + 0.35), (0.015, 0.22, 0.42), LINE, bev=0.004)
    box((s * (XW + 0.069), F + 0.62, ZC + 0.35), (0.004, 0.17, 0.36), RED, bev=0.0)

# ------------------------------------------------------------------ arka duvar (ortada kapı boşluğu: 1.1 x 2.15)
DW = 1.1
for s in (-1, 1):
    x0, x1 = s * (DW / 2), s * (XW + 0.05)
    cx, w = (x0 + x1) / 2, abs(x1 - x0)
    box((cx, (F + TOP) / 2, ZR - 0.025), (w, TOP - F, 0.05), PAINT, bev=0.006)
    box((cx, (F + SILL) / 2, ZR + 0.025), (w, SILL - F, 0.05), WOOD, bev=0.006)
    box((cx, (SILL + TOP) / 2, ZR + 0.025), (w, TOP - SILL, 0.05), CREAM, bev=0.006)
    # arka küçük pencere
box((0, (LINTEL + TOP) / 2, ZR), (DW, TOP - LINTEL, 0.1), PAINT, bev=0.006)
for s in (-1, 1):
    box((s * (DW / 2 + 0.04), (F + LINTEL) / 2, ZR), (0.08, LINTEL - F, 0.14), IRON, bev=0.006)  # kapı pervazı
box((0, LINTEL + 0.04, ZR), (DW + 0.16, 0.08, 0.14), IRON, bev=0.006)
box((0, F + 0.02, ZR), (DW, 0.04, 0.16), PLATE, bev=0.0)                                     # eşik

# ------------------------------------------------------------------ ön duvar (ocak arkası) + iki yuvarlak gözlük pencere
box((0, (F + TOP) / 2, ZF + 0.025), (XW * 2 + 0.1, TOP - F, 0.05), PAINT, bev=0.006)
box((0, (F + TOP) / 2, ZF - 0.025), (XW * 2 - 0.05, TOP - F, 0.05), CREAM, bev=0.006)
for s in (-1, 1):
    cx, cy = s * 1.15, F + 2.05
    # pirinç halka + koyu cam
    bpy.ops.mesh.primitive_torus_add(major_radius=0.27, minor_radius=0.035, major_segments=32, minor_segments=8, location=B(cx, cy, ZF - 0.06))
    o = bpy.context.active_object; o.rotation_euler = (math.radians(90), 0, 0)
    bpy.ops.object.transform_apply(rotation=True); keep(o, LINE)
    cyl((cx, cy, ZF - 0.07), (cx, cy, ZF - 0.05), 0.26, mat("CabGlass", (0.08, 0.12, 0.13), 0.2, 0.05), verts=28)
    for k in range(8):
        a = k * math.tau / 8
        rivet((cx + math.cos(a) * 0.33, cy + math.sin(a) * 0.33, ZF - 0.06), LINE, 0.012)

# ------------------------------------------------------------------ kemerli çatı + iç kaburgalar + havalandırma
N = 14
RW = XW + 0.18
for i in range(N):
    a0 = -1 + 2 * i / N; a1 = -1 + 2 * (i + 1) / N
    x0, x1 = a0 * RW, a1 * RW
    y0 = TOP + 0.28 * (1 - a0 * a0); y1 = TOP + 0.28 * (1 - a1 * a1)
    mx, my = (x0 + x1) / 2, (y0 + y1) / 2
    ln = math.hypot(x1 - x0, y1 - y0)
    ang = math.atan2(y1 - y0, x1 - x0)
    box((mx, my + 0.03, ZC), (ln + 0.01, 0.05, ZL + 0.35), PAINT, bev=0.0, rot=(0, ang, 0))
    box((mx, my - 0.005, ZC), (ln + 0.01, 0.02, ZL - 0.05), CREAM, bev=0.0, rot=(0, ang, 0))
# ön ve arka uçta kemerin altı kapatılır (alın panosu)
for zz, mout, min_ in ((ZF + 0.025, PAINT, CREAM), (ZR - 0.025, PAINT, CREAM)):
    for i in range(N):
        a = -1 + 2 * (i + 0.5) / N
        x = a * XW
        h = 0.28 * (1 - (a * XW / RW) ** 2) + 0.02
        if h <= 0.01: continue
        box((x, TOP + h / 2, zz), (2 * XW / N + 0.01, h, 0.05), mout if zz > ZC else min_, bev=0.0)
for zz in [ZR + 0.3 + i * 0.75 for i in range(7)]:                                   # iç ahşap kaburgalar
    for i in range(N):
        a0 = -1 + 2 * i / N; a1 = -1 + 2 * (i + 1) / N
        x0, x1 = a0 * XW, a1 * XW
        y0 = TOP + 0.28 * (1 - (a0 * XW / RW) ** 2) - 0.04; y1 = TOP + 0.28 * (1 - (a1 * XW / RW) ** 2) - 0.04
        ang = math.atan2(y1 - y0, x1 - x0)
        box(((x0 + x1) / 2, (y0 + y1) / 2 - 0.03, zz), (math.hypot(x1 - x0, y1 - y0) + 0.01, 0.06, 0.07), WOOD2, bev=0.0, rot=(0, ang, 0))
for s in (-1, 1):                                                                    # saçak oluğu
    box((s * (RW + 0.02), TOP + 0.02, ZC), (0.06, 0.05, ZL + 0.35), IRON, bev=0.004)
box((0, TOP + 0.33, ZC - 0.6), (0.8, 0.1, 1.1), PAINT, bev=0.01)                       # çatı havalandırması
for k in range(5):
    box((0, TOP + 0.4, ZC - 1.05 + k * 0.22), (0.82, 0.03, 0.08), IRON, bev=0.0)

# ------------------------------------------------------------------ birleştir + dışa aktar
bpy.ops.object.select_all(action='DESELECT')
for o in P:
    o.select_set(True); bpy.context.view_layer.objects.active = o
    for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
for o in P: o.select_set(True)
bpy.context.view_layer.objects.active = P[0]
bpy.ops.object.join()
shell = bpy.context.active_object
shell.name = shell.data.name = "CabShell"
bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "CabShell.fbx"), use_selection=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         mesh_smooth_type='FACE', add_leaf_bones=False)

# ------------------------------------------------------------------ önizleme (dış + iç)
scn = bpy.context.scene
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
for pos, e in (((4, 6, 2), 4.0), ((-3, 3, -4), 1.5)):
    ld = bpy.data.lights.new("L", 'SUN'); ld.energy = e
    lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
    lo.rotation_mode = 'QUATERNION'; lo.rotation_quaternion = (B(0, 0, 0) - B(*pos)).to_track_quat('-Z', 'Y')
scn.world = scn.world or bpy.data.worlds.new("W")
scn.world.use_nodes = True
bg = scn.world.node_tree.nodes.get("Background")
if bg: bg.inputs[0].default_value = (0.32, 0.33, 0.36, 1); bg.inputs[1].default_value = 0.9
scn.render.resolution_x, scn.render.resolution_y = 1280, 720
def shot(fname, cam_u, look_u, lens=30):
    cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
    cam.location = B(*cam_u)
    cam.rotation_mode = 'QUATERNION'; cam.rotation_quaternion = (B(*look_u) - cam.location).to_track_quat('-Z', 'Y')
    cd.lens = lens; scn.camera = cam
    scn.render.filepath = os.path.join(PREV, fname)
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)
shot("cabshell_out.png", (6.5, 4.5, -9.0), (0, 2.4, -4.5), 32)
shot("cabshell_in.png", (0.0, 2.9, -6.6), (0, 2.3, -2.1), 20)
print("BRAKEMAN cabshell OK", len(shell.data.polygons))
