import bpy, os
SRC = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art\Characters\UACP"
lines = []
for fn in sorted(os.listdir(SRC)):
    if not fn.lower().endswith(".fbx"): continue
    char = fn[:-4]
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.materials): bpy.data.materials.remove(m)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, fn))
    for o in bpy.data.objects:
        if o.type != 'MESH': continue
        for i, s in enumerate(o.material_slots):
            m = s.material
            if m is None: continue
            c = list(m.diffuse_color)[:3]
            if m.use_nodes and m.node_tree:
                for n in m.node_tree.nodes:
                    if n.type == 'BSDF_PRINCIPLED':
                        inp = n.inputs['Base Color']
                        c = list(inp.default_value)[:3]
                        if inp.is_linked:
                            src = inp.links[0].from_node
                            extra = src.type + (":" + src.image.filepath if getattr(src, 'image', None) else "")
                            if src.type == 'RGB': c = list(src.outputs[0].default_value)[:3]
                            lines.append(f"#LINK {char}|{m.name}|{extra}")
                        break
            name = m.name.split('.')[0]
            lines.append(f"{char}|{i}|{name}|{c[0]:.4f},{c[1]:.4f},{c[2]:.4f}")
open(os.path.join(SRC, "colors2.txt"), "w", encoding="utf-8").write("\n".join(lines))
print("BRAKEMAN colors OK", len(lines))
