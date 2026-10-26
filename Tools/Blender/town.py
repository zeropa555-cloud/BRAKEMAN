# BRAKEMAN: yağma yerleşimleri — köy, kasaba, garnizon (sıfırdan, içleri eşyalı).
# Koordinatlar UNITY ekseninde: x = raydan uzaklaşan yön (bina önü/kapısı -x, raya bakar), y = yukarı, z = ray boyunca.
# Her binanın kökü zemin ortası (y=0 avlu üstü). İçeride ORTA ŞERİT |z| < 2.3 boş bırakılır
# (kapıdan arka duvara yürüme yolu; sandıklar ve pusudaki zombiler Unity'de buraya konur), eşyalar yan şeritlerde.
#
#  Girilebilen binalar (kapı -x ortasında, 1.6 m):
#   Village_House     taş-ahşap köy evi 8x8: yatak, soba, sofra, sandık, kilim, dolap
#   Village_Barn      ahır 10x12: saman balyaları, bölmeler, araba, alet duvarı, yem tekneleri
#   Village_Kahve     köy kahvesi 9x9: masalar, tabureler, ocak tezgahı, semaver, tavla, soba
#   Village_Jandarma  jandarma karakolu 8x10: masa, dolaplar, silah askısı, telsiz, nezarethane
#   Town_Karakol      polis karakolu 11x12: masalar, dosya dolapları, demir parmaklıklı hücre
#   Town_Eczane       eczane 10x10: raflar, tezgah, ilaç dolabı, sedye
#   Town_Market       bakkal/market 10x12: raf sıraları, buzdolabı, kasa tezgahı
#   Town_Garage       tamirhane 11x14: kırık araba, tezgah, alet panosu, varil, lastikler
#   Town_Lokanta      lokanta 10x10: masalar, sandalyeler, tezgah, mutfak ocağı
#   Garrison_Barracks koğuş 10x14: ranzalar, dolaplar, masa, soba
#   Garrison_Armory   cephanelik 9x10: silah rafları, mühimmat sandıkları, masa
#  Açık yapılar: Village_CoalShed (kömürlük sundurma 8x8), Town_Mine (maden girişi + kömür vagonları 10x12)
#  Dekor (girilmez): Deco_House, Deco_BlockA/B (2 katlı), Deco_WaterTower, Deco_Watchtower
#  Eşya: Prop_Well, Prop_Hay, Prop_Fence, Prop_Tree, Prop_Pine, Prop_Cart, Prop_Lamp, Prop_Car, Prop_Barrels,
#        Prop_Sandbags, Prop_Bench, Prop_Rubble
import bpy, bmesh, os, math, random
from mathutils import Vector

OUT = globals().get("OUT_DIR", r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Models\Town")
PREV = globals().get("PREV_DIR", r"D:\indirilenler\BRAKEMAN_Assets\town_preview")
for d in (OUT, PREV): os.makedirs(d, exist_ok=True)
ONLY = globals().get("ONLY", [])
random.seed(7)

def B(x, y, z): return Vector((-x, -z, y))
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
bpy.context.scene.cursor.location = (0, 0, 0)

def mat(name, rgb, metal=0.0, rough=0.7, emit=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    m.diffuse_color = (*rgb, 1)
    if emit > 0:
        b.inputs["Emission Color"].default_value = (*rgb, 1); b.inputs["Emission Strength"].default_value = emit
    return m

# --- palet (Unity'de Town_* malzemeleriyle eşleşir; renkleri builder'daki TownMatDefs belirler) ---
STONE = mat("TStone", (0.52, 0.49, 0.44)); STONED = mat("TStoneDark", (0.33, 0.31, 0.29))
PLAST = mat("TPlaster", (0.82, 0.76, 0.64)); PLASTG = mat("TPlasterGreen", (0.5, 0.6, 0.45)); PLASTB = mat("TPlasterBlue", (0.48, 0.58, 0.68))
PLASTP = mat("TPlasterPink", (0.78, 0.55, 0.5))
BRICK = mat("TBrick", (0.55, 0.26, 0.18)); BRICKD = mat("TBrickDark", (0.36, 0.18, 0.13))
TIMBER = mat("TTimber", (0.32, 0.2, 0.11)); WOOD = mat("TWood", (0.52, 0.35, 0.19)); WOODL = mat("TWoodLight", (0.7, 0.54, 0.33))
WOODD = mat("TWoodDark", (0.3, 0.19, 0.1)); WOODG = mat("TWoodGrey", (0.45, 0.42, 0.38))
TILE = mat("TRoofTile", (0.6, 0.27, 0.16)); TIN = mat("TRoofTin", (0.42, 0.44, 0.45), 0.4, 0.5); SLATE = mat("TRoofSlate", (0.24, 0.25, 0.28))
FLOORW = mat("TFloorWood", (0.46, 0.31, 0.18)); FLOORT = mat("TFloorTile", (0.68, 0.66, 0.6)); CONC = mat("TConcrete", (0.55, 0.55, 0.53))
GLASS = mat("TGlass", (0.16, 0.2, 0.22), 0.2, 0.15); IRON = mat("TIron", (0.22, 0.22, 0.23), 0.5, 0.5); RUST = mat("TRust", (0.45, 0.24, 0.12), 0.2, 0.8)
CHROME = mat("TChrome", (0.7, 0.7, 0.72), 0.7, 0.3)
RED = mat("TPaintRed", (0.6, 0.12, 0.08)); BLUE = mat("TPaintBlue", (0.15, 0.27, 0.5)); GREEN = mat("TPaintGreen", (0.2, 0.4, 0.22))
YEL = mat("TPaintYellow", (0.85, 0.65, 0.15)); WHITE = mat("TPaintWhite", (0.88, 0.87, 0.82)); BLACK = mat("TPaintBlack", (0.07, 0.07, 0.08))
FAB = mat("TFabricRed", (0.55, 0.14, 0.12)); FABB = mat("TFabricBlue", (0.2, 0.28, 0.45)); BED = mat("TBedding", (0.8, 0.77, 0.7))
RUG = mat("TRug", (0.55, 0.2, 0.15)); HAY = mat("THay", (0.78, 0.65, 0.3)); LEAF = mat("TLeaf", (0.27, 0.4, 0.18)); LEAFD = mat("TLeafDark", (0.15, 0.27, 0.15))
BARK = mat("TBark", (0.28, 0.2, 0.13)); DIRT = mat("TDirt", (0.36, 0.29, 0.2)); SAND = mat("TSandbag", (0.6, 0.53, 0.38)); OLIVE = mat("TOlive", (0.28, 0.31, 0.17))
BRASS = mat("TBrass", (0.75, 0.56, 0.22), 0.6, 0.4); GLOW = mat("TGlowWarm", (1.0, 0.75, 0.4), 0.0, 0.5, 4.0); PAPER = mat("TPaper", (0.88, 0.85, 0.76))
COAL = mat("TCoal", (0.08, 0.08, 0.08)); BOTTLE = mat("TBottle", (0.25, 0.5, 0.35), 0.1, 0.2); CARD = mat("TCardboard", (0.62, 0.48, 0.3))

# ------------------------------------------------------------------ çerçeve (yaw 0/90/180/270 + öteleme)
FR = [0.0, 0.0, 0.0, 0]   # ox, oy, oz, yaw (derece, 90'ın katı)
def at(ox=0.0, oz=0.0, yaw=0, oy=0.0): FR[0], FR[1], FR[2], FR[3] = ox, oy, oz, yaw % 360
def TP(x, y, z):
    yw = FR[3]
    if yw == 90: x, z = z, -x
    elif yw == 180: x, z = -x, -z
    elif yw == 270: x, z = -z, x
    return (x + FR[0], y + FR[1], z + FR[2])
def TS(s):
    return (s[2], s[1], s[0]) if FR[3] in (90, 270) else tuple(s)

P = []
def keep(o, m, smooth=False):
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = smooth
    P.append(o); return o

def box(c, s, m, bevel=0.0):
    c = TP(*c); s = TS(s)
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*c))
    o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1]); bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        mod = o.modifiers.new("bv", 'BEVEL'); mod.width = bevel; mod.segments = 1
        bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="bv")
    return keep(o, m)

def cylv(x, y0, y1, z, r, m, r2=None, v=12, smooth=True):
    c = TP(x, (y0 + y1) / 2, z)
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=max(0.0005, y1 - y0), location=B(*c))
    else: bpy.ops.mesh.primitive_cone_add(vertices=v, radius1=r, radius2=r2, depth=max(0.0005, y1 - y0), location=B(*c))
    return keep(bpy.context.active_object, m, smooth)

def cyl(a, b, r, m, v=10, smooth=True):
    A, Bv = B(*TP(*a)), B(*TP(*b)); d = Bv - A
    bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=max(0.001, d.length), location=(A + Bv) / 2)
    o = bpy.context.active_object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    bpy.ops.object.transform_apply(rotation=True); return keep(o, m, smooth)

def sphere(c, r, m, sc=(1, 1, 1), seg=10):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=r, location=B(*TP(*c)))
    o = bpy.context.active_object; s = TS(sc); o.scale = (s[0], s[2], s[1]); bpy.ops.object.transform_apply(scale=True)
    return keep(o, m, False)

def poly(verts, faces, m):
    """Unity koordinatlı serbest mesh (köşeler çerçeveden geçer). B yansıma olduğu için yüzler ters çevrilir."""
    me = bpy.data.meshes.new("p"); bm = bmesh.new()
    vs = [bm.verts.new(B(*TP(*v))) for v in verts]
    for f in faces: bm.faces.new([vs[i] for i in reversed(f)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("p", me); bpy.context.scene.collection.objects.link(o)
    return keep(o, m)

def slab(p0, p1, p2, p3, t, m):
    """Dörtgen levha (p0..p3 üst yüz, t kalınlık aşağı)."""
    top = [p0, p1, p2, p3]; bot = [(p[0], p[1] - t, p[2]) for p in top]
    return poly(top + bot, [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], m)

def gable(x0, x1, y0, h, z, t, m):
    """Üçgen alınlık: x0..x1 tabanı y0'da, tepesi ortada y0+h; z merkezli t kalınlık."""
    xm = (x0 + x1) / 2; a, b = z - t / 2, z + t / 2
    v = [(x0, y0, a), (x1, y0, a), (xm, y0 + h, a), (x0, y0, b), (x1, y0, b), (xm, y0 + h, b)]
    return poly(v, [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], m)

done = []
def finish(name, slot=None):
    global P
    if not P: return
    at()
    bpy.ops.object.select_all(action='DESELECT')
    for o in P: o.select_set(True)
    bpy.context.view_layer.objects.active = P[0]; bpy.ops.object.join()
    ob = bpy.context.active_object; ob.name = ob.data.name = name
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
    if not ONLY or name in ONLY:
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                                 bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)
    if slot is not None: ob.location = B(slot[0], 0, slot[1])
    else: ob.hide_render = True; ob.hide_set(True)
    P = []; done.append((name, len(ob.data.polygons))); return ob

# ===================================================================== MİMARİ PARÇALAR
T = 0.2          # duvar kalınlığı
SILL, HEAD = 1.0, 2.1
DOORW, DOORH = 1.6, 2.4

def wall_x(x, z0, z1, H, m, opens=(), t=T):
    """Ön/arka duvar (x sabit, z0..z1). opens: (zc, w, y0, y1) boşluklar."""
    ops = sorted(opens); z = z0
    for zc, w, y0, y1 in ops:
        a, b = zc - w / 2, zc + w / 2
        if a > z + 0.001: box((x, H / 2, (z + a) / 2), (t, H, a - z), m)
        if y0 > 0.001: box((x, y0 / 2, zc), (t, y0, w), m)
        if y1 < H - 0.001: box((x, (y1 + H) / 2, zc), (t, H - y1, w), m)
        z = b
    if z1 > z + 0.001: box((x, H / 2, (z + z1) / 2), (t, H, z1 - z), m)

def wall_z(z, x0, x1, H, m, opens=(), t=T):
    """Yan duvar (z sabit, x0..x1). opens: (xc, w, y0, y1)."""
    ops = sorted(opens); x = x0
    for xc, w, y0, y1 in ops:
        a, b = xc - w / 2, xc + w / 2
        if a > x + 0.001: box(((x + a) / 2, H / 2, z), (a - x, H, t), m)
        if y0 > 0.001: box((xc, y0 / 2, z), (w, y0, t), m)
        if y1 < H - 0.001: box((xc, (y1 + H) / 2, z), (w, H - y1, t), m)
        x = b
    if x1 > x + 0.001: box(((x + x1) / 2, H / 2, z), (x1 - x, H, t), m)

def window_x(x, zc, w, frame, boarded=False, outside=-1):
    """x sabit duvardaki pencere: çerçeve, denizlik, cam (bazıları tahtayla çakılı)."""
    xo = x + outside * (T / 2 + 0.03)
    for y in (SILL, HEAD): box((xo, y, zc), (0.06, 0.08, w + 0.16), frame)
    for s in (-1, 1): box((xo, (SILL + HEAD) / 2, zc + s * (w / 2 + 0.04)), (0.06, HEAD - SILL, 0.08), frame)
    box((xo + outside * 0.04, SILL - 0.06, zc), (0.14, 0.06, w + 0.3), frame)
    box((x, (SILL + HEAD) / 2, zc), (0.03, HEAD - SILL, w), GLASS)
    box((xo, (SILL + HEAD) / 2, zc), (0.04, 0.05, w), frame)      # kayıt
    if boarded:
        for k, yy in enumerate((SILL + 0.25, SILL + 0.6, SILL + 0.92)):
            box((xo + outside * 0.05, yy, zc + (k - 1) * 0.05), (0.03, 0.16, w + 0.25), WOODG)

def window_z(z, xc, w, frame, boarded=False, outside=1):
    zo = z + outside * (T / 2 + 0.03)
    for y in (SILL, HEAD): box((xc, y, zo), (w + 0.16, 0.08, 0.06), frame)
    for s in (-1, 1): box((xc + s * (w / 2 + 0.04), (SILL + HEAD) / 2, zo), (0.08, HEAD - SILL, 0.06), frame)
    box((xc, SILL - 0.06, zo + outside * 0.04), (w + 0.3, 0.06, 0.14), frame)
    box((xc, (SILL + HEAD) / 2, z), (w, HEAD - SILL, 0.03), GLASS)
    box((xc, (SILL + HEAD) / 2, zo), (w, 0.05, 0.04), frame)
    if boarded:
        for k, yy in enumerate((SILL + 0.3, SILL + 0.75)):
            box((xc + (k - 0.5) * 0.06, yy, zo + outside * 0.05), (w + 0.25, 0.16, 0.03), WOODG)

def shell(D, L, H, wall, floor, frame, roof='pitch', roofm=TILE, pitch=1.4, front_wins=None, side_wins=None,
          back_wins=None, boarded=(), base=None, cornice=None, door_leaf=WOODD):
    """Tek odalı bina kabuğu. Ön yüz -x (kapı ortada)."""
    hx, hz = D / 2, L / 2
    box((0, 0.03, 0), (D - 0.05, 0.06, L - 0.05), floor)
    if front_wins is None: front_wins = [-(DOORW / 2 + (hz - DOORW / 2) / 2), DOORW / 2 + (hz - DOORW / 2) / 2]
    if side_wins is None: side_wins = [0.0] if D < 9 else [-D / 4, D / 4]
    if back_wins is None: back_wins = [-L / 4, L / 4] if L >= 9 else [0.0]
    ww = 1.1
    wall_x(-hx + T / 2, -hz, hz, H, wall, [(0, DOORW, 0, DOORH)] + [(z, ww, SILL, HEAD) for z in front_wins])
    wall_x(hx - T / 2, -hz, hz, H, wall, [(z, ww, SILL, HEAD) for z in back_wins])
    for s in (-1, 1):
        wall_z(s * (hz - T / 2), -hx + T, hx - T, H, wall, [(x, ww, SILL, HEAD) for x in side_wins])
    k = 0
    for z in front_wins: window_x(-hx + T / 2, z, ww, frame, k in boarded, -1); k += 1
    for z in back_wins: window_x(hx - T / 2, z, ww, frame, k in boarded, 1); k += 1
    for s in (-1, 1):
        for x in side_wins: window_z(s * (hz - T / 2), x, ww, frame, k in boarded, s); k += 1
    # kapı pervazı + açık kanat (içeride, ön duvara yaslı)
    # pervaz boşluğa 2 cm taşar: duvarın kesik yüzüyle aynı düzlemde kalıp titremesin
    for s in (-1, 1): box((-hx + T / 2 - 0.02, DOORH / 2, s * (DOORW / 2 + 0.03)), (T + 0.08, DOORH, 0.1), frame)
    box((-hx + T / 2 - 0.02, DOORH + 0.03, 0), (T + 0.08, 0.1, DOORW + 0.16), frame)
    box((-hx + T + 0.45, DOORH / 2 - 0.02, -DOORW / 2 - 0.06), (0.75, DOORH - 0.06, 0.05), door_leaf)
    box((-hx + T / 2 - 0.1, 0.04, 0), (0.35, 0.08, DOORW + 0.2), STONED)      # eşik
    if base: box((0, 0.2, 0), (D + 0.06, 0.4, L + 0.06), base)                 # taş taban kuşağı
    if roof == 'pitch':
        e = 0.4; y0 = H; yr = H + pitch
        for s in (-1, 1):
            slab((s * (hx + e), y0 - 0.1, -hz - e), (0, yr, -hz - e), (0, yr, hz + e), (s * (hx + e), y0 - 0.1, hz + e), 0.12, roofm)
        for s in (-1, 1): gable(-hx, hx, H, pitch - 0.05, s * (hz - T / 2), T, wall)
        box((0, H + 0.03, 0), (D - 2 * T - 0.004, 0.06, L - 2 * T - 0.004), WOODD)   # tavan (duvarların arasında, alınlıkla çakışmaz)
        box((0, yr + 0.03, 0), (0.18, 0.12, L + 2 * e + 0.05), roofm)        # mahya
    elif roof == 'shed':  # tek eğim (arkaya düşer)
        e = 0.35
        slab((-hx - e, H + pitch, -hz - e), (hx + e, H - 0.1, -hz - e), (hx + e, H - 0.1, hz + e), (-hx - e, H + pitch, hz + e), 0.12, roofm)
        for s in (-1, 1):
            poly([(-hx, H, s * (hz - T / 2) - T / 2), (hx, H, s * (hz - T / 2) - T / 2), (-hx, H + pitch - 0.05, s * (hz - T / 2) - T / 2),
                  (-hx, H, s * (hz - T / 2) + T / 2), (hx, H, s * (hz - T / 2) + T / 2), (-hx, H + pitch - 0.05, s * (hz - T / 2) + T / 2)],
                 [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], wall)
        box((0, H + 0.03, 0), (D - 2 * T - 0.004, 0.06, L - 2 * T - 0.004), WOODD)
    else:  # düz çatı + parapet
        box((0, H + 0.1, 0), (D + 0.1, 0.2, L + 0.1), CONC)
        for s in (-1, 1):
            box((s * (hx + 0.02), H + 0.45, 0), (0.22, 0.5, L + 0.14), wall)
            box((0, H + 0.45, s * (hz + 0.02)), (D + 0.14, 0.5, 0.22), wall)
        if cornice: box((-hx - 0.08, H - 0.05, 0), (0.2, 0.18, L + 0.3), cornice)
    return hx, hz

def sign(hx, w, color, y=2.75, txt_mat=WHITE):
    """Kapı üstü tabela (yazı Unity'de bölge etiketiyle gelir)."""
    box((-hx - 0.12, y, 0), (0.08, 0.55, w), color, 0.01)
    box((-hx - 0.17, y, 0), (0.02, 0.06, w * 0.7), txt_mat)
    box((-hx - 0.17, y - 0.12, 0), (0.02, 0.05, w * 0.5), txt_mat)

def awning(hx, w, m, y=2.55):
    slab((-hx - 0.95, y - 0.35, -w / 2), (-hx - 0.95, y - 0.35, w / 2), (-hx, y, w / 2), (-hx, y, -w / 2), 0.04, m)
    for s in (-1, 1): cyl((-hx - 0.9, y - 0.35, s * w / 2), (-hx - 0.05, y - 0.05, s * w / 2), 0.02, IRON)

def lamp_hang(x, y, z):
    cyl((x, y, z), (x, y - 0.5, z), 0.01, IRON, 4)
    cylv(x, y - 0.65, y - 0.5, z, 0.16, IRON, r2=0.04, v=10)
    sphere((x, y - 0.66, z), 0.06, GLOW)

# ===================================================================== EŞYALAR (y=0.06 zemin)
F = 0.06
def table(x, z, w=1.2, d=0.7, h=0.75, m=WOOD, rz=False):
    if rz: w, d = d, w
    box((x, F + h - 0.03, z), (w, 0.06, d), m, 0.005)
    for sx in (-1, 1):
        for sz in (-1, 1): box((x + sx * (w / 2 - 0.06), F + (h - 0.06) / 2, z + sz * (d / 2 - 0.06)), (0.06, h - 0.06, 0.06), m)

def chair(x, z, face=0, m=WOOD):
    box((x, F + 0.44, z), (0.42, 0.04, 0.42), m)
    for sx in (-1, 1):
        for sz in (-1, 1): box((x + sx * 0.18, F + 0.22, z + sz * 0.18), (0.04, 0.44, 0.04), m)
    dx, dz = [(0, -1), (1, 0), (0, 1), (-1, 0)][face]
    box((x + dx * 0.19, F + 0.7, z + dz * 0.19), (0.42 if dx == 0 else 0.04, 0.5, 0.04 if dx == 0 else 0.42), m)

def stool(x, z, m=WOOD):
    cylv(x, F + 0.42, F + 0.46, z, 0.17, m, v=10)
    for a in range(3):
        ang = a * 2.09; cyl((x + math.cos(ang) * 0.12, F, z + math.sin(ang) * 0.12), (x + math.cos(ang) * 0.06, F + 0.42, z + math.sin(ang) * 0.06), 0.018, m, 5)

def bed(x, z, along_x=True, blanket=FAB):
    w, l = (2.0, 0.95) if along_x else (0.95, 2.0)
    box((x, F + 0.25, z), (w, 0.2, l), WOODD, 0.01)
    box((x, F + 0.42, z), (w - 0.06, 0.14, l - 0.06), BED, 0.03)
    if along_x: box((x + 0.25, F + 0.5, z), (w * 0.62, 0.05, l - 0.02), blanket, 0.01); box((x - w / 2 + 0.25, F + 0.53, z), (0.35, 0.1, l * 0.7), BED, 0.04)
    else: box((x, F + 0.5, z + 0.25), (w - 0.02, 0.05, l * 0.62), blanket, 0.01); box((x, F + 0.53, z - l / 2 + 0.25), (w * 0.7, 0.1, 0.35), BED, 0.04)
    for sx in (-1, 1):
        for sz in (-1, 1): box((x + sx * (w / 2 - 0.04), F + 0.12, z + sz * (l / 2 - 0.04)), (0.07, 0.24, 0.07), WOODD)

def bunk(x, z):
    for y in (0.0, 1.1):
        box((x, F + 0.35 + y, z), (2.0, 0.1, 0.9), IRON)
        box((x, F + 0.45 + y, z), (1.95, 0.1, 0.85), OLIVE, 0.02)
    for sx in (-1, 1):
        for sz in (-1, 1): box((x + sx * 0.97, F + 0.95, z + sz * 0.42), (0.05, 1.9, 0.05), IRON)

def shelf(x, z, w=1.6, h=2.0, d=0.4, along_z=True, m=WOOD, items=True):
    W, Dp = (d, w) if along_z else (w, d)
    for s in (-1, 1):
        if along_z: box((x, F + h / 2, z + s * (w / 2 - 0.02)), (d, h, 0.04), m)
        else: box((x + s * (w / 2 - 0.02), F + h / 2, z), (0.04, h, d), m)
    for k in range(5):
        y = F + 0.06 + k * (h - 0.1) / 4
        box((x, y, z), (W, 0.03, Dp), m)
        if items and k < 4:
            n = int(w / 0.22)
            for i in range(n):
                if random.random() < 0.3: continue
                t = -w / 2 + 0.15 + i * (w - 0.3) / max(1, n - 1)
                px, pz = (x, z + t) if along_z else (x + t, z)
                r = random.random()
                if r < 0.35: cylv(px, y + 0.015, y + 0.24, pz, 0.045, random.choice([BOTTLE, GLASS, RED]), v=8)
                elif r < 0.7: box((px, y + 0.1, pz), (0.16, 0.18, 0.16) if along_z else (0.16, 0.18, 0.16), random.choice([CARD, PAPER, YEL, BLUE]))
                else: cylv(px, y + 0.015, y + 0.13, pz, 0.06, random.choice([CHROME, RUST]), v=8)

def cabinet(x, z, w=0.9, h=1.0, d=0.5, along_z=True, m=WOOD, top=None):
    s = (d, h, w) if along_z else (w, h, d)
    box((x, F + h / 2, z), s, m, 0.01)
    if top: box((x, F + h + 0.02, z), (s[0] + 0.04, 0.04, s[2] + 0.04), top)
    fx = -1 if along_z else 0
    for k in (-1, 1):
        if along_z: box((x - d / 2 * (1 if x > 0 else -1) * -1, F + h * 0.7, z + k * w / 4), (0.02, 0.05, 0.03), BRASS)

def wardrobe(x, z, along_z=True):
    cabinet(x, z, 1.1, 2.0, 0.55, along_z, WOODD)
    box((x, F + 2.05, z), (0.6 if along_z else 1.2, 0.1, 1.2 if along_z else 0.6), WOODD)

def stove(x, z, pipe_to=3.0):
    box((x, F + 0.45, z), (0.6, 0.9, 0.6), IRON, 0.02)
    box((x, F + 0.93, z), (0.66, 0.06, 0.66), IRON)
    box((x - 0.31, F + 0.4, z), (0.02, 0.3, 0.35), RUST)
    cylv(x + 0.1, F + 0.96, pipe_to, z, 0.07, IRON, v=10)

def crate_stack(x, z, n=3):
    for i in range(n):
        s = 0.55 - i * 0.05
        box((x + random.uniform(-0.05, 0.05), F + 0.03 + i * 0.5 + s / 2, z + random.uniform(-0.05, 0.05)), (s, s, s), WOODL, 0.01)

def barrel(x, z, m=RUST, tipped=False):
    if tipped: cyl((x - 0.42, F + 0.3, z), (x + 0.42, F + 0.3, z), 0.29, m, 12)
    else:
        cylv(x, F, F + 0.88, z, 0.29, m, v=12)
        for y in (0.15, 0.73): cylv(x, F + y - 0.02, F + y + 0.02, z, 0.3, IRON, v=12)

def hay(x, z, along_x=True):
    box((x, F + 0.25, z), (1.0, 0.48, 0.5) if along_x else (0.5, 0.48, 1.0), HAY, 0.04)

def rug(x, z, w, l, m=RUG):   # katlar arası 6 mm (eskiden 2 mm: uzaktan titriyordu)
    box((x, F + 0.006, z), (w, 0.012, l), m)
    box((x, F + 0.012, z), (w * 0.75, 0.012, l * 0.75), YEL)
    box((x, F + 0.018, z), (w * 0.5, 0.012, l * 0.5), m)

def picture(x, z, y=1.7, along_z=True, m=None):
    m = m or random.choice([GREEN, BLUE, RED])
    if along_z: box((x, y, z), (0.03, 0.5, 0.7), WOODD); box((x + (-0.01 if x > 0 else 0.01), y, z), (0.02, 0.4, 0.6), m)
    else: box((x, y, z), (0.7, 0.5, 0.03), WOODD); box((x, y, z + (-0.01 if z > 0 else 0.01)), (0.6, 0.4, 0.02), m)

def debris(hx, hz, n=10):
    for i in range(n):
        x = random.uniform(-hx + 0.6, hx - 0.6); z = random.choice([-1, 1]) * random.uniform(2.5, hz - 0.5)
        box((x, F + 0.02, z), (random.uniform(0.1, 0.35), 0.03, random.uniform(0.08, 0.3)), random.choice([PAPER, WOODG, STONED]))

def locker_row(x, z0, n, along_z=True, m=BLUE):
    for k in range(n):
        z = z0 + k * 0.55
        if along_z: box((x, F + 0.95, z), (0.5, 1.9, 0.52), m, 0.01); box((x - 0.26 * (1 if x > 0 else -1), F + 1.2, z + 0.15), (0.02, 0.15, 0.02), CHROME)
        else: box((z, F + 0.95, x), (0.52, 1.9, 0.5), m, 0.01)

def counter(x, z, w, along_z=True, m=WOOD, top=WOODL):
    s = (0.65, 1.0, w) if along_z else (w, 1.0, 0.65)
    box((x, F + 0.5, z), s, m, 0.01)
    box((x, F + 1.02, z), (s[0] + 0.08, 0.05, s[2] + 0.08), top)

def wreck_car(x, z, m=BLUE):
    box((x, 0.55, z), (1.7, 0.55, 3.8), m, 0.06)
    box((x, 1.05, z - 0.1), (1.5, 0.5, 2.0), m, 0.08)
    box((x, 1.05, z - 0.1), (1.52, 0.38, 1.6), GLASS)
    for sx in (-1, 1):
        for sz in (-1, 1):
            if sx == 1 and sz == -1: cyl((x + 0.8, 0.12, z + sz * 1.25), (x + 0.92, 0.12, z + sz * 1.25), 0.3, BLACK, 10)  # patlak
            else: cyl((x + sx * 0.78, 0.3, z + sz * 1.25), (x + sx * 0.92, 0.3, z + sz * 1.25), 0.3, BLACK, 10)
    box((x, 0.55, z - 1.92), (1.5, 0.2, 0.06), CHROME)
    box((x, 0.55, z + 1.92), (1.5, 0.2, 0.06), CHROME)
    box((x, 0.85, z - 1.4), (1.65, 0.05, 0.9), RUST)

# ===================================================================== BİNALAR
def village_house():
    D, L, H = 8.0, 8.0, 2.9
    hx, hz = shell(D, L, H, PLAST, FLOORW, TIMBER, 'pitch', TILE, 1.6, base=STONE, boarded=(1, 3))
    # ahşap karkas çizgileri (dış)
    for s in (-1, 1):
        box((-hx - 0.03, H - 0.1, s * (hz - 0.1)), (0.06, 0.15, 0.2), TIMBER)
        box((-hx - 0.03, H / 2 + 0.4, s * (hz - 0.08)), (0.06, H - 0.8, 0.14), TIMBER)
    box((-hx - 0.04, H - 0.08, 0), (0.06, 0.14, L), TIMBER)
    box((1.6, H + 1.4, -hz + 1.2), (0.6, 2.2, 0.6), STONE)                          # baca
    # iç: sağ yan (z+) yatak odası, sol (z-) mutfak/sofra
    bed(1.9, hz - 0.8, True); cabinet(0.4, hz - 0.45, 0.6, 0.6, 0.45, False, WOODD)
    wardrobe(hx - 0.45, 2.9, True)
    stove(1.6, -hz + 1.2, H)
    table(-1.2, -hz + 0.9, 1.3, 0.75); chair(-1.2, -hz + 1.55, 0); chair(-2.0, -hz + 0.9, 1)
    shelf(-hx + 0.45, -2.9, 1.0, 1.6, 0.35, True, WOOD)
    rug(0.3, 0, 2.6, 1.8)
    cabinet(hx - 0.35, -2.8, 0.9, 0.9, 0.5, True, WOOD, WOODL)      # sandık
    picture(hx - T - 0.02, 0, 1.75); lamp_hang(0, H, 0)
    debris(hx, hz, 6)

def village_barn():
    D, L, H = 10.0, 12.0, 3.6
    hx, hz = shell(D, L, H, WOODG, FLOORW, TIMBER, 'pitch', TIN, 2.0, side_wins=[0.0], boarded=(0, 1, 2, 3), base=STONED, door_leaf=RED)
    for k in range(-5, 6):                                          # dikey tahta çıtalar
        if abs(k) <= 1: continue
        box((-hx - 0.04, H / 2, k * 1.05), (0.04, H, 0.08), TIMBER)
    for s in (-1, 1):                                               # bölmeler
        for k in range(2):
            x = -1.5 + k * 3.0
            box((x, F + 0.6, s * (hz - 1.6)), (0.08, 1.2, 2.6), WOOD)
            box((x + 1.5, F + 0.35, s * (hz - 0.5)), (1.2, 0.35, 0.4), WOODD)   # yem teknesi
            for i in range(2): hay(x + 0.7, s * (hz - 1.6 - i * 0.7) * 1.0, True)
    for i in range(3):
        hay(hx - 0.8, -hz + 2.7 + i * 0.55, False); hay(hx - 0.8, -hz + 2.7 + i * 0.55, False)
    for k in range(3): box((hx - 0.8, F + 0.75, hz - 2.8 - k * 0.55), (0.5, 0.48, 1.0), HAY, 0.04)
    # alet duvarı (arka)
    box((hx - T - 0.03, 1.6, 2.9), (0.04, 1.2, 1.8), WOODL)
    for k in range(4): cyl((hx - T - 0.07, 1.1 + (k % 2) * 0.2, 2.3 + k * 0.4), (hx - T - 0.07, 2.05, 2.3 + k * 0.4), 0.02, WOODD, 5)
    barrel(-hx + 0.6, -hz + 0.6); barrel(-hx + 1.2, -hz + 0.6, RUST, False)
    lamp_hang(0, H, -2); lamp_hang(0, H, 2)
    debris(hx, hz, 12)

def village_kahve():
    D, L, H = 9.0, 9.0, 3.0
    hx, hz = shell(D, L, H, PLASTB, FLOORW, WOODD, 'pitch', TILE, 1.5, base=STONE)
    sign(hx, 3.4, GREEN); awning(hx, 4.2, FABB)
    for z in (-hz + 1.3, hz - 1.3):                                     # masalar + tabureler
        for x in (-1.8, 1.0):
            table(x, z, 0.8, 0.8, 0.72)
            for dz in (-0.6, 0.6): stool(x, z + dz * (1 if z < 0 else -1))
            if random.random() < 0.6: box((x, F + 0.74, z), (0.4, 0.03, 0.25), WOODL)   # tavla
            cylv(x + 0.2, F + 0.73, F + 0.82, z + 0.15, 0.03, GLASS, v=6)
    counter(hx - 0.55, -3.3, 2.0, True)                                   # ocak tezgahı (arka sol)
    cylv(hx - 0.55, F + 1.05, F + 1.55, -2.8, 0.18, BRASS, r2=0.12, v=12)       # semaver
    cylv(hx - 0.55, F + 1.55, F + 1.7, -2.8, 0.07, BRASS, v=8)
    for k in range(5): cylv(hx - 0.5, F + 1.05, F + 1.13, -4.0 + k * 0.12, 0.025, GLASS, v=6)
    stove(hx - 0.6, 3.2, H)
    shelf(hx - 0.25, 2.9, 0.9, 1.4, 0.3, True, WOODD)
    picture(-hx + T + 0.02, -2.9, 1.8); picture(-hx + T + 0.02, 2.9, 1.8)
    box((hx - T - 0.02, 2.2, 0), (0.03, 0.6, 1.0), BLACK)                  # eski televizyon / pano
    lamp_hang(-1, H, -2.5); lamp_hang(-1, H, 2.5)
    debris(hx, hz, 8)

def village_jandarma():
    D, L, H = 8.0, 10.0, 3.0
    hx, hz = shell(D, L, H, PLAST, FLOORT, GREEN, 'pitch', SLATE, 1.3, base=STONED)
    sign(hx, 3.0, GREEN, txt_mat=WHITE)
    box((-hx - 0.04, 1.2, -1.4), (0.05, 0.6, 0.4), RED)                     # kırmızı çizgi pano
    table(-1.3, -hz + 1.2, 1.4, 0.75, 0.76, WOODD); chair(-1.3, -hz + 1.9, 0)
    box((-1.5, F + 0.82, -hz + 1.1), (0.35, 0.12, 0.25), OLIVE)              # telsiz
    cylv(-1.3, F + 0.88, F + 1.3, -hz + 1.0, 0.005, IRON, v=4)
    locker_row(hx - 0.35, -hz + 0.6, 4, True, OLIVE)
    # silah askısı (boş)
    box((hx - T - 0.05, 1.5, 2.4), (0.06, 1.3, 1.6), WOODD)
    for k in range(4): box((hx - T - 0.1, 1.5, 1.8 + k * 0.4), (0.06, 1.1, 0.04), WOOD)
    # nezarethane: sağ ön köşe, parmaklık
    for k in range(8): cylv(-0.4 + k * 0.35, F, H, hz - 2.1, 0.03, IRON, v=6)
    box((0.85, H - 0.1, hz - 2.1), (2.8, 0.08, 0.06), IRON)
    box((1.6, F + 0.25, hz - 0.5), (1.6, 0.4, 0.55), WOODD)                  # ranza
    picture(-hx + T + 0.02, 2.0, 1.9, True, RED)
    lamp_hang(0, H, 0)
    debris(hx, hz, 8)

def town_karakol():
    D, L, H = 11.0, 12.0, 3.4
    hx, hz = shell(D, L, H, BRICK, FLOORT, WHITE, 'flat', base=STONED, cornice=WHITE)
    box((-hx - 0.05, H - 0.4, 0), (0.06, 0.35, L), BLUE)                   # mavi bant
    sign(hx, 3.6, BLUE)
    for s in (-1, 1): sphere((-hx - 0.25, H + 0.75, s * 1.0), 0.16, RED if s < 0 else BLUE)   # siren
    for z in (-hz + 1.3, hz - 1.3):                                        # masalar
        table(-2.0, z, 1.5, 0.8, 0.76, WOODD); chair(-2.0, z + (0.6 if z < 0 else -0.6), 0 if z < 0 else 2)
        box((-2.3, F + 0.86, z), (0.4, 0.18, 0.3), PAPER)
        box((-1.6, F + 0.8, z), (0.3, 0.06, 0.4), BLACK)
    for k in range(3): cabinet(1.3 + k * 0.62, -hz + 0.4, 0.58, 1.4, 0.55, False, WOODG)   # dosya dolapları
    # hücre (arka sağ): parmaklık + ranza
    for k in range(10): cylv(0.8 + k * 0.4, F, H, hz - 2.3, 0.035, IRON, v=6)
    box((2.6, H - 0.15, hz - 2.3), (4.2, 0.1, 0.08), IRON)
    box((3.8, F + 0.3, hz - 0.55), (2.0, 0.5, 0.6), CONC)
    box((hx - T - 0.02, 1.8, -2.6), (0.03, 1.0, 1.4), WHITE); box((hx - T - 0.03, 1.8, -2.6), (0.02, 0.8, 1.2), BLUE)  # pano
    locker_row(hx - 0.35, 2.6, 1, True, BLUE)
    lamp_hang(-1.5, H, -2.8); lamp_hang(-1.5, H, 2.8); lamp_hang(2.5, H, 0)
    debris(hx, hz, 10)

def town_eczane():
    D, L, H = 10.0, 10.0, 3.3
    hx, hz = shell(D, L, H, PLAST, FLOORT, WHITE, 'flat', front_wins=[-3.0, 3.0], base=STONE, cornice=WHITE)
    sign(hx, 3.2, GREEN); awning(hx, 3.4, GREEN)
    box((-hx - 0.05, 2.75, -2.1), (0.06, 0.5, 0.18), RED); box((-hx - 0.05, 2.75, -2.1), (0.06, 0.18, 0.5), RED)   # haç
    for z in (-hz + 0.45, hz - 0.45):
        for k in range(3): shelf(-2.6 + k * 1.75, z, 1.6, 2.1, 0.35, False, WHITE)
    counter(hx - 1.6, -3.4, 2.2, True, WHITE, WOODL)
    box((hx - 1.6, F + 1.2, -3.0), (0.3, 0.3, 0.3), CHROME)                 # yazar kasa
    cabinet(hx - 0.3, 3.0, 1.6, 1.9, 0.45, True, WHITE)                    # ilaç dolabı
    box((hx - 0.53, F + 1.2, 3.0), (0.02, 1.5, 1.4), GLASS)
    box((1.4, F + 0.55, 3.2), (1.9, 0.08, 0.7), WHITE)                     # sedye
    for sx in (-1, 1): box((1.4 + sx * 0.85, F + 0.27, 3.2), (0.05, 0.52, 0.6), CHROME)
    box((1.4, F + 0.62, 3.2), (1.8, 0.06, 0.65), BED)
    lamp_hang(-1, H, 0); lamp_hang(2.5, H, 0)
    debris(hx, hz, 10)

def town_market():
    D, L, H = 10.0, 12.0, 3.3
    hx, hz = shell(D, L, H, PLASTP, FLOORT, WHITE, 'flat', front_wins=[-3.3, 3.3], base=STONE, cornice=WHITE)
    sign(hx, 4.0, RED); awning(hx, 5.0, FAB)
    for z in (-hz + 1.5, hz - 1.5):                                     # raf sıraları (yan şeritlerde)
        shelf(-1.0, z, 3.2, 1.7, 0.6, False, WOODL)
        shelf(2.4, z, 2.6, 1.7, 0.6, False, WOODL)
    for k in range(2): box((hx - 0.45, F + 1.0, -hz + 0.9 + k * 0.85), (0.7, 2.0, 0.8), WHITE, 0.03)   # buzdolapları
    for k in range(2): box((hx - 0.8, F + 1.0, -hz + 0.9 + k * 0.85), (0.02, 1.7, 0.65), GLASS)
    counter(-hx + 1.5, hz - 0.9, 1.8, False, WOOD, WOODL)                 # kasa
    box((-hx + 1.3, F + 1.2, hz - 0.9), (0.35, 0.25, 0.3), CHROME)
    for k in range(4): crate_stack(hx - 0.6 - (k % 2) * 0.6, 2.6 + (k // 2) * 0.6, 1 + k % 2)
    lamp_hang(-1.5, H, 0); lamp_hang(2.0, H, 0)
    debris(hx, hz, 14)

def town_garage():
    D, L, H = 11.0, 14.0, 4.0
    hx, hz = shell(D, L, H, CONC, CONC, IRON, 'shed', TIN, 0.9, front_wins=[-4.5, 4.5], base=None)
    box((-hx - 0.05, H - 0.4, 0), (0.06, 0.4, L), YEL)
    sign(hx, 3.6, YEL, y=3.2, txt_mat=BLACK)
    wreck_car(1.0, -hz + 2.3, RED)                                      # yan şeritte araba (z-)
    box((hx - 0.5, F + 0.45, 3.7), (0.8, 0.9, 2.6), WOODD)                # tezgah
    box((hx - 0.5, F + 0.92, 3.7), (0.85, 0.05, 2.7), IRON)
    box((hx - 0.25, F + 0.98, 2.8), (0.25, 0.12, 0.2), BLUE)               # mengene
    box((hx - T - 0.03, 1.9, 3.7), (0.04, 1.2, 2.6), WOODG)                # alet panosu
    for k in range(7): cyl((hx - T - 0.08, 1.5, 2.6 + k * 0.35), (hx - T - 0.08, 2.2, 2.6 + k * 0.35), 0.02, CHROME, 5)
    for k in range(3): barrel(-1.5 + k * 0.7, hz - 0.6, [RUST, BLUE, RED][k])
    for k in range(4): cyl((-3.8 + k * 0.05, F + 0.3 + k * 0.2, hz - 1.1), (-3.8 + k * 0.05, F + 0.3 + k * 0.2 + 0.18, hz - 1.1), 0.33, BLACK, 12)  # lastikler
    box((2.2, F + 0.01, -1.5), (1.5, 0.02, 1.0), BLACK)                    # yağ lekesi
    lamp_hang(-1, H - 0.3, 0); lamp_hang(3, H - 0.3, 0)
    debris(hx, hz, 12)

def town_lokanta():
    D, L, H = 10.0, 10.0, 3.3
    hx, hz = shell(D, L, H, PLASTG, FLOORW, WHITE, 'flat', front_wins=[-3.0, 3.0], base=STONE, cornice=WHITE)
    sign(hx, 3.4, RED); awning(hx, 4.2, FAB)
    for z in (-hz + 1.4, hz - 1.4):
        for x in (-2.6, -0.2):
            table(x, z, 0.9, 0.9, 0.75, WOODD)
            box((x, F + 0.76, z), (0.95, 0.01, 0.95), WHITE)
            chair(x - 0.65, z, 1); chair(x + 0.65, z, 3)
    counter(hx - 2.0, -3.4, 2.2, True, WOOD, WOODL)
    box((hx - 0.4, F + 0.45, -3.0), (0.65, 0.9, 1.6), CHROME)              # ocak
    for k in range(3): cylv(hx - 0.4, F + 0.92, F + 1.08, -3.5 + k * 0.5, 0.13, IRON, v=10)
    shelf(hx - 0.25, 3.0, 1.6, 1.8, 0.35, True, WOOD)
    for k in range(3): picture(-hx + T + 0.02, -3 + k * 3, 2.0)
    lamp_hang(-1.4, H, -2.8); lamp_hang(-1.4, H, 2.8); lamp_hang(2, H, 0)
    debris(hx, hz, 10)

def garrison_barracks():
    D, L, H = 10.0, 14.0, 3.2
    hx, hz = shell(D, L, H, OLIVE, FLOORW, WOODD, 'pitch', TIN, 1.5, side_wins=[-2.5, 2.5], back_wins=[-4.5, 0.0, 4.5], base=CONC)
    sign(hx, 3.4, OLIVE, txt_mat=YEL)
    for s in (-1, 1):
        for k in range(3): bunk(-2.3 + k * 2.4, s * (hz - 0.75))
    for k in range(4): locker_row(hx - 0.35, -hz + 2.3 + k * 0.55, 1, True, OLIVE)
    stove(-hx + 0.8, -hz + 2.5, H)
    for k in range(3): box((hx - 0.5, F + 0.2, 2.2 + k * 0.6), (0.6, 0.35, 0.45), OLIVE, 0.02)   # askeri sandık
    picture(hx - T - 0.02, 0, 1.9, True, GREEN)
    lamp_hang(-2, H, 0); lamp_hang(2, H, 0)
    debris(hx, hz, 12)

def garrison_armory():
    D, L, H = 9.0, 10.0, 3.2
    hx, hz = shell(D, L, H, CONC, CONC, IRON, 'flat', front_wins=[-3.0, 3.0], back_wins=[], side_wins=[], base=None, cornice=OLIVE)
    box((-hx - 0.05, H - 0.35, 0), (0.06, 0.3, L), OLIVE)
    sign(hx, 3.0, RED, txt_mat=WHITE)
    for s in (-1, 1):                                                    # silah rafları (yan duvarlar)
        z = s * (hz - 0.4)
        box((0, F + 1.0, z), (5.0, 2.0, 0.1), WOODD)
        for k in range(10):
            x = -2.2 + k * 0.48
            cyl((x, F + 0.35, z - s * 0.12), (x, F + 1.55, z - s * 0.12), 0.025, BLACK, 5)
            box((x, F + 0.3, z - s * 0.12), (0.06, 0.25, 0.12), WOODD)
        box((0, F + 0.25, z - s * 0.2), (5.0, 0.05, 0.25), WOOD)
    for k in range(3):
        for j in range(2): box((hx - 0.5 - j * 0.65, F + 0.22 + 0.0, 2.6 + k * 0.6), (0.6, 0.38, 0.5), OLIVE, 0.02)
    for k in range(3): box((hx - 0.5, F + 0.22, -2.6 - k * 0.6), (0.6, 0.38, 0.5), OLIVE, 0.02)
    lamp_hang(0, H, -1.5); lamp_hang(0, H, 1.5)
    debris(hx, hz, 8)

def coal_shed():
    D, L, H = 8.0, 8.0, 3.0
    hx, hz = D / 2, L / 2
    box((0, 0.03, 0), (D - 0.04, 0.06, L - 0.04), CONC)
    for x in (-hx + 0.15, hx - 0.15):
        for z in (-hz + 0.15, hz - 0.15): box((x, H / 2, z), (0.2, H, 0.2), TIMBER)
    wall_x(hx - 0.1, -hz, hz, H, WOODG, (), 0.12)
    for s in (-1, 1): wall_z(s * (hz - 0.06), 0, hx - 0.17, H * 0.7, WOODG, (), 0.12)
    slab((-hx - 0.4, H + 0.5, -hz - 0.4), (hx + 0.4, H, -hz - 0.4), (hx + 0.4, H, hz + 0.4), (-hx - 0.4, H + 0.5, hz + 0.4), 0.1, TIN)
    for s in (-1, 1):                                                   # kömür yığınları (yanlarda)
        for i in range(10):
            sphere((random.uniform(0.5, hx - 0.6), F + random.uniform(0.0, 0.5), s * random.uniform(2.6, hz - 0.5)), random.uniform(0.3, 0.6), COAL, (1, 0.6, 1))
    for k in range(3): box((hx - 0.5, F + 0.35, -1.0 + k * 0.9), (0.6, 0.6, 0.6), WOODL, 0.01)
    cyl((hx - 0.3, F + 0.1, 2.0), (hx - 0.3, F + 1.4, 2.4), 0.02, WOODD, 5)      # kürek sapı

def town_mine():
    D, L, H = 10.0, 12.0, 4.0
    hx, hz = D / 2, L / 2
    box((0, 0.03, 0), (D, 0.06, L), DIRT)
    # arka: kaya yamacı + ahşap destekli tünel ağzı
    for i in range(14):
        sphere((hx + random.uniform(-0.6, 0.9), random.uniform(0.5, 3.5), random.uniform(-hz, hz)), random.uniform(1.2, 2.2), STONED, (1, 0.9, 1))
    box((hx - 0.6, 1.6, 0), (0.6, 3.2, 3.0), BLACK)                       # karanlık ağız
    for s in (-1, 1): box((hx - 1.0, 1.6, s * 1.55), (0.3, 3.2, 0.3), TIMBER)
    box((hx - 1.0, 3.3, 0), (0.35, 0.35, 3.6), TIMBER)
    box((hx - 1.25, 3.75, 0), (0.06, 0.5, 2.0), WOODL)                       # tabela
    # raylar + kömür vagonları (yan şeritlerde)
    for s in (-0.5, 0.5): box((0, F + 0.04, s), (D, 0.08, 0.06), IRON)
    for k in range(int(D / 0.6)): box((-hx + 0.3 + k * 0.6, F + 0.02, 0), (0.12, 0.04, 1.4), WOODD)
    for zc in (-3.4, 3.4):
        box((-1.0, F + 0.65, zc), (1.4, 0.7, 1.0), RUST, 0.03)
        for sx in (-1, 1):
            for sz in (-1, 1): cyl((-1.0 + sx * 0.45, F + 0.18, zc + sz * 0.52), (-1.0 + sx * 0.45, F + 0.18, zc + sz * 0.6), 0.16, IRON, 8)
        for i in range(6): sphere((-1.0 + random.uniform(-0.45, 0.45), F + 1.05, zc + random.uniform(-0.3, 0.3)), 0.22, COAL, (1, 0.6, 1))
    # ofis kulübesi + fener direği
    box((-hx + 1.2, 1.2, -hz + 1.0), (2.0, 2.4, 1.6), WOODG)
    slab((-hx + 0.0, 2.6, -hz + 0.0), (-hx + 2.4, 2.4, -hz + 0.0), (-hx + 2.4, 2.4, -hz + 2.0), (-hx + 0.0, 2.6, -hz + 2.0), 0.08, TIN)
    cylv(-hx + 0.5, 0, 4.0, hz - 0.5, 0.08, TIMBER, v=8)
    cylv(-hx + 0.5, 3.6, 3.85, hz - 0.5, 0.15, IRON, r2=0.05, v=8); sphere((-hx + 0.5, 3.55, hz - 0.5), 0.08, GLOW)
    for i in range(8): sphere((random.uniform(-hx + 1, hx - 2), F + 0.1, random.choice([-1, 1]) * random.uniform(4.6, 5.6)), 0.4, COAL, (1, 0.5, 1))

# ===================================================================== DEKOR (girilmez)
def deco_house(wall=PLAST):
    D, L, H = 7.0, 7.0, 2.8
    hx, hz = D / 2, L / 2
    box((0, H / 2, 0), (D, H, L), wall)
    box((0, 0.2, 0), (D + 0.06, 0.4, L + 0.06), STONE)
    e = 0.4
    for s in (-1, 1): slab((s * (hx + e), H - 0.1, -hz - e), (0, H + 1.5, -hz - e), (0, H + 1.5, hz + e), (s * (hx + e), H - 0.1, hz + e), 0.12, TILE)
    for s in (-1, 1): gable(-hx, hx, H, 1.45, s * (hz - 0.1), 0.2, wall)
    for z in (-1.8, 1.8):
        box((-hx - 0.02, 1.55, z), (0.04, 1.0, 0.9), GLASS); box((-hx - 0.05, 1.0, z), (0.08, 0.06, 1.1), WOODD)
    box((-hx - 0.03, 1.1, 0), (0.05, 2.2, 1.0), WOODD)
    box((1.2, H + 1.2, 1.5), (0.5, 1.6, 0.5), STONE)

def deco_block(wall=BRICK, floors=2, trim=WHITE):
    D, L = 8.0, 10.0; H = floors * 3.0
    hx, hz = D / 2, L / 2
    box((0, H / 2, 0), (D, H, L), wall)
    box((0, H + 0.25, 0), (D + 0.2, 0.5, L + 0.2), trim)
    for f in range(floors):
        y = 1.6 + f * 3.0
        for z in (-3.3, -1.1, 1.1, 3.3):
            box((-hx - 0.02, y, z), (0.04, 1.3, 0.9), GLASS)
            box((-hx - 0.06, y - 0.7, z), (0.1, 0.08, 1.1), trim)
            box((-hx - 0.06, y + 0.7, z), (0.1, 0.12, 1.1), trim)
        if f > 0: box((-hx - 0.5, y - 1.2, 0), (0.9, 0.08, 2.4), IRON)        # balkon
        if f > 0:
            for k in range(7): cylv(-hx - 0.92, y - 1.15, y - 0.5, -1.15 + k * 0.38, 0.015, IRON, v=4)
    box((-hx - 0.04, 2.6, 0), (0.06, 0.45, 4.0), random.choice([RED, BLUE, GREEN]))   # dükkan tabelası
    box((-hx - 0.03, 1.1, 0), (0.05, 2.2, 1.2), WOODD)

def water_tower():
    for sx in (-1, 1):
        for sz in (-1, 1): cyl((sx * 1.4, 0, sz * 1.4), (sx * 1.0, 6.0, sz * 1.0), 0.1, RUST, 6)
    for y in (2.0, 4.0):
        for s in (-1, 1): box((0, y, s * 1.3), (2.6, 0.08, 0.08), RUST); box((s * 1.3, y, 0), (0.08, 0.08, 2.6), RUST)
    cylv(0, 6.0, 8.5, 0, 1.8, WOODG, v=16)
    cylv(0, 8.5, 9.4, 0, 2.0, TIN, r2=0.1, v=16)
    for y in (6.4, 7.4, 8.3): cylv(0, y - 0.03, y + 0.03, 0, 1.83, IRON, v=16)
    cyl((1.8, 7.5, 0), (2.4, 0.2, 0), 0.08, IRON, 6)

def watchtower():
    for sx in (-1, 1):
        for sz in (-1, 1): cyl((sx * 1.3, 0, sz * 1.3), (sx * 1.0, 5.0, sz * 1.0), 0.12, TIMBER, 6)
    box((0, 5.05, 0), (2.6, 0.12, 2.6), WOOD)
    for s in (-1, 1):
        box((0, 5.6, s * 1.25), (2.6, 1.0, 0.08), WOODG); box((s * 1.25, 5.6, 0), (0.08, 1.0, 2.42), WOODG)
    for sx in (-1, 1):
        for sz in (-1, 1): cylv(sx * 1.2, 5.1, 7.0, sz * 1.2, 0.06, TIMBER, v=6)
    slab((-1.7, 7.4, -1.7), (1.7, 7.4, -1.7), (1.7, 7.4, 1.7), (-1.7, 7.4, 1.7), 0.1, TIN)
    poly([(-1.7, 7.4, -1.7), (1.7, 7.4, -1.7), (1.7, 7.4, 1.7), (-1.7, 7.4, 1.7), (0, 8.1, 0)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (3, 2, 1, 0)], TIN)
    cylv(-1.2, 6.7, 6.95, 0, 0.18, IRON, r2=0.12, v=10); sphere((-1.35, 6.82, 0), 0.1, GLOW)   # projektör
    for k in range(10): box((1.4, 0.4 + k * 0.5, 0), (0.06, 0.05, 0.6), WOOD)      # merdiven
    for s in (-1, 1): cyl((1.4, 0, s * 0.3), (1.4, 5.0, s * 0.3), 0.03, WOOD, 5)

# ===================================================================== EŞYA (dış)
def p_well():
    cylv(0, 0, 0.8, 0, 0.75, STONE, v=14); cylv(0, 0.78, 0.86, 0, 0.8, STONED, v=14); cylv(0, 0.5, 0.82, 0, 0.6, BLACK, v=14)
    for s in (-1, 1): box((0, 1.4, s * 0.72), (0.12, 1.2, 0.12), TIMBER)
    cyl((0, 1.85, -0.75), (0, 1.85, 0.75), 0.06, WOOD, 8)
    slab((-0.7, 2.05, -1.0), (0, 2.45, -1.0), (0, 2.45, 1.0), (-0.7, 2.05, 1.0), 0.06, TILE)
    slab((0.7, 2.05, -1.0), (0.7, 2.05, 1.0), (0, 2.45, 1.0), (0, 2.45, -1.0), 0.06, TILE)
    cylv(0.4, 0.86, 1.15, 0.0, 0.14, WOOD, r2=0.16, v=8)

def p_hay():
    cyl((0, 0.65, -0.55), (0, 0.65, 0.55), 0.65, HAY, 14)
    cyl((1.2, 0.65, 0.2), (1.2, 0.65, 1.3), 0.65, HAY, 14)
    box((0.5, 0.25, -1.4), (1.0, 0.48, 0.5), HAY, 0.04)

def p_fence():  # 4 m çit parçası (z boyunca)
    for k in range(5): box((0, 0.6, -2 + k), (0.1, 1.2, 0.1), WOODG)
    for y in (0.4, 0.95): box((0, y, 0), (0.05, 0.1, 4.0), WOODG)

def p_tree():
    cyl((0, 0, 0), (0.1, 2.4, 0.05), 0.18, BARK, 7)
    for (x, y, z, r) in [(0, 3.0, 0, 1.4), (0.6, 2.6, 0.5, 0.9), (-0.5, 2.7, -0.4, 1.0), (0.1, 3.8, -0.2, 0.9)]:
        sphere((x, y, z), r, random.choice([LEAF, LEAFD]), (1, 0.85, 1))

def p_pine():
    cylv(0, 0, 1.2, 0, 0.16, BARK, v=7)
    for i, (y0, r) in enumerate([(1.0, 1.4), (2.2, 1.1), (3.3, 0.8), (4.3, 0.5)]):
        cylv(0, y0, y0 + 1.6, 0, r, LEAFD, r2=0.02, v=9, smooth=False)

def p_cart():
    box((0, 0.75, 0), (1.3, 0.1, 2.2), WOOD)
    for s in (-1, 1): box((s * 0.62, 0.95, 0), (0.06, 0.35, 2.2), WOOD)
    box((0, 0.95, 1.08), (1.3, 0.35, 0.06), WOOD)
    for s in (-1, 1): cyl((s * 0.72, 0.5, -0.2), (s * 0.8, 0.5, -0.2), 0.5, WOODD, 12)
    for s in (-1, 1): cyl((s * 0.35, 0.75, -1.1), (s * 0.35, 0.3, -2.4), 0.04, WOOD, 5)
    for i in range(4): hay_b = box((random.uniform(-0.3, 0.3), 1.05, random.uniform(-0.6, 0.6)), (0.5, 0.35, 0.5), HAY, 0.03)

def p_lamp():
    cylv(0, 0, 0.3, 0, 0.16, IRON, v=8); cylv(0, 0.3, 4.2, 0, 0.06, IRON, v=8)
    cyl((0, 4.0, 0), (-0.7, 4.2, 0), 0.04, IRON, 6)
    cylv(-0.75, 3.85, 4.1, 0, 0.22, IRON, r2=0.06, v=10); sphere((-0.75, 3.84, 0), 0.1, GLOW)

def p_car(): wreck_car(0, 0, random.choice([BLUE, GREEN, WHITE]))

def p_barrels():
    barrel(0, 0, RUST); barrel(0.62, 0.15, BLUE); barrel(0.25, 0.65, RED, True)

def p_sandbags():  # 4 m kum torbası siper (z boyunca)
    for row in range(3):
        for k in range(7):
            box((0, 0.17 + row * 0.3, -1.8 + k * 0.6 + (row % 2) * 0.3), (0.55, 0.3, 0.6), SAND, 0.08)

def p_bench():
    box((0, 0.45, 0), (0.45, 0.05, 1.6), WOOD)
    box((0.2, 0.75, 0), (0.05, 0.4, 1.6), WOOD)
    for s in (-1, 1): box((0, 0.22, s * 0.7), (0.45, 0.44, 0.06), IRON)

def p_rubble():
    for i in range(12):
        box((random.uniform(-1.2, 1.2), random.uniform(0.05, 0.4), random.uniform(-1.2, 1.2)), (random.uniform(0.2, 0.6), random.uniform(0.1, 0.35), random.uniform(0.2, 0.6)),
            random.choice([BRICK, STONED, CONC, WOODG]))

# ===================================================================== ÜRET
ITEMS = [
    ("Village_House", village_house, (0, 0)), ("Village_Barn", village_barn, (12, 0)), ("Village_Kahve", village_kahve, (26, 0)),
    ("Village_Jandarma", village_jandarma, (38, 0)), ("Village_CoalShed", coal_shed, (50, 0)),
    ("Town_Karakol", town_karakol, (0, 20)), ("Town_Eczane", town_eczane, (14, 20)), ("Town_Market", town_market, (27, 20)),
    ("Town_Garage", town_garage, (41, 20)), ("Town_Lokanta", town_lokanta, (56, 20)), ("Town_Mine", town_mine, (70, 20)),
    ("Garrison_Barracks", garrison_barracks, (0, 40)), ("Garrison_Armory", garrison_armory, (14, 40)),
    ("Deco_House", lambda: deco_house(PLASTG), (26, 40)), ("Deco_BlockA", lambda: deco_block(BRICK, 2, WHITE), (38, 40)),
    ("Deco_BlockB", lambda: deco_block(PLASTP, 3, WHITE), (50, 40)), ("Deco_WaterTower", water_tower, (62, 40)), ("Deco_Watchtower", watchtower, (72, 40)),
    ("Prop_Well", p_well, (0, 56)), ("Prop_Hay", p_hay, (5, 56)), ("Prop_Fence", p_fence, (10, 56)), ("Prop_Tree", p_tree, (14, 56)),
    ("Prop_Pine", p_pine, (19, 56)), ("Prop_Cart", p_cart, (24, 56)), ("Prop_Lamp", p_lamp, (29, 56)), ("Prop_Car", p_car, (34, 56)),
    ("Prop_Barrels", p_barrels, (39, 56)), ("Prop_Sandbags", p_sandbags, (43, 56)), ("Prop_Bench", p_bench, (47, 56)), ("Prop_Rubble", p_rubble, (51, 56)),
]
if globals().get("LIB_ONLY"):
    raise SystemExit  # yalnız yardımcılar (intro.py gibi başka scriptler kullanır)
for name, fn, slot in ITEMS:
    at()
    fn()
    finish(name, slot)

# ===================================================================== önizleme
scn = bpy.context.scene
if globals().get("ENGINE"):
    scn.render.engine = ENGINE
    if ENGINE == "BLENDER_WORKBENCH":
        scn.display.shading.color_type = "MATERIAL"; scn.display.shading.light = "STUDIO"
        scn.display.shading.show_shadows = True; scn.display.shading.show_cavity = True
for ob in list(scn.objects):
    if ob.type in ('CAMERA', 'LIGHT'): bpy.data.objects.remove(ob, do_unlink=True)
ld = bpy.data.lights.new("L", 'SUN'); ld.energy = 3.5; lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
lo.rotation_euler = (0.9, 0.3, 0.8)
scn.world = scn.world or bpy.data.worlds.new("W")
scn.world.use_nodes = True
bg = scn.world.node_tree.nodes.get("Background")
if bg: bg.inputs[0].default_value = (0.5, 0.55, 0.6, 1); bg.inputs[1].default_value = 0.8
def shot(fname, cam_u, look_u, lens=30):
    cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
    cam.location = B(*cam_u); cam.rotation_mode = 'QUATERNION'
    cam.rotation_quaternion = (B(*look_u) - cam.location).to_track_quat('-Z', 'Y'); cd.lens = lens; cd.clip_start = 0.05; scn.camera = cam
    scn.render.resolution_x, scn.render.resolution_y = 1400, 760
    scn.render.filepath = os.path.join(PREV, fname); bpy.ops.render.render(write_still=True)
for nm, cu, lu, ln in globals().get("EXTRA_SHOTS", []): shot(nm, cu, lu, ln)
if globals().get("SHOTS", True):
    shot("village.png", (-14, 14, -8), (22, 0, 0), 22)
    shot("town.png", (-14, 16, 12), (34, 0, 20), 20)
    shot("garrison.png", (-12, 16, 30), (40, 2, 42), 20)
    shot("props.png", (-8, 9, 48), (26, 0, 56), 22)
    # iç mekânlar: çatıyı görmeden yukarıdan kesit yerine kapıdan içeri bak
    shot("in_kahve.png", (26 - 4.3, 1.7, 0), (26 + 3, 1.0, 0), 16)
    shot("in_market.png", (27 - 4.8, 1.7, 20), (27 + 3, 1.0, 20), 16)
    shot("in_karakol.png", (0 - 5.3, 1.7, 20), (3, 1.0, 20), 16)
print("BRAKEMAN town OK", done)
