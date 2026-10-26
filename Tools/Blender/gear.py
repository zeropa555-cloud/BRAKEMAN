# BRAKEMAN: her role özel kıyafet / eşya ("sevimli ama karanlık" tema).
# Her rol karakterinin FBX'i Blender'a alınır, kemik ve vücut ölçüleri okunur, eşyalar o karaktere göre
# modellenir. Her eşya "G__<Kemik>__<ad>" adlı ayrı obje (kökü kemiğin başında) -> Unity'de o kemiğe takılır,
# animasyonla birlikte hareket eder (ileride eklenecek animasyonlarla da).
# Çıktı: Art/Characters/Gear/Gear_<Karakter>.fbx + .json (kemik konumları, Unity ekseninde)
import bpy, bmesh, math, os, json
from mathutils import Vector, Matrix

ROOT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Characters"
SRC = ROOT + r"\UACP"
OUT = ROOT + r"\Gear"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\gear_preview"
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREV, exist_ok=True)

ROLES = {"Worker_Male": "Makinist", "Casual_Bald": "Atesci", "Worker_Female": "Makasci", "Soldier_Male": "Nisanci", "Casual2_Male": "Asci", "OldClassy_Male": "Silahci"}
# Sadece bazılarını üretmek için: ONLY = ["Casual2_Male"] (boşsa hepsi)
ONLY = globals().get("ONLY", [])

def U(v):  # Blender dünya -> Unity ekseni (diğer scriptlerle aynı çevrim)
    return [-v.x, v.z, -v.y]

def mat(name, rgb, metal=0.0, rough=0.6, emit=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = 3.0
    return m

def mats():
    return dict(
        LEATH=mat("GearLeather", (0.12, 0.065, 0.035), 0.0, 0.65),
        LEATH2=mat("GearLeatherDark", (0.06, 0.035, 0.02), 0.0, 0.7),
        CLOTH=mat("GearCloth", (0.07, 0.07, 0.08), 0.0, 0.9),
        RED=mat("GearRed", (0.32, 0.04, 0.03), 0.0, 0.8),
        BRASS=mat("GearBrass", (0.5, 0.35, 0.12), 0.9, 0.4),
        METAL=mat("GearMetal", (0.18, 0.18, 0.19), 0.85, 0.45),
        LENS=mat("GearLens", (0.05, 0.12, 0.1), 0.3, 0.05),
        SOOT=mat("GearSoot", (0.03, 0.03, 0.03), 0.0, 0.95),
        CANVAS=mat("GearCanvas", (0.16, 0.14, 0.09), 0.0, 0.9),
        LAMP=mat("GearLamp", (1.0, 0.75, 0.35), 0.0, 0.3, emit=(1.0, 0.65, 0.25)),
        WHITE=mat("GearWhite", (0.85, 0.83, 0.78), 0.0, 0.8),
    )

# ------------------------------------------------------------------ çerçeve (karakterin yerel ekseni)
class Frame:
    def __init__(self, origin, right, fwd, up):
        self.o, self.r, self.f, self.u = Vector(origin), right.normalized(), fwd.normalized(), up.normalized()
    def p(self, a, b, c):
        return self.o + self.r * a + self.f * b + self.u * c
    def rot(self):
        return Matrix((self.r, self.f, self.u)).transposed()

PARTS = []  # (obj, bone)

def place(o, F, a, b, c, extra=None):
    m = F.rot().to_4x4()
    if extra is not None: m = m @ extra
    m.translation = F.p(a, b, c)
    o.matrix_world = m
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

def fin(o, m, bone, smooth=True, bev=0.0):
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = smooth
    if bev > 0:
        mod = o.modifiers.new("bev", 'BEVEL'); mod.width = bev; mod.segments = 2; mod.limit_method = 'ANGLE'
    PARTS.append((o, bone))
    return o

def gbox(F, a, b, c, sx, sy, sz, m, bone, extra=None, bev=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1)
    o = bpy.context.active_object
    o.scale = (sx, sy, sz)
    bpy.ops.object.transform_apply(scale=True)
    place(o, F, a, b, c, extra)
    return fin(o, m, bone, smooth=False, bev=bev)

def gcyl(F, a, b, c, r, h, m, bone, axis='u', verts=20, r2=None, extra=None):
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=h)
    else: bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=h)
    o = bpy.context.active_object
    if axis == 'f': o.rotation_euler = (math.radians(90), 0, 0)
    if axis == 'r': o.rotation_euler = (0, math.radians(90), 0)
    bpy.ops.object.transform_apply(rotation=True)
    place(o, F, a, b, c, extra)
    return fin(o, m, bone)

def gtorus(F, a, b, c, R, r, m, bone, axis='u', sx=1.0, sy=1.0, extra=None):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=32, minor_segments=8)
    o = bpy.context.active_object
    o.scale = (sx, sy, 1)
    if axis == 'f': o.rotation_euler = (math.radians(90), 0, 0)
    if axis == 'r': o.rotation_euler = (0, math.radians(90), 0)
    bpy.ops.object.transform_apply(rotation=True, scale=True)
    place(o, F, a, b, c, extra)
    return fin(o, m, bone)

def gsphere(F, a, b, c, r, m, bone, sx=1, sy=1, sz=1):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, radius=r)
    o = bpy.context.active_object
    o.scale = (sx, sy, sz)
    bpy.ops.object.transform_apply(scale=True)
    place(o, F, a, b, c)
    return fin(o, m, bone)

def tilt(axis, deg):  # yerel çerçevede ekstra dönüş
    return Matrix.Rotation(math.radians(deg), 4, {'r': 'X', 'f': 'Y', 'u': 'Z'}[axis])

# ------------------------------------------------------------------ karakter ölçüleri
def load_char(name):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
    for a in list(bpy.data.armatures): bpy.data.armatures.remove(a)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, name + ".fbx"))
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    return arm, meshes

def bone_head(arm, n):
    b = arm.data.bones.get(n)
    return arm.matrix_world @ b.head_local if b else None

def bone_tail(arm, n):
    b = arm.data.bones.get(n)
    return arm.matrix_world @ b.tail_local if b else None

def group_pts(meshes, g, wmin=0.4):
    pts = []
    for m in meshes:
        vg = m.vertex_groups.get(g)
        if not vg: continue
        for v in m.data.vertices:
            for gg in v.groups:
                if gg.group == vg.index and gg.weight >= wmin:
                    pts.append(m.matrix_world @ v.co); break
    return pts

def extent(pts, F):
    """Çerçeve eksenlerinde min/max (sağ, ön, yukarı)."""
    rs = [(p - F.o).dot(F.r) for p in pts]; fs = [(p - F.o).dot(F.f) for p in pts]; us = [(p - F.o).dot(F.u) for p in pts]
    return (min(rs), max(rs)), (min(fs), max(fs)), (min(us), max(us))

def body(arm, meshes):
    up = Vector((0, 0, 1))
    toe = bone_tail(arm, "Foot.L") - bone_head(arm, "Foot.L")
    fwd = Vector((toe.x, toe.y, 0)).normalized()
    right = fwd.cross(up)
    fl, fr = bone_head(arm, "Fist.L"), bone_head(arm, "Fist.R")
    if (fr - fl).dot(right) < 0: right = -right
    B = {}
    for g in ("Head", "Neck", "Torso", "Abdomen", "Hips", "LowerArm.L", "LowerArm.R", "UpperLeg.L", "UpperLeg.R", "Fist.L", "Fist.R"):
        h = bone_head(arm, g)
        if h is None: continue
        F = Frame(h, right, fwd, up)
        pts = group_pts(meshes, g)
        B[g] = (F, extent(pts, F) if pts else ((0, 0), (0, 0), (0, 0)))
    return B, right, fwd, up

# ------------------------------------------------------------------ rollerin eşyaları
# Dilim ölçüsü: belli bir yükseklikte gövdenin (kollar hariç) kesiti -> halka/kemer/önlük tam oturur
VERTS = []  # (dünya konumu, baskın kemik grubu)

def collect_verts(meshes):
    VERTS.clear()
    for m in meshes:
        names = {vg.index: vg.name for vg in m.vertex_groups}
        for v in m.data.vertices:
            if not v.groups: continue
            g = max(v.groups, key=lambda g: g.weight)
            VERTS.append((m.matrix_world @ v.co, names.get(g.group, "")))

def slab(F, z, groups, half):
    """F çerçevesinde, yükseklik z (F.o'ya göre) etrafındaki dilim: (cx, cy, yarıgen, yarıder, ön, arka)."""
    rs, fs = [], []
    for p, g in VERTS:
        if g not in groups: continue
        d = p - F.o
        if abs(d.dot(F.u) - z) > half: continue
        rs.append(d.dot(F.r)); fs.append(d.dot(F.f))
    if not rs: return 0, 0, 0.1, 0.1, 0.1, -0.1
    return (min(rs) + max(rs)) / 2, (min(fs) + max(fs)) / 2, (max(rs) - min(rs)) / 2, (max(fs) - min(fs)) / 2, max(fs), min(fs)

HEAD_G = {"Head"}
NECK_G = {"Neck", "Head", "Torso"}
BODY_G = {"Torso", "Abdomen", "Neck"}
HIP_G = {"Hips", "Abdomen", "UpperLeg.L", "UpperLeg.R"}

def ring(F, z, groups, half, grow, thick, m, bone, flat=1.0):
    cx, cy, hw, hd, fr, bk = slab(F, z, groups, half)
    gtorus(F, cx, cy, z, 1.0, thick, m, bone, sx=hw * grow, sy=hd * grow)
    return cx, cy, hw, hd, fr, bk

def gear_makinist(B, M):
    F, (rx, fy, uz) = B["Head"]
    H = uz[1] - uz[0]
    # şapkanın etrafında deri bant + pirinç gözlük
    zb = uz[0] + H * 0.74   # baretin kubbesinde, siperin üstünde
    cx, cy, hw, hd, fr, bk = ring(F, zb, HEAD_G, H * 0.03, 1.04, H * 0.025, M["LEATH2"], "Head")
    for s in (-1, 1):
        x = cx + s * hw * 0.3
        gcyl(F, x, fr + H * 0.03, zb, H * 0.085, H * 0.08, M["BRASS"], "Head", axis='f', verts=20)
        gcyl(F, x, fr + H * 0.072, zb, H * 0.065, H * 0.006, M["LENS"], "Head", axis='f', verts=20)
    gbox(F, cx, fr + H * 0.04, zb, hw * 0.12, H * 0.03, H * 0.03, M["BRASS"], "Head")
    # boyunda kırmızı mendil
    Fn, _ = B["Neck"]
    ncx, ncy, nhw, nhd, nfr, nbk = ring(Fn, 0.0, NECK_G, 0.06, 1.15, 0.05, M["RED"], "Neck")
    gbox(Fn, ncx, nfr + 0.03, -0.17, nhw * 1.1, 0.04, nhw * 1.1, M["RED"], "Neck", extra=tilt('f', 45), bev=0.02)
    gsphere(Fn, ncx, nfr + 0.05, -0.02, 0.07, M["RED"], "Neck")
    # yelekte cep saati + zincir
    Ft, (trx, tfy, tuz) = B["Torso"]
    tz = (tuz[0] + tuz[1]) * 0.5
    tcx, tcy, thw, thd, tfr, tbk = slab(Ft, tz, BODY_G, 0.08)
    gcyl(Ft, tcx + thw * 0.45, tfr + 0.02, tz - 0.05, thw * 0.16, 0.04, M["BRASS"], "Torso", axis='f')
    gtorus(Ft, tcx + thw * 0.15, tfr + 0.02, tz + 0.02, thw * 0.3, 0.012, M["BRASS"], "Torso", axis='f', sy=0.5)

def gear_atesci(B, M):
    F, (rx, fy, uz) = B["Head"]
    H = uz[1] - uz[0]
    # kırmızı ter bandı + üstünde kaynakçı gözlüğü
    z1 = uz[0] + H * 0.66
    cx, cy, hw, hd, fr, bk = ring(F, z1, HEAD_G, H * 0.03, 1.03, H * 0.03, M["RED"], "Head")
    z2 = uz[0] + H * 0.78
    cx, cy, hw, hd, fr, bk = ring(F, z2, HEAD_G, H * 0.03, 1.04, H * 0.022, M["LEATH2"], "Head")
    for s in (-1, 1):
        x = cx + s * hw * 0.3
        gcyl(F, x, fr + H * 0.01, z2, H * 0.09, H * 0.07, M["METAL"], "Head", axis='f', verts=8)
        gcyl(F, x, fr + H * 0.047, z2, H * 0.07, H * 0.006, M["LENS"], "Head", axis='f', verts=8)
    # kurumlu deri önlük: göğüsten dizlere
    Ft, (trx, tfy, tuz) = B["Torso"]
    Fh, (hrx, hfy, huz) = B["Hips"]
    tz = (tuz[0] + tuz[1]) * 0.5
    tcx, tcy, thw, thd, tfr, tbk = slab(Ft, tz, BODY_G, 0.1)
    th = (tuz[1] - tuz[0])
    hcx, hcy, hhw, hhd, hfr, hbk = slab(Fh, 0.0, HIP_G, 0.12)
    aw = max(thw * 1.5, hhw * 1.5)
    gbox(Ft, tcx, tfr + 0.03, tz, aw, 0.04, th * 0.95, M["LEATH"], "Torso", bev=0.015)
    gbox(Ft, tcx + aw * 0.15, tfr + 0.055, tz - th * 0.1, aw * 0.45, 0.012, th * 0.3, M["SOOT"], "Torso")
    gbox(Fh, hcx, hfr + 0.04, -0.25, hhw * 1.6, 0.04, 0.75, M["LEATH"], "Hips", bev=0.015)
    for s in (-1, 1):  # boyun askısı
        gbox(Ft, tcx + s * thw * 0.55, tcy, tuz[1] + 0.06, 0.06, thd * 2.3, 0.04, M["LEATH2"], "Torso")
    # kalın deri kolluk (önkollar)
    for side in ("L", "R"):
        Fa, (arx, afy, auz) = B["LowerArm." + side]
        fist = B["Fist." + side][0].o
        d = (fist - Fa.o)
        L = d.length
        r = max(afy[1] - afy[0], auz[1] - auz[0]) * 0.6
        bpy.ops.mesh.primitive_cone_add(vertices=16, radius1=r * 0.95, radius2=r * 1.25, depth=L * 0.55)
        o = bpy.context.active_object
        o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
        o.location = Fa.o + d * 0.7
        bpy.ops.object.transform_apply(location=False, rotation=True)
        fin(o, M["LEATH2"], "LowerArm." + side)

def gear_makasci(B, M):
    # alet kemeri + cepler + anahtar + belde yanan fener
    Fh, (hrx, hfy, huz) = B["Hips"]
    z = 0.12
    cx, cy, w, d, fr, bk = ring(Fh, z, HIP_G, 0.08, 1.07, 0.06, M["LEATH"], "Hips")
    gbox(Fh, cx, fr + 0.06, z, w * 0.3, 0.04, 0.14, M["BRASS"], "Hips", bev=0.01)
    for s in (-1, 1):
        gbox(Fh, cx + s * w * 0.72, cy + d * 0.75, z - 0.1, w * 0.4, d * 0.45, 0.24, M["LEATH2"], "Hips", bev=0.02)
    gbox(Fh, cx - w * 1.08, cy + d * 0.2, z - 0.25, 0.04, 0.08, 0.45, M["METAL"], "Hips", extra=tilt('f', 12))
    gtorus(Fh, cx - w * 1.1, cy + d * 0.2, z - 0.5, 0.07, 0.022, M["METAL"], "Hips", axis='r')
    lx = cx + w * 1.12
    gtorus(Fh, lx, cy, z - 0.08, 0.05, 0.012, M["METAL"], "Hips", axis='r')
    gcyl(Fh, lx, cy, z - 0.18, 0.075, 0.05, M["METAL"], "Hips")
    gcyl(Fh, lx, cy, z - 0.3, 0.065, 0.19, M["LAMP"], "Hips")
    gcyl(Fh, lx, cy, z - 0.42, 0.085, 0.05, M["METAL"], "Hips")
    # boyunda kırmızı ip + pirinç düdük
    Fn, _ = B["Neck"]
    ncx, ncy, nhw, nhd, nfr, nbk = ring(Fn, -0.02, NECK_G, 0.06, 1.12, 0.015, M["RED"], "Neck")
    Ft, (trx, tfy, tuz) = B["Torso"]
    tz = tuz[1] - (tuz[1] - tuz[0]) * 0.3
    tcx, tcy, thw, thd, tfr, tbk = slab(Ft, tz, BODY_G, 0.08)
    gcyl(Ft, tcx, tfr + 0.04, tz, 0.035, 0.13, M["BRASS"], "Torso", axis='r')

def gear_nisanci(B, M):
    Ft, (trx, tfy, tuz) = B["Torso"]
    tz = (tuz[0] + tuz[1]) / 2
    tcx, tcy, thw, thd, tfr, tbk = slab(Ft, tz, BODY_G, 0.12)
    th = tuz[1] - tuz[0]
    # çapraz fişeklik (önde ve arkada), pirinç fişekler
    for yy in (tfr + 0.03, tbk - 0.03):
        gbox(Ft, tcx, yy, tz, thw * 2.6, 0.04, 0.13, M["LEATH"], "Torso", extra=tilt('f', 38))
    for k in range(7):
        t = (k - 3) / 3.5
        a = math.radians(38)
        gcyl(Ft, tcx + t * thw * 1.1 * math.cos(a), tfr + 0.065, tz + t * thw * 1.1 * math.sin(a), 0.026, 0.15, M["BRASS"], "Torso", extra=tilt('f', 38))
    # sırt çantası
    gbox(Ft, tcx, tbk - thd * 0.55, tz, thw * 1.3, thd * 1.0, th * 0.85, M["CANVAS"], "Torso", bev=0.04)
    gbox(Ft, tcx, tbk - thd * 1.06, tz + th * 0.08, thw * 1.05, 0.04, th * 0.45, M["LEATH2"], "Torso", bev=0.015)
    # yüzün altına atkı-maske, kaskta gözlük
    F, (rx, fy, uz) = B["Head"]
    H = uz[1] - uz[0]
    zm = uz[0] + H * 0.24
    ring(F, zm, HEAD_G, H * 0.05, 1.06, H * 0.075, M["CLOTH"], "Head")
    zg = uz[0] + H * 0.6
    cx, cy, hw, hd, fr, bk = slab(F, zg, HEAD_G, H * 0.03)
    for s in (-1, 1):
        x = cx + s * hw * 0.3
        gcyl(F, x, fr + H * 0.015, zg, H * 0.075, H * 0.06, M["METAL"], "Head", axis='f', verts=16)
        gcyl(F, x, fr + H * 0.047, zg, H * 0.06, H * 0.006, M["LENS"], "Head", axis='f', verts=16)
    gtorus(F, cx, cy, zg, 1.0, H * 0.018, M["LEATH2"], "Head", sx=hw * 1.03, sy=hd * 1.03)

def gear_asci(B, M):
    # aşçı şapkası (uzun, kabarık tepe) + beyaz önlük + kırmızı boyun mendili + belde kepçe
    F, (rx, fy, uz) = B["Head"]
    H = uz[1] - uz[0]
    zb = uz[0] + H * 0.8
    cx, cy, hw, hd, fr, bk = slab(F, zb, HEAD_G, H * 0.04)
    r = max(hw, hd) * 1.05
    gcyl(F, cx, cy, zb + H * 0.12, r, H * 0.3, M["WHITE"], "Head", verts=24)                 # şapkanın gövdesi
    gsphere(F, cx, cy, zb + H * 0.32, r * 1.25, M["WHITE"], "Head", 1, 1, 0.6)               # kabarık tepe
    for k in range(5):
        a = k / 5 * math.pi * 2
        gsphere(F, cx + math.cos(a) * r * 0.75, cy + math.sin(a) * r * 0.75, zb + H * 0.36, r * 0.45, M["WHITE"], "Head")
    gtorus(F, cx, cy, zb, 1.0, H * 0.02, M["WHITE"], "Head", sx=r, sy=r)                     # şapka bandı
    # boyunda kırmızı mendil
    Fn, _ = B["Neck"]
    ncx, ncy, nhw, nhd, nfr, nbk = ring(Fn, 0.0, NECK_G, 0.06, 1.15, 0.045, M["RED"], "Neck")
    gsphere(Fn, ncx, nfr + 0.04, -0.03, 0.06, M["RED"], "Neck")
    # beyaz önlük: göğüsten dizlere, kenarı kırmızı
    Ft, (trx, tfy, tuz) = B["Torso"]
    Fh, (hrx, hfy, huz) = B["Hips"]
    tz = (tuz[0] + tuz[1]) * 0.5
    tcx, tcy, thw, thd, tfr, tbk = slab(Ft, tz, BODY_G, 0.1)
    th = (tuz[1] - tuz[0])
    hcx, hcy, hhw, hhd, hfr, hbk = slab(Fh, 0.0, HIP_G, 0.12)
    aw = max(thw * 1.4, hhw * 1.4)
    gbox(Ft, tcx, tfr + 0.03, tz - th * 0.35, aw * 1.15, 0.035, th * 1.7, M["WHITE"], "Torso", bev=0.015)
    gbox(Fh, hcx, hfr + 0.04, -0.28, hhw * 1.9, 0.035, 0.8, M["WHITE"], "Hips", bev=0.015)
    gbox(Fh, hcx, hfr + 0.06, -0.66, hhw * 1.92, 0.02, 0.05, M["RED"], "Hips")
    gbox(Fh, hcx, hfr + 0.065, -0.12, hhw * 0.7, 0.012, 0.18, M["WHITE"], "Hips", bev=0.01)  # cep
    for s in (-1, 1):
        gbox(Ft, tcx + s * thw * 0.5, tcy, tuz[1] + 0.06, 0.05, thd * 2.3, 0.035, M["WHITE"], "Torso")
    # belde asılı kepçe
    hcx2, hcy2, w2, d2, fr2, bk2 = slab(Fh, 0.1, HIP_G, 0.08)
    gcyl(Fh, hcx2 + w2 * 1.1, hcy2, -0.1, 0.015, 0.35, M["METAL"], "Hips")
    gsphere(Fh, hcx2 + w2 * 1.1, hcy2, -0.3, 0.06, M["METAL"], "Hips", 1, 1, 0.5)

def gear_silahci(B, M):
    # istasyondaki silah tüccarı: geniş kenarlı şapka + şapkada gözlük, göz bandı, çapraz fişeklik, belde tabanca kılıfı
    F, (rx, fy, uz) = B["Head"]
    H = uz[1] - uz[0]
    zb = uz[0] + H * 0.68
    cx, cy, hw, hd, fr, bk = slab(F, zb, HEAD_G, H * 0.04)
    r = max(hw, hd)
    gcyl(F, cx, cy, zb, r * 1.9, H * 0.025, M["LEATH2"], "Head", verts=32)                   # şapka kenarı
    gcyl(F, cx, cy, zb + H * 0.13, r * 1.0, H * 0.26, M["LEATH2"], "Head", verts=24, r2=r * 0.9)   # tepe
    gtorus(F, cx, cy, zb + H * 0.03, 1.0, H * 0.02, M["RED"], "Head", sx=r * 1.02, sy=r * 1.02)    # bant
    for s in (-1, 1):                                                                          # şapkada gözlük
        x = cx + s * r * 0.35
        gcyl(F, x, fr - H * 0.05, zb + H * 0.1, H * 0.07, H * 0.06, M["BRASS"], "Head", axis='f', verts=16)
        gcyl(F, x, fr - H * 0.02, zb + H * 0.1, H * 0.055, H * 0.006, M["LENS"], "Head", axis='f', verts=16)
    zg = uz[0] + H * 0.55                                                                     # göz bandı
    cx2, cy2, hw2, hd2, fr2, bk2 = slab(F, zg, HEAD_G, H * 0.03)
    gtorus(F, cx2, cy2, zg, 1.0, H * 0.012, M["SOOT"], "Head", sx=hw2 * 1.03, sy=hd2 * 1.03)
    gcyl(F, cx2 - hw2 * 0.3, fr2 + H * 0.01, zg, H * 0.07, H * 0.02, M["SOOT"], "Head", axis='f', verts=12)
    # çapraz fişeklik
    Ft, (trx, tfy, tuz) = B["Torso"]
    tz = (tuz[0] + tuz[1]) / 2
    tcx, tcy, thw, thd, tfr, tbk = slab(Ft, tz, BODY_G, 0.12)
    gbox(Ft, tcx, tfr + 0.03, tz, thw * 2.6, 0.04, 0.12, M["LEATH"], "Torso", extra=tilt('f', -38))
    for k in range(6):
        t = (k - 2.5) / 3.0
        a = math.radians(-38)
        gcyl(Ft, tcx + t * thw * 1.1 * math.cos(a), tfr + 0.06, tz + t * thw * 1.1 * math.sin(a), 0.024, 0.13, M["BRASS"], "Torso", extra=tilt('f', -38))
    # belde kemer + kılıf
    Fh, (hrx, hfy, huz) = B["Hips"]
    cxh, cyh, w, d, frh, bkh = ring(Fh, 0.12, HIP_G, 0.08, 1.07, 0.05, M["LEATH2"], "Hips")
    gbox(Fh, cxh + w * 1.05, cyh, -0.05, 0.08, 0.14, 0.3, M["LEATH"], "Hips", bev=0.02)
    gbox(Fh, cxh + w * 1.05, cyh + 0.03, 0.12, 0.05, 0.08, 0.1, M["METAL"], "Hips")

BUILD = {"Makinist": gear_makinist, "Atesci": gear_atesci, "Makasci": gear_makasci, "Nisanci": gear_nisanci, "Asci": gear_asci, "Silahci": gear_silahci}

# ------------------------------------------------------------------ önizleme
def render(char, fname, right, fwd, center, height):
    scn = bpy.context.scene
    for ob in list(scn.objects):
        if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
    for d, e in ((fwd * 1.0 + right * 0.6 + Vector((0, 0, 1.2)), 4.0), (-fwd + Vector((0, 0, 0.5)), 1.5)):
        ld = bpy.data.lights.new("L", 'SUN'); ld.energy = e
        lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
        lo.rotation_mode = 'QUATERNION'; lo.rotation_quaternion = (-d).to_track_quat('-Z', 'Y')
    scn.world = scn.world or bpy.data.worlds.new("W")
    scn.world.use_nodes = True
    bg = scn.world.node_tree.nodes.get("Background")
    if bg: bg.inputs[0].default_value = (0.3, 0.31, 0.34, 1); bg.inputs[1].default_value = 0.8
    scn.render.resolution_x, scn.render.resolution_y = 720, 900
    cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
    cam.location = center + fwd * height * 1.9 + right * height * 0.7 + Vector((0, 0, height * 0.15))
    cam.rotation_mode = 'QUATERNION'; cam.rotation_quaternion = (center - cam.location).to_track_quat('-Z', 'Y')
    cd.lens = 50; scn.camera = cam
    scn.render.filepath = os.path.join(PREV, fname)
    bpy.ops.render.render(write_still=True)

# ------------------------------------------------------------------ ana döngü
report = {}
for char, role in ROLES.items():
    if ONLY and char not in ONLY: continue
    PARTS.clear()
    arm, meshes = load_char(char)
    M = mats()
    B, right, fwd, up = body(arm, meshes)
    collect_verts(meshes)
    BUILD[role](B, M)
    # her parçanın kökü kemiğin başında
    objs = []
    for i, (o, bone) in enumerate(PARTS):
        bpy.ops.object.select_all(action='DESELECT')
        o.select_set(True); bpy.context.view_layer.objects.active = o
        for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.context.scene.cursor.location = bone_head(arm, bone)
        bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
        o.name = o.data.name = f"G__{bone}__{i:02d}"
        objs.append(o)
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"Gear_{char}.fbx"), use_selection=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             mesh_smooth_type='FACE', add_leaf_bones=False, object_types={'MESH'})
    bones = {}
    for n in ("Hips", "Head", "Fist.L", "Fist.R", "Neck", "Torso"):
        h = bone_head(arm, n)
        if h is not None: bones[n] = U(h)
    with open(os.path.join(OUT, f"Gear_{char}.json"), "w", encoding="utf-8") as f:
        json.dump({"character": char, "role": role, "bones": bones}, f, indent=1)
    # önizleme: karakter + eşyalar (gövde düz gri; FBX'e etkisi yok)
    prev = mat("PrevBody", (0.55, 0.5, 0.45), 0.0, 0.7)
    for m in meshes:
        for i in range(len(m.data.materials)): m.data.materials[i] = prev
    hz = bone_head(arm, "Head"); hp = bone_head(arm, "Hips")
    height = (hz - hp).length * 2.4
    render(char, f"gear_{role}.png", right, fwd, (hz + hp) / 2, height)
    report[role] = len(objs)
print("BRAKEMAN gear OK", report)
