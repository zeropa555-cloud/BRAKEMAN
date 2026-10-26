# BRAKEMAN: eğilme (crouch) animasyonları — tüm UACP karakterleri aynı iskeleti kullanır.
# Worker_Male.fbx'in Idle ve Walk kliplerinden yola çıkar, her karede:
#   kalça aşağı + biraz geri, gövde öne eğilir, kafa öne bakmaya devam eder, kollar hafif öne,
#   bacaklar 2 kemikli IK ile ayakları (orijinal adım yerinde) yere basar halde büker (diz öne).
# Çıktı: Art/Characters/Anims/Crouch.fbx  (klipler: Crouch_Idle, Crouch_Walk — sadece iskelet)
import bpy, math, os, traceback
from mathutils import Vector, Matrix

SRC = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Characters\UACP\Worker_Male.fbx"
OUTDIR = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Characters\Anims"
OUT = OUTDIR + r"\Crouch.fbx"
LOG = r"D:\indirilenler\BRAKEMAN_Assets\crouch_log.txt"
log = []

# klip ayarları: (kaynak, yeni ad, düşüş, geri, öne eğilme°, kafa telafisi°, kol öne°)
CLIPS = [
    ("Idle", "Crouch_Idle", 0.36, 0.07, 20.0, 15.0, 10.0),
    ("Walk", "Crouch_Walk", 0.34, 0.06, 26.0, 19.0, 16.0),
]

def find_action(short):
    for a in bpy.data.actions:
        if a.name.split("|")[-1] == short: return a
    return None

def rot_about(point, axis, deg):
    return Matrix.Translation(point) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-point)

def aim(morig, head, tip):
    y = (tip - head).normalized()
    x = morig.col[0].xyz.copy()
    x = (x - y * x.dot(y)).normalized()
    z = x.cross(y)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = head
    return m

def two_bone(h, t, l1, l2, pole):
    d = (t - h).length
    d = max(1e-4, min(d, (l1 + l2) * 0.999))
    dirv = (t - h).normalized()
    a = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
    hh = math.sqrt(max(0.0, l1 * l1 - a * a))
    p = pole - dirv * pole.dot(dirv)
    p = p.normalized() if p.length > 1e-5 else Vector((0, -1, 0))
    return h + dirv * a + p * hh

try:
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    for a in list(bpy.data.armatures): bpy.data.armatures.remove(a)
    bpy.ops.import_scene.fbx(filepath=SRC)
    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    scene = bpy.context.scene
    bones = arm.data.bones
    pbs = arm.pose.bones
    for pb in pbs: pb.rotation_mode = 'QUATERNION'

    # hiyerarşi sırası (önce ebeveyn)
    order = []
    def walk(b):
        order.append(b.name)
        for c in b.children: walk(c)
    for b in bones:
        if b.parent is None: walk(b)

    rest = {b.name: b.matrix_local.copy() for b in bones}
    par = {b.name: (b.parent.name if b.parent else None) for b in bones}
    relrest = {n: (rest[par[n]].inverted() @ rest[n] if par[n] else rest[n]) for n in order}
    L = {b.name: b.length for b in bones}
    X = Vector((1, 0, 0))

    def set_action(act):
        if arm.animation_data is None: arm.animation_data_create()
        arm.animation_data.action = act
        if act is not None and hasattr(arm.animation_data, "action_slot") and len(act.slots) > 0:
            arm.animation_data.action_slot = act.slots[0]

    def sample(act, f):
        set_action(act)
        scene.frame_set(f)
        bpy.context.view_layer.update()
        return {n: pbs[n].matrix.copy() for n in order}

    def crouch(M, drop, back, lean, headc, armf):
        W = {}
        def prop(n):
            p = par[n]
            base = M[p].inverted() @ M[n] if p else M[n]   # = relrest @ basis
            return (W[p] @ base) if p else base
        for n in order:
            w = prop(n)
            if n == "Body":
                w = Matrix.Translation(Vector((0, back, -drop))) @ M[n]
            elif n in ("Hips", "Abdomen"):
                w = rot_about(w.translation.copy(), X, lean * 0.5) @ w
            elif n in ("Neck", "Head"):
                w = rot_about(w.translation.copy(), X, -headc * 0.5) @ w
            elif n in ("UpperArm.L", "UpperArm.R"):
                w = rot_about(w.translation.copy(), X, -armf) @ w
            elif n in ("UpperLeg.L", "UpperLeg.R"):
                s = n[-1]
                low = "LowerLeg." + s
                h = w.translation.copy()
                t = (M[low] @ Matrix.Translation(Vector((0, L[low], 0)))).translation.copy()
                pole = Vector((0.28 if s == "L" else -0.28, -1.0, 0.0))
                k = two_bone(h, t, L[n], L[low], pole)
                w = aim(M[n], h, k)
                W[n] = w
                W["_knee" + s] = k
                W["_ankle" + s] = t
                continue
            elif n in ("LowerLeg.L", "LowerLeg.R"):
                s = n[-1]
                w = aim(M[n], W["_knee" + s], W["_ankle" + s])
            W[n] = w
        return W

    made = []
    for src, dst, drop, back, lean, headc, armf in CLIPS:
        sa = find_action(src)
        if sa is None:
            log.append("kaynak yok: " + src); continue
        f0, f1 = int(sa.frame_range[0]), int(sa.frame_range[1])
        frames = list(range(f0, f1 + 1))
        poses = [crouch(sample(sa, f), drop, back, lean, headc, armf) for f in frames]
        na = bpy.data.actions.new(dst)
        na.use_fake_user = True
        set_action(na)
        for f, W in zip(frames, poses):
            for n in order:
                p = par[n]
                local = W[p].inverted() @ W[n] if p else W[n]
                basis = relrest[n].inverted() @ local
                pb = pbs[n]
                pb.matrix_basis = basis
                pb.keyframe_insert("location", frame=f)
                pb.keyframe_insert("rotation_quaternion", frame=f)
                pb.keyframe_insert("scale", frame=f)
        made.append(na)
        log.append(f"{dst}: {len(frames)} kare ({src} {f0}-{f1})")

    # sadece yeni klipler kalsın
    for a in list(bpy.data.actions):
        if a not in made: bpy.data.actions.remove(a)
    set_action(None)
    os.makedirs(OUTDIR, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'ARMATURE'},
                             add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                             bake_anim_simplify_factor=0.0)
    log.append("export: " + OUT)
    # önizleme: eğilerek yürüme
    if made:
        set_action(made[-1])
        scene.frame_start, scene.frame_end = 1, 31
        scene.frame_set(8)
    log.append("OK")
except Exception:
    log.append(traceback.format_exc())
open(LOG, "w", encoding="utf-8").write("\n".join(log))
print("\n".join(log))
