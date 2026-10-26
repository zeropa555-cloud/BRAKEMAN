# BRAKEMAN: tüfek mermisi — uçan kurşun (Ammo_Bullet) + atılan boş kovan (Ammo_Casing).
# Unity ekseni: z ileri (kurşunun ucu +z), kök = ortası. Gerçek ölçü (~.44 levyeli tüfek fişeği).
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
BRASS = mat("ABrass", (0.7, 0.5, 0.16), 0.95, 0.28)
COPPER = mat("ACopper", (0.62, 0.3, 0.14), 0.95, 0.3)
LEAD = mat("ALead", (0.3, 0.3, 0.32), 0.6, 0.5)
DARK = mat("APrimer", (0.25, 0.2, 0.12), 0.9, 0.4)
P = []
def keep(o, m):
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = True
    P.append(o); return o
def cyl(z0, z1, r, m, r2=None, v=16):
    a, b = B(0, 0, z0), B(0, 0, z1); d = b - a
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=d.length, location=(a + b) / 2)
    else: bpy.ops.mesh.primitive_cone_add(vertices=v, radius1=r, radius2=r2, depth=d.length, location=(a + b) / 2)
    o = bpy.context.active_object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True); return keep(o, m)
def finish(name, dx):
    global P
    bpy.ops.object.select_all(action='DESELECT')
    for o in P: o.select_set(True)
    bpy.context.view_layer.objects.active = P[0]; bpy.ops.object.join()
    ob = bpy.context.active_object; ob.name = ob.data.name = name
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                             bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)
    ob.location = B(dx, 0, 0); P = []; return ob
# kurşun: bakır gömlekli, yuvarlak burunlu
cyl(-0.009, 0.004, 0.0053, COPPER)
cyl(0.004, 0.012, 0.0053, COPPER, r2=0.0028)
bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, radius=0.0029, location=B(0, 0, 0.0118)); keep(bpy.context.active_object, LEAD)
cyl(-0.0095, -0.009, 0.0046, LEAD)
finish("Ammo_Bullet", -0.03)
# boş kovan: dip kenarı, kapsül, hafif daralan ağız
cyl(-0.016, -0.0145, 0.0066, BRASS, v=20)
cyl(-0.0145, -0.012, 0.0056, BRASS, v=20)
cyl(-0.012, 0.012, 0.0062, BRASS, r2=0.0058, v=20)
cyl(0.012, 0.016, 0.0057, BRASS, v=20)
cyl(-0.0162, -0.016, 0.002, DARK, v=12)
finish("Ammo_Casing", 0.03)
scn = bpy.context.scene
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
ld = bpy.data.lights.new("L", 'SUN'); ld.energy = 4; lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
lo.rotation_euler = (0.8, 0.2, 0.5)
cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
cam.location = B(0.0, 0.05, 0.12); cam.rotation_mode = 'QUATERNION'
cam.rotation_quaternion = (B(0, 0, 0) - cam.location).to_track_quat('-Z', 'Y'); cd.lens = 50; cd.clip_start = 0.001; scn.camera = cam
scn.render.resolution_x, scn.render.resolution_y = 1000, 600
scn.render.filepath = os.path.join(PREV, "ammo.png"); bpy.ops.render.render(write_still=True)
print("BRAKEMAN ammo OK")
