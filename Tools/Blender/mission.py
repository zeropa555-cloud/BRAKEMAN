# BRAKEMAN: gizli görev modelleri
#  Mission_Vial     panzehir parçası (teneke kutu + yeşil parlayan şişe)
#  Mission_Package  kaçak paket (kahverengi kâğıt, sicim, mühür)
#  Mission_Hatch    gizli bölme kapağı (zemindeki gevşek tahta)
#  VipBuffet        VIP büfesi (tezgah: semaver, ince belli bardaklar, ekmek; altta battaniye rafı)
#  Mission_Food / Mission_Tea / Mission_Blanket   elde taşınanlar
#  Mission_VipMark  VIP yolcunun başındaki altın işaret
# Unity ekseni: y yukarı, z ileri. Kök = tabanın ortası (zemine konur). Büfenin ön yüzü +x'e (koridora) bakar.
import bpy, os, math
from mathutils import Vector

OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Mission"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\mission_preview"
os.makedirs(OUT, exist_ok=True); os.makedirs(PREV, exist_ok=True)
def B(x, y, z): return Vector((-x, -z, y))
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
bpy.context.scene.cursor.location = (0, 0, 0)

def mat(name, rgb, metal, rough, emit=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    if emit > 0:
        b.inputs["Emission Color"].default_value = (*rgb, 1); b.inputs["Emission Strength"].default_value = emit
    return m

TIN = mat("MTin", (0.32, 0.33, 0.3), 0.85, 0.45)
CROSS = mat("MCross", (0.6, 0.06, 0.05), 0.1, 0.5)
GLASS = mat("MGlass", (0.6, 0.75, 0.72), 0.0, 0.08)
VGLOW = mat("MVialGlow", (0.35, 0.95, 0.25), 0.0, 0.3, 3.0)
PAPER = mat("MPaper", (0.45, 0.32, 0.18), 0.0, 0.85)
TWINE = mat("MTwine", (0.7, 0.6, 0.42), 0.0, 0.9)
WAX = mat("MWax", (0.5, 0.05, 0.05), 0.0, 0.35)
WOOD = mat("MWood", (0.28, 0.17, 0.09), 0.0, 0.6)
WOODL = mat("MWoodLight", (0.42, 0.28, 0.15), 0.0, 0.65)
IRON = mat("MIron", (0.12, 0.12, 0.13), 0.8, 0.5)
BRASS = mat("MBrass", (0.75, 0.55, 0.22), 0.95, 0.3)
TEA = mat("MTea", (0.55, 0.12, 0.03), 0.0, 0.15)
BREAD = mat("MBread", (0.72, 0.48, 0.22), 0.0, 0.8)
CHEESE = mat("MCheese", (0.92, 0.9, 0.8), 0.0, 0.7)
PLATE = mat("MPlate", (0.9, 0.88, 0.84), 0.0, 0.3)
BLANKET = mat("MBlanket", (0.45, 0.07, 0.07), 0.0, 0.95)
STRIPE = mat("MBlanketStripe", (0.85, 0.7, 0.35), 0.0, 0.9)
GOLD = mat("MMarkGlow", (1.0, 0.75, 0.25), 0.6, 0.25, 2.5)

P = []
def keep(o, m, smooth=False):
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = smooth
    P.append(o); return o

def box(c, s, m, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1]); bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        mod = o.modifiers.new("bv", 'BEVEL'); mod.width = bevel; mod.segments = 2
        bpy.ops.object.modifier_apply(modifier="bv")
    return keep(o, m)

def cylv(x, y0, y1, z, r, m, r2=None, v=20, smooth=True):
    """Dikey (Unity y) silindir / koni."""
    loc = B(x, (y0 + y1) / 2, z)
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=y1 - y0, location=loc)
    else: bpy.ops.mesh.primitive_cone_add(vertices=v, radius1=r, radius2=r2, depth=y1 - y0, location=loc)
    return keep(bpy.context.active_object, m, smooth)

def cyl(a, b, r, m, v=16, smooth=True):
    """İki nokta arası silindir (Unity koordinatı)."""
    A, Bv = B(*a), B(*b); d = Bv - A
    bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=d.length, location=(A + Bv) / 2)
    o = bpy.context.active_object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True); return keep(o, m, smooth)

def sphere(c, r, m, sc=(1, 1, 1), seg=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=seg // 2, radius=r, location=B(*c))
    o = bpy.context.active_object; o.scale = (sc[0], sc[2], sc[1]); bpy.ops.object.transform_apply(scale=True)
    return keep(o, m, True)

def torus(c, R, r, m, axis='y'):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=20, minor_segments=8, location=B(*c))
    o = bpy.context.active_object
    if axis == 'x': o.rotation_euler = (0, math.pi / 2, 0)
    elif axis == 'z': o.rotation_euler = (math.pi / 2, 0, 0)
    bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m, True)

done = []
def finish(name, slot):
    global P
    bpy.ops.object.select_all(action='DESELECT')
    for o in P: o.select_set(True)
    bpy.context.view_layer.objects.active = P[0]; bpy.ops.object.join()
    ob = bpy.context.active_object; ob.name = ob.data.name = name
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                             bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)
    ob.location = B(slot[0], 0, slot[1]); P = []; done.append((name, len(ob.data.polygons))); return ob

# ---------------- panzehir: teneke ilk yardım kutusu + şişe ----------------
box((0, 0.03, 0), (0.2, 0.06, 0.13), TIN, 0.006)
box((0, 0.062, 0), (0.205, 0.006, 0.135), TIN, 0.002)             # kapak
box((0, 0.066, 0), (0.05, 0.002, 0.016), CROSS)                    # kırmızı haç
box((0, 0.066, 0), (0.016, 0.002, 0.05), CROSS)
box((0.103, 0.035, 0), (0.008, 0.02, 0.03), IRON)                  # mandal
cyl((-0.06, 0.082, -0.01), (0.04, 0.082, 0.03), 0.014, GLASS)     # şişe (yatık)
cyl((-0.055, 0.082, -0.008), (0.035, 0.082, 0.028), 0.0115, VGLOW)  # içindeki ilaç
cyl((0.04, 0.082, 0.03), (0.06, 0.082, 0.038), 0.006, GLASS)      # boyun
cyl((0.058, 0.082, 0.037), (0.07, 0.082, 0.042), 0.0068, WAX)     # mantar
finish("Mission_Vial", (-0.6, 0))

# ---------------- kaçak paket ----------------
box((0, 0.09, 0), (0.34, 0.18, 0.24), PAPER, 0.012)
box((0, 0.09, 0), (0.345, 0.185, 0.02), TWINE)                     # sicim çaprazı
box((0, 0.09, 0), (0.02, 0.185, 0.245), TWINE)
box((0, 0.181, 0), (0.06, 0.006, 0.06), TWINE)                     # düğüm
cylv(0.07, 0.18, 0.186, 0.06, 0.022, WAX)                          # mühür
box((-0.09, 0.181, -0.07), (0.1, 0.002, 0.06), mat("MLabel", (0.82, 0.78, 0.65), 0, 0.8))  # etiket
finish("Mission_Package", (-0.2, 0))

# ---------------- gizli bölme kapağı (zemin) ----------------
for i in range(4):
    box((0, 0.012, -0.255 + i * 0.17), (0.68, 0.024, 0.16), WOODL if i % 2 else WOOD, 0.004)
box((0.27, 0.026, 0), (0.05, 0.006, 0.62), IRON)                   # menteşe şeridi
box((-0.27, 0.026, 0), (0.05, 0.006, 0.62), IRON)
torus((0, 0.03, 0.2), 0.035, 0.006, IRON)                           # halka
for x in (-0.3, 0.3):
    for z in (-0.3, 0.3): cylv(x, 0.024, 0.03, z, 0.007, IRON, v=8)  # çiviler
finish("Mission_Hatch", (0.3, 0))

# ---------------- VIP büfesi (ön yüz +x) ----------------
W, H, D = 0.62, 0.95, 0.7      # x derinlik, y yükseklik, z genişlik
box((0, 0.04, 0), (W, 0.08, D), WOOD)                               # süpürgelik
box((-W / 2 + 0.02, H / 2, 0), (0.04, H, D), WOOD)                  # arka
box((0, H / 2, -D / 2 + 0.02), (W, H, 0.04), WOOD)                  # yanlar
box((0, H / 2, D / 2 - 0.02), (W, H, 0.04), WOOD)
box((0, 0.42, 0), (W - 0.04, 0.03, D - 0.06), WOODL)                # orta raf
box((0, H - 0.02, 0), (W + 0.06, 0.04, D + 0.06), WOODL, 0.006)     # tezgah
box((W / 2 + 0.03, H - 0.045, 0), (0.012, 0.012, D + 0.06), BRASS)  # pirinç kenar
box((W / 2 - 0.02, 0.75, 0), (0.025, 0.06, D - 0.08), WOOD)        # ön perde tahtası
# alt raf: katlı battaniyeler
box((0.02, 0.15, 0.13), (0.4, 0.1, 0.26), BLANKET, 0.02)
box((0.02, 0.25, 0.13), (0.38, 0.09, 0.25), BLANKET, 0.02)
box((0.222, 0.15, 0.13), (0.008, 0.022, 0.27), STRIPE)
box((0.212, 0.25, 0.13), (0.008, 0.02, 0.26), STRIPE)
# orta raf: tabaklar
for i in range(3): cylv(0.05, 0.44 + i * 0.012, 0.45 + i * 0.012, -0.15, 0.09, PLATE, v=24)
# üstte semaver
top = H
cylv(-0.12, top, top + 0.03, -0.17, 0.08, BRASS, r2=0.06, v=24)
cylv(-0.12, top + 0.03, top + 0.07, -0.17, 0.035, BRASS, v=16)
cylv(-0.12, top + 0.07, top + 0.25, -0.17, 0.085, BRASS, v=24)
sphere((-0.12, top + 0.25, -0.17), 0.085, BRASS, (1, 0.45, 1), 24)
cylv(-0.12, top + 0.28, top + 0.31, -0.17, 0.03, BRASS, v=16)
cylv(-0.12, top + 0.31, top + 0.38, -0.17, 0.05, mat("MPorcelain", (0.88, 0.86, 0.8), 0, 0.3), r2=0.035, v=20)  # demlik
sphere((-0.12, top + 0.39, -0.17), 0.018, BRASS)
cyl((-0.04, top + 0.12, -0.17), (0.0, top + 0.11, -0.17), 0.008, BRASS)  # musluk
for s in (-1, 1): torus((-0.12, top + 0.2, -0.17 + s * 0.095), 0.025, 0.005, IRON, 'z')
# tepsi + ince belli çay bardakları
cylv(0.1, top, top + 0.012, 0.08, 0.13, BRASS, v=28)
for i, (x, z) in enumerate([(0.06, 0.04), (0.14, 0.04), (0.06, 0.13), (0.14, 0.13)]):
    cylv(x, top + 0.012, top + 0.017, z, 0.03, PLATE, v=16)               # tabak
    cylv(x, top + 0.017, top + 0.05, z, 0.02, GLASS, r2=0.015, v=12)      # bel
    cylv(x, top + 0.05, top + 0.09, z, 0.015, GLASS, r2=0.023, v=12)
    cylv(x, top + 0.02, top + 0.075, z, 0.016, TEA, r2=0.017, v=12)       # çay
# ekmek
sphere((0.12, top + 0.03, -0.02 - 0.16), 0.06, BREAD, (1.4, 0.55, 0.8))
finish("VipBuffet", (1.2, 0))

# ---------------- elde: yemek tabağı ----------------
cylv(0, 0, 0.012, 0, 0.11, PLATE, r2=0.12, v=28)
sphere((-0.02, 0.035, 0.0), 0.05, BREAD, (1.5, 0.55, 0.85))
box((0.05, 0.03, 0.04), (0.06, 0.035, 0.045), CHEESE, 0.004)
sphere((0.05, 0.025, -0.05), 0.02, mat("MOlive", (0.08, 0.06, 0.05), 0, 0.3))
sphere((0.07, 0.025, -0.03), 0.02, mat("MOlive", (0.08, 0.06, 0.05), 0, 0.3))
finish("Mission_Food", (-0.6, 0.6))

# ---------------- elde: ince belli çay bardağı ----------------
cylv(0, 0, 0.008, 0, 0.055, PLATE, v=24)
cylv(0, 0.008, 0.05, 0, 0.026, GLASS, r2=0.02, v=16)
cylv(0, 0.05, 0.1, 0, 0.02, GLASS, r2=0.03, v=16)
cylv(0, 0.012, 0.085, 0, 0.021, TEA, r2=0.023, v=16)
box((0.04, 0.012, 0.01), (0.06, 0.004, 0.012), mat("MSpoon", (0.75, 0.75, 0.75), 1.0, 0.25))
finish("Mission_Tea", (-0.2, 0.6))

# ---------------- elde: katlı battaniye ----------------
box((0, 0.05, 0), (0.32, 0.1, 0.24), BLANKET, 0.025)
box((0.162, 0.05, 0), (0.008, 0.022, 0.245), STRIPE)
box((0, 0.05, 0.122), (0.325, 0.022, 0.008), STRIPE)
finish("Mission_Blanket", (0.3, 0.6))

# ---------------- VIP işareti: altın elmas ----------------
bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.055, radius2=0, depth=0.07, location=B(0, 0.035, 0)); keep(bpy.context.active_object, GOLD)
bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.055, radius2=0, depth=0.05, location=B(0, -0.025, 0))
o = bpy.context.active_object; o.rotation_euler = (math.pi, 0, 0); bpy.ops.object.transform_apply(rotation=True); keep(o, GOLD)
finish("Mission_VipMark", (0.8, 0.6))

# ---------------- önizleme ----------------
scn = bpy.context.scene
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
ld = bpy.data.lights.new("L", 'SUN'); ld.energy = 4; lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
lo.rotation_euler = (0.8, 0.2, 0.5)
cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
look = B(0.3, 0.35, 0.3)
cam.location = B(2.4, 1.6, 1.6); cam.rotation_mode = 'QUATERNION'
cam.rotation_quaternion = (look - cam.location).to_track_quat('-Z', 'Y'); cd.lens = 38; scn.camera = cam
scn.render.resolution_x, scn.render.resolution_y = 1280, 720
scn.render.filepath = os.path.join(PREV, "mission_all.png"); bpy.ops.render.render(write_still=True)
print("BRAKEMAN mission OK", done)
