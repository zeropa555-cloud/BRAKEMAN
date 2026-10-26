# BRAKEMAN: Nişancı tüfeği — sade levyeli tüfek + atölyede takılan parçalar (ayrı objeler):
#   Rifle_Base  : çıplak tüfek (başlangıç)
#   Att_Scope   : hurdadan dürbün            (Dürbün geliştirmesi)
#   Att_Mag     : uzun şarjör borusu + deri fişeklik  (Uzun Şarjör)
#   Att_Brake   : namlu freni + bez sargılar (Namlu Freni)
# Blender'da kodla modellenir, tek FBX'e aktarılır; Unity parçaları geliştirmeye göre açar.
# Koordinatlar UNITY ekseninde: x=sağ, y=yukarı, z=ileri (namlu +z). Kabza/tetik = (0,0,0).
import bpy, bmesh, math, os
from mathutils import Vector

OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Weapons"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\weapon_preview"
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREV, exist_ok=True)

def B(x, y, z): return Vector((-x, -z, y))

for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
bpy.context.scene.cursor.location = (0, 0, 0)

MATS = {}
def mat(name, rgb, metal=0.0, rough=0.6):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    MATS[name] = m
    return m

GUN   = mat("Gunmetal", (0.05, 0.05, 0.055), 0.85, 0.4)
STEEL = mat("Steel",    (0.30, 0.29, 0.28), 0.9, 0.35)
BRASS = mat("Brass",    (0.62, 0.43, 0.14), 0.95, 0.3)
WOOD  = mat("Wood",     (0.20, 0.09, 0.035), 0.0, 0.5)
TAPE  = mat("Tape",     (0.52, 0.47, 0.37), 0.0, 0.95)
LEATH = mat("Leather",  (0.16, 0.08, 0.04), 0.0, 0.7)
LENS  = mat("Lens",     (0.04, 0.10, 0.12), 0.3, 0.05)
RUST  = mat("Rust",     (0.20, 0.08, 0.035), 0.5, 0.8)

GROUPS = {"Rifle_Base": [], "Att_Scope": [], "Att_Mag": [], "Att_Brake": [], "Rifle_Lever": [], "Rifle_Bolt": []}
# hareketli parçalar: Unity'de atışta / doldururken oynar (kökleri dönme / kayma noktasında)
PIVOTS = {"Rifle_Lever": (0, -0.004, 0.03), "Rifle_Bolt": (0, 0.072, 0.07)}
CUR = "Rifle_Base"
def keep(o, m, bev=0.0, seg=2, smooth=False):
    o.data.materials.clear(); o.data.materials.append(m)
    if bev > 0:
        mod = o.modifiers.new("bev", 'BEVEL'); mod.width = bev; mod.segments = seg; mod.limit_method = 'ANGLE'
    if smooth:
        for p in o.data.polygons: p.use_smooth = True
    GROUPS[CUR].append(o)
    return o

def box(c, size, m, bev=0.003):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (size[0], size[2], size[1])
    bpy.ops.object.transform_apply(scale=True)
    return keep(o, m, bev)

def bar(p0, p1, w, h, m, bev=0.0):
    a, b = B(*p0), B(*p1)
    d = b - a
    bpy.ops.mesh.primitive_cube_add(size=1, location=(a + b) / 2)
    o = bpy.context.active_object
    o.scale = (w, h, d.length)
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True, scale=True)
    return keep(o, m, bev)

def cyl_z(c, r, length, m, verts=24, bev=0.0, r2=None):
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=length, location=B(*c))
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=length, location=B(*c))
    o = bpy.context.active_object
    o.rotation_euler = (math.radians(90), 0, 0)
    bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m, bev, smooth=True)

def cyl_y(c, r, length, m, verts=16):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=length, location=B(*c))
    return keep(bpy.context.active_object, m, 0, smooth=True)

def profile(name, pts_zy, half_w, m, bev=0.008):
    """Yandan görünüş çokgeni (z, y) -> x yönünde kalınlık verilmiş parça (kundak, dipçik)."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    front = [bm.verts.new(B(-half_w, y, z)) for z, y in pts_zy]
    back = [bm.verts.new(B(half_w, y, z)) for z, y in pts_zy]
    bm.faces.new(front)
    bm.faces.new(list(reversed(back)))
    n = len(pts_zy)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new([front[i], front[j], back[j], back[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    keep(o, m, bev, seg=3, smooth=True)
    return o

# ------------------------------------------------------------------ gövde (mekanizma)
box((0, 0.035, 0.06), (0.034, 0.072, 0.20), GUN, bev=0.004)
for s in (-1, 1):
    box((s * 0.0178, 0.033, 0.055), (0.002, 0.052, 0.15), BRASS, bev=0.001)   # pirinç yan kapak
CUR = "Rifle_Bolt"
box((0.0, 0.0725, 0.07), (0.022, 0.005, 0.10), STEEL)          # sürgü (üst kapak): atışta geri kayar, kovan çıkar
box((0.0, 0.076, 0.035), (0.008, 0.006, 0.012), STEEL)          # sürgü tırnağı
CUR = "Rifle_Base"
box((0.0, 0.0695, 0.075), (0.016, 0.003, 0.05), mat("Bore", (0.0, 0.0, 0.0), 0.0, 1.0), bev=0.0)  # boşaltma deliği (sürgü açılınca görünür)
box((0.0185, 0.045, 0.09), (0.003, 0.016, 0.045), GUN)         # fişek atma penceresi çerçevesi
bar((0, 0.065, -0.02), (0, 0.092, -0.04), 0.008, 0.01, STEEL)  # horoz
box((0, 0.094, -0.043), (0.012, 0.006, 0.01), STEEL)

# ------------------------------------------------------------------ namlu + şarjör borusu
cyl_z((0, 0.056, 0.45), 0.012, 0.58, GUN, verts=28)
cyl_z((0, 0.056, 0.745), 0.0135, 0.012, STEEL, verts=28)        # namlu ağzı
cyl_z((0, 0.056, 0.752), 0.006, 0.006, mat("Bore", (0.0, 0.0, 0.0), 0.0, 1.0), verts=16)
cyl_z((0, 0.030, 0.40), 0.0095, 0.48, GUN, verts=20)            # şarjör borusu
cyl_z((0, 0.030, 0.645), 0.011, 0.012, BRASS, verts=20)
for z in (0.42, 0.63):                                          # namlu bilezikleri
    box((0, 0.043, z), (0.03, 0.05, 0.014), STEEL, bev=0.004)
box((0, 0.073, 0.725), (0.003, 0.014, 0.014), STEEL)            # arpacık
box((0, 0.07, 0.25), (0.02, 0.01, 0.01), STEEL)                 # gez

# ------------------------------------------------------------------ hurdadan dürbün
CUR = "Att_Scope"
cyl_z((0, 0.108, 0.07), 0.015, 0.20, GUN, verts=24)
cyl_z((0, 0.108, 0.19), 0.015, 0.05, GUN, verts=24, r2=0.021)
cyl_z((0, 0.108, -0.045), 0.017, 0.035, GUN, verts=24)
cyl_z((0, 0.108, 0.217), 0.019, 0.004, LENS, verts=24)
cyl_z((0, 0.108, -0.063), 0.014, 0.003, LENS, verts=24)
for z in (0.02, 0.12):                                          # bağlantı ayakları (kelepçe)
    box((0, 0.088, z), (0.012, 0.026, 0.014), STEEL)
    cyl_z((0, 0.108, z), 0.0165, 0.012, RUST, verts=20)
cyl_y((0.017, 0.108, 0.08), 0.006, 0.016, STEEL)                # ayar düğmesi
cyl_y((0, 0.127, 0.08), 0.006, 0.012, STEEL)

CUR = "Rifle_Base"
# ------------------------------------------------------------------ levye + tetik
CUR = "Rifle_Lever"
pts = [(0, 0.0, 0.035), (0, -0.032, 0.035), (0, -0.052, 0.01), (0, -0.058, -0.04),
       (0, -0.052, -0.095), (0, -0.032, -0.11), (0, -0.012, -0.095), (0, -0.008, -0.05)]
for a, b in zip(pts, pts[1:]):
    bar(a, b, 0.008, 0.01, STEEL)
CUR = "Rifle_Base"
bar((0, 0.0, 0.012), (0, -0.026, 0.0), 0.005, 0.006, STEEL)     # tetik

# ------------------------------------------------------------------ kundak (ön) + bez sargı
profile("Forend", [(0.17, 0.045), (0.36, 0.044), (0.37, 0.03), (0.36, 0.017), (0.17, 0.014)], 0.019, WOOD, bev=0.008)
CUR = "Att_Brake"
for k, z in enumerate((0.205, 0.226, 0.247, 0.268, 0.289)):
    cyl_z((0, 0.0295 + (k % 2) * 0.0008, z), 0.0212 + (k % 2) * 0.0006, 0.019, TAPE, verts=24)
# namlu freni: kalın yarıklı uç
cyl_z((0, 0.056, 0.785), 0.017, 0.065, GUN, verts=24, bev=0.0)
cyl_z((0, 0.056, 0.82), 0.0175, 0.006, STEEL, verts=24)
for k in range(3):
    for s in (-1, 1):
        box((s * 0.016, 0.056, 0.765 + k * 0.018), (0.006, 0.02, 0.009), mat("Bore", (0, 0, 0), 0, 1), bev=0.0)
cyl_z((0, 0.056, 0.75), 0.013, 0.012, BRASS, verts=20)          # bağlantı bileziği
# kabza sargısı
for k in range(3):
    cyl_z((0, 0.03, -0.06 - k * 0.018), 0.031, 0.016, TAPE, verts=20)
CUR = "Rifle_Base"

# ------------------------------------------------------------------ dipçik
profile("Stock", [(-0.035, 0.062), (-0.11, 0.052), (-0.39, 0.040), (-0.41, 0.036), (-0.41, -0.092),
                  (-0.39, -0.095), (-0.24, -0.058), (-0.12, -0.022), (-0.05, -0.005), (-0.035, 0.002)],
        0.02, WOOD, bev=0.009)
box((0, -0.028, -0.415), (0.043, 0.138, 0.012), STEEL, bev=0.003)   # dipçik plakası
# deri fişeklik (sağ yan) + pirinç fişekler
CUR = "Att_Mag"
cyl_z((0, 0.030, 0.675), 0.0105, 0.05, BRASS, verts=20)        # uzatılmış şarjör borusu
cyl_z((0, 0.030, 0.703), 0.012, 0.008, STEEL, verts=20)
box((0, 0.02, 0.68), (0.026, 0.012, 0.012), STEEL)
box((0.022, -0.012, -0.235), (0.005, 0.05, 0.10), LEATH, bev=0.002)
for k in range(5):
    cyl_y((0.026, -0.006, -0.27 + k * 0.018), 0.0048, 0.05, BRASS)
    cyl_y((0.026, 0.021, -0.27 + k * 0.018), 0.003, 0.006, mat("Lead", (0.25, 0.25, 0.27), 0.6, 0.5))
CUR = "Rifle_Base"
# askı kayışı (sol yan, hafif sarkık)
sling = [(-0.022, -0.072, -0.30), (-0.024, -0.075, -0.15), (-0.025, -0.07, 0.05), (-0.025, -0.05, 0.25), (-0.024, -0.02, 0.45), (-0.022, 0.018, 0.60)]
for a, b in zip(sling, sling[1:]):
    bar(a, b, 0.004, 0.022, LEATH)
for z in (-0.30, 0.60):
    box((-0.02, -0.065 if z < 0 else 0.022, z), (0.006, 0.014, 0.01), STEEL)

# ------------------------------------------------------------------ birleştir, dışa aktar
OBJS = {}
for gname, parts in GROUPS.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        for mod in list(o.modifiers):
            bpy.ops.object.modifier_apply(modifier=mod.name)
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    g = bpy.context.active_object
    g.name = g.data.name = gname
    bpy.context.scene.cursor.location = B(*PIVOTS[gname]) if gname in PIVOTS else (0, 0, 0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')  # kabza = (0,0,0); hareketli parçalar kendi ekseninde
    bpy.context.scene.cursor.location = (0, 0, 0)
    OBJS[gname] = g
rifle = OBJS["Rifle_Base"]

bpy.ops.object.select_all(action='DESELECT')
for g in OBJS.values(): g.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Rifle.fbx"), use_selection=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         mesh_smooth_type='FACE', add_leaf_bones=False)

# ------------------------------------------------------------------ önizleme
scn = bpy.context.scene
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
def shot(fname, cam_u, look_u, lens=50):
    cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd)
    scn.collection.objects.link(cam)
    cam.location = B(*cam_u)
    cam.rotation_mode = 'QUATERNION'
    cam.rotation_quaternion = (B(*look_u) - cam.location).to_track_quat('-Z', 'Y')
    cd.lens = lens
    scn.camera = cam
    scn.render.filepath = os.path.join(PREV, fname)
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)
for pos, e in (((1.5, 2.0, 1.0), 4.0), ((-1.5, 1.0, -1.0), 2.0)):
    ld = bpy.data.lights.new("L", 'SUN'); ld.energy = e
    lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
    lo.rotation_mode = 'QUATERNION'; lo.rotation_quaternion = (B(0, 0, 0) - B(*pos)).to_track_quat('-Z', 'Y')
scn.world = scn.world or bpy.data.worlds.new("W")
scn.world.use_nodes = True
bg = scn.world.node_tree.nodes.get("Background")
if bg: bg.inputs[0].default_value = (0.3, 0.32, 0.35, 1); bg.inputs[1].default_value = 0.7
scn.render.resolution_x, scn.render.resolution_y = 1280, 720
def show_all(on):
    for k, g in OBJS.items():
        if k != "Rifle_Base": g.hide_render = not on
show_all(False)
shot("rifle_base.png", (0.75, 0.35, 0.85), (0, 0.03, 0.15), 50)
show_all(True)
shot("rifle_full.png", (0.75, 0.35, 0.85), (0, 0.03, 0.15), 50)
shot("rifle_side.png", (1.3, 0.05, 0.2), (0, 0.02, 0.2), 45)
print("BRAKEMAN rifle OK", {k: len(g.data.polygons) for k, g in OBJS.items()})
