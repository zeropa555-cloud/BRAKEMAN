# BRAKEMAN: rollerin yakın dövüş aletleri ("sevimli ama karanlık": eski, kurumlu, bantlı, pirinç detaylı)
#   Melee_Shovel  : Ateşçi — kömür küreği (D-saplı, kurumlu ağız)
#   Melee_Wrench  : Makinist — büyük İngiliz anahtarı (kırmızı boyalı sap, pirinç ayar çarkı)
#   Melee_Crowbar : Makasçı — makas levyesi (kırmızı boyası dökülmüş, kaz boynu pençe)
#   Melee_Bayonet : Nişancı — süngü (elde kullanılır ya da tüfeğin namlusuna takılır)
# Koordinatlar UNITY ekseninde: x=sağ, y=yukarı, z=ileri (aletin başı +z). Tutma yeri = (0,0,0).
# Süngünün halkası (0, 0.035, 0.005): tüfeğe takılınca namlunun etrafına oturur.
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

def mat(name, rgb, metal=0.0, rough=0.6):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    return m

STEEL = mat("MSteel", (0.32, 0.31, 0.30), 0.9, 0.35)
IRON  = mat("MIron", (0.07, 0.07, 0.075), 0.75, 0.5)
SOOT  = mat("MSoot", (0.03, 0.028, 0.026), 0.2, 0.9)
RUST  = mat("MRust", (0.24, 0.09, 0.035), 0.4, 0.85)
WOOD  = mat("MWood", (0.22, 0.11, 0.045), 0.0, 0.55)
WOODD = mat("MWoodDark", (0.1, 0.05, 0.025), 0.0, 0.6)
TAPE  = mat("MTape", (0.5, 0.45, 0.35), 0.0, 0.95)
LEATH = mat("MLeather", (0.16, 0.08, 0.04), 0.0, 0.7)
RED   = mat("MRedPaint", (0.45, 0.06, 0.04), 0.2, 0.55)
BRASS = mat("MBrass", (0.62, 0.43, 0.14), 0.95, 0.3)
RAG   = mat("MRag", (0.28, 0.06, 0.05), 0.0, 0.95)
GROOVE = mat("MGroove", (0.02, 0.02, 0.02), 0.5, 0.6)

P = []
def keep(o, m, bev=0.0, smooth=False):
    o.data.materials.clear(); o.data.materials.append(m)
    if bev > 0:
        mod = o.modifiers.new("bev", 'BEVEL'); mod.width = bev; mod.segments = 2; mod.limit_method = 'ANGLE'
    for p in o.data.polygons: p.use_smooth = smooth
    P.append(o)
    return o

def box(c, size, m, bev=0.002, rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (size[0], size[2], size[1])
    if rot: o.rotation_euler = rot
    bpy.ops.object.transform_apply(rotation=True, scale=True)
    return keep(o, m, bev)

def cyl(p0, p1, r, m, verts=16, r2=None, smooth=True):
    a, b = B(*p0), B(*p1); d = b - a
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=d.length, location=(a + b) / 2)
    else: bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=d.length, location=(a + b) / 2)
    o = bpy.context.active_object
    o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True)
    return keep(o, m, smooth=smooth)

def ball(c, r, m, s=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=6, radius=r, location=B(*c))
    o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1]); bpy.ops.object.transform_apply(scale=True)
    return keep(o, m, smooth=True)

def torus(c, R, r, m, axis='z'):
    rot = {'z': (math.radians(90), 0, 0), 'x': (0, math.radians(90), 0), 'y': (0, 0, 0)}[axis]
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=20, minor_segments=8, location=B(*c), rotation=rot)
    bpy.ops.object.transform_apply(rotation=True)
    return keep(bpy.context.active_object, m, smooth=True)

def prism_yz(pts_zy, x0, x1, m, name="P", bev=0.0):
    """Yandan profil (z, y), x0..x1 kalınlığında."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    a = [bm.verts.new(B(x0, y, z)) for z, y in pts_zy]
    b = [bm.verts.new(B(x1, y, z)) for z, y in pts_zy]
    caps = [bm.faces.new(a), bm.faces.new(list(reversed(b)))]
    for i in range(len(pts_zy)):
        j = (i + 1) % len(pts_zy)
        bm.faces.new([a[i], a[j], b[j], b[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=caps)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    return keep(o, m, bev)

def prism_xz(pts_zx, y0, y1, m, name="P", bev=0.0):
    """Üstten profil (z, x), y0..y1 kalınlığında."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    a = [bm.verts.new(B(x, y0, z)) for z, x in pts_zx]
    b = [bm.verts.new(B(x, y1, z)) for z, x in pts_zx]
    caps = [bm.faces.new(a), bm.faces.new(list(reversed(b)))]
    for i in range(len(pts_zx)):
        j = (i + 1) % len(pts_zx)
        bm.faces.new([a[i], a[j], b[j], b[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=caps)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    return keep(o, m, bev)

def finish(name, dx):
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
    ob.location = B(dx, 0, 0)
    P = []
    return ob

# =====================================================================
# 1) KÖMÜR KÜREĞİ (Ateşçi) ~1.15 m
# =====================================================================
cyl((0, 0, -0.34), (0, 0, 0.62), 0.017, WOOD, verts=12)
for z0, z1 in ((-0.07, 0.07), (0.28, 0.33)):                         # bez sargılar
    for k in range(int((z1 - z0) / 0.018)):
        z = z0 + k * 0.018
        cyl((0, 0, z), (0, 0, z + 0.016), 0.0195 + (k % 2) * 0.0008, TAPE, verts=12)
for s in (-1, 1):                                                       # D-sap
    cyl((s * 0.012, 0, -0.33), (s * 0.06, 0, -0.45), 0.011, WOODD, verts=8)
cyl((-0.07, 0, -0.46), (0.07, 0, -0.46), 0.016, WOOD, verts=12)
for s in (-1, 1): ball((s * 0.068, 0, -0.455), 0.017, IRON)
cyl((0, 0, 0.58), (0, 0, 0.72), 0.02, IRON, verts=12, r2=0.03)          # demir yuva
for z in (0.6, 0.66): cyl((0.02, 0, z), (0.03, 0, z), 0.005, BRASS, verts=6)  # perçin
# kurumlu ağız: kenarları kalkık kepçe
me = bpy.data.meshes.new("Blade"); bm = bmesh.new()
nx, nz, W, z0, z1 = 8, 6, 0.13, 0.70, 0.99
grid = []
for iz in range(nz + 1):
    row = []
    t = iz / nz
    z = z0 + (z1 - z0) * t
    w = W * (0.82 + 0.18 * min(1, t * 2.5))
    for ix in range(nx + 1):
        x = -w + 2 * w * ix / nx
        y = 0.032 * (x / W) ** 2 - 0.004 * t
        row.append(bm.verts.new(B(x, y, z)))
    grid.append(row)
for iz in range(nz):
    for ix in range(nx):
        bm.faces.new([grid[iz][ix], grid[iz][ix + 1], grid[iz + 1][ix + 1], grid[iz + 1][ix]])
bm.to_mesh(me); bm.free()
blade = bpy.data.objects.new("Blade", me); bpy.context.scene.collection.objects.link(blade)
sol = blade.modifiers.new("sol", 'SOLIDIFY'); sol.thickness = 0.006
keep(blade, SOOT)
box((0, 0.0, 0.985), (0.25, 0.007, 0.012), RUST, bev=0.0)               # paslı uç
box((0, 0.004, 0.73), (0.06, 0.012, 0.06), IRON, bev=0.003)             # yuva-ağız bağlantısı
ball((0.0, 0.03, 0.67), 0.025, RAG, s=(1.2, 0.8, 1.0))                   # sapa bağlı kırmızı bez
box((0.012, 0.0, 0.62), (0.012, 0.07, 0.03), RAG, bev=0.004, rot=(0.3, 0, 0.4))
finish("Melee_Shovel", -0.45)

# =====================================================================
# 2) İNGİLİZ ANAHTARI (Makinist) ~0.52 m
# =====================================================================
prism_xz([(-0.17, -0.016), (0.20, -0.02), (0.22, -0.026), (0.22, 0.026), (0.20, 0.02), (-0.17, 0.016)],
         -0.011, 0.011, RED, "Handle", bev=0.003)
for k in range(8):                                                      # deri kabza sargısı
    z = -0.15 + k * 0.02
    box((0, 0, z), (0.04, 0.03, 0.017), LEATH, bev=0.004)
torus((0, 0, -0.185), 0.016, 0.006, STEEL, axis='y')                    # askı halkası
box((-0.03, 0, 0.29), (0.03, 0.03, 0.16), STEEL, bev=0.004)             # gövde (sırt)
box((0.022, 0, 0.36), (0.11, 0.03, 0.035), STEEL, bev=0.004)            # sabit çene
box((0.022, 0, 0.285), (0.11, 0.03, 0.03), IRON, bev=0.004)             # oynar çene
cyl((-0.012, 0, 0.225), (-0.012, 0, 0.255), 0.02, BRASS, verts=18)      # ayar çarkı
for k in range(9):
    a = k * 2 * math.pi / 9
    box((-0.012 + math.cos(a) * 0.02, math.sin(a) * 0.02, 0.24), (0.005, 0.005, 0.028), BRASS, bev=0.0)
cyl((-0.03, 0, 0.2), (-0.03, 0, 0.27), 0.007, STEEL, verts=8)           # vida mili
box((0.07, 0.0161, 0.36), (0.02, 0.002, 0.02), RUST, bev=0.0)           # pas lekesi
box((0.0, 0.0115, 0.1), (0.018, 0.002, 0.05), BRASS, bev=0.0)           # pirinç damga
finish("Melee_Wrench", -0.1)

# =====================================================================
# 3) MAKAS LEVYESİ (Makasçı) ~0.95 m
# =====================================================================
segs = [(-0.30, 0.10, RED), (-0.10, 0.10, TAPE), (0.10, 0.25, RED), (0.25, 0.33, IRON), (0.33, 0.55, RED)]
cyl((0, 0, -0.30), (0, 0, 0.56), 0.0135, IRON, verts=6, smooth=False)
for z0, z1, m in segs:
    if m is TAPE:
        for k in range(int((z1 - z0) / 0.016)):
            z = z0 + k * 0.016
            cyl((0, 0, z), (0, 0, z + 0.014), 0.016 + (k % 2) * 0.0007, TAPE, verts=10)
    else:
        cyl((0, 0, z0), (0, 0, z1), 0.0142, m, verts=6, smooth=False)
# ön uç: hafif bükük yassı keski
prism_yz([(0.55, 0.012), (0.63, 0.002), (0.66, -0.012), (0.66, -0.018), (0.62, -0.012), (0.55, -0.012)], -0.016, 0.016, IRON, "Chisel", bev=0.002)
# arka: kaz boynu + çatallı pençe
arc = []
for k in range(9):
    a = math.radians(90 + k * 22)
    arc.append((0, -0.075 + math.sin(a) * 0.075, -0.30 + math.cos(a) * 0.075 - 0.0))
for a, b in zip(arc, arc[1:]):
    cyl(a, b, 0.0145, RED, verts=6, smooth=False)
end = arc[-1]
for s in (-1, 1):
    prism_yz([(end[2], end[1] + 0.01), (end[2] + 0.06, end[1] + 0.03), (end[2] + 0.065, end[1] + 0.022), (end[2], end[1] - 0.01)],
             s * 0.004, s * 0.016, IRON, "Claw", bev=0.001)
box((0.0145, 0, 0.0), (0.002, 0.012, 0.06), BRASS, bev=0.0)             # makasçı damgası
finish("Melee_Crowbar", 0.2)

# =====================================================================
# 4) SÜNGÜ (Nişancı) ~0.38 m — elde ya da tüfekte
# =====================================================================
for s in (-1, 1):
    prism_xz([(-0.095, s * 0.004), (0.0, s * 0.004), (0.0, s * 0.012), (-0.095, s * 0.012)], -0.016, 0.016, WOOD, "Grip", bev=0.003)
box((0, 0, -0.045), (0.009, 0.026, 0.095), IRON, bev=0.0)               # tang
for z in (-0.07, -0.025):
    cyl((-0.013, 0, z), (0.013, 0, z), 0.0045, BRASS, verts=8)          # perçinler
cyl((0, 0, -0.105), (0, 0, -0.092), 0.014, STEEL, verts=14)             # topuz
box((0, 0.012, 0.005), (0.016, 0.06, 0.012), STEEL, bev=0.002)           # balçak
torus((0, 0.035, 0.005), 0.0135, 0.0035, STEEL, axis='z')               # namlu halkası
prism_yz([(0.011, -0.011), (0.22, -0.009), (0.27, 0.0), (0.24, 0.006), (0.011, 0.011)], -0.0022, 0.0022, STEEL, "Blade", bev=0.0)
box((0, 0.0, 0.12), (0.0047, 0.004, 0.18), GROOVE, bev=0.0)              # oluk
box((0, -0.006, 0.2), (0.0048, 0.006, 0.03), RUST, bev=0.0)
finish("Melee_Bayonet", 0.5)

# ------------------------------------------------------------------ önizleme
scn = bpy.context.scene
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
for pos, e in (((1.0, 2.5, 1.5), 4.0), ((-1.5, 1.0, -1.0), 1.5)):
    ld = bpy.data.lights.new("L", 'SUN'); ld.energy = e
    lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
    lo.rotation_mode = 'QUATERNION'; lo.rotation_quaternion = (B(0, 0, 0) - B(*pos)).to_track_quat('-Z', 'Y')
scn.world = scn.world or bpy.data.worlds.new("W")
scn.world.use_nodes = True
bg = scn.world.node_tree.nodes.get("Background")
if bg: bg.inputs[0].default_value = (0.32, 0.33, 0.36, 1); bg.inputs[1].default_value = 0.8
scn.render.resolution_x, scn.render.resolution_y = 1280, 900
cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
cam.location = B(0.05, 1.5, 0.25)
cam.rotation_mode = 'QUATERNION'; cam.rotation_quaternion = (B(0.05, 0, 0.25) - cam.location).to_track_quat('-Z', 'Y')
cd.type = 'ORTHO'; cd.ortho_scale = 1.6; scn.camera = cam
scn.render.filepath = os.path.join(PREV, "melee_all.png")
bpy.ops.render.render(write_still=True)
cam.location = B(0.9, 0.6, 1.1); cd.type = 'PERSP'; cd.lens = 40
cam.rotation_quaternion = (B(0.05, 0, 0.25) - cam.location).to_track_quat('-Z', 'Y')
scn.render.filepath = os.path.join(PREV, "melee_persp.png")
bpy.ops.render.render(write_still=True)
print("BRAKEMAN melee OK")
