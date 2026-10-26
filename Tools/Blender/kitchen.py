# BRAKEMAN: yemekli vagon + aşçı + tüccar modelleri
#  Mutfak (ön yüz +x = koridora bakar; sağ duvara konunca Unity'de 180° döner):
#    Kitchen_Stove    döküm ocak: iki göz (tava + ızgara), fırın kapağı, duvara çıkan baca
#    Kitchen_Counter  hazırlık tezgahı: kesme tahtası, bıçak, domates, soğan, ekmek
#    Kitchen_Samovar  dolap üstünde büyük semaver + ince belli bardaklar
#    Kitchen_Pantry   erzak dolabı: kavanozlar, çuvallar, yumurta kasası, somunlar, asılı sucuk
#    Kitchen_Pass     servis tezgahı: 6 tabak yeri, pirinç zil
#    Dining_Table     küçük masa + iki tabure
#  Yemekler (taban ortası kök): Dish_Cay, Dish_Sandvic, Dish_Menemen, Dish_Kofte
#  Shop_Stall: istasyon tüccar tezgahı (tente, sandıklar, fener, tabela) — ön yüz +x
#  Silahlar (tutma yeri kök, baş +z): Melee_Pan (Aşçı'nın tavası), Melee_Axe (yangın baltası)
#  Coin: madeni para (arayüz / tezgah süsü)
import bpy, os, math, random
from mathutils import Vector

OUT_K = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Kitchen"
OUT_W = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Weapons"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\kitchen_preview"
for d in (OUT_K, OUT_W, PREV): os.makedirs(d, exist_ok=True)
random.seed(11)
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

IRON = mat("KIron", (0.24, 0.23, 0.22), 0.35, 0.6)
STEEL = mat("KSteel", (0.4, 0.4, 0.42), 0.9, 0.3)
BRASS = mat("KBrass", (0.7, 0.5, 0.18), 0.95, 0.3)
COPPER = mat("KCopper", (0.6, 0.3, 0.14), 0.95, 0.35)
WOOD = mat("KWood", (0.56, 0.37, 0.2), 0.0, 0.6)          # bal rengi meşe (eski koyu kahve gölge gibi duruyordu)
WOODL = mat("KWoodLight", (0.74, 0.57, 0.36), 0.0, 0.65)
WOODD = mat("KWoodDark", (0.4, 0.25, 0.13), 0.0, 0.6)
TILE = mat("KTile", (0.75, 0.72, 0.62), 0.0, 0.35)
PLATE = mat("KPlate", (0.9, 0.88, 0.83), 0.0, 0.3)
GLASS = mat("KGlass", (0.6, 0.75, 0.72), 0.0, 0.08)
TEA = mat("KTea", (0.55, 0.12, 0.03), 0.0, 0.15)
BREAD = mat("KBread", (0.72, 0.46, 0.2), 0.0, 0.8)
CHEESE = mat("KCheese", (0.93, 0.9, 0.78), 0.0, 0.6)
EGG = mat("KEgg", (0.95, 0.75, 0.15), 0.0, 0.5)
EGGW = mat("KEggWhite", (0.95, 0.93, 0.88), 0.0, 0.5)
TOMATO = mat("KTomato", (0.7, 0.08, 0.04), 0.0, 0.4)
PEPPER = mat("KPepper", (0.15, 0.45, 0.08), 0.0, 0.45)
MEAT = mat("KMeat", (0.35, 0.14, 0.07), 0.0, 0.7)
ONION = mat("KOnion", (0.75, 0.6, 0.45), 0.0, 0.5)
SACK = mat("KSack", (0.55, 0.45, 0.3), 0.0, 0.95)
JAR = mat("KJar", (0.55, 0.6, 0.5), 0.0, 0.15)
RED = mat("KRedPaint", (0.55, 0.07, 0.05), 0.2, 0.55)
CANVAS = mat("KCanvas", (0.82, 0.76, 0.6), 0.0, 0.9)
CANVASR = mat("KCanvasRed", (0.55, 0.08, 0.06), 0.0, 0.9)
COAL = mat("KCoal", (0.04, 0.04, 0.04), 0.1, 0.8)
FIRE = mat("KFireGlow", (1.0, 0.45, 0.12), 0.0, 0.5, 6.0)
LAMP = mat("KLampGlow", (1.0, 0.72, 0.35), 0.0, 0.4, 5.0)
GOLD = mat("KGold", (0.9, 0.66, 0.2), 1.0, 0.25)

P = []
def keep(o, m, smooth=False):
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = smooth
    P.append(o); return o

def box(c, s, m, bevel=0.0, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1]); bpy.ops.object.transform_apply(scale=True)
    if rot != (0, 0, 0):
        # Unity eksenleri: rx (sağ), ry (yukarı), rz (ileri) derece
        o.rotation_euler = (math.radians(-rot[0]), math.radians(-rot[2]), math.radians(rot[1]))
        bpy.ops.object.transform_apply(rotation=True)
    if bevel > 0:
        mod = o.modifiers.new("bv", 'BEVEL'); mod.width = bevel; mod.segments = 2
        bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="bv")
    return keep(o, m)

def cylv(x, y0, y1, z, r, m, r2=None, v=20, smooth=True):
    loc = B(x, (y0 + y1) / 2, z)
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=max(0.0005, y1 - y0), location=loc)
    else: bpy.ops.mesh.primitive_cone_add(vertices=v, radius1=r, radius2=r2, depth=max(0.0005, y1 - y0), location=loc)
    return keep(bpy.context.active_object, m, smooth)

def cyl(a, b, r, m, v=16, smooth=True, r2=None):
    A, Bv = B(*a), B(*b); d = Bv - A
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=d.length, location=(A + Bv) / 2)
    else: bpy.ops.mesh.primitive_cone_add(vertices=v, radius1=r, radius2=r2, depth=d.length, location=(A + Bv) / 2)
    o = bpy.context.active_object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True); return keep(o, m, smooth)

def sphere(c, r, m, sc=(1, 1, 1), seg=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=max(4, seg // 2), radius=r, location=B(*c))
    o = bpy.context.active_object; o.scale = (sc[0], sc[2], sc[1]); bpy.ops.object.transform_apply(scale=True)
    return keep(o, m, True)

def torus(c, R, r, m, axis='y'):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=24, minor_segments=8, location=B(*c))
    o = bpy.context.active_object
    if axis == 'x': o.rotation_euler = (0, math.pi / 2, 0)
    elif axis == 'z': o.rotation_euler = (math.pi / 2, 0, 0)
    bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m, True)

done = []
def finish(name, slot, out=OUT_K):
    global P
    bpy.ops.object.select_all(action='DESELECT')
    for o in P: o.select_set(True)
    bpy.context.view_layer.objects.active = P[0]; bpy.ops.object.join()
    ob = bpy.context.active_object; ob.name = ob.data.name = name
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + ".fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                             bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)
    ob.location = B(slot[0], 0, slot[1]); P = []; done.append((name, len(ob.data.polygons))); return ob

# ===================================================================== MUTFAK
# --- ocak: x derinlik 0.65 (arka -x duvarda), z uzunluk 1.1, yükseklik 0.85 ---
W, L, H = 0.65, 1.1, 0.85
box((0, 0.06, 0), (W - 0.04, 0.12, L - 0.04), IRON)                       # ayaklık
box((0, 0.45, 0), (W, 0.68, L), IRON, 0.01)                                # gövde
box((0, H - 0.04, 0), (W + 0.04, 0.08, L + 0.04), IRON, 0.01)               # üst plaka
box((W / 2 + 0.005, 0.42, 0.2), (0.02, 0.36, 0.42), WOODD)                 # fırın kapağı (koyu)
box((W / 2 + 0.02, 0.42, 0.2), (0.012, 0.04, 0.3), BRASS)                   # kapak kolu
box((W / 2 + 0.005, 0.42, -0.3), (0.02, 0.22, 0.28), IRON)                  # ateş kapağı
box((W / 2 + 0.019, 0.42, -0.3), (0.012, 0.1, 0.2), FIRE)                  # aralıktan görünen ateş (kapaktan önde, yüzeyler çakışmasın)
box((W / 2 + 0.03, 0.62, 0), (0.025, 0.025, L - 0.1), BRASS)                # havlu çubuğu
for z in (-0.28, 0.25):
    torus((0.03, H + 0.005, z), 0.15, 0.015, STEEL)                         # ocak gözleri
# gözde tava (menemen) + ızgara
cylv(0.03, H + 0.01, H + 0.05, -0.28, 0.14, IRON, v=24)
cylv(0.03, H + 0.045, H + 0.062, -0.28, 0.125, EGG, v=24)
for i in range(3): sphere((0.03 + random.uniform(-0.06, 0.06), H + 0.06, -0.28 + random.uniform(-0.06, 0.06)), 0.02, TOMATO, (1, 0.5, 1))
cyl((0.03, H + 0.03, -0.42), (0.03, H + 0.06, -0.62), 0.012, WOODD)
box((0.03, H + 0.02, 0.25), (0.3, 0.02, 0.32), IRON)                        # ızgara
for k in range(5): box((0.03, H + 0.037, 0.13 + k * 0.06), (0.3, 0.012, 0.012), STEEL)
for k in range(2): sphere((0.0 + k * 0.08, H + 0.055, 0.25), 0.04, MEAT, (1.3, 0.5, 0.9))
# baca: arka köşeden tavana
cylv(-0.2, H, 2.4, 0.42, 0.065, IRON, v=16)
cylv(-0.2, 1.4, 1.46, 0.42, 0.08, BRASS, v=16)
finish("Kitchen_Stove", (0, -3))

# --- hazırlık tezgahı: 0.6 x 0.9 x 1.2 ---
W, L, H = 0.6, 1.2, 0.9
box((0, H / 2 - 0.02, 0), (W, H - 0.04, L), WOOD, 0.008)
box((0, H - 0.02, 0), (W + 0.04, 0.04, L + 0.04), TILE, 0.005)              # fayans üst
for z in (-0.3, 0.3):
    box((W / 2 + 0.005, 0.45, z), (0.012, 0.6, 0.5), WOODD)                 # dolap kapakları
    sphere((W / 2 + 0.02, 0.55, z + (0.18 if z < 0 else -0.18)), 0.018, BRASS)
box((0.05, H + 0.02, -0.1), (0.36, 0.03, 0.5), WOODL, 0.006)                 # kesme tahtası
box((0.12, H + 0.04, 0.12), (0.03, 0.006, 0.2), STEEL)                       # bıçak
box((0.12, H + 0.045, 0.27), (0.03, 0.02, 0.1), WOODD)
sphere((-0.05, H + 0.07, -0.2), 0.04, TOMATO)
sphere((0.05, H + 0.06, -0.02), 0.035, ONION)
box((0.0, H + 0.05, 0.42), (0.14, 0.08, 0.3), BREAD, 0.03)                   # somun
for k in range(3): box((-0.18, H + 0.08 + k * 0.0, -0.45 + k * 0.08), (0.04, 0.14, 0.04), JAR, 0.01)
finish("Kitchen_Counter", (1, -3))

# --- semaver dolabı ---
W, L, H0 = 0.5, 0.75, 0.8
box((0, (H0 - 0.03) / 2, 0), (W, H0 - 0.03, L), WOOD, 0.008)
box((0, H0 - 0.015, 0), (W + 0.04, 0.03, L + 0.04), WOODL, 0.005)
H = H0 + 0.002                                                               # her şey tahtanın ÜSTÜNDE başlar
box((W / 2 + 0.005, 0.4, 0), (0.012, 0.6, 0.6), WOODD)
cylv(-0.05, H, H + 0.04, -0.12, 0.13, BRASS, r2=0.09, v=24)
cylv(-0.05, H + 0.04, H + 0.1, -0.12, 0.05, BRASS, v=16)
cylv(-0.05, H + 0.1, H + 0.42, -0.12, 0.14, BRASS, v=24)
sphere((-0.05, H + 0.42, -0.12), 0.14, BRASS, (1, 0.45, 1), 24)
cylv(-0.05, H + 0.47, H + 0.52, -0.12, 0.05, BRASS, v=16)
cylv(-0.05, H + 0.52, H + 0.64, -0.12, 0.08, PLATE, r2=0.055, v=20)        # demlik
sphere((-0.05, H + 0.66, -0.12), 0.025, BRASS)
cyl((0.08, H + 0.2, -0.12), (0.14, H + 0.18, -0.12), 0.012, BRASS)          # musluk
for s in (-1, 1): torus((-0.05, H + 0.33, -0.12 + s * 0.15), 0.035, 0.007, IRON, 'x')
cylv(0.08, H, H + 0.012, 0.2, 0.15, BRASS, v=28)                              # tepsi
for (x, z) in [(0.03, 0.14), (0.13, 0.14), (0.03, 0.26), (0.13, 0.26)]:
    cylv(x, H + 0.012, H + 0.019, z, 0.03, PLATE, v=16)
    cylv(x, H + 0.019, H + 0.05, z, 0.02, GLASS, r2=0.015, v=12)
    cylv(x, H + 0.05, H + 0.09, z, 0.015, GLASS, r2=0.023, v=12)
    cylv(x, H + 0.023, H + 0.072, z, 0.0165, TEA, r2=0.019, v=12)      # çay camın içinde (yüzeyler çakışmaz)
finish("Kitchen_Samovar", (2, -3))

# --- erzak dolabı: 0.45 derin, 0.9 geniş, 1.9 yüksek, açık raflar ---
W, L, H = 0.45, 0.9, 1.9
box((-W / 2 + 0.02, H / 2, 0), (0.04, H, L), WOOD)
for s in (-1, 1): box((0.02, H / 2, s * (L / 2 - 0.02)), (W - 0.04, H, 0.04), WOOD)   # yanlar arka panele gömülmesin
for y in (0.04, 0.5, 0.95, 1.4, H - 0.02): box((0.0225, y, 0), (W - 0.045, 0.035, L - 0.085), WOODL)
# alt raf: çuvallar
for z in (-0.22, 0.2):
    sphere((0.0, 0.25, z), 0.2, SACK, (1, 1.1, 0.9))
# 2. raf: yumurta kasası + somunlar
box((0.02, 0.56, -0.2), (0.3, 0.08, 0.3), WOODL, 0.005)
for i in range(3):
    for j in range(3): sphere((-0.08 + i * 0.08, 0.62, -0.28 + j * 0.08), 0.025, EGGW, (1, 1.3, 1))
for k in range(2): box((0.03, 0.57, 0.15 + k * 0.14), (0.16, 0.09, 0.12), BREAD, 0.03)
# 3. raf: kavanozlar (renkli)
cols = [TOMATO, PEPPER, CHEESE, ONION, JAR]
for k in range(5):
    z = -0.34 + k * 0.17
    cylv(0.02, 0.97, 1.17, z, 0.055, JAR, v=14)
    cylv(0.02, 0.99, 1.12, z, 0.048, cols[k], v=14)
    cylv(0.02, 1.17, 1.2, z, 0.058, BRASS, v=14)
# 4. raf: çay paketleri + peynir tekeri
for k in range(3): box((0.03, 1.48, -0.3 + k * 0.12), (0.12, 0.14, 0.09), RED, 0.005)
cylv(0.03, 1.42, 1.52, 0.22, 0.12, CHEESE, v=24)
# üstten asılı sucuk / et
for k in range(3):
    cyl((0.1, H - 0.05, -0.25 + k * 0.25), (0.1, H - 0.4, -0.25 + k * 0.25 + 0.03), 0.03, MEAT, v=10)
finish("Kitchen_Pantry", (3, -3))

# --- servis tezgahı: 0.6 x 1.0 x 1.3, 6 tabak yeri (tepsiler) ---
W, L, H = 0.6, 1.3, 1.0
box((0, (H - 0.04) / 2, 0), (W, H - 0.04, L), WOODD, 0.008)
box((0, H - 0.02, 0), (W + 0.06, 0.04, L + 0.06), WOODL, 0.006)
box((W / 2 + 0.035, H - 0.05, 0), (0.015, 0.015, L + 0.06), BRASS)
for i in range(2):
    for j in range(3):
        cylv(-0.13 + i * 0.26, H + 0.001, H + 0.008, -0.42 + j * 0.42, 0.11, STEEL, v=24)   # tabak altlığı
cylv(0.22, H, H + 0.015, 0.58, 0.04, WOODD, v=16)                                    # zil
sphere((0.22, H + 0.04, 0.58), 0.04, BRASS, (1, 0.8, 1))
cylv(0.22, H + 0.07, H + 0.09, 0.58, 0.008, BRASS, v=8)
finish("Kitchen_Pass", (4, -3))

# --- küçük masa + iki tabure ---
box((0, 0.72, 0), (0.55, 0.04, 0.7), WOODL, 0.008)
cylv(0, 0, 0.7, 0, 0.04, IRON, v=12)
cylv(0, 0, 0.03, 0, 0.22, IRON, v=20)
for s in (-1, 1):
    cylv(0, 0, 0.45, s * 0.55, 0.035, IRON, v=10)
    cylv(0, 0.45, 0.49, s * 0.55, 0.17, RED, v=20)
box((0.05, 0.75, 0.1), (0.3, 0.01, 0.2), CANVAS)                                       # örtü
cylv(-0.1, 0.74, 0.86, -0.12, 0.03, GLASS, r2=0.02, v=12)                              # vazo
sphere((-0.1, 0.9, -0.12), 0.035, TOMATO, (1, 0.7, 1))
finish("Dining_Table", (5, -3))

# ===================================================================== YEMEKLER
def plate(r=0.11):
    cylv(0, 0, 0.012, 0, r, PLATE, r2=r + 0.012, v=28)

# çay: ince belli bardak + tabak + şeker
cylv(0, 0, 0.008, 0, 0.055, PLATE, v=24)
cylv(0, 0.008, 0.05, 0, 0.026, GLASS, r2=0.02, v=16)
cylv(0, 0.05, 0.1, 0, 0.02, GLASS, r2=0.03, v=16)
cylv(0, 0.012, 0.085, 0, 0.021, TEA, r2=0.023, v=16)
box((0.04, 0.014, 0.0), (0.014, 0.012, 0.014), CHEESE)
box((0.035, 0.014, 0.025), (0.014, 0.012, 0.014), CHEESE)
finish("Dish_Cay", (0, 0))

# sandviç: tabakta yarım ekmek arası peynir-domates
plate()
box((0, 0.03, 0), (0.16, 0.035, 0.08), BREAD, 0.015)
box((0, 0.052, 0), (0.15, 0.01, 0.075), CHEESE)
for k in range(3): cylv(-0.05 + k * 0.05, 0.057, 0.064, 0, 0.022, TOMATO, v=12)
box((0, 0.075, 0), (0.16, 0.03, 0.08), BREAD, 0.015)
sphere((0.08, 0.025, 0.06), 0.02, PEPPER, (1.6, 0.6, 0.6))
finish("Dish_Sandvic", (0.4, 0))

# menemen: küçük sahan (tava) içinde yumurta-domates-biber
cylv(0, 0, 0.04, 0, 0.1, IRON, r2=0.11, v=24)
cylv(0, 0.03, 0.042, 0, 0.095, TOMATO, v=24)
for (x, z) in [(-0.03, 0.02), (0.035, -0.03)]:
    cylv(x, 0.04, 0.046, z, 0.035, EGGW, v=16)
    sphere((x, 0.048, z), 0.016, EGG, (1, 0.5, 1))
for k in range(4): box((random.uniform(-0.06, 0.06), 0.045, random.uniform(-0.06, 0.06)), (0.03, 0.006, 0.012), PEPPER)
for s in (-1, 1): box((s * 0.12, 0.03, 0), (0.035, 0.012, 0.02), IRON)
finish("Dish_Menemen", (0.8, 0))

# köfte: tabakta köfteler + domates + ekmek
plate(0.12)
for k in range(4): sphere((-0.05 + k * 0.035, 0.025, -0.02 + (k % 2) * 0.03), 0.025, MEAT, (1.3, 0.6, 1))
sphere((0.06, 0.025, 0.05), 0.022, TOMATO, (1, 0.7, 1))
cyl((0.06, 0.025, -0.06), (0.09, 0.025, -0.01), 0.012, PEPPER, v=8)
box((-0.04, 0.025, 0.07), (0.08, 0.03, 0.05), BREAD, 0.01)
finish("Dish_Kofte", (1.2, 0))

# ===================================================================== TÜCCAR TEZGAHI (ön +x)
W, L = 1.1, 2.4
box((0, 0.5, 0), (W, 1.0, L), WOOD, 0.01)                                   # tezgah gövdesi
box((0.02, 1.02, 0), (W + 0.1, 0.05, L + 0.1), WOODL, 0.008)                # üst tahta
for z in (-0.8, 0, 0.8): box((W / 2 + 0.01, 0.5, z), (0.02, 0.85, 0.7), WOODD)
for s in (-1, 1):
    for x in (-W / 2 + 0.05, W / 2 - 0.05):
        cylv(x, 0, 2.35, s * (L / 2 - 0.05), 0.04, WOODD, v=10)               # direkler
# çizgili tente (kırmızı-krem), öne doğru eğik
for k in range(8):
    z = -L / 2 + 0.15 + k * 0.3
    box((0.15, 2.38, z), (W + 0.6, 0.03, 0.3), CANVASR if k % 2 == 0 else CANVAS, rot=(0, 0, 0))
for k in range(8):
    z = -L / 2 + 0.15 + k * 0.3
    box((W / 2 + 0.47, 2.25, z), (0.03, 0.25, 0.3), CANVASR if k % 2 == 0 else CANVAS)  # saçak
# tabela: üstte, ortası madeni para
box((W / 2 + 0.05, 2.0, 0), (0.04, 0.35, 1.0), WOODL, 0.01)
cyl((W / 2 + 0.07, 2.0, 0), (W / 2 + 0.1, 2.0, 0), 0.12, GOLD, v=24)
# üstte mallar: kömür kovası, mermi kutusu, erzak çuvalı, kavanozlar
cylv(0.0, 1.045, 1.3, -0.85, 0.15, IRON, r2=0.17, v=16)
for k in range(6): sphere((random.uniform(-0.08, 0.08), 1.3, -0.85 + random.uniform(-0.08, 0.08)), 0.05, COAL, (1, 0.8, 1), 8)
box((0.05, 1.12, -0.35), (0.35, 0.18, 0.5), mat("KOlive", (0.18, 0.21, 0.1), 0, 0.8), 0.01)
box((0.24, 1.12, -0.35), (0.01, 0.06, 0.2), BRASS)
sphere((0.0, 1.25, 0.25), 0.2, SACK, (1, 1.1, 0.8))
for k in range(3): cylv(0.1, 1.045, 1.22, 0.6 + k * 0.11 - 0.1, 0.045, JAR, v=12)
for k in range(4): cyl((0.25, 1.06, 0.95 - k * 0.012), (0.25, 1.06 + 0.015, 0.95 - k * 0.012), 0.03, GOLD, v=16)   # para yığını
# fener (direkte asılı)
cyl((W / 2 - 0.05, 2.1, -L / 2 + 0.05), (W / 2 + 0.2, 2.1, -L / 2 + 0.05), 0.012, IRON)
cylv(W / 2 + 0.2, 1.75, 2.0, -L / 2 + 0.05, 0.06, LAMP, v=12)
cylv(W / 2 + 0.2, 2.0, 2.05, -L / 2 + 0.05, 0.075, IRON, r2=0.03, v=12)
cylv(W / 2 + 0.2, 1.72, 1.75, -L / 2 + 0.05, 0.07, IRON, v=12)
# yanında sandık yığını
box((0.1, 0.25, L / 2 + 0.45), (0.6, 0.5, 0.6), WOODL, 0.01)
box((0.1, 0.7, L / 2 + 0.45), (0.5, 0.4, 0.5), WOOD, 0.01, rot=(0, 15, 0))
finish("Shop_Stall", (2, 3))

# ===================================================================== SİLAHLAR (tutma yeri kök, baş +z)
# Aşçı'nın döküm tavası
cyl((0, 0, -0.14), (0, 0, 0.12), 0.016, WOODD, v=12)                 # tahta sap
cyl((0, 0, 0.12), (0, 0, 0.2), 0.012, IRON, v=10)
cylv(0, -0.02, 0.025, 0.33, 0.13, IRON, r2=0.145, v=28)             # tava (yatay)
cylv(0, -0.005, 0.0, 0.33, 0.12, mat("KPanInside", (0.03, 0.03, 0.03), 0.6, 0.4), v=28)
torus((0, 0.0, -0.15), 0.018, 0.005, STEEL, 'x')
finish("Melee_Pan", (0.5, 1.5), OUT_W)

# yangın baltası: kırmızı baş, tahta sap
cyl((0, 0, -0.18), (0, 0, 0.42), 0.017, WOOD, v=12)
box((0, 0, -0.12), (0.04, 0.04, 0.12), mat("KGrip", (0.08, 0.07, 0.06), 0, 0.9), 0.006)
box((0.0, 0.0, 0.42), (0.03, 0.06, 0.08), RED, 0.004)
box((0.0, 0.07, 0.42), (0.026, 0.14, 0.1), RED, 0.004)               # balta ağzı (yukarı)
box((0.0, 0.15, 0.42), (0.02, 0.02, 0.15), STEEL)                     # keskin kenar
cyl((0, -0.03, 0.42), (0, -0.12, 0.42), 0.012, RED, v=8, r2=0.003)  # arka sivri
finish("Melee_Axe", (1.0, 1.5), OUT_W)

# madeni para
cyl((0, 0, -0.003), (0, 0, 0.003), 0.03, GOLD, v=24)
torus((0, 0, 0.0), 0.026, 0.003, BRASS, 'z')
finish("Coin", (1.4, 1.5))

# ===================================================================== önizleme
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
shot("kitchen.png", (3.5, 2.6, -1.2), (2.5, 0.6, -3.0), 24)
shot("dishes.png", (0.6, 0.45, 0.6), (0.6, 0.0, 0.0), 40)
shot("stall.png", (5.5, 2.2, 3.0), (2.0, 1.1, 3.0), 28)
print("BRAKEMAN kitchen OK", done)
