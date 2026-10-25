# BRAKEMAN: yolcu karakterlerini UACP klasörüne kopyala ve hepsinin renklerini colors.txt'ye yaz
import bpy, os, shutil
SRC = r"D:\indirilenler\BRAKEMAN_Assets\uacp\x\Ultimate Animated Character Pack - Nov 2019\FBX"
DST = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Characters\UACP"
EXTRA = ["Casual_Female", "Casual2_Male", "Casual3_Male", "Casual3_Female", "OldClassy_Male",
         "OldClassy_Female", "Suit_Male", "Suit_Female", "Doctor_Female_Young", "Doctor_Male_Old"]
for n in EXTRA:
    s = os.path.join(SRC, n + ".fbx")
    if os.path.exists(s): shutil.copy2(s, os.path.join(DST, n + ".fbx"))
lines = []
for fn in sorted(os.listdir(DST)):
    if not fn.lower().endswith(".fbx"): continue
    char = fn[:-4]
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.materials): bpy.data.materials.remove(m)
    bpy.ops.import_scene.fbx(filepath=os.path.join(DST, fn))
    for o in bpy.data.objects:
        if o.type != 'MESH': continue
        for i, sl in enumerate(o.material_slots):
            m = sl.material
            if m is None: continue
            c = list(m.diffuse_color)[:3]
            if m.node_tree:
                for nd in m.node_tree.nodes:
                    if nd.type == 'BSDF_PRINCIPLED':
                        c = list(nd.inputs['Base Color'].default_value)[:3]; break
            lines.append(f"{char}|{i}|{m.name.split('.')[0]}|{c[0]:.4f},{c[1]:.4f},{c[2]:.4f}")
open(os.path.join(DST, "colors.txt"), "w", encoding="utf-8").write("\n".join(lines))
print("BRAKEMAN passengers OK", len(lines))
