# BRAKEMAN: yolcuların yeni görünüşü ("sevimli ama karanlık" — yorgun göçmen yolcular).
# 1) Her yolcu karakteri için giyilebilir eşyalar (gear.py ile aynı sistem: "G__<Kemik>__<tür>_<nn>"):
#    kafa: kasket / bere / melon şapka / başörtüsü / sargı bezi; boyun: atkı; gövde: tahliye etiketi /
#    omuz çantası / omuza sarılmış battaniye. Unity her yolcu için rastgele birkaç tanesini bırakır.
# 2) Yanlarına konan eşyalar (ayrı FBX): bavul, bohça, sepet, oyuncak ayı, fener, kuş kafesi.
import bpy, bmesh, math, os, json, random
from mathutils import Vector, Matrix

GEAR_SRC = r"D:\indirilenler\BRAKEMAN_Assets\tools\gear.py"
exec(open(GEAR_SRC, encoding="utf-8").read().split("def gear_makinist")[0])
_g = open(GEAR_SRC, encoding="utf-8").read()
exec("def render" + _g.split("def render")[1].split("# ------------------------------------------------------------------ ana")[0])

OUT = ROOT + r"\PassengerGear"
PROP_OUT = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Passenger"
PREV = r"D:\indirilenler\BRAKEMAN_Assets\passenger_preview"
for d in (OUT, PROP_OUT, PREV): os.makedirs(d, exist_ok=True)

CHARS = ["Casual_Male", "Casual_Female", "Casual2_Male", "Casual2_Female", "Casual3_Male", "Casual3_Female",
         "OldClassy_Male", "OldClassy_Female", "Suit_Male", "Suit_Female", "Casual_Bald",
         "Doctor_Male_Young", "Doctor_Female_Young", "Doctor_Male_Old"]

def pmats():
    return dict(
        MUSTARD=mat("PWoolMustard", (0.36, 0.25, 0.06), 0.0, 0.95),
        WINE=mat("PWoolWine", (0.25, 0.05, 0.07), 0.0, 0.95),
        MOSS=mat("PWoolMoss", (0.12, 0.16, 0.08), 0.0, 0.95),
        SLATE=mat("PWoolSlate", (0.12, 0.14, 0.17), 0.0, 0.95),
        FELT=mat("PFelt", (0.05, 0.045, 0.045), 0.0, 0.85),
        BANDAGE=mat("PBandage", (0.62, 0.58, 0.5), 0.0, 0.9),
        BLOOD=mat("PBlood", (0.28, 0.02, 0.02), 0.0, 0.6),
        PAPER=mat("PPaper", (0.6, 0.54, 0.4), 0.0, 0.9),
        LEATH=mat("PLeather", (0.2, 0.1, 0.05), 0.0, 0.6),
        LEATH2=mat("PLeatherDark", (0.08, 0.045, 0.03), 0.0, 0.65),
        BRASS=mat("PBrass", (0.5, 0.35, 0.12), 0.9, 0.4),
        CLOTH=mat("PCloth", (0.3, 0.24, 0.16), 0.0, 0.95),
        PATCH=mat("PPatch", (0.18, 0.2, 0.26), 0.0, 0.95),
        FUR=mat("PFur", (0.3, 0.18, 0.09), 0.0, 0.95),
        BUTTON=mat("PButton", (0.02, 0.02, 0.02), 0.2, 0.3),
        WICKER=mat("PWicker", (0.35, 0.24, 0.11), 0.0, 0.85),
        METAL=mat("PMetal", (0.12, 0.12, 0.13), 0.8, 0.5),
        GLOW=mat("PGlow", (1.0, 0.7, 0.35), 0.0, 0.3, emit=(1.0, 0.6, 0.25)),
        BIRD=mat("PBird", (0.7, 0.55, 0.12), 0.0, 0.7),
    )

WOOLS = ("MUSTARD", "WINE", "MOSS", "SLATE")

def gdome(F, a, b, c, rx, ry, rz, m, bone, seg=24, extra=None):
    """Yarım küre (alt açık), çerçevede (a,b,c) noktasına."""
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=seg // 2, radius=1)
    o = bpy.context.active_object
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -1e-4], context='VERTS')
    bm.to_mesh(o.data); bm.free()
    o.scale = (rx, ry, rz)
    bpy.ops.object.transform_apply(scale=True)
    mod = o.modifiers.new("sol", 'SOLIDIFY'); mod.thickness = 0.012; mod.offset = 1.0
    place(o, F, a, b, c, extra)
    return fin(o, m, bone)

def gs(F, a, b, c, m, bone, sx, sy, sz):
    return gsphere(F, a, b, c, 1.0, m, bone, sx=sx, sy=sy, sz=sz)

# ------------------------------------------------------------------ giyilebilir eşyalar
def head_frame(B, k):
    F, (rx, fy, uz) = B["Head"]
    H = uz[1] - uz[0]
    z = uz[0] + H * k
    return F, H, z, slab(F, z, HEAD_G, H * 0.04)

def it_cap(B, M, c, c2):
    F, H, z, (cx, cy, hw, hd, fr, bk) = head_frame(B, 0.70)
    gdome(F, cx, cy, z, hw * 1.12, hd * 1.14, H * 0.3, c, "Head")
    gs(F, cx, fr + H * 0.07, z + H * 0.01, c, "Head", hw * 0.8, H * 0.17, H * 0.025)    # siper
    gs(F, cx, cy, z + H * 0.3, c2, "Head", H * 0.035, H * 0.035, H * 0.025)              # tepe düğmesi

def it_beanie(B, M, c, c2):
    F, H, z, (cx, cy, hw, hd, fr, bk) = head_frame(B, 0.64)
    gdome(F, cx, cy, z, hw * 1.13, hd * 1.15, H * 0.4, c, "Head")
    gtorus(F, cx, cy, z, 1.0, H * 0.055, c, "Head", sx=hw * 1.16, sy=hd * 1.18)          # katlı kenar
    gs(F, cx, cy, z + H * 0.43, c2, "Head", H * 0.09, H * 0.09, H * 0.08)                # ponpon

def it_bowler(B, M, c, c2):
    F, H, z, (cx, cy, hw, hd, fr, bk) = head_frame(B, 0.80)
    gdome(F, cx, cy, z, hw * 1.08, hd * 1.08, H * 0.32, M["FELT"], "Head")
    gs(F, cx, cy, z, M["FELT"], "Head", hw * 1.55, hd * 1.55, H * 0.022)               # kenar
    gtorus(F, cx, cy, z + H * 0.035, 1.0, H * 0.028, c, "Head", sx=hw * 1.09, sy=hd * 1.09)  # bant

def it_hood(B, M, c, c2):
    F, H, z, (cx, cy, hw, hd, fr, bk) = head_frame(B, 0.6)
    gdome(F, cx, cy - hd * 0.15, z, hw * 1.2, hd * 1.18, H * 0.5, c, "Head")
    gs(F, cx, bk - H * 0.04, z - H * 0.06, c, "Head", H * 0.08, H * 0.07, H * 0.07)      # ense düğümü
    for s in (-1, 1):
        gbox(F, cx + s * H * 0.05, bk - H * 0.06, z - H * 0.22, H * 0.06, H * 0.03, H * 0.26, c, "Head", extra=tilt('f', s * 12))

def it_bandage(B, M, c, c2):
    F, H, z, (cx, cy, hw, hd, fr, bk) = head_frame(B, 0.62)
    gtorus(F, cx, cy, z, 1.0, H * 0.035, M["BANDAGE"], "Head", sx=hw * 1.04, sy=hd * 1.04)
    gtorus(F, cx, cy, z + H * 0.05, 1.0, H * 0.03, M["BANDAGE"], "Head", sx=hw * 1.02, sy=hd * 1.03, extra=tilt('r', 10))
    gs(F, cx + hw * 0.45, cy + hd * 0.9, z + H * 0.01, M["BLOOD"], "Head", H * 0.045, H * 0.02, H * 0.04)

def it_muffler(B, M, c, c2):
    Fn, _ = B["Neck"]
    ncx, ncy, nhw, nhd, nfr, nbk = ring(Fn, 0.0, NECK_G, 0.06, 1.2, 0.055, c, "Neck")
    gbox(Fn, ncx + nhw * 0.45, nfr + 0.04, -0.17, nhw * 0.5, 0.04, 0.3, c, "Neck", bev=0.015, extra=tilt('f', -6))
    for k in range(3):                                                                  # püskül
        gbox(Fn, ncx + nhw * (0.3 + k * 0.15), nfr + 0.045, -0.35, 0.02, 0.02, 0.06, c2, "Neck")

def it_tag(B, M, c, c2):
    Ft, (trx, tfy, tuz) = B["Torso"]
    th = tuz[1] - tuz[0]
    tz = tuz[1] - th * 0.32
    tcx, tcy, thw, thd, tfr, tbk = slab(Ft, tz, BODY_G, 0.08)
    x = tcx - thw * 0.45
    gbox(Ft, x, tfr + 0.012, tz, thw * 0.42, 0.012, thw * 0.3, M["PAPER"], "Torso", extra=tilt('f', 8))
    gbox(Ft, x, tfr + 0.02, tz + thw * 0.05, thw * 0.42, 0.004, thw * 0.05, M["BLOOD"], "Torso", extra=tilt('f', 8))
    gs(Ft, x, tfr + 0.022, tz + thw * 0.17, M["BRASS"], "Torso", 0.012, 0.008, 0.012)

def it_satchel(B, M, c, c2):
    Ft, (trx, tfy, tuz) = B["Torso"]
    tz = (tuz[0] + tuz[1]) / 2
    tcx, tcy, thw, thd, tfr, tbk = slab(Ft, tz, BODY_G, 0.12)
    for yy in (tfr + 0.02, tbk - 0.02):
        gbox(Ft, tcx, yy, tz, thw * 2.5, 0.025, 0.07, M["LEATH"], "Torso", extra=tilt('f', -40))
    Fh, _ = B["Hips"]
    hcx, hcy, hhw, hhd, hfr, hbk = slab(Fh, 0.0, HIP_G, 0.12)
    gbox(Fh, hcx + hhw * 1.12, hcy, 0.02, 0.1, hhd * 1.25, 0.26, M["LEATH"], "Hips", bev=0.02)
    gbox(Fh, hcx + hhw * 1.12 + 0.05, hcy, 0.1, 0.02, hhd * 1.27, 0.12, M["LEATH2"], "Hips", bev=0.005)
    gs(Fh, hcx + hhw * 1.12 + 0.065, hcy, 0.06, M["BRASS"], "Hips", 0.012, 0.02, 0.012)

def it_shawl(B, M, c, c2):
    Ft, (trx, tfy, tuz) = B["Torso"]
    th = tuz[1] - tuz[0]
    tcx, tcy, thw, thd, tfr, tbk = ring(Ft, tuz[1] - th * 0.08, BODY_G, 0.08, 1.14, th * 0.13, c, "Torso")
    gbox(Ft, tcx, tfr + 0.04, tuz[1] - th * 0.4, thw * 1.1, 0.04, th * 0.45, c, "Torso", bev=0.02, extra=tilt('r', -8))
    gbox(Ft, tcx, tbk - 0.05, tuz[1] - th * 0.35, thw * 1.9, 0.05, th * 0.6, c, "Torso", bev=0.02)
    for k in range(4):                                                                  # kenar çizgisi
        gbox(Ft, tcx - thw * 0.45 + k * thw * 0.3, tfr + 0.065, tuz[1] - th * 0.62, thw * 0.12, 0.01, 0.025, c2, "Torso")

ITEMS = [("cap", it_cap), ("beanie", it_beanie), ("bowler", it_bowler), ("hood", it_hood), ("bandage", it_bandage),
         ("muffler", it_muffler), ("tag", it_tag), ("satchel", it_satchel), ("shawl", it_shawl)]

report = {}
for char in CHARS:
    if not os.path.exists(os.path.join(SRC, char + ".fbx")): continue
    PARTS.clear()
    arm, meshes = load_char(char)
    M = pmats()
    B, right, fwd, up = body(arm, meshes)
    collect_verts(meshes)
    rng = random.Random(sum(map(ord, char)) * 7)
    keys = []
    for key, fn in ITEMS:
        start = len(PARTS)
        w1, w2 = rng.sample(WOOLS, 2)
        fn(B, M, M[w1], M[w2])
        keys += [key] * (len(PARTS) - start)
    objs = []
    for i, (o, bone) in enumerate(PARTS):
        bpy.ops.object.select_all(action='DESELECT')
        o.select_set(True); bpy.context.view_layer.objects.active = o
        for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.context.scene.cursor.location = bone_head(arm, bone)
        bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
        o.name = o.data.name = f"G__{bone}__{keys[i]}_{i:02d}"
        objs.append(o)
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"PGear_{char}.fbx"), use_selection=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             mesh_smooth_type='FACE', add_leaf_bones=False, object_types={'MESH'})
    bones = {}
    for n in ("Hips", "Head", "Fist.L", "Fist.R", "Neck", "Torso"):
        h = bone_head(arm, n)
        if h is not None: bones[n] = U(h)
    with open(os.path.join(OUT, f"PGear_{char}.json"), "w", encoding="utf-8") as f:
        json.dump({"character": char, "bones": bones}, f, indent=1)
    report[char] = len(objs)
    # önizleme (3 karakter): her birinde bir kombinasyon
    combos = {"Casual_Female": ("beanie", "muffler", "tag"), "OldClassy_Male": ("bowler", "satchel"),
              "Casual3_Female": ("hood", "shawl"), "Casual_Bald": ("bandage", "muffler")}
    if char in combos:
        for o in objs:
            k = o.name.split("__")[2].rsplit("_", 1)[0]
            o.hide_render = k not in combos[char]
        prev = mat("PrevBody", (0.55, 0.5, 0.45), 0.0, 0.7)
        for mm in meshes:
            for i in range(len(mm.data.materials)): mm.data.materials[i] = prev
        hz = bone_head(arm, "Head"); hp = bone_head(arm, "Hips")
        height = (hz - hp).length * 2.4
        render(char, f"pgear_{char}.png", right, fwd, (hz + hp) / 2 + Vector((0, 0, height * 0.12)), height)
print("BRAKEMAN passenger gear", report)

# ------------------------------------------------------------------ yanlarına konan eşyalar
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
bpy.context.scene.cursor.location = (0, 0, 0)
M = pmats()
def B3(x, y, z): return Vector((-x, -z, y))
Q = []
def pk(o, m, smooth=True, bev=0.0):
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = smooth
    if bev > 0:
        mod = o.modifiers.new("bev", 'BEVEL'); mod.width = bev; mod.segments = 2; mod.limit_method = 'ANGLE'
    Q.append(o); return o
def pbox(c, s, m, bev=0.008, rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=B3(*c)); o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1])
    if rot: o.rotation_euler = rot
    bpy.ops.object.transform_apply(rotation=True, scale=True); return pk(o, m, False, bev)
def pball(c, s, m, seg=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=seg // 2, radius=1, location=B3(*c)); o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1]); bpy.ops.object.transform_apply(scale=True); return pk(o, m)
def pcyl(p0, p1, r, m, verts=16, r2=None):
    a, b = B3(*p0), B3(*p1); d = b - a
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=d.length, location=(a + b) / 2)
    else: bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=d.length, location=(a + b) / 2)
    o = bpy.context.active_object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True); return pk(o, m)
def ptorus(c, R, r, m, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=24, minor_segments=8, location=B3(*c), rotation=rot)
    bpy.ops.object.transform_apply(rotation=True); return pk(bpy.context.active_object, M["METAL"])

def export_prop(name):
    global Q
    bpy.ops.object.select_all(action='DESELECT')
    for o in Q:
        bpy.context.view_layer.objects.active = o; o.select_set(True)
        for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
        o.select_set(False)
    for o in Q: o.select_set(True)
    bpy.context.view_layer.objects.active = Q[0]
    bpy.ops.object.join()
    ob = bpy.context.active_object; ob.name = ob.data.name = name
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(PROP_OUT, name + ".fbx"), use_selection=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             mesh_smooth_type='FACE', add_leaf_bones=False)
    Q = []
    return ob

placed = []
def done(name, dx):
    ob = export_prop(name)
    ob.location = B3(dx, 0, 0)
    placed.append(ob)

# Bavul (yatık, bankın altına sığar: 0.15 yüksek). Kulp +x yanında.
pbox((0, 0.075, 0), (0.36, 0.15, 0.54), M["LEATH"], bev=0.02)
for z in (-0.16, 0.16): pbox((0, 0.075, z), (0.372, 0.155, 0.04), M["LEATH2"], bev=0.004)
for x in (-0.17, 0.17):
    for z in (-0.26, 0.26): pbox((x, 0.075, z), (0.04, 0.158, 0.04), M["BRASS"], bev=0.005)
pbox((0.185, 0.09, 0), (0.03, 0.03, 0.14), M["LEATH2"], bev=0.008)
pbox((0.0, 0.151, 0.07), (0.14, 0.004, 0.1), M["PAPER"], bev=0.0)
done("Prop_Suitcase", -1.6)

# Bohça
pball((0, 0.12, 0), (0.17, 0.12, 0.15), M["CLOTH"])
pball((0, 0.25, 0), (0.05, 0.04, 0.05), M["CLOTH"])
for s in (-1, 1): pcyl((0, 0.25, 0), (s * 0.08, 0.3, 0.02), 0.025, M["CLOTH"], verts=8, r2=0.005)
pbox((0.08, 0.12, 0.09), (0.08, 0.08, 0.004), M["PATCH"], bev=0.0, rot=(0, 0, math.radians(30)))
done("Prop_Bundle", -1.0)

# Sepet (bez örtülü, kulplu)
pcyl((0, 0, 0), (0, 0.17, 0), 0.15, M["WICKER"], verts=20, r2=0.17)
for y in (0.05, 0.1, 0.15):
    bpy.ops.mesh.primitive_torus_add(major_radius=0.155 + y * 0.12, minor_radius=0.008, major_segments=24, minor_segments=6, location=B3(0, y, 0))
    pk(bpy.context.active_object, M["LEATH2"])
pball((0, 0.17, 0), (0.16, 0.05, 0.16), M["WINE"])
bpy.ops.mesh.primitive_torus_add(major_radius=0.16, minor_radius=0.012, major_segments=24, minor_segments=6, location=B3(0, 0.17, 0), rotation=(math.radians(90), 0, 0))
pk(bpy.context.active_object, M["WICKER"])
done("Prop_Basket", -0.4)

# Oyuncak ayı (yüzü -x'e: koridora), tek düğme göz, yamalı
F0 = -1
pball((0, 0.08, 0), (0.075, 0.085, 0.07), M["FUR"])
pball((F0 * 0.06, 0.07, 0), (0.02, 0.045, 0.04), M["PATCH"])
pball((0, 0.2, 0), (0.07, 0.065, 0.068), M["FUR"])
for z in (-0.05, 0.05): pball((0.005, 0.26, z), (0.025, 0.025, 0.012), M["FUR"])
pball((F0 * 0.06, 0.19, 0), (0.025, 0.022, 0.03), M["PAPER"])
pball((F0 * 0.085, 0.195, 0), (0.008, 0.008, 0.01), M["BUTTON"])
pcyl((F0 * 0.058, 0.215, -0.025), (F0 * 0.07, 0.215, -0.025), 0.012, M["BUTTON"], verts=10)       # düğme göz
pbox((F0 * 0.062, 0.218, 0.025), (0.004, 0.026, 0.004), M["BUTTON"], bev=0.0, rot=(math.radians(45), 0, 0))  # dikiş göz
pbox((F0 * 0.062, 0.218, 0.025), (0.004, 0.026, 0.004), M["BUTTON"], bev=0.0, rot=(math.radians(-45), 0, 0))
for z in (-0.07, 0.07):
    pball((F0 * 0.03, 0.1, z), (0.025, 0.045, 0.025), M["FUR"])                                   # kollar
    pball((F0 * 0.07, 0.025, z * 0.6), (0.045, 0.025, 0.03), M["FUR"])                            # bacaklar
pcyl((0, 0.15, 0), (F0 * 0.02, 0.145, 0.0), 0.04, M["WINE"], verts=12)                            # boyun kurdelesi
done("Prop_Teddy", 0.15)

# Fener (yanar)
pcyl((0, 0, 0), (0, 0.04, 0), 0.07, M["METAL"], verts=16)
pcyl((0, 0.04, 0), (0, 0.17, 0), 0.05, M["GLOW"], verts=16)
for k in range(4):
    a = k * math.pi / 2 + math.pi / 4
    pcyl((math.cos(a) * 0.06, 0.04, math.sin(a) * 0.06), (math.cos(a) * 0.06, 0.17, math.sin(a) * 0.06), 0.006, M["METAL"], verts=6)
pcyl((0, 0.17, 0), (0, 0.22, 0), 0.07, M["METAL"], verts=16, r2=0.02)
bpy.ops.mesh.primitive_torus_add(major_radius=0.04, minor_radius=0.006, major_segments=16, minor_segments=6, location=B3(0, 0.26, 0), rotation=(math.radians(90), 0, 0))
pk(bpy.context.active_object, M["METAL"])
done("Prop_Lantern", 0.6)

# Kuş kafesi + içinde minik sarı kuş
pcyl((0, 0, 0), (0, 0.03, 0), 0.12, M["BRASS"], verts=20)
for k in range(14):
    a = k * 2 * math.pi / 14
    pcyl((math.cos(a) * 0.11, 0.03, math.sin(a) * 0.11), (math.cos(a) * 0.11, 0.26, math.sin(a) * 0.11), 0.004, M["BRASS"], verts=5)
for y in (0.14, 0.26):
    bpy.ops.mesh.primitive_torus_add(major_radius=0.11, minor_radius=0.005, major_segments=24, minor_segments=5, location=B3(0, y, 0))
    pk(bpy.context.active_object, M["BRASS"])
for k in range(4):
    a = k * math.pi / 4
    bpy.ops.mesh.primitive_torus_add(major_radius=0.11, minor_radius=0.004, major_segments=24, minor_segments=5,
                                     location=B3(0, 0.26, 0), rotation=(math.radians(90), 0, a))
    o = bpy.context.active_object
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y < -0.001], context='VERTS')
    bm.to_mesh(o.data); bm.free()
    bpy.ops.object.transform_apply(rotation=True)
    pk(o, M["BRASS"])
pcyl((0, 0.36, 0), (0, 0.4, 0), 0.006, M["BRASS"], verts=6)
pcyl((-0.08, 0.1, 0), (0.08, 0.1, 0), 0.004, M["LEATH2"], verts=6)                                # tünek
pball((0, 0.135, 0), (0.035, 0.03, 0.028), M["BIRD"])
pball((-0.03, 0.165, 0), (0.022, 0.022, 0.022), M["BIRD"])
pcyl((-0.05, 0.165, 0), (-0.068, 0.162, 0), 0.008, M["PAPER"], verts=6, r2=0.001)
pbox((0.04, 0.13, 0), (0.04, 0.006, 0.02), M["BIRD"], bev=0.0, rot=(0, math.radians(20), 0))
done("Prop_Birdcage", 1.1)

# önizleme
scn = bpy.context.scene
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
for pos, e in (((-2.0, 2.5, 1.5), 4.0), ((1.5, 1.0, -1.0), 1.5)):
    ld = bpy.data.lights.new("L", 'SUN'); ld.energy = e
    lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
    lo.rotation_mode = 'QUATERNION'; lo.rotation_quaternion = (B3(0, 0, 0) - B3(*pos)).to_track_quat('-Z', 'Y')
scn.render.resolution_x, scn.render.resolution_y = 1280, 560
cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
cam.location = B3(-0.2, 0.9, -2.2)
cam.rotation_mode = 'QUATERNION'; cam.rotation_quaternion = (B3(-0.2, 0.12, 0) - cam.location).to_track_quat('-Z', 'Y')
cd.lens = 45; scn.camera = cam
scn.render.filepath = os.path.join(PREV, "props.png")
bpy.ops.render.render(write_still=True)
print("BRAKEMAN passengers OK", len(placed))
