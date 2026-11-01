# BRAKEMAN açılış logosu (altın at-ejderha) — Blender 5.x, bpy ile arka planda çalışır.
#  1) logo_paths.json (OpenCV ile çizilen 18 altın parça + delikler) → kalın, kenarı pahlı altın parçalar
#  2) animasyon: parçalar sarmal boyunca, kafadan kuyruğa sırayla derinlikten dönerek gelip yerine oturur,
#     sonra altının üstünden ışık süzülür, közler havada uçuşur, kamera yavaşça yaklaşır.
#  3) Cycles ile PNG kareler (ffmpeg ile mp4'e çevrilir).
# Kullanım: python logo_anim.py <logo_paths.json> <çıktı klasörü> [genişlik yükseklik örnek başkare sonkare]
import sys, os, json, math, random
import bpy
from mathutils import Vector, Euler

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]   # blender --python x.py -- ...
PATHS, OUT = ARGS[0], ARGS[1]
W = int(ARGS[2]) if len(ARGS) > 2 else 1920
H = int(ARGS[3]) if len(ARGS) > 3 else 1080
SAMPLES = int(ARGS[4]) if len(ARGS) > 4 else 24
F0 = int(ARGS[5]) if len(ARGS) > 5 else 1
F1 = int(ARGS[6]) if len(ARGS) > 6 else 150
GPU = (ARGS[7] if len(ARGS) > 7 else "cpu").upper()     # cpu / optix / cuda / hip
os.makedirs(OUT, exist_ok=True)

FPS, END = 24, 150
IMG, C = 1254.0, 627.0
SCALE = 4.2 / IMG            # logo yaklaşık 4.2 birim

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene
scn.render.engine = 'CYCLES'
scn.cycles.device = 'CPU'
if GPU != "CPU":
    try:
        prefs = bpy.context.preferences.addons['cycles'].preferences
        prefs.compute_device_type = GPU
        prefs.get_devices()
        for d in prefs.devices: d.use = d.type != 'CPU'
        scn.cycles.device = 'GPU'
        print("GPU:", [d.name for d in prefs.devices if d.use], flush=True)
    except Exception as ex:
        print("GPU yok, CPU ile:", ex, flush=True)
scn.cycles.samples = SAMPLES
scn.cycles.use_denoising = True
scn.cycles.max_bounces = 4
scn.cycles.glossy_bounces = 3
scn.cycles.transparent_max_bounces = 2
scn.render.resolution_x, scn.render.resolution_y = W, H
scn.render.fps = FPS
scn.frame_start, scn.frame_end = 1, END
scn.render.image_settings.file_format = 'PNG'
scn.view_settings.view_transform = 'Standard'   # AgX altını soldurur; Standard doygun kalır
scn.view_settings.look = 'None'
scn.view_settings.exposure = -0.35

world = bpy.data.worlds.new("W"); scn.world = world
world.use_nodes = True
bg = world.node_tree.nodes.get("Background")
bg.inputs[0].default_value = (0.006, 0.0045, 0.003, 1); bg.inputs[1].default_value = 1.0

# ---------------- malzemeler
def gold_mat(name, rough, col):
    m = bpy.data.materials.new(name); m.use_nodes = True
    p = m.node_tree.nodes.get("Principled BSDF")
    p.inputs["Base Color"].default_value = col
    p.inputs["Metallic"].default_value = 1.0
    p.inputs["Roughness"].default_value = rough
    return m
GOLD = gold_mat("Gold", 0.3, (1.0, 0.58, 0.14, 1))
GOLD_EDGE = gold_mat("GoldEdge", 0.18, (1.0, 0.68, 0.24, 1))
EMBER = bpy.data.materials.new("Ember"); EMBER.use_nodes = True
nt = EMBER.node_tree; nt.nodes.clear()
em = nt.nodes.new("ShaderNodeEmission"); em.inputs[0].default_value = (1.0, 0.32, 0.05, 1); em.inputs[1].default_value = 10
out = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(em.outputs[0], out.inputs[0])

# ---------------- logo parçaları
data = json.load(open(PATHS))
pieces = []
for idx, isl in enumerate(data):
    cu = bpy.data.curves.new(f"P{idx}", 'CURVE')
    cu.dimensions = '2D'; cu.fill_mode = 'BOTH'
    cu.extrude = 0.075; cu.bevel_depth = 0.018; cu.bevel_resolution = 3
    cu.resolution_u = 1
    pts_all = []
    for poly in [isl["outer"]] + isl["holes"]:
        sp = cu.splines.new('POLY'); sp.points.add(len(poly) - 1)
        for k, (x, y) in enumerate(poly):
            X, Y = (x - C) * SCALE, -(y - C) * SCALE
            sp.points[k].co = (X, Y, 0, 1); pts_all.append((X, Y))
        sp.use_cyclic_u = True
    ob = bpy.data.objects.new(f"Piece{idx}", cu)
    scn.collection.objects.link(ob)
    cu.materials.append(GOLD); cu.materials.append(GOLD_EDGE)
    # merkez: noktaların ortalaması → nesne orijini oraya (dönüş parçanın kendi etrafında olsun)
    cx = sum(p[0] for p in pts_all) / len(pts_all); cy = sum(p[1] for p in pts_all) / len(pts_all)
    for sp in cu.splines:
        for p in sp.points: p.co = (p.co[0] - cx, p.co[1] - cy, 0, 1)
    ob.location = (cx, cy, 0)
    pieces.append({"ob": ob, "home": Vector((cx, cy, 0)), "area": isl["area"]})

# kenar (pah) yüzeylerine ikinci malzeme: eğri → mesh'e çevirip normali öne bakmayan yüzlere ata
for pc in pieces:
    ob = pc["ob"]
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects: o.select_set(False)
    ob.select_set(True)
    bpy.ops.object.convert(target='MESH')
    me = ob.data
    for poly in me.polygons:
        poly.material_index = 0 if poly.normal.z > 0.97 else 1
        poly.use_smooth = poly.normal.z <= 0.97
    pc["ob"] = ob

# sıra: kafadan (sağ üst) başlayıp saat yönünde sarmal (kuyruk en son)
head = math.atan2(0.9, 0.9)
def order_key(pc):
    a = math.atan2(pc["home"].y, pc["home"].x)
    return (head - a) % (2 * math.pi)
pieces.sort(key=order_key)
for r, pc in enumerate(pieces):
    pc["start"] = 10 + r * 3.4
    pc["dur"] = 26.0
    rng = random.Random(r * 7 + 3)
    pc["spin"] = rng.uniform(-50, 50)
    pc["tilt"] = (rng.uniform(-35, 35), rng.uniform(-35, 35))

# ---------------- közler
embers = []
rng = random.Random(5)
for i in range(46):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1)
    e = bpy.context.active_object; e.name = f"Ember{i}"
    e.data.materials.append(EMBER)
    e.visible_shadow = False
    embers.append({"ob": e, "x": rng.uniform(-4.8, 4.8), "z": rng.uniform(-3.0, -0.6), "y0": rng.uniform(-4.5, 3.5),
                   "v": rng.uniform(0.25, 0.6), "r": rng.uniform(0.014, 0.034), "ph": rng.uniform(0, 6.28)})

# ---------------- ışıklar
def area(name, loc, rot, size, power, col=(1, 0.92, 0.8)):
    L = bpy.data.lights.new(name, 'AREA'); L.size = size; L.energy = power; L.color = col
    o = bpy.data.objects.new(name, L); o.location = loc; o.rotation_euler = Euler([math.radians(a) for a in rot])
    scn.collection.objects.link(o); return o
key = area("Key", (-3.5, 4.0, 7.5), (-28, -22, 0), 6.0, 900)
fill = area("Fill", (5.0, -3.0, 6.0), (25, 35, 0), 5.0, 260, (1, 0.85, 0.65))
rim = area("Rim", (0, 0, -3.0), (180, 0, 0), 8.0, 300, (1, 0.6, 0.3))
sweep = area("Sweep", (-8, 0, 4.0), (0, 0, 0), 1.2, 0)
sweep.data.shape = 'RECTANGLE'; sweep.data.size = 0.6; sweep.data.size_y = 9.0

# ---------------- kamera
cam_d = bpy.data.cameras.new("Cam"); cam_d.lens = 50
cam = bpy.data.objects.new("Cam", cam_d); scn.collection.objects.link(cam); scn.camera = cam

def smooth(t): t = min(1, max(0, t)); return t * t * (3 - 2 * t)
def back_out(t, s=1.6):
    t = min(1, max(0, t)) - 1
    return t * t * ((s + 1) * t + s) + 1

def pose(frame):
    f = float(frame)
    for pc in pieces:
        t = (f - pc["start"]) / pc["dur"]
        ob = pc["ob"]
        if t <= 0:
            ob.hide_render = True; ob.scale = (0.001,) * 3; continue
        ob.hide_render = False
        e = back_out(t); k = smooth(t)
        h = pc["home"]
        radial = Vector((h.x, h.y, 0)); radial = radial.normalized() if radial.length > 1e-4 else Vector((0, 1, 0))
        ob.location = h + radial * (1 - k) * 1.4 + Vector((0, 0, (1 - k) * -2.6))
        sc = max(0.001, min(1.0, e)) if t < 1 else 1.0
        ob.scale = (sc, sc, sc)
        ob.rotation_euler = Euler((math.radians(pc["tilt"][0] * (1 - k)), math.radians(pc["tilt"][1] * (1 - k)),
                                   math.radians(pc["spin"] * (1 - e))))
    # ışık süzülmesi (altının üstünden geçen parlak şerit)
    s = smooth((f - 86) / 40)
    sweep.location = (-7 + 14 * s, 1.0, 3.2)
    sweep.rotation_euler = Euler((0, math.radians(-25 + 50 * s), math.radians(18)))
    sweep.data.energy = 0 if f < 84 or f > 128 else 950 * math.sin(math.pi * s)
    # anahtar ışık parçalar oturdukça açılır
    key.data.energy = 250 + 650 * smooth((f - 8) / 70)
    # kamera: yavaş yaklaşma + hafif dönüş
    z = 13.4 - 1.8 * smooth(f / END)
    cam.location = (0.35 * math.sin(f / END * 1.2), -0.25, z)
    cam.rotation_euler = Euler((math.radians(1.2), math.radians(-1.6 * math.sin(f / END * 1.2)), math.radians(-1.5 + 1.5 * f / END)))
    # közler: alttan yukarı süzülür, yanıp söner
    tt = f / FPS
    for em_ in embers:
        o = em_["ob"]
        y = em_["y0"] + em_["v"] * tt
        y = (y + 4.5) % 8.5 - 4.5
        o.location = (em_["x"] + 0.15 * math.sin(tt * 1.3 + em_["ph"]), y, em_["z"])
        fl = 0.55 + 0.45 * math.sin(tt * 5 + em_["ph"] * 3)
        rr = em_["r"] * fl * smooth(f / 30)
        o.scale = (max(rr, 1e-4),) * 3

def handler(scene, *_):
    pose(scene.frame_current)
bpy.app.handlers.frame_change_pre.append(handler)

for f in range(F0, F1 + 1):
    scn.frame_set(f)
    pose(f)
    scn.render.filepath = os.path.join(OUT, f"logo_{f:04d}.png")
    bpy.ops.render.render(write_still=True)
    print("frame", f, flush=True)
