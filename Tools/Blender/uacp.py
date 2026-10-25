# BRAKEMAN: Quaternius Ultimate Animated Character Pack (CC0) indir ve listele
import urllib.request, zipfile, os, shutil, json
URL = "https://opengameart.org/sites/default/files/ultimate_animated_character_pack_by_quaternius.zip"
BASE = r"D:\indirilenler\BRAKEMAN_Assets\uacp"
os.makedirs(BASE, exist_ok=True)
zp = os.path.join(BASE, "uacp.zip")
if not os.path.exists(zp) or os.path.getsize(zp) < 1000000:
    req = urllib.request.Request(URL, headers={"User-Agent": "Mozilla/5.0"})
    with urllib.request.urlopen(req, timeout=300) as r, open(zp, "wb") as f:
        shutil.copyfileobj(r, f)
ex = os.path.join(BASE, "x")
with zipfile.ZipFile(zp) as z:
    names = z.namelist()
    z.extractall(ex)
json.dump(names, open(os.path.join(BASE, "uacp_list.json"), "w"), indent=0)
print("BRAKEMAN uacp:", len(names), "dosya")
