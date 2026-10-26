# BRAKEMAN: lokomotif bacası dumanı — low-poly "pamuk" duman topakları (parçacık mesh'i olarak kullanılır).
#   Smoke_Puff_A/B/C : ~1 m çaplı, gürültüyle şişirilmiş yumru bulutlar (yumuşak gölgeli, altı biraz basık)
#   Smoke_Ember      : küçük köşeli kor parçası (bacadan uçuşan kıvılcım)
# Hepsi tek FBX: Art/Models/Fx/Fx_Smoke.fbx (Unity'de alt-mesh olarak okunur). Kök = topak merkezi.
import bpy, bmesh, os, math, random
from mathutils import Vector, noise

OUT = globals().get("OUT_DIR", r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Fx")
os.makedirs(OUT, exist_ok=True)
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)

def mat(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = 1.0
    m.diffuse_color = (*rgb, 1)
    return m

SMOKE = mat("SmokeGrey", (0.75, 0.75, 0.75))
EMBER = mat("EmberGlow", (1.0, 0.5, 0.15))

def puff(name, seed, lumps):
    """Birkaç yumru küreden oluşan, gürültüyle şişirilmiş tek parça bulut."""
    random.seed(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=0.5)
    centers = [(Vector((0, 0, 0)), 0.42)]
    for i in range(lumps):
        d = Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-0.3, 1))).normalized()
        centers.append((d * random.uniform(0.38, 0.52), random.uniform(0.24, 0.36)))
    off = Vector((seed * 3.1, seed * 1.7, seed * 2.3))
    for v in bm.verts:
        dirv = v.co.normalized()
        # yön boyunca en dıştaki yumru yüzeyine it
        r = 0.0
        for c, cr in centers:
            # ışın (0'dan dirv yönünde) ile küre (c, cr) kesişimi: en uzak t
            b = dirv.dot(c); cc = c.length_squared - cr * cr
            disc = b * b - cc
            if disc >= 0: r = max(r, b + math.sqrt(disc))
        r = max(r, 0.35)
        n = noise.noise(dirv * 2.2 + off) * 0.05 + noise.noise(dirv * 6.0 + off) * 0.03
        p = dirv * (r + n)
        if p.z < -0.18: p.z = -0.18 + (p.z + 0.18) * 0.35          # altı basık
        v.co = p
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for poly in me.polygons: poly.use_smooth = True
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(SMOKE)
    # 1 m çapa ölçekle
    dims = max(o.dimensions); s = 1.0 / dims
    for v in me.vertices: v.co *= s
    return o

def ember(name):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.5)
    for v in bm.verts: v.co *= Vector((1.0, 0.7, 0.55))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(EMBER)
    return o

objs = [puff("Smoke_Puff_A", 1, 5), puff("Smoke_Puff_B", 2, 7), puff("Smoke_Puff_C", 3, 4), ember("Smoke_Ember")]
bpy.ops.object.select_all(action='DESELECT')
for o in objs: o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Fx_Smoke.fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                         bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)
# önizleme yerleşimi
for i, o in enumerate(objs): o.location = (i * 1.4, 0, 0)
print("BRAKEMAN smoke OK", [(o.name, len(o.data.polygons)) for o in objs])
