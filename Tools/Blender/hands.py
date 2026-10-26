# BRAKEMAN: birinci şahıs el (sağ el; sol el Unity'de aynalanır) — merdivende görünür.
# Unity ekseni: kök = bilek, parmaklar +z yönünde, avuç içi -y. Deri eldiven + koyu kol + yıpranmış manşet.
import bpy, os, math
from mathutils import Vector
OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Weapons"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\weapon_preview"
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
GLOVE = mat("HGlove", (0.2, 0.11, 0.05), 0.0, 0.6)
GLOVE2 = mat("HGloveDark", (0.1, 0.055, 0.03), 0.0, 0.65)
SLEEVE = mat("HSleeve", (0.08, 0.085, 0.09), 0.0, 0.9)
CUFF = mat("HCuff", (0.3, 0.06, 0.05), 0.0, 0.9)
P = []
def keep(o, m, bev=0.0):
    o.data.materials.clear(); o.data.materials.append(m)
    if bev:
        mod = o.modifiers.new("b", 'BEVEL'); mod.width = bev; mod.segments = 2
    for p in o.data.polygons: p.use_smooth = True
    P.append(o); return o
def box(c, s, m, bev=0.006, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c)); o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1]); o.rotation_euler = rot
    bpy.ops.object.transform_apply(rotation=True, scale=True); return keep(o, m, bev)
def cyl(p0, p1, r, m, r2=None, v=14):
    a, b = B(*p0), B(*p1); d = b - a
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=d.length, location=(a + b) / 2)
    else: bpy.ops.mesh.primitive_cone_add(vertices=v, radius1=r, radius2=r2, depth=d.length, location=(a + b) / 2)
    o = bpy.context.active_object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True); return keep(o, m)
def ball(c, r, m, s=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=6, radius=r, location=B(*c)); o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1]); bpy.ops.object.transform_apply(scale=True); return keep(o, m)
cyl((0, 0, -0.34), (0, 0, -0.02), 0.042, SLEEVE, r2=0.036)            # kol
cyl((0, 0, -0.06), (0, 0, -0.015), 0.04, CUFF)                         # manşet
cyl((0, 0, -0.02), (0, 0, 0.02), 0.033, GLOVE2)                        # bilek
box((0, 0, 0.06), (0.085, 0.032, 0.095), GLOVE, 0.012)                 # avuç
for i, x in enumerate((-0.03, -0.01, 0.01, 0.03)):                     # kıvrık parmaklar (basamağı kavrar)
    L = 0.042 - abs(x) * 0.25
    p0 = (x, 0.0, 0.105); p1 = (x, -0.012, 0.105 + L); p2 = (x, -0.038, 0.105 + L + 0.012); p3 = (x, -0.055, 0.11 + L * 0.5)
    for a, b in ((p0, p1), (p1, p2), (p2, p3)):
        cyl(a, b, 0.0095, GLOVE, v=10)
    for q in (p1, p2): ball(q, 0.0098, GLOVE)
cyl((0.042, -0.006, 0.04), (0.06, -0.02, 0.085), 0.011, GLOVE, v=10)   # baş parmak
cyl((0.06, -0.02, 0.085), (0.05, -0.04, 0.115), 0.01, GLOVE, v=10)
box((0, 0.017, 0.05), (0.06, 0.004, 0.05), GLOVE2, 0.004)              # dikiş yaması
bpy.ops.object.select_all(action='DESELECT')
for o in P:
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
    o.select_set(False)
for o in P: o.select_set(True)
bpy.context.view_layer.objects.active = P[0]; bpy.ops.object.join()
ob = bpy.context.active_object; ob.name = ob.data.name = "FP_Hand"
bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "FP_Hand.fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                         bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)
scn = bpy.context.scene
for o in list(scn.objects):
    if o.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(o, do_unlink=True)
ld = bpy.data.lights.new("L", 'SUN'); ld.energy = 4; lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo); lo.rotation_euler = (0.7, 0.3, 0.6)
cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
cam.location = B(0.25, 0.18, 0.25); cam.rotation_mode = 'QUATERNION'
cam.rotation_quaternion = (B(0, 0, 0.03) - cam.location).to_track_quat('-Z', 'Y'); cd.lens = 45; cd.clip_start = 0.01; scn.camera = cam
scn.render.resolution_x, scn.render.resolution_y = 900, 700
scn.render.filepath = os.path.join(PREV, "fp_hand.png"); bpy.ops.render.render(write_still=True)
print("BRAKEMAN hands OK")
