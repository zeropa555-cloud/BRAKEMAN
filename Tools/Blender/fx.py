# BRAKEMAN: vagon kopma efekti parçaları
#  Fx_Spark          kıvılcım (uzun ince, parlayan; parçacık sistemi hız yönüne çevirir — +z ileri)
#  Fx_Debris_Hook    kırılmış koşum kancası (ucu kopuk)
#  Fx_Debris_Link    kopmuş zincir halkası (açık)
#  Fx_Debris_Bolt    cıvata + somun
#  Fx_Debris_Plate   eğrilmiş sac parçası
#  Fx_Debris_Splinter tahta kıymığı
# Unity ekseni: y yukarı, z ileri. Kök = parçanın ortası (fizikle döner).
import bpy, os, math, random
from mathutils import Vector

OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Fx"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\fx_preview"
os.makedirs(OUT, exist_ok=True); os.makedirs(PREV, exist_ok=True)
random.seed(7)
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

IRON = mat("FxIron", (0.13, 0.13, 0.14), 0.8, 0.5)
RUST = mat("FxRust", (0.36, 0.15, 0.07), 0.4, 0.8)
STEEL = mat("FxSteel", (0.5, 0.5, 0.5), 0.9, 0.35)
WOOD = mat("FxWood", (0.36, 0.22, 0.11), 0.0, 0.8)
GLOW = mat("FxSparkGlow", (1.0, 0.62, 0.18), 0.0, 0.5, 8.0)

P = []
def keep(o, m, smooth=False):
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = smooth
    P.append(o); return o

def box(c, s, m, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1]); bpy.ops.object.transform_apply(scale=True)
    if rot != (0, 0, 0):
        o.rotation_euler = (math.radians(rot[0]), math.radians(rot[2]), math.radians(rot[1]))
        bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m)

def cyl(a, b, r, m, v=12, smooth=True):
    A, Bv = B(*a), B(*b); d = Bv - A
    bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=d.length, location=(A + Bv) / 2)
    o = bpy.context.active_object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True); return keep(o, m, smooth)

def jag(o, amount):
    """Kırık kenar: köşeleri rastgele oynat."""
    for v in o.data.vertices:
        v.co += Vector((random.uniform(-amount, amount), random.uniform(-amount, amount), random.uniform(-amount, amount)))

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
    ob.location = B(slot, 0, 0); P = []; done.append((name, len(ob.data.polygons))); return ob

# ---------------- kıvılcım: 1 birim uzunlukta ince iğne (parçacık boyutu ölçekler) ----------------
bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.06, radius2=0.0, depth=0.7, location=B(0, 0, 0.15))
o = bpy.context.active_object; o.rotation_euler = (math.pi / 2, 0, 0); bpy.ops.object.transform_apply(rotation=True); keep(o, GLOW)
bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.06, radius2=0.0, depth=0.3, location=B(0, 0, -0.35))
o = bpy.context.active_object; o.rotation_euler = (-math.pi / 2, 0, 0); bpy.ops.object.transform_apply(rotation=True); keep(o, GLOW)
finish("Fx_Spark", -1.0)

# ---------------- kırık koşum kancası ----------------
box((0, 0, -0.06), (0.07, 0.07, 0.22), IRON)                      # gövde
box((0, 0.045, 0.07), (0.07, 0.16, 0.06), IRON)                   # kanca boynu
o = box((0, 0.11, 0.1), (0.07, 0.05, 0.08), RUST); jag(o, 0.012)  # kopuk uç
cyl((0, -0.045, -0.17), (0, 0.045, -0.17), 0.022, STEEL)          # pim
finish("Fx_Debris_Hook", -0.6)

# ---------------- kopmuş zincir halkası (C şeklinde) ----------------
R, r = 0.06, 0.014
segs = 10
for i in range(segs):
    a0 = math.radians(40 + i * 28); a1 = math.radians(40 + (i + 1) * 28)
    p0 = (math.cos(a0) * R * 0.6, math.sin(a0) * R, 0); p1 = (math.cos(a1) * R * 0.6, math.sin(a1) * R, 0)
    cyl(p0, p1, r, IRON if i % 3 else RUST, v=8)
finish("Fx_Debris_Link", -0.3)

# ---------------- cıvata + somun ----------------
cyl((0, -0.05, 0), (0, 0.05, 0), 0.012, STEEL)
cyl((0, 0.05, 0), (0, 0.065, 0), 0.026, IRON, v=6, smooth=False)
cyl((0, -0.02, 0), (0, -0.005, 0), 0.024, RUST, v=6, smooth=False)
finish("Fx_Debris_Bolt", 0.0)

# ---------------- eğrilmiş sac ----------------
bpy.ops.mesh.primitive_grid_add(x_subdivisions=6, y_subdivisions=4, size=0.24, location=(0, 0, 0))
o = bpy.context.active_object
for v in o.data.vertices:
    v.co.z += (v.co.x ** 2) * 2.2 + random.uniform(-0.006, 0.006)
mod = o.modifiers.new("s", 'SOLIDIFY'); mod.thickness = 0.008
bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="s")
keep(o, RUST)
finish("Fx_Debris_Plate", 0.35)

# ---------------- tahta kıymığı ----------------
o = box((0, 0, 0), (0.035, 0.02, 0.26), WOOD)
for v in o.data.vertices:
    if v.co.y < 0: v.co.x *= 0.3; v.co.z *= 0.3          # bir ucu sivri (Blender -y = Unity +z)
jag(o, 0.006)
finish("Fx_Debris_Splinter", 0.7)

# ---------------- önizleme ----------------
scn = bpy.context.scene
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
ld = bpy.data.lights.new("L", 'SUN'); ld.energy = 4; lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
lo.rotation_euler = (0.8, 0.2, 0.5)
cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
look = B(-0.15, 0, 0)
cam.location = B(-0.15, 0.6, 1.3); cam.rotation_mode = 'QUATERNION'
cam.rotation_quaternion = (look - cam.location).to_track_quat('-Z', 'Y'); cd.lens = 45; scn.camera = cam
scn.render.resolution_x, scn.render.resolution_y = 1280, 600
scn.render.filepath = os.path.join(PREV, "fx_parts.png"); bpy.ops.render.render(write_still=True)
print("BRAKEMAN fx OK", done)
