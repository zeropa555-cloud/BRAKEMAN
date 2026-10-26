# BRAKEMAN: işaret fişeği tabancası (kırma namlulu, turuncu) + fişek kartuşu
#  FlareGun: parçalar ayrı nesne (animasyon için):
#    FlareGun_Frame   gövde, kabza, tetik korkuluğu, tetik
#    FlareGun_Barrel  kalın namlu — menteşe pivotu (namlunun altında, gövdenin önünde); +x ekseninde dönünce namlu ağzı aşağı iner, hazne açılır
#    FlareGun_Hammer  horoz — pivotu arkasında
#  Flare_Shell: kırmızı karton fişek, pirinç dip (namluya geriden girer, +z ileri)
# Unity ekseni: y yukarı, z ileri (namlu ağzı +z). Kök = kabzanın üst ortası (elin tuttuğu yer).
import bpy, os, math
from mathutils import Vector

OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Weapons"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\weapon_preview"
os.makedirs(OUT, exist_ok=True); os.makedirs(PREV, exist_ok=True)
def B(x, y, z): return Vector((-x, -z, y))
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
bpy.context.scene.cursor.location = (0, 0, 0)

def mat(name, rgb, metal, rough):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    return m

ORANGE = mat("FGOrange", (0.85, 0.28, 0.04), 0.1, 0.45)
GRIP = mat("FGGrip", (0.06, 0.055, 0.05), 0.0, 0.75)
STEEL = mat("FGSteel", (0.32, 0.32, 0.33), 0.9, 0.35)
BORE = mat("FGBore", (0.02, 0.02, 0.02), 0.5, 0.6)
SHELL = mat("FGShellRed", (0.6, 0.05, 0.04), 0.0, 0.7)
BRASS = mat("FGBrass", (0.75, 0.55, 0.22), 0.95, 0.3)
CAP = mat("FGShellCap", (0.85, 0.82, 0.75), 0.0, 0.6)

GROUPS = {"FlareGun_Frame": [], "FlareGun_Barrel": [], "FlareGun_Hammer": []}
PIVOTS = {"FlareGun_Frame": (0, 0, 0), "FlareGun_Barrel": (0, 0.012, 0.045), "FlareGun_Hammer": (0, 0.03, -0.05)}
cur = "FlareGun_Frame"

def keep(o, m, smooth=False):
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = smooth
    GROUPS[cur].append(o); return o

def box(c, s, m, rot_x=0.0, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1]); bpy.ops.object.transform_apply(scale=True)
    if rot_x:
        o.rotation_euler = (math.radians(rot_x), 0, 0); bpy.ops.object.transform_apply(rotation=True)
    if bevel:
        mod = o.modifiers.new("bv", 'BEVEL'); mod.width = bevel; mod.segments = 2
        bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="bv")
    return keep(o, m)

def cyl(a, b, r, m, v=24, smooth=True):
    A, Bv = B(*a), B(*b); d = Bv - A
    bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=d.length, location=(A + Bv) / 2)
    o = bpy.context.active_object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True); return keep(o, m, smooth)

def torus_x(c, R, r, m):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=24, minor_segments=8, location=B(*c))
    o = bpy.context.active_object; o.rotation_euler = (0, math.pi / 2, 0); bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m, True)

# ---------------- gövde ----------------
cur = "FlareGun_Frame"
box((0, 0.012, 0.0), (0.034, 0.03, 0.11), ORANGE, bevel=0.004)          # alt gövde (namlunun altında)
box((0, 0.04, -0.045), (0.034, 0.05, 0.022), ORANGE, bevel=0.003)       # arka kalkan (namlu dipçiği buna dayanır)
box((0, -0.055, -0.035), (0.03, 0.12, 0.04), GRIP, rot_x=-18, bevel=0.006)   # kabza
box((0, -0.11, -0.055), (0.034, 0.014, 0.048), ORANGE, rot_x=-18, bevel=0.003)  # kabza dibi
box((0, -0.004, 0.022), (0.006, 0.026, 0.006), STEEL, rot_x=15)         # tetik
torus_x((0, -0.01, 0.024), 0.022, 0.0035, ORANGE)                        # tetik korkuluğu
cyl((-0.019, 0.012, 0.045), (0.019, 0.012, 0.045), 0.005, STEEL)        # menteşe pimi
box((0, 0.06, -0.03), (0.01, 0.006, 0.012), STEEL)                       # açma mandalı

# ---------------- namlu (kırma) ----------------
cur = "FlareGun_Barrel"
cyl((0, 0.04, -0.034), (0, 0.04, 0.19), 0.023, ORANGE)                   # kalın namlu
cyl((0, 0.04, 0.17), (0, 0.04, 0.195), 0.026, ORANGE)                    # ağız bileziği
cyl((0, 0.04, 0.12), (0, 0.04, 0.1962), 0.0165, BORE)                    # namlu içi (ağızdan görünür)
cyl((0, 0.04, -0.0345), (0, 0.04, 0.0), 0.0165, BORE)                    # hazne (açılınca görünür)
box((0, 0.018, 0.045), (0.016, 0.03, 0.03), ORANGE)                       # menteşe kulağı
box((0, 0.065, 0.12), (0.004, 0.006, 0.01), STEEL)                        # arpacık

# ---------------- horoz ----------------
cur = "FlareGun_Hammer"
box((0, 0.055, -0.058), (0.008, 0.03, 0.01), STEEL, rot_x=-25)
box((0, 0.07, -0.066), (0.012, 0.006, 0.014), STEEL, rot_x=-25)

def export_group(name, piv, slot):
    objs = GROUPS[name]
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
    ob = bpy.context.active_object; ob.name = ob.data.name = name
    bpy.context.scene.cursor.location = B(*piv)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.context.scene.cursor.location = (0, 0, 0)
    return ob

parts = [export_group(n, PIVOTS[n], 0) for n in GROUPS]
# tek FBX: kök boş nesne altında parçalar (Unity'de çocuk olarak gelir)
root = bpy.data.objects.new("FlareGun", None); bpy.context.scene.collection.objects.link(root)
for p in parts:
    mw = p.matrix_world.copy(); p.parent = root; p.matrix_world = mw
bpy.ops.object.select_all(action='DESELECT')
root.select_set(True)
for p in parts: p.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "FlareGun.fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                         bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False, object_types={'EMPTY', 'MESH'})

# ---------------- fişek kartuşu ----------------
GROUPS["Flare_Shell"] = []; cur = "Flare_Shell"
cyl((0, 0, -0.035), (0, 0, 0.03), 0.0155, SHELL)                         # karton gövde
cyl((0, 0, -0.035), (0, 0, -0.022), 0.0158, BRASS)                       # pirinç dip
cyl((0, 0, -0.0375), (0, 0, -0.035), 0.0185, BRASS)                      # dip kenarı
cyl((0, 0, -0.0378), (0, 0, -0.0374), 0.004, STEEL)                      # kapsül
cyl((0, 0, 0.03), (0, 0, 0.034), 0.0152, CAP)                            # beyaz kapak
shell = export_group("Flare_Shell", (0, 0, 0), 0)
bpy.ops.object.select_all(action='DESELECT'); shell.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Flare_Shell.fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                         bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)
shell.location = B(0.12, 0.04, 0)

# ---------------- önizleme: kapalı + açık görünüm ----------------
import copy
scn = bpy.context.scene
bar = bpy.data.objects["FlareGun_Barrel"]
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
ld = bpy.data.lights.new("L", 'SUN'); ld.energy = 4; lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
lo.rotation_euler = (0.8, 0.2, 0.5)
cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
look = B(0.04, 0.0, 0.05)
cam.location = B(0.42, 0.12, 0.12); cam.rotation_mode = 'QUATERNION'
cam.rotation_quaternion = (look - cam.location).to_track_quat('-Z', 'Y'); cd.lens = 50; cd.clip_start = 0.01; scn.camera = cam
scn.render.resolution_x, scn.render.resolution_y = 1100, 700
scn.render.filepath = os.path.join(PREV, "flaregun_closed.png"); bpy.ops.render.render(write_still=True)
bar.rotation_mode = 'XYZ'; bar.rotation_euler = (math.radians(50), 0, 0)   # Blender +x = Unity -x ekseni; görsel kontrol
scn.render.filepath = os.path.join(PREV, "flaregun_open.png"); bpy.ops.render.render(write_still=True)
bar.rotation_euler = (0, 0, 0)
print("BRAKEMAN flaregun OK")
