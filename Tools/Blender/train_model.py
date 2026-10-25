# BRAKEMAN: buharlı lokomotif ön gövdesi + vagon alt takımı (Blender'da kodla modellenir, FBX'e aktarılır)
# Koordinatlar UNITY ekseninde yazılır: U(x, y, z)  x=sağ, y=yukarı, z=ileri (metre).
# Blender'a çevrim: (bx, by, bz) = (-x, -z, y)  -> varsayılan FBX ayarıyla Unity'de doğru yöne bakar.
import bpy, bmesh, math, os, json
from mathutils import Vector, Euler

OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Train"
os.makedirs(OUT, exist_ok=True)

def B(x, y, z): return Vector((-x, -z, y))

def reset():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)

MATS = {}
def mat(name, rgb, metal=0.0, rough=0.6, emit=None):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1)
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = rough
    if emit:
        bsdf.inputs["Emission Color"].default_value = (*emit, 1)
        bsdf.inputs["Emission Strength"].default_value = 3.0
    MATS[name] = m
    return m

def setmat(o, m):
    o.data.materials.clear(); o.data.materials.append(m)

def bevel(o, w=0.02, seg=2):
    mod = o.modifiers.new("bev", 'BEVEL'); mod.width = w; mod.segments = seg; mod.limit_method = 'ANGLE'

PARTS = []
def keep(o, m, bev=0.0, smooth=False):
    setmat(o, m)
    if bev > 0: bevel(o, bev)
    if smooth:
        for p in o.data.polygons: p.use_smooth = True
    PARTS.append(o)
    return o

def box(c, size, m, bev=0.015):
    # c, size Unity ekseninde; size=(sx, sy, sz)
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (size[0], size[2], size[1])
    bpy.ops.object.transform_apply(scale=True)
    return keep(o, m, bev)

def bar(p0, p1, w, h, m, bev=0.0):
    """p0'dan p1'e uzanan dikdörtgen çubuk (Unity koordinatı)."""
    a, b = B(*p0), B(*p1)
    d = b - a
    bpy.ops.mesh.primitive_cube_add(size=1, location=(a + b) / 2)
    o = bpy.context.active_object
    o.scale = (w, h, d.length)
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True, scale=True)
    return keep(o, m, bev)

def cyl_z(c, r, length, m, verts=32, bev=0.01, r2=None):
    """Ekseni Unity z (ileri) olan silindir / koni."""
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=length, location=B(*c))
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=length, location=B(*c))
    o = bpy.context.active_object
    o.rotation_euler = (math.radians(90), 0, 0)  # Blender z -> -y (Unity z)
    bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m, bev, smooth=True)

def cyl_y(c, r, length, m, verts=32, bev=0.01, r2=None):
    """Dikey (Unity y) silindir / koni. r = alt, r2 = üst."""
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=length, location=B(*c))
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=length, location=B(*c))
    return keep(bpy.context.active_object, m, bev, smooth=True)

def cyl_x(c, r, length, m, verts=32, bev=0.008):
    """Ekseni Unity x (yan) olan silindir: tekerlek, aks."""
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=length, location=B(*c))
    o = bpy.context.active_object
    o.rotation_euler = (0, math.radians(90), 0)
    bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m, bev, smooth=True)

def sphere(c, r, m, sy=1.0):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=r, location=B(*c))
    o = bpy.context.active_object
    o.scale = (1, 1, sy)
    bpy.ops.object.transform_apply(scale=True)
    return keep(o, m, 0, smooth=True)

def wheel(x, y, z, r, m_tire, m_body, spokes=10, thick=0.12, counter=False):
    side = 1 if x > 0 else -1
    cyl_x((x, y, z), r, thick, m_tire, verts=40)                       # bandaj
    cyl_x((x + side * 0.03, y, z), r * 0.86, thick * 0.6, m_body, verts=40)  # iç disk (koyu)
    cyl_x((x + side * 0.05, y, z), r * 0.2, thick * 1.2, m_tire, verts=20)   # göbek
    for k in range(spokes):
        a = k / spokes * math.tau
        p0 = (x + side * 0.055, y + math.sin(a) * r * 0.18, z + math.cos(a) * r * 0.18)
        p1 = (x + side * 0.055, y + math.sin(a) * r * 0.84, z + math.cos(a) * r * 0.84)
        bar(p0, p1, 0.04, 0.06, m_tire)
    if counter:
        box((x + side * 0.065, y + r * 0.45, z), (0.05, r * 0.45, r * 0.9), m_body, bev=0.01)


def arch(z0, z1, width, rise, thick, y0, m, seg=16):
    """Kavisli çatı kabuğu (Unity: x genişlik, y yukarı, z boy)."""
    bm = bmesh.new()
    rows = []
    for zz in (z0, z1):
        top, bot = [], []
        for i in range(seg + 1):
            u = i / seg * 2 - 1                       # -1..1
            x = u * width / 2
            y = y0 + rise * (1 - u * u)
            top.append(bm.verts.new(B(x, y + thick, zz)))
            bot.append(bm.verts.new(B(x, y, zz)))
        rows.append((top, bot))
    (t0, b0), (t1, b1) = rows
    for i in range(seg):
        bm.faces.new((t0[i], t0[i + 1], t1[i + 1], t1[i]))
        bm.faces.new((b0[i + 1], b0[i], b1[i], b1[i + 1]))
    for (t, b) in rows:                                # ön / arka kenar
        for i in range(seg):
            bm.faces.new((t[i], b[i], b[i + 1], t[i + 1]))
    for i in (0, seg):                                 # yan kenarlar
        bm.faces.new((t0[i], t1[i], b1[i], b0[i]))
    me = bpy.data.meshes.new("arch"); bm.normal_update(); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("arch", me); bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
    return keep(o, m, 0, smooth=True)

def join_all(name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in PARTS:
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        for mod in list(o.modifiers):
            bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.context.view_layer.objects.active = PARTS[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    o.data.name = name
    return o

def bounds_unity(o):
    xs, ys, zs = [], [], []
    for v in o.data.vertices:
        w = o.matrix_world @ v.co
        xs.append(-w.x); ys.append(w.z); zs.append(-w.y)
    return {"min": [min(xs), min(ys), min(zs)], "max": [max(xs), max(ys), max(zs)]}

def export(o, fname):
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, fname), use_selection=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             mesh_smooth_type='FACE', add_leaf_bones=False)


PREV = r"D:\indirilenler\BRAKEMAN_Assets\train_preview"
os.makedirs(PREV, exist_ok=True)
def render(o, fname, cam_u, look_u):
    scn = bpy.context.scene
    for ob in list(scn.objects):
        if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
    cam_data = bpy.data.cameras.new("PrevCam"); cam = bpy.data.objects.new("PrevCam", cam_data)
    scn.collection.objects.link(cam)
    cam.location = B(*cam_u)
    d = B(*look_u) - cam.location
    cam.rotation_mode = 'QUATERNION'; cam.rotation_quaternion = d.to_track_quat('-Z', 'Y')
    cam_data.lens = 35
    scn.camera = cam
    for pos, e in (((6, 9, 6), 4.0), ((-6, 5, -4), 2.0)):
        ld = bpy.data.lights.new("L", 'SUN'); ld.energy = e
        lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
        lo.rotation_mode = 'QUATERNION'; lo.rotation_quaternion = (B(0, 0, 0) - B(*pos)).to_track_quat('-Z', 'Y')
    scn.world = scn.world or bpy.data.worlds.new("W")
    scn.world.use_nodes = True
    bg = scn.world.node_tree.nodes.get("Background")
    if bg: bg.inputs[0].default_value = (0.25, 0.27, 0.3, 1); bg.inputs[1].default_value = 0.6
    scn.render.resolution_x, scn.render.resolution_y = 1280, 720
    scn.render.filepath = os.path.join(PREV, fname)
    bpy.ops.render.render(write_still=True)

# ------------------------------------------------------------------ malzemeler
IRON  = lambda: mat("Iron",  (0.045, 0.045, 0.05), 0.6, 0.55)
STEEL = lambda: mat("Steel", (0.32, 0.31, 0.30), 0.85, 0.35)
BRASS = lambda: mat("Brass", (0.75, 0.52, 0.18), 0.9, 0.3)
RED   = lambda: mat("Red",   (0.45, 0.06, 0.04), 0.2, 0.55)
GREEN = lambda: mat("Paint", (0.10, 0.16, 0.12), 0.3, 0.5)
LAMP  = lambda: mat("Lamp",  (1.0, 0.85, 0.55), 0.0, 0.2, emit=(1.0, 0.8, 0.45))

# ================================================================== LOKOMOTİF (ön kısım)
reset(); PARTS.clear()
FY = 1.2           # zemin üstü
BY = FY + 1.25     # kazan ekseni yüksekliği (2.45)

# Şasi ve yürüme platformu
for s in (-1, 1):
    box((s * 0.62, 0.78, 0.4), (0.12, 0.42, 14.2), IRON())                        # ana kiriş
    box((s * 1.36, FY + 0.22, 2.2), (0.42, 0.05, 9.4), IRON(), bev=0.01)          # yürüme tahtası
    box((s * 1.56, FY + 0.30, 2.2), (0.03, 0.14, 9.4), STEEL(), bev=0.005)        # kenar şeridi
    for z in (-1.6, 0.6, 2.8, 5.0):
        box((s * 1.2, FY + 0.05, z), (0.3, 0.3, 0.08), IRON(), bev=0.005)          # konsol

# Kazan + bantlar + borular
cyl_z((0, BY, 2.0), 1.05, 8.0, GREEN(), verts=48)
for z in (-1.6, 0.4, 2.4, 4.4):
    cyl_z((0, BY, z), 1.075, 0.09, BRASS(), verts=48, bev=0.005)
for s in (-1, 1):
    cyl_z((s * 0.98, BY - 0.35, 2.0), 0.05, 7.6, BRASS(), verts=12)              # yan boru
    cyl_z((s * 0.80, BY + 0.62, 2.4), 0.035, 6.4, STEEL(), verts=10)              # tutamak

# Duman kutusu + ön kapak
cyl_z((0, BY, 6.55), 1.12, 1.1, IRON(), verts=48)
cyl_z((0, BY, 7.13), 0.95, 0.08, IRON(), verts=48)
cyl_z((0, BY, 7.19), 0.18, 0.08, STEEL(), verts=20)                              # kapak göbeği
for s in (-1, 1):
    box((s * 0.55, BY, 7.19), (0.5, 0.06, 0.05), STEEL(), bev=0)                  # kapak kolları
box((0, BY + 0.62, 7.2), (0.5, 0.18, 0.04), BRASS(), bev=0.005)                   # numara plakası

# Baca (genişleyen ağız)
cyl_y((0, BY + 1.35, 5.7), 0.34, 0.9, IRON(), r2=0.30)
cyl_y((0, BY + 1.95, 5.7), 0.30, 0.35, IRON(), r2=0.45)
cyl_y((0, BY + 2.16, 5.7), 0.46, 0.08, IRON())

# Kubbeler, emniyet valfi, düdük, kum kutusu
cyl_y((0, BY + 1.15, 2.5), 0.40, 0.35, BRASS())
sphere((0, BY + 1.32, 2.5), 0.40, BRASS(), sy=0.55)
cyl_y((0, BY + 1.12, 0.6), 0.32, 0.3, GREEN())
sphere((0, BY + 1.27, 0.6), 0.32, GREEN(), sy=0.5)
cyl_y((0, BY + 1.12, -1.0), 0.12, 0.35, BRASS())
cyl_y((0.25, BY + 1.15, -1.2), 0.05, 0.4, BRASS())
cyl_y((0.25, BY + 1.4, -1.2), 0.08, 0.12, BRASS(), r2=0.04)

# Fener (ışık nesnesi Unity'de aynı yerde duruyor)
box((0, FY + 1.95, 7.05), (0.55, 0.55, 0.45), IRON())
cyl_z((0, FY + 1.95, 7.3), 0.2, 0.06, LAMP(), verts=24)
box((0, FY + 2.28, 7.05), (0.62, 0.08, 0.52), IRON())

# Ön tampon kirişi + tamponlar + kanca
box((0, FY - 0.2, 7.3), (2.9, 0.42, 0.22), RED())
for s in (-1, 1):
    cyl_z((s * 1.05, FY - 0.2, 7.55), 0.09, 0.3, STEEL(), verts=16)
    cyl_z((s * 1.05, FY - 0.2, 7.72), 0.2, 0.05, STEEL(), verts=24)
box((0, FY - 0.25, 7.55), (0.12, 0.12, 0.35), IRON())

# Mahmuz (cowcatcher): V şeklinde çubuklar
for k in range(9):
    x = -1.2 + k * 0.3
    tipz = 8.3 - abs(x) * 0.6
    bar((x, 1.0, 7.42), (x, 0.4, tipz), 0.07, 0.07, IRON())
box((0, 0.42, 7.95), (2.2, 0.08, 0.1), IRON(), bev=0)

# Silindirler (piston) + piston kolu
for s in (-1, 1):
    cyl_z((s * 1.18, 1.32, 5.6), 0.36, 1.3, IRON(), verts=32)
    cyl_z((s * 1.18, 1.32, 4.92), 0.38, 0.08, STEEL(), verts=32)
    cyl_z((s * 1.18, 1.32, 6.28), 0.38, 0.08, STEEL(), verts=32)
    cyl_z((s * 1.18, 1.32, 4.4), 0.05, 1.1, STEEL(), verts=10)                   # piston kolu

# Tekerlekler: 2 küçük ön, 3 büyük tahrik, 2 arka (kabin altı)
for s in (-1, 1):
    x = s * 0.82
    for z in (5.55, 4.6):
        wheel(x, 0.75, z, 0.42, STEEL(), IRON(), spokes=8)
    drivers = (-0.6, 1.0, 2.6)
    for z in drivers:
        wheel(x, 0.98, z, 0.65, STEEL(), IRON(), spokes=12, counter=True)
    for z in (-3.5, -5.5):
        wheel(x, 0.82, z, 0.48, STEEL(), IRON(), spokes=10)
    # biyel (yan kol) ve ana kol
    box((s * 0.98, 0.98 - 0.32, 1.0), (0.05, 0.1, 3.5), STEEL(), bev=0.005)
    bar((s * 1.02, 0.98 - 0.32, 2.6), (s * 1.02, 1.32, 4.4), 0.05, 0.1, STEEL())
    for z in drivers:
        cyl_x((s * 1.0, 0.98 - 0.32, z), 0.07, 0.08, STEEL(), verts=12)

# Kabin dış süsleri: çatı saçağı ve pencere çerçeveleri (kabin duvarlarına dokunmadan)

# Kabin: kavisli çatı (düz çatının hemen üstünde, gölgelik saçaklı) + yan pencere çerçeveleri
arch(-7.15, -1.85, 3.5, 0.14, 0.06, FY + 2.6 + 0.16, IRON())
for s in (-1, 1):
    box((s * 1.535, FY + 1.0, -4.5), (0.04, 0.06, 5.0), BRASS(), bev=0.003)
    box((s * 1.535, FY + 1.95, -4.5), (0.04, 0.06, 5.0), BRASS(), bev=0.003)
loco = join_all("LocoBody")
lb = bounds_unity(loco)
export(loco, "LocoBody.fbx")
render(loco, "loco.png", (7.5, 4.5, 11.0), (0, 1.8, 2.5))

# ================================================================== VAGON ALT TAKIMI (12 m vagon, merkezde)
reset(); PARTS.clear()
L = 12.0
for s in (-1, 1):
    box((s * 0.75, 0.86, 0), (0.12, 0.18, L - 0.5), IRON())                       # ana kiriş
    box((s * 1.52, FY + 0.06, 0), (0.06, 0.16, L), STEEL(), bev=0.005)           # alt etek şeridi
    box((s * 1.56, FY + 2.55, 0), (0.05, 0.1, L), STEEL(), bev=0.004)            # üst korniş
for z in (-3.5, -1.2, 1.2, 3.5):
    box((0, 0.86, z), (1.4, 0.12, 0.12), IRON(), bev=0.005)                      # traversler
cyl_z((0, 0.62, -1.0), 0.32, 2.6, IRON(), verts=24)                               # hava tankı
cyl_z((0.55, 0.65, 1.6), 0.2, 1.6, IRON(), verts=20)
for bz in (-L / 2 + 2.0, L / 2 - 2.0):
    # boji (tekerlekler raya otursun: ray üstü y=0.35)
    for s in (-1, 1):
        box((s * 0.95, 0.75, bz), (0.12, 0.26, 2.4), IRON())
        for k in range(3):                                                         # yaylar
            cyl_y((s * 0.95, 0.95, bz - 0.35 + k * 0.35), 0.06, 0.14, STEEL(), verts=12)
    box((0, 0.84, bz), (1.95, 0.1, 0.5), IRON())
    for wz in (bz - 0.8, bz + 0.8):
        cyl_x((0, 0.75, wz), 0.06, 1.7, STEEL(), verts=12)                       # aks
        for s in (-1, 1):
            wheel(s * 0.78, 0.75, wz, 0.40, STEEL(), IRON(), spokes=8)
# uç tamponlar
for ez in (-L / 2 - 0.05, L / 2 + 0.05):
    sgn = 1 if ez > 0 else -1
    box((0, FY - 0.18, ez), (2.9, 0.3, 0.14), RED())
    for s in (-1, 1):
        cyl_z((s * 1.0, FY - 0.18, ez + sgn * 0.18), 0.07, 0.25, STEEL(), verts=12)
        cyl_z((s * 1.0, FY - 0.18, ez + sgn * 0.32), 0.17, 0.04, STEEL(), verts=20)

wag = join_all("WagonUnder")
wb = bounds_unity(wag)
export(wag, "WagonUnder.fbx")
render(wag, "wagon.png", (6.5, 2.5, 8.0), (0, 0.8, 0))

with open(os.path.join(OUT, "train_bounds.json"), "w") as f:
    json.dump({"LocoBody": lb, "WagonUnder": wb}, f, indent=1)
print("BRAKEMAN train OK", lb, wb)
