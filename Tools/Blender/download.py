# BRAKEMAN - Poly Haven (CC0) kaplama + model indirici.
# Indirir: D:\indirilenler\BRAKEMAN_Assets ; kopyalar: Unity projesi Assets\BRAKEMAN\Art
import json, os, shutil, urllib.request

ROOT = r"D:\indirilenler\BRAKEMAN_Assets"
UNITY_ART = r"D:\Egitim\GitHub\BRAKEMAN\Assets\BRAKEMAN\Art"

TEXTURES = ["rusty_metal_02", "metal_plate_02", "corrugated_iron_02", "brown_planks_05", "dark_planks",
            "gravel", "burned_ground_01", "chipped_concrete", "dark_rock", "concrete_block_wall"]
MODELS = ["wooden_crate_02", "old_military_crate", "barrel_03", "dead_tree_trunk", "dead_tree_trunk_02",
          "tree_stump_01", "boulder_01", "rock_07", "covered_car", "painted_wooden_bench",
          "metal_toolbox", "bench_vice_01"]

UA = {"User-Agent": "BRAKEMAN-student-project/1.0"}
log = []

def get_json(url):
    with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60) as f:
        return json.loads(f.read().decode("utf-8"))

def download(url, path):
    if os.path.exists(path) and os.path.getsize(path) > 0:
        return
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=120) as f, open(path, "wb") as o:
        shutil.copyfileobj(f, o)

def pick(files, keys, res="1k", fmt="jpg"):
    for k in keys:
        if k in files and res in files[k] and fmt in files[k][res]:
            return files[k][res][fmt]["url"]
    return None

# ---- Kaplamalar ----
for tid in TEXTURES:
    try:
        files = get_json("https://api.polyhaven.com/files/" + tid)
        maps = {"albedo": pick(files, ["Diffuse", "diff"]), "normal": pick(files, ["nor_gl"]),
                "rough": pick(files, ["Rough", "rough"])}
        for name, url in maps.items():
            if not url:
                continue
            src = os.path.join(ROOT, "Textures", tid, name + ".jpg")
            download(url, src)
            dst = os.path.join(UNITY_ART, "Textures", tid, name + ".jpg")
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            shutil.copy2(src, dst)
        log.append(("tex", tid, "ok"))
    except Exception as e:
        log.append(("tex", tid, "HATA " + str(e)[:100]))

# ---- Modeller (FBX 1k + kaplamaları) ----
for mid in MODELS:
    try:
        files = get_json("https://api.polyhaven.com/files/" + mid)
        fbx = files.get("fbx", {}).get("1k", {}).get("fbx")
        if not fbx:
            log.append(("model", mid, "fbx yok"))
            continue
        base = os.path.join(ROOT, "Models", mid)
        download(fbx["url"], os.path.join(base, mid + ".fbx"))
        for rel, info in fbx.get("include", {}).items():
            download(info["url"], os.path.join(base, rel.replace("/", os.sep)))
        dst = os.path.join(UNITY_ART, "Models", mid)
        if os.path.exists(dst):
            shutil.rmtree(dst)
        shutil.copytree(base, dst)
        log.append(("model", mid, "ok"))
    except Exception as e:
        log.append(("model", mid, "HATA " + str(e)[:100]))

with open(os.path.join(UNITY_ART, "CREDITS.txt"), "w", encoding="utf-8") as f:
    f.write("BRAKEMAN - kullanilan hazir assetler\n")
    f.write("Kaplamalar ve modeller: Poly Haven (https://polyhaven.com) - CC0 (kamu malı, atif zorunlu degil)\n\n")
    for t, n, s in log:
        f.write(f"{t}: {n} -> {s}\n")

with open(os.path.join(ROOT, "download_log.json"), "w", encoding="utf-8") as f:
    json.dump(log, f, indent=1)
print("BRAKEMAN download bitti:", sum(1 for l in log if l[2] == "ok"), "/", len(log))
