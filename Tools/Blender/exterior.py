# BRAKEMAN: trenin dış detayları — her biri ayrı FBX, oyundaki objenin kendi ekseninde (Unity: x sağ, y yukarı, z ileri).
#   Ext_Ladder       : vagon arka duvarındaki çatı merdiveni (kök = Ladder objesi: vagonda x 0.9, z -6.06; duvar yüzü z=+0.06)
#   Ext_Coupling     : iki vagon arası geçit (kök = Coupling, boşluk 1.5 m: vagon uçları z ±0.75; zemin üstü y 1.2)
#   Ext_RearPlatform : son vagonun arka balkonu (kök = RearPlatform, boy 1.6: vagon ucu z +0.8, arka z -0.8)
#   Ext_AmmoCrate    : çatıdaki mermi sandığı (kök = sandığın ortası; 0.7 x 0.5 x 0.5, tabanı y -0.25)
import bpy, bmesh, math, os, random
from mathutils import Vector

OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Exterior"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\exterior_preview"
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREV, exist_ok=True)
random.seed(5)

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

IRON  = mat("XIron", (0.06, 0.06, 0.065), 0.75, 0.5)
STEEL = mat("XSteel", (0.3, 0.29, 0.28), 0.9, 0.4)
TREAD = mat("XTread", (0.16, 0.16, 0.17), 0.85, 0.45)
RUST  = mat("XRust", (0.24, 0.09, 0.035), 0.4, 0.85)
BRASS = mat("XBrass", (0.62, 0.43, 0.14), 0.95, 0.3)
PAINT = mat("XPaint", (0.07, 0.15, 0.12), 0.25, 0.5)
RED   = mat("XRed", (0.45, 0.06, 0.04), 0.2, 0.55)
HOSE  = mat("XHose", (0.04, 0.04, 0.04), 0.0, 0.7)
WOOD  = mat("XWood", (0.22, 0.12, 0.05), 0.0, 0.6)
OLIVE = mat("XOlive", (0.12, 0.14, 0.07), 0.0, 0.75)
STENC = mat("XStencil", (0.55, 0.45, 0.12), 0.0, 0.8)
ROPE  = mat("XRope", (0.42, 0.34, 0.2), 0.0, 0.95)
CANV  = mat("XCanvas", (0.2, 0.19, 0.13), 0.0, 0.95)
TAIL  = mat("XTailGlow", (1.0, 0.12, 0.05), 0.0, 0.3, emit=4.0)
LAMPG = mat("XLampGlow", (1.0, 0.6, 0.28), 0.0, 0.3, emit=3.0)

P = []
def keep(o, m, bev=0.0, smooth=False):
    o.data.materials.clear(); o.data.materials.append(m)
    if bev > 0:
        mod = o.modifiers.new("bev", 'BEVEL'); mod.width = bev; mod.segments = 1; mod.limit_method = 'ANGLE'
    for p in o.data.polygons: p.use_smooth = smooth
    P.append(o); return o

def box(c, s, m, bev=0.003, rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c)); o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1])
    if rot: o.rotation_euler = rot
    bpy.ops.object.transform_apply(rotation=True, scale=True); return keep(o, m, bev)

def bx(x0, x1, y0, y1, z0, z1, m, bev=0.003):
    return box(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)), m, bev)

def cyl(p0, p1, r, m, verts=12, r2=None):
    a, b = B(*p0), B(*p1); d = b - a
    if d.length < 1e-5: return None
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=d.length, location=(a + b) / 2)
    else: bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=d.length, location=(a + b) / 2)
    o = bpy.context.active_object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True); return keep(o, m, smooth=True)

def path(pts, r, m, verts=10):
    for a, b in zip(pts, pts[1:]): cyl(a, b, r, m, verts)
    for p in pts[1:-1]: ball(p, r, m)

def ball(c, r, m, s=(1, 1, 1), seg=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=seg // 2, radius=r, location=B(*c)); o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1]); bpy.ops.object.transform_apply(scale=True); return keep(o, m, smooth=True)

def torus(c, R, r, m, rot=(0, 0, 0), seg=16):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=seg, minor_segments=6, location=B(*c), rotation=rot)
    bpy.ops.object.transform_apply(rotation=True); return keep(bpy.context.active_object, m, smooth=True)

def arc(center, R, a0, a1, n, plane='yz'):
    pts = []
    for k in range(n + 1):
        a = math.radians(a0 + (a1 - a0) * k / n)
        if plane == 'yz': pts.append((center[0], center[1] + math.sin(a) * R, center[2] + math.cos(a) * R))
        else: pts.append((center[0] + math.cos(a) * R, center[1] + math.sin(a) * R, center[2]))
    return pts

def finish(name, at):
    global P
    bpy.ops.object.select_all(action='DESELECT')
    for o in P:
        bpy.context.view_layer.objects.active = o; o.select_set(True)
        for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
        o.select_set(False)
    for o in P: o.select_set(True)
    bpy.context.view_layer.objects.active = P[0]
    bpy.ops.object.join()
    ob = bpy.context.active_object; ob.name = ob.data.name = name
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             mesh_smooth_type='FACE', add_leaf_bones=False)
    ob.location = B(*at)
    P = []
    return ob

def buffer(x, y, zbase, zdir, length):
    """Tampon: gövde + piston + kafa (zdir: +1 / -1 yönünde uzanır)."""
    z1 = zbase + zdir * length * 0.55
    cyl((x, y, zbase), (x, y, z1), 0.075, IRON, 14)
    bx(x - 0.13, x + 0.13, y - 0.13, y + 0.13, min(zbase, zbase + zdir * 0.03), max(zbase, zbase + zdir * 0.03), IRON, 0.004)
    z2 = zbase + zdir * (length - 0.05)
    cyl((x, y, z1), (x, y, z2), 0.045, STEEL, 12)
    cyl((x, y, z2), (x, y, z2 + zdir * 0.05), 0.17, IRON, 20)
    cyl((x, y, z2 + zdir * 0.05), (x, y, z2 + zdir * 0.052), 0.15, STEEL, 20)

# =====================================================================
# 1) MERDİVEN — duvardan 18 cm açıkta (çatı saçağının dışında), tutamaklar saçağın üstünden kıvrılıp çatıya iner
# =====================================================================
ZL = -0.12                                                                       # dikmelerin z'si (vagon ucu -6.18)
for s in (-1, 1):
    x = s * 0.22
    cyl((x, 1.12, ZL), (x, 4.25, ZL), 0.02, IRON, 10)                            # dikme
    path([(x, 4.25, ZL), (x, 4.38, ZL + 0.04), (x, 4.43, ZL + 0.16), (x, 4.36, ZL + 0.28), (x, 3.97, ZL + 0.38)], 0.02, IRON)
    for y in (1.6, 2.6, 3.5):                                                    # duvar ayakları
        cyl((x, y, ZL), (x, y, 0.06), 0.012, IRON, 8)
        bx(x - 0.03, x + 0.03, y - 0.04, y + 0.04, 0.055, 0.065, IRON, 0.0)
        for k in (-1, 1): cyl((x + k * 0.018, y + 0.025, 0.066), (x + k * 0.018, y + 0.025, 0.07), 0.006, BRASS, 6)
y = 1.5
while y < 3.95:
    cyl((-0.22, y, ZL), (0.22, y, ZL), 0.014, STEEL, 8)                           # basamak
    bx(-0.12, 0.12, y + 0.011, y + 0.016, ZL - 0.01, ZL + 0.01, RUST, 0.0)        # aşınmış pas
    y += 0.35
path([(-0.16, 1.12, ZL), (-0.16, 0.78, ZL - 0.05), (0.16, 0.78, ZL - 0.05), (0.16, 1.12, ZL)], 0.016, IRON)  # alt üzengi
bx(-0.05, 0.05, 2.15, 2.21, 0.06, 0.065, BRASS, 0.0)                              # pirinç levha
ladder = finish("Ext_Ladder", (-3.0, 0, 0))

# =====================================================================
# 2) VAGON ARASI GEÇİT
# =====================================================================
bx(-1.36, 1.36, 1.02, 1.19, -0.8, 0.8, IRON, 0.004)                               # taşıyıcı
for e in (-1, 1):                                                                # her vagondan uzanan köprü sacı
    z0, z1 = sorted((e * 0.76, e * 0.02))
    yy = 1.19 if e < 0 else 1.205
    bx(-0.62, 0.62, yy, yy + 0.014, z0, z1, TREAD, 0.002)
    for k in range(9):                                                           # kaymaz baklava deseni
        for j in range(5):
            xx = -0.5 + k * 0.125
            zz = e * (0.12 + j * 0.13)
            box((xx, yy + 0.016, zz), (0.03, 0.005, 0.012), STEEL, 0.0, rot=(0, math.radians(45 if (k + j) % 2 else -45), 0))
    cyl((-0.55, yy + 0.005, e * 0.74), (0.55, yy + 0.005, e * 0.74), 0.012, STEEL, 8)   # menteşe
bx(-1.36, -0.62, 1.19, 1.2, -0.75, 0.75, TREAD, 0.002)
bx(0.62, 1.36, 1.19, 1.2, -0.75, 0.75, TREAD, 0.002)
for s in (-1, 1):                                                                # korkuluk + sarkan zincir
    for z in (-0.7, 0.7):
        cyl((s * 1.38, 1.2, z), (s * 1.38, 2.25, z), 0.022, IRON, 10)
        ball((s * 1.38, 2.27, z), 0.03, BRASS)
    cyl((s * 1.38, 2.2, -0.7), (s * 1.38, 2.2, 0.7), 0.018, IRON, 10)
    for k in range(11):
        t = k / 10
        z = -0.66 + 1.32 * t
        yy = 1.72 - math.sin(t * math.pi) * 0.12
        torus((s * 1.38, yy, z), 0.04, 0.008, STEEL, rot=(0, math.radians(90) if k % 2 else 0, 0), seg=10)
for s in (-1, 1):                                                                # tamponlar (iki vagon)
    for e in (-1, 1):
        buffer(s * 0.85, 0.95, e * 0.75, -e, 0.72)
for e in (-1, 1):                                                                # vidalı bağlantı + kancalar
    bx(-0.05, 0.05, 0.86, 0.98, min(e * 0.75, e * 0.5), max(e * 0.75, e * 0.5), IRON, 0.004)
    path([(0, 0.95, e * 0.5), (0, 1.0, e * 0.42), (0, 0.93, e * 0.36)], 0.025, IRON)
for k in range(5):
    torus((0, 0.9, -0.24 + k * 0.12), 0.06, 0.013, STEEL, rot=(0, math.radians(90) if k % 2 else 0, math.radians(90)), seg=12)
cyl((0, 0.9, -0.08), (0, 0.9, 0.08), 0.03, BRASS, 12)                              # gergi
for s in (-1, 1):                                                                # hava hortumları (kırmızı rakor)
    path([(s * 0.35, 0.92, -0.75), (s * 0.33, 0.7, -0.45), (s * 0.3, 0.62, -0.05)], 0.028, HOSE)
    path([(s * 0.35, 0.92, 0.75), (s * 0.33, 0.7, 0.45), (s * 0.3, 0.62, 0.05)], 0.028, HOSE)
    cyl((s * 0.3, 0.62, -0.06), (s * 0.3, 0.62, 0.06), 0.04, RED, 12)
coupling = finish("Ext_Coupling", (0, 0, 0))

# =====================================================================
# 3) ARKA BALKON (son vagon)
# =====================================================================
bx(-1.5, 1.5, 1.0, 1.19, -0.8, 0.8, IRON, 0.004)
bx(-1.46, 1.46, 1.19, 1.205, -0.78, 0.8, TREAD, 0.002)
for k in range(12):
    for j in range(6):
        box((-1.3 + k * 0.236, 1.21, -0.65 + j * 0.25), (0.03, 0.005, 0.012), STEEL, 0.0, rot=(0, math.radians(45 if (k + j) % 2 else -45), 0))
posts = [(-1.47, -0.77), (1.47, -0.77), (-1.47, 0.0), (1.47, 0.0), (-1.47, 0.77), (1.47, 0.77), (-0.5, -0.77), (0.5, -0.77)]
for x, z in posts:
    cyl((x, 1.2, z), (x, 2.22, z), 0.025, IRON, 10)
    ball((x, 2.25, z), 0.035, BRASS)
for y in (2.2, 1.72):                                                            # üst + orta kuşak
    cyl((-1.47, y, -0.77), (1.47, y, -0.77), 0.018, IRON, 10)
    for s in (-1, 1): cyl((s * 1.47, y, -0.77), (s * 1.47, y, 0.77), 0.018, IRON, 10)
for k in range(25):                                                              # parmaklıklar
    x = -1.4 + k * 0.1167
    cyl((x, 1.2, -0.77), (x, 1.72, -0.77), 0.008, IRON, 6)
for s in (-1, 1):
    for k in range(13):
        z = -0.7 + k * 0.1167
        cyl((s * 1.47, 1.2, z), (s * 1.47, 1.72, z), 0.008, IRON, 6)
torus((0, 1.95, -0.77), 0.16, 0.012, IRON, rot=(0, 0, 0), seg=24)                  # arka süs halkası
torus((0, 1.95, -0.77), 0.08, 0.01, BRASS, rot=(0, 0, 0), seg=20)
bx(-0.32, 0.32, 1.25, 1.62, -0.8, -0.785, RED, 0.002)                              # kırmızı-beyaz uyarı levhası
for k in range(4):
    box((-0.24 + k * 0.16, 1.435, -0.801), (0.06, 0.4, 0.002), mat("XWhite", (0.7, 0.68, 0.62), 0.0, 0.6), 0.0, rot=(0, 0, math.radians(35)))
for s in (-1, 1):                                                                # arka lambalar (kırmızı)
    cyl((s * 1.2, 0.95, -0.8), (s * 1.2, 0.95, -0.9), 0.1, IRON, 18)
    cyl((s * 1.2, 0.95, -0.9), (s * 1.2, 0.95, -0.915), 0.08, TAIL, 18)
    buffer(s * 0.85, 0.95, -0.8, -1, 0.35)
# korkuluk fenerinde kırmızı fener
cyl((1.47, 2.25, -0.77), (1.47, 2.35, -0.77), 0.008, IRON, 6)
cyl((1.47, 2.35, -0.77), (1.47, 2.38, -0.77), 0.06, IRON, 12)
cyl((1.47, 2.38, -0.77), (1.47, 2.52, -0.77), 0.045, TAIL, 12)
cyl((1.47, 2.52, -0.77), (1.47, 2.58, -0.77), 0.06, IRON, 12, r2=0.015)
torus((1.47, 2.62, -0.77), 0.025, 0.005, IRON, rot=(math.radians(90), 0, 0), seg=10)
# el freni çarkı
cyl((-1.05, 1.2, -0.55), (-1.05, 2.05, -0.55), 0.03, IRON, 10)
torus((-1.05, 2.07, -0.55), 0.2, 0.018, RED, seg=24)
for k in range(4):
    a = k * math.pi / 2
    cyl((-1.05, 2.07, -0.55), (-1.05 + math.cos(a) * 0.19, 2.07, -0.55 + math.sin(a) * 0.19), 0.01, IRON, 6)
# sarılı halat + branda örtülü varil
for k in range(4): torus((0.9, 1.24 + k * 0.025, 0.35), 0.16 - k * 0.01, 0.018, ROPE, seg=20)
cyl((-0.85, 1.2, 0.4), (-0.85, 1.75, 0.4), 0.22, IRON, 18)
ball((-0.85, 1.75, 0.4), 0.235, CANV, s=(1, 0.35, 1))
torus((-0.85, 1.68, 0.4), 0.23, 0.012, ROPE, seg=20)
rear = finish("Ext_RearPlatform", (0, 0, -3.0))

# =====================================================================
# 4) MERMİ SANDIĞI (çatıda)
# =====================================================================
W2, H2, D2 = 0.35, 0.25, 0.25
for k in range(3):                                                               # tahta yan duvarlar (yatay tahtalar)
    y0 = -H2 + k * 0.125
    for s in (-1, 1):
        bx(-W2, W2, y0 + 0.004, y0 + 0.121, s * D2 - 0.012, s * D2 + 0.012, OLIVE, 0.004)
        bx(s * W2 - 0.012, s * W2 + 0.012, y0 + 0.004, y0 + 0.121, -D2, D2, OLIVE, 0.004)
bx(-W2, W2, -H2, -H2 + 0.02, -D2, D2, WOOD, 0.0)
for sx in (-1, 1):                                                               # köşe sacları + perçin
    for sz in (-1, 1):
        bx(sx * W2 - 0.03, sx * W2 + 0.016 * sx, -H2, H2 - 0.02, sz * D2 - 0.03, sz * D2 + 0.016 * sz, IRON, 0.002)
bx(-W2 - 0.005, W2 + 0.005, 0.02, 0.07, D2 + 0.012, D2 + 0.016, STENC, 0.0)      # sarı şerit
bx(-0.12, 0.12, -0.12, -0.04, D2 + 0.012, D2 + 0.016, STENC, 0.0)
for s in (-1, 1):                                                                # ip kulplar
    path([(s * (W2 + 0.012), 0.05, -0.1), (s * (W2 + 0.05), -0.02, -0.06), (s * (W2 + 0.05), -0.02, 0.06), (s * (W2 + 0.012), 0.05, 0.1)], 0.012, ROPE, 8)
# içi: sıra sıra pirinç fişekler
for i in range(9):
    for j in range(6):
        x = -0.28 + i * 0.07
        z = -0.17 + j * 0.068
        cyl((x, H2 - 0.1, z), (x, H2 - 0.03, z), 0.013, BRASS, 8)
        cyl((x, H2 - 0.03, z), (x, H2 - 0.005, z), 0.012, mat("XLead", (0.3, 0.3, 0.32), 0.6, 0.5), 8, r2=0.004)
bx(-W2 + 0.02, W2 - 0.02, H2 - 0.1, H2 - 0.09, -D2 + 0.02, D2 - 0.02, WOOD, 0.0)
# aralık kapak: arkadan menteşeli, 28° açık
lid = []
import mathutils
ang = math.radians(28)
for k in range(2):
    zc = -D2 + 0.125 + k * 0.25
    y = H2 + 0.012 + math.sin(ang) * (zc + D2)
    z = -D2 + math.cos(ang) * (zc + D2)
    box((0, y, z), (2 * W2 + 0.02, 0.024, 0.245), OLIVE, 0.004, rot=(math.radians(-28), 0, 0))
cyl((-W2, H2, -D2), (W2, H2, -D2), 0.012, IRON, 8)
# çatıya bağlayan kayışlar
for x in (-0.2, 0.2):
    path([(x, -H2, -D2 - 0.12), (x, H2 - 0.04, -D2 - 0.005)], 0.006, mat("XStrap", (0.12, 0.08, 0.04), 0.0, 0.7), 6)
    bx(x - 0.02, x + 0.02, -H2, -H2 + 0.01, -D2 - 0.14, -D2 - 0.1, IRON, 0.0)
# yanında sarılı branda
cyl((W2 + 0.18, -H2 + 0.08, -0.22), (W2 + 0.18, -H2 + 0.08, 0.22), 0.08, CANV, 14)
for z in (-0.12, 0.12): torus((W2 + 0.18, -H2 + 0.08, z), 0.082, 0.008, ROPE, rot=(math.radians(90), 0, math.radians(90)), seg=14)
crate = finish("Ext_AmmoCrate", (3.0, 0, 0))

# =====================================================================
# 5) YAN KAPI BASAMAĞI (vagon ekseninde, +x tarafı; -x için Unity'de 180° döner)
#    Çarpışma kutuları: x 1.65-1.95 y .80-.90 / x 1.95-2.25 y .50-.60 / x 2.25-2.55 y .20-.30, z ±0.55
# =====================================================================
for s in (-1, 1):                                                                # yan sac (yanak)
    me = bpy.data.meshes.new("Stringer"); bm = bmesh.new()
    pts = [(1.55, 0.93), (1.98, 0.93), (2.58, 0.33), (2.58, 0.15), (2.45, 0.15), (1.55, 0.82)]
    zz = s * 0.57
    a = [bm.verts.new(B(x, y, zz - 0.012)) for x, y in pts]
    b = [bm.verts.new(B(x, y, zz + 0.012)) for x, y in pts]
    caps = [bm.faces.new(a), bm.faces.new(list(reversed(b)))]
    for i in range(len(pts)):
        j = (i + 1) % len(pts); bm.faces.new([a[i], a[j], b[j], b[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=caps)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("Stringer", me); bpy.context.scene.collection.objects.link(o); keep(o, IRON)
    for y in (0.62, 0.32):                                                       # perçin
        pass
for (x0, x1, y1) in ((1.65, 1.95, 0.90), (1.95, 2.25, 0.60), (2.25, 2.55, 0.30)):
    bx(x0, x1, y1 - 0.03, y1, -0.555, 0.555, TREAD, 0.003)                       # basamak sacı
    bx(x1 - 0.025, x1, y1 - 0.06, y1, -0.555, 0.555, STEEL, 0.002)               # aşınmış ön kenar
    for k in range(8):
        for j in range(2):
            box((x0 + 0.08 + j * 0.14, y1 + 0.003, -0.46 + k * 0.13), (0.03, 0.005, 0.012), STEEL, 0.0,
                rot=(0, math.radians(45 if (k + j) % 2 else -45), 0))
    bx(x0 + 0.02, x1 - 0.02, y1 - 0.09, y1 - 0.03, -0.02, 0.02, IRON, 0.0)       # alt destek
for z in (-0.45, 0.45):                                                          # şasiye bağlantı
    bx(1.5, 1.68, 0.84, 0.92, z - 0.03, z + 0.03, IRON, 0.002)
step = finish("Ext_DoorStep", (-1.0, 0, 3.0))

# =====================================================================
# 6) RAY PARÇASI (40 m, kayan dünya): balast + traversler + bağlantı + raylar
#    Ray başı y 0.35 (tekerlekler x ±0.72'de), travers üstü y 0.26.
# =====================================================================
random.seed(9)
L = 40.0
BAL = mat("XBallast", (0.12, 0.115, 0.11), 0.0, 0.95)
STONE = mat("XStone", (0.2, 0.19, 0.18), 0.0, 0.9)
SLEEP = mat("XSleeper", (0.13, 0.085, 0.055), 0.0, 0.85)
RAILB = mat("XRailBody", (0.2, 0.11, 0.06), 0.5, 0.8)
RAILT = mat("XRailTop", (0.5, 0.5, 0.52), 0.95, 0.25)
def prism_xy(pts, z0, z1, m, name):
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    a = [bm.verts.new(B(x, y, z0)) for x, y in pts]
    b = [bm.verts.new(B(x, y, z1)) for x, y in pts]
    caps = [bm.faces.new(a), bm.faces.new(list(reversed(b)))]
    for i in range(len(pts)):
        j = (i + 1) % len(pts); bm.faces.new([a[i], a[j], b[j], b[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=caps)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return keep(o, m)
prism_xy([(-1.95, 0.0), (1.95, 0.0), (1.4, 0.2), (-1.4, 0.2)], -L / 2, L / 2, BAL, "Ballast")
for k in range(140):                                                             # taşlar
    x = random.choice((-1, 1)) * (0.2 + random.random() * 1.6)
    z = (random.random() - 0.5) * L
    y = 0.2 if abs(x) < 1.4 else 0.2 - (abs(x) - 1.4) * 0.36
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.05 + random.random() * 0.05, location=B(x, y, z))
    o = bpy.context.active_object
    o.scale = (1, 0.8 + random.random() * 0.5, 0.6); o.rotation_euler = (random.random() * 3, random.random() * 3, random.random() * 3)
    bpy.ops.object.transform_apply(rotation=True, scale=True); keep(o, STONE if random.random() < 0.6 else BAL)
for k in range(int(L)):                                                          # traversler
    z = -L / 2 + 0.5 + k + (random.random() - 0.5) * 0.06
    rot = (0, (random.random() - 0.5) * 0.04, 0)
    box((0 + (random.random() - 0.5) * 0.05, 0.22, z), (2.4, 0.08, 0.24), SLEEP, 0.01, rot=rot)
    if random.random() < 0.3: bx(-1.0, -0.7, 0.259, 0.262, z - 0.08, z + 0.02, mat("XSleeperDark", (0.07, 0.05, 0.035), 0, 0.9), 0.0)
    for s in (-1, 1):
        bx(s * 0.72 - 0.11, s * 0.72 + 0.11, 0.26, 0.275, z - 0.085, z + 0.085, IRON, 0.002)   # ray altlığı
        for e in (-1, 1):
            for q in (-1, 1):
                box((s * 0.72 + e * 0.08, 0.282, z + q * 0.05), (0.022, 0.014, 0.022), IRON, 0.0)  # çivi başı
rail_prof = [(-0.06, 0.275), (0.06, 0.275), (0.06, 0.284), (0.011, 0.293), (0.008, 0.326), (0.03, 0.332),
             (0.03, 0.345), (-0.03, 0.345), (-0.03, 0.332), (-0.008, 0.326), (-0.011, 0.293), (-0.06, 0.284)]
for s in (-1, 1):
    prism_xy([(s * 0.72 + x, y) for x, y in rail_prof], -L / 2, L / 2, RAILB, "Rail")
    bx(s * 0.72 - 0.03, s * 0.72 + 0.03, 0.345, 0.35, -L / 2, L / 2, RAILT, 0.0)        # parlak ray başı
    for zc in (-L / 2 + 0.22, L / 2 - 0.22):                                              # cebire (ek lamaları)
        for e in (-1, 1):
            bx(s * 0.72 + e * 0.012, s * 0.72 + e * 0.03, 0.293, 0.325, zc - 0.22, zc + 0.22, IRON, 0.002)
            for q in (-0.12, -0.04, 0.04, 0.12):
                cyl((s * 0.72 + e * 0.03, 0.309, zc + q), (s * 0.72 + e * 0.045, 0.309, zc + q), 0.009, STEEL, 6)
track = finish("Ext_TrackTile", (0, 0, -30.0))

# ------------------------------------------------------------------ önizleme
scn = bpy.context.scene
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
for pos, e in (((3.0, 5.0, 4.0), 3.5), ((-3.0, 2.0, -4.0), 1.2)):
    ld = bpy.data.lights.new("L", 'SUN'); ld.energy = e
    lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
    lo.rotation_mode = 'QUATERNION'; lo.rotation_quaternion = (B(0, 0, 0) - B(*pos)).to_track_quat('-Z', 'Y')
scn.world = scn.world or bpy.data.worlds.new("W")
scn.world.use_nodes = True
bg = scn.world.node_tree.nodes.get("Background")
if bg: bg.inputs[0].default_value = (0.32, 0.33, 0.36, 1); bg.inputs[1].default_value = 0.8
scn.render.resolution_x, scn.render.resolution_y = 1400, 800
def shot(cpos, look, lens, fname):
    for ob in list(scn.objects):
        if ob.type == 'CAMERA': bpy.data.objects.remove(ob, do_unlink=True)
    cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
    cam.location = B(*cpos); cam.rotation_mode = 'QUATERNION'
    cam.rotation_quaternion = (B(*look) - cam.location).to_track_quat('-Z', 'Y')
    cd.lens = lens; scn.camera = cam
    scn.render.filepath = os.path.join(PREV, fname); bpy.ops.render.render(write_still=True)
shot((5.0, 3.6, -7.5), (0, 1.6, -1.2), 30, "exterior_all.png")
shot((1.8, 2.2, 2.4), (0, 1.1, 0), 32, "exterior_coupling.png")
shot((4.0, 2.6, -24.0), (0, 0.3, -32.0), 30, "exterior_track.png")
shot((1.5, 1.4, 6.0), (-1.0, 0.5, 3.0), 32, "exterior_step.png")
print("BRAKEMAN exterior OK")
