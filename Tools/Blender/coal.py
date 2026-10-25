# BRAKEMAN: kömür — taşınan kömür kovası (CoalBucket) + kömür yığını (CoalPile, kömürlük için).
# Kömür parçaları: bozulmuş ikosfer, düz gölgeli, antrasit parlaklığında.
# Koordinatlar UNITY ekseninde: x=sağ, y=yukarı, z=ileri.
import bpy, bmesh, math, os, random
from mathutils import Vector

OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Coal"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\coal_preview"
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREV, exist_ok=True)
random.seed(7)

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

COAL  = mat("Coal",      (0.018, 0.018, 0.02), 0.25, 0.3)
COAL2 = mat("CoalDull",  (0.035, 0.032, 0.03), 0.0, 0.8)
IRON  = mat("BucketIron", (0.11, 0.095, 0.085), 0.65, 0.55)
RUST  = mat("BucketRust", (0.24, 0.10, 0.045), 0.3, 0.85)
GRIP  = mat("Grip",      (0.22, 0.11, 0.05), 0.0, 0.6)

def keep(o, m, smooth=False, parts=None):
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = smooth
    parts.append(o)
    return o

def lump(c, r, parts, m=None):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=r, location=B(*c))
    o = bpy.context.active_object
    for v in o.data.vertices:
        v.co *= 0.75 + random.random() * 0.45
    o.scale = (0.8 + random.random() * 0.5, 0.8 + random.random() * 0.5, 0.65 + random.random() * 0.4)
    o.rotation_euler = (random.random() * 6.28, random.random() * 6.28, random.random() * 6.28)
    bpy.ops.object.transform_apply(rotation=True, scale=True)
    return keep(o, m or (COAL if random.random() < 0.7 else COAL2), False, parts)

def cyl_y(c, r1, r2, h, m, parts, verts=28):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=h, location=B(*c), end_fill_type='TRIFAN')
    return keep(bpy.context.active_object, m, True, parts)

def torus_y(c, R, r, m, parts):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=32, minor_segments=8, location=B(*c))
    return keep(bpy.context.active_object, m, True, parts)

def bar(p0, p1, w, m, parts):
    a, b = B(*p0), B(*p1)
    d = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=w, depth=d.length, location=(a + b) / 2)
    o = bpy.context.active_object
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m, True, parts)

def join(parts, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = o.data.name = name
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    return o

def export(o, fname):
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, fname), use_selection=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             mesh_smooth_type='FACE', add_leaf_bones=False)

# ================================================================ KOVA (merkez = kova gövdesinin ortası)
P = []
cyl_y((0, 0, 0), 0.125, 0.165, 0.28, IRON, P)                     # gövde (alt dar, üst geniş)
torus_y((0, 0.14, 0), 0.166, 0.011, RUST, P)                      # ağız kenarı
torus_y((0, -0.135, 0), 0.126, 0.009, RUST, P)                    # dip çemberi
torus_y((0, 0.0, 0), 0.147, 0.006, IRON, P)                       # orta bant
for s in (-1, 1):                                                  # kulplar
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(s * 0.168, 0.105, 0))
    o = bpy.context.active_object; o.scale = (0.012, 0.03, 0.04)
    bpy.ops.object.transform_apply(scale=True); keep(o, RUST, False, P)
# sap: kova üstünde yarım daire
N = 12
pts = [(math.cos(math.pi * k / N) * 0.172, 0.118 + math.sin(math.pi * k / N) * 0.2, 0.0) for k in range(N + 1)]
for a, b in zip(pts, pts[1:]):
    bar(a, b, 0.006, IRON, P)
bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.017, depth=0.1, location=B(0, 0.318, 0))
o = bpy.context.active_object; o.rotation_euler = (0, math.radians(90), 0)
bpy.ops.object.transform_apply(rotation=True); keep(o, GRIP, True, P)
# tepeleme kömür
for k in range(26):
    a = random.random() * math.tau
    d = math.sqrt(random.random()) * 0.14
    h = 0.12 + (1 - d / 0.15) * 0.07 + random.random() * 0.02
    lump((math.cos(a) * d, h, math.sin(a) * d), 0.03 + random.random() * 0.028, P)
bucket = join(P, "CoalBucket")
export(bucket, "CoalBucket.fbx")

# ================================================================ YIĞIN (alt orta = 0; 1 x 1.6 m, ~0.35 m)
bucket.hide_render = True
bucket.hide_set(True)
Q = []
bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=1, location=B(0, 0, 0))
o = bpy.context.active_object
o.scale = (0.44, 0.76, 0.2)          # Blender: x=-x, y=-z(ileri), z=y(yukarı)
bpy.ops.object.transform_apply(scale=True)
keep(o, COAL2, True, Q)               # taban tümsek
for k in range(110):
    a = random.random() * math.tau
    d = math.sqrt(random.random())
    x, z = math.cos(a) * d * 0.42, math.sin(a) * d * 0.74
    top = 0.2 * math.sqrt(max(0.0, 1 - d * d))
    lump((x, top + random.random() * 0.03, z), 0.035 + random.random() * 0.045, Q)
pile = join(Q, "CoalPile")
export(pile, "CoalPile.fbx")

# ================================================================ önizleme
scn = bpy.context.scene
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
for pos, e in (((1.5, 2.5, 1.0), 4.0), ((-1.5, 1.0, -1.0), 1.5)):
    ld = bpy.data.lights.new("L", 'SUN'); ld.energy = e
    lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
    lo.rotation_mode = 'QUATERNION'; lo.rotation_quaternion = (B(0, 0, 0) - B(*pos)).to_track_quat('-Z', 'Y')
scn.world = scn.world or bpy.data.worlds.new("W")
scn.world.use_nodes = True
bg = scn.world.node_tree.nodes.get("Background")
if bg: bg.inputs[0].default_value = (0.32, 0.33, 0.36, 1); bg.inputs[1].default_value = 0.8
scn.render.resolution_x, scn.render.resolution_y = 1280, 720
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
shot("coal_pile.png", (1.3, 1.1, 1.6), (0, 0.08, 0), 40)
pile.hide_render = True
bucket.hide_render = False
shot("coal_bucket.png", (0.55, 0.45, 0.75), (0, 0.06, 0), 45)
print("BRAKEMAN coal OK", len(bucket.data.polygons), len(pile.data.polygons))
