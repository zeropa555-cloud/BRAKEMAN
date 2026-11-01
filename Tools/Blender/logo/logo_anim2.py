# BRAKEMAN açılış logosu (altın at-ejderha) — Blender 5.x, bpy ile arka planda çalışır.
#  1) logo_paths.json (OpenCV ile çizilen 18 altın parça + delikler) → kalın, kenarı pahlı altın parçalar
#  2) animasyon: parçalar sarmal boyunca, kafadan kuyruğa sırayla derinlikten dönerek gelip yerine oturur,
#     sonra altının üstünden ışık süzülür, közler havada uçuşur, kamera yavaşça yaklaşır.
#  3) Cycles ile PNG kareler (ffmpeg ile mp4'e çevrilir).
#  4) (v2) altında VARKHUN yazısı: soldan sağa yanan bir cephe ile belirir (kızgın turuncu → altın);
#     her karede yazının siluet maskesi de çıkar (mask_####.png) — alevler fire_post.py ile eklenir.
# Kullanım: python logo_anim.py <logo_paths.json> <çıktı klasörü> [genişlik yükseklik örnek başkare sonkare gpu font.ttf]
import sys, os, json, math, random
import bpy
from mathutils import Vector, Euler

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]   # blender --python x.py -- ...
PATHS, OUT = ARGS[0], ARGS[1]
W = int(ARGS[2]) if len(ARGS) > 2 else 1920
H = int(ARGS[3]) if len(ARGS) > 3 else 1080
SAMPLES = int(ARGS[4]) if len(ARGS) > 4 else 24
F0 = int(ARGS[5]) if len(ARGS) > 5 else 1
F1 = int(ARGS[6]) if len(ARGS) > 6 else 192
GPU = (ARGS[7] if len(ARGS) > 7 else "cpu").upper()     # cpu / optix / cuda / hip
FONT = ARGS[8] if len(ARGS) > 8 else os.path.join(os.path.dirname(PATHS), "fonts", "CinzelDecorative-Bold.ttf")
NAME = "VARKHUN"
LOGO_Y = 0.74          # logo yukarı, yazı altına
TEXT_Y = -2.62
IGNITE0, IGNITE1 = 100, 140   # yazının soldan sağa yanma cephesi (kare)
os.makedirs(OUT, exist_ok=True)

FPS, END = 24, 192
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
    ob.location = (cx, cy + LOGO_Y, 0)
    pieces.append({"ob": ob, "home": Vector((cx, cy + LOGO_Y, 0)), "area": isl["area"]})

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
    a = math.atan2(pc["home"].y - LOGO_Y, pc["home"].x)
    return (head - a) % (2 * math.pi)
pieces.sort(key=order_key)
for r, pc in enumerate(pieces):
    pc["start"] = 10 + r * 3.4
    pc["dur"] = 26.0
    rng = random.Random(r * 7 + 3)
    pc["spin"] = rng.uniform(-50, 50)
    pc["tilt"] = (rng.uniform(-35, 35), rng.uniform(-35, 35))

# ---------------- VARKHUN yazısı (yanarak beliren altın)
TXT = bpy.data.materials.new("NameGold"); TXT.use_nodes = True
tn = TXT.node_tree; tn.nodes.clear()
o_ = tn.nodes.new("ShaderNodeOutputMaterial")
pr = tn.nodes.new("ShaderNodeBsdfPrincipled")
pr.inputs["Base Color"].default_value = (1.0, 0.58, 0.14, 1); pr.inputs["Metallic"].default_value = 1.0; pr.inputs["Roughness"].default_value = 0.28
pr.inputs["Emission Color"].default_value = (1.0, 0.33, 0.06, 1)
tc = tn.nodes.new("ShaderNodeTexCoord")
sep = tn.nodes.new("ShaderNodeSeparateXYZ"); tn.links.new(tc.outputs["Object"], sep.inputs[0])
noi = tn.nodes.new("ShaderNodeTexNoise"); noi.inputs["Scale"].default_value = 3.5; noi.inputs["Detail"].default_value = 4
tn.links.new(tc.outputs["Object"], noi.inputs["Vector"])
FRONT = tn.nodes.new("ShaderNodeValue"); FRONT.label = "front"; FRONT.outputs[0].default_value = -10
def mnode(op, a=None, b=None, v1=None):
    n = tn.nodes.new("ShaderNodeMath"); n.operation = op
    if a is not None: tn.links.new(a, n.inputs[0])
    if b is not None: tn.links.new(b, n.inputs[1])
    if v1 is not None: n.inputs[1].default_value = v1
    return n
# yamuk cephe: d = front - (x + (noise-0.5)*0.5)
nz = mnode('SUBTRACT', noi.outputs["Fac"], None, 0.5); nz2 = mnode('MULTIPLY', nz.outputs[0], None, 0.55)
xs = mnode('ADD', sep.outputs[0], nz2.outputs[0])
d = mnode('SUBTRACT', FRONT.outputs[0], xs.outputs[0])
vis = mnode('GREATER_THAN', d.outputs[0], None, 0.0)                       # cephenin gerisi görünür
heat = mnode('MULTIPLY', d.outputs[0], None, -2.2); heat = mnode('EXPONENT', heat.outputs[0])   # cepheye yakın = kızgın
heat = mnode('MULTIPLY', heat.outputs[0], vis.outputs[0]); HEATK = mnode('MULTIPLY', heat.outputs[0], None, 9.0)
tn.links.new(HEATK.outputs[0], pr.inputs["Emission Strength"])
tr = tn.nodes.new("ShaderNodeBsdfTransparent")
mix = tn.nodes.new("ShaderNodeMixShader")
tn.links.new(vis.outputs[0], mix.inputs[0]); tn.links.new(tr.outputs[0], mix.inputs[1]); tn.links.new(pr.outputs[0], mix.inputs[2])
tn.links.new(mix.outputs[0], o_.inputs[0])

tcu = bpy.data.curves.new("NameText", 'FONT')
tcu.body = NAME
try: tcu.font = bpy.data.fonts.load(FONT)
except Exception as ex: print("font yok:", ex)
tcu.align_x = 'CENTER'; tcu.align_y = 'CENTER'
tcu.size = 1.12; tcu.space_character = 1.06
tcu.extrude = 0.05; tcu.bevel_depth = 0.012; tcu.bevel_resolution = 2
TEXT = bpy.data.objects.new("NameText", tcu); scn.collection.objects.link(TEXT)
TEXT.location = (0, TEXT_Y, 0)
tcu.materials.append(TXT)
bpy.context.view_layer.objects.active = TEXT
for o in bpy.context.selected_objects: o.select_set(False)
TEXT.select_set(True)
bpy.ops.object.convert(target='MESH')
for p_ in TEXT.data.polygons: p_.use_smooth = p_.normal.z <= 0.97
TBB = [TEXT.matrix_world @ Vector(c) for c in TEXT.bound_box]
TXMIN = min(v.x for v in TBB) - TEXT.location.x - 0.3; TXMAX = max(v.x for v in TBB) - TEXT.location.x + 0.3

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
        radial = Vector((h.x, h.y - LOGO_Y, 0)); radial = radial.normalized() if radial.length > 1e-4 else Vector((0, 1, 0))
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
    fr = TXMIN + (TXMAX - TXMIN) * smooth((f - IGNITE0) / (IGNITE1 - IGNITE0))
    FRONT.outputs[0].default_value = fr if f >= IGNITE0 else -50
    z = 19.6 - 1.7 * smooth(f / END)
    cam.location = (0.3 * math.sin(f / END * 1.2), -0.5, z)
    cam.rotation_euler = Euler((0.0, math.radians(-1.6 * math.sin(f / END * 1.2)), math.radians(-1.2 + 1.2 * f / END)))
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

MASKING = [False]
def handler(scene, *_):
    if not MASKING[0]: pose(scene.frame_current)
bpy.app.handlers.frame_change_pre.append(handler)

from bpy_extras.object_utils import world_to_camera_view
meta = {}
def render_mask(f):
    # yazının siluet maskesi: Workbench, düz beyaz, diğer her şey gizli
    hidden = []
    for o in scn.objects:
        if o != TEXT and o.type in ('MESH', 'CURVE', 'LIGHT') and not o.hide_render:
            o.hide_render = True; hidden.append(o)
    eng = scn.render.engine
    scn.render.engine = 'BLENDER_WORKBENCH'
    sh = scn.display.shading
    sh.light = 'FLAT'; sh.color_type = 'SINGLE'; sh.single_color = (1, 1, 1)
    sh.background_type = 'WORLD'
    wc = world.color[:]; world.color = (0, 0, 0)
    vt = scn.view_settings.view_transform; scn.view_settings.view_transform = 'Standard'
    ex = scn.view_settings.exposure; scn.view_settings.exposure = 0
    scn.render.filepath = os.path.join(OUT, f"mask_{f:04d}.png")
    MASKING[0] = True
    bpy.ops.render.render(write_still=True)
    MASKING[0] = False
    scn.view_settings.view_transform = vt; scn.view_settings.exposure = ex
    world.color = wc
    scn.render.engine = eng
    for o in hidden: o.hide_render = False

for f in range(F0, F1 + 1):
    scn.frame_set(f)
    pose(f)
    scn.render.filepath = os.path.join(OUT, f"logo_{f:04d}.png")
    bpy.ops.render.render(write_still=True)
    if f >= IGNITE0 - 4:
        render_mask(f)
        fx = FRONT.outputs[0].default_value
        p = world_to_camera_view(scn, cam, Vector((TEXT.location.x + fx, TEXT_Y, 0)))
        meta[f] = {"front_u": p.x}
    print("frame", f, flush=True)
import json as _j
mp = os.path.join(OUT, "front.json")
old = _j.load(open(mp)) if os.path.exists(mp) else {}
old.update({str(k): v for k, v in meta.items()})
_j.dump(old, open(mp, "w"))
