# BRAKEMAN: lokomotif kabinindeki kömürlük — demir köşebentli ahşap sandık, koridora bakan önü alçak,
# tepeleme kömür (önden taşmış), içine saplanmış kürek. Ölçü: 0.9 (x) x 0.8 (y) x 1.6 (z) m, kök = alt orta.
# Koordinatlar UNITY ekseninde: x=sağ (koridor tarafı +x), y=yukarı, z=ileri.
import bpy, bmesh, math, os, random
from mathutils import Vector

OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Coal"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\coal_preview"
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREV, exist_ok=True)
random.seed(11)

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
WOOD  = mat("BinWood",   (0.17, 0.10, 0.055), 0.0, 0.75)
WOOD2 = mat("BinWoodDark", (0.10, 0.06, 0.035), 0.0, 0.8)
IRON  = mat("BucketIron", (0.11, 0.095, 0.085), 0.65, 0.55)
RUST  = mat("BucketRust", (0.24, 0.10, 0.045), 0.3, 0.85)
GRIP  = mat("Grip",      (0.22, 0.11, 0.05), 0.0, 0.6)
BRASS = mat("Brass",     (0.62, 0.43, 0.14), 0.95, 0.3)

P = []
def keep(o, m, smooth=False, bev=0.0):
    o.data.materials.clear(); o.data.materials.append(m)
    if bev > 0:
        mod = o.modifiers.new("bev", 'BEVEL'); mod.width = bev; mod.segments = 1; mod.limit_method = 'ANGLE'
    for p in o.data.polygons: p.use_smooth = smooth
    P.append(o)
    return o

def box(c, size, m, bev=0.004, rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (size[0], size[2], size[1])
    if rot: o.rotation_euler = rot
    bpy.ops.object.transform_apply(rotation=True, scale=True)
    return keep(o, m, False, bev)

def cyl(p0, p1, r, m, verts=10):
    a, b = B(*p0), B(*p1)
    d = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=d.length, location=(a + b) / 2)
    o = bpy.context.active_object
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m, True)

def lump(c, r, m=None):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=r, location=B(*c))
    o = bpy.context.active_object
    for v in o.data.vertices: v.co *= 0.75 + random.random() * 0.45
    o.scale = (0.8 + random.random() * 0.5, 0.8 + random.random() * 0.5, 0.65 + random.random() * 0.4)
    o.rotation_euler = (random.random() * 6.28, random.random() * 6.28, random.random() * 6.28)
    bpy.ops.object.transform_apply(rotation=True, scale=True)
    return keep(o, m or (COAL if random.random() < 0.7 else COAL2))

W, H, L = 0.9, 0.8, 1.6
hx, hz = W / 2, L / 2
LIP = 0.42  # ön (koridor tarafı) duvar yüksekliği

def plank_wall(axis, fixed, span, h_of, th=0.04):
    """Tahta tahta duvar. axis='x' -> duvar x=fixed düzleminde, z boyunca; 'z' -> z=fixed, x boyunca."""
    y, k = 0.0, 0
    top = h_of
    while y < top - 0.02:
        ph = min(0.13, top - y)
        mtl = WOOD if k % 3 else WOOD2
        jitter = (random.random() - 0.5) * 0.004
        if axis == 'x':
            box((fixed + jitter, y + ph / 2, 0), (th, ph - 0.008, span), mtl, bev=0.006)
        else:
            box((0, y + ph / 2, fixed + jitter), (span, ph - 0.008, th), mtl, bev=0.006)
        y += ph
        k += 1

# arka (yüksek), ön (alçak dudak), yanlar (arkadan öne eğimli)
plank_wall('x', -hx + 0.02, L, H)
plank_wall('x', hx - 0.02, L, LIP)
# yan duvarlar: arka yarı yüksek, ön yarı alçak (kürekle almak kolay olsun)
for s in (-1, 1):
    for x0, x1, top in ((-hx, 0.0, H), (0.0, hx, LIP + 0.1)):
        y, k = 0.0, 0
        while y < top - 0.02:
            ph = min(0.13, top - y)
            box(((x0 + x1) / 2, y + ph / 2, s * (hz - 0.02)), (x1 - x0, ph - 0.008, 0.04), WOOD if k % 3 else WOOD2, bev=0.006)
            y += ph; k += 1
box((0, 0.02, 0), (W, 0.04, L), WOOD2, bev=0.0)                     # taban

# demir köşebentler + kayışlar + perçinler
for sx in (-1, 1):
    for sz in (-1, 1):
        hh = H if sx < 0 else LIP + 0.1
        box((sx * (hx - 0.005), hh / 2, sz * (hz - 0.005)), (0.05, hh, 0.05), IRON, bev=0.003)
for z in (-0.4, 0.0, 0.4):
    box((-hx - 0.005, H / 2, z), (0.012, H, 0.05), RUST, bev=0.0)
    box((hx + 0.005, (LIP + 0.1) / 2, z), (0.012, LIP + 0.1, 0.05), RUST, bev=0.0)
    for y in (0.1, 0.35, 0.6):
        cyl((-hx - 0.012, y, z), (-hx - 0.02, y, z), 0.008, IRON, verts=8)
    for y in (0.1, 0.35):
        cyl((hx + 0.012, y, z), (hx + 0.02, y, z), 0.008, IRON, verts=8)
box((-hx + 0.02, H + 0.012, 0), (0.07, 0.025, L + 0.02), IRON, bev=0.003)   # arka üst kenar sacı
box((hx - 0.02, LIP + 0.11, 0), (0.07, 0.025, L + 0.02), IRON, bev=0.003)   # ön dudak sacı
box((hx + 0.006, 0.3, -0.25), (0.006, 0.07, 0.22), BRASS, bev=0.0)          # pirinç levha

# kömür: önce dolgu (eğimli koyu kütle), üstüne parçalar
me = bpy.data.meshes.new("CoalFill")
bm = bmesh.new()
prof = [(-hx + 0.04, 0.03), (-hx + 0.04, H * 0.8), (0.0, (H * 0.8 + LIP) * 0.5 - 0.02), (hx - 0.04, LIP - 0.02), (hx - 0.04, 0.03)]
zs = (-hz + 0.04, hz - 0.04)
ring = [[bm.verts.new(B(x, y, z)) for x, y in prof] for z in zs]
bm.faces.new(ring[0]); bm.faces.new(list(reversed(ring[1])))
for i in range(len(prof)):
    j = (i + 1) % len(prof)
    bm.faces.new([ring[0][i], ring[0][j], ring[1][j], ring[1][i]])
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(me); bm.free()
fill = bpy.data.objects.new("CoalFill", me); bpy.context.scene.collection.objects.link(fill)
keep(fill, COAL2)
for k in range(260):
    x = -hx + 0.07 + random.random() * (W - 0.1)
    z = (random.random() - 0.5) * (L - 0.12)
    t = (x + hx) / W                       # 0 arka .. 1 ön
    top = H * 0.86 * (1 - t) + (LIP + 0.04) * t
    top -= abs(z) / hz * 0.05
    y = top - random.random() * 0.06
    lump((x, y, z), 0.03 + random.random() * 0.045)
for k in range(14):                        # öne dökülmüş parçalar
    lump((hx + 0.05 + random.random() * 0.3, 0.02 + random.random() * 0.02, (random.random() - 0.5) * 1.2),
         0.022 + random.random() * 0.03)

# kömüre saplanmış kürek
blade_c = (0.05, 0.62, 0.35)
box(blade_c, (0.24, 0.02, 0.28), IRON, bev=0.004, rot=(math.radians(-25), 0, math.radians(15)))
cyl((0.08, 0.72, 0.42), (0.32, 1.42, 0.62), 0.016, GRIP)
cyl((0.30, 1.44, 0.56), (0.34, 1.40, 0.68), 0.014, GRIP)   # D-tutamak
cyl((0.26, 1.36, 0.60), (0.30, 1.44, 0.56), 0.009, IRON)
cyl((0.34, 1.40, 0.68), (0.36, 1.33, 0.66), 0.009, IRON)

# birleştir + dışa aktar
bpy.ops.object.select_all(action='DESELECT')
for o in P:
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
for o in P: o.select_set(True)
bpy.context.view_layer.objects.active = P[0]
bpy.ops.object.join()
binobj = bpy.context.active_object
binobj.name = binobj.data.name = "CoalBunker"
bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
bpy.ops.object.select_all(action='DESELECT')
binobj.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "CoalBunker.fbx"), use_selection=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         mesh_smooth_type='FACE', add_leaf_bones=False)

# önizleme
scn = bpy.context.scene
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
for pos, e in (((2.0, 2.5, 1.0), 4.0), ((-1.5, 1.0, -1.0), 1.5)):
    ld = bpy.data.lights.new("L", 'SUN'); ld.energy = e
    lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
    lo.rotation_mode = 'QUATERNION'; lo.rotation_quaternion = (B(0, 0, 0) - B(*pos)).to_track_quat('-Z', 'Y')
scn.world = scn.world or bpy.data.worlds.new("W")
scn.world.use_nodes = True
bg = scn.world.node_tree.nodes.get("Background")
if bg: bg.inputs[0].default_value = (0.32, 0.33, 0.36, 1); bg.inputs[1].default_value = 0.8
scn.render.resolution_x, scn.render.resolution_y = 1280, 720
cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
cam.location = B(2.2, 1.9, 1.6)
cam.rotation_mode = 'QUATERNION'; cam.rotation_quaternion = (B(0, 0.45, 0) - cam.location).to_track_quat('-Z', 'Y')
cd.lens = 40; scn.camera = cam
scn.render.filepath = os.path.join(PREV, "coal_bunker.png")
bpy.ops.render.render(write_still=True)
print("BRAKEMAN coalbin OK", len(binobj.data.polygons))
