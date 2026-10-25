# BRAKEMAN — Blender araçları

Oyundaki modeller bu scriptlerle Blender'da kodla üretildi. Çıktılar (FBX) zaten `Assets/BRAKEMAN/Art/` içinde;
bunları sadece modeli değiştirmek isterseniz yeniden çalıştırın.

Blender > Scripting > Python konsolu:

    exec(open(r'<proje yolu>\Tools\Blender\rifle.py', encoding='utf-8').read())

| Script | Ne yapar | Çıktı |
|---|---|---|
| rifle.py | Nişancı tüfeği + takılabilir parçalar (dürbün, uzun şarjör, namlu freni) | Art/Models/Weapons/Rifle.fbx |
| coal.py | Kömür kovası + kömür yığını | Art/Models/Coal/*.fbx |
| train_model.py | Lokomotif gövdesi + vagon alt takımı | Art/Models/Train/*.fbx |
| passengers.py / uacp*.py | Quaternius karakterlerini kopyalar, renk listesini çıkarır | Art/Characters/UACP |
| download.py | Poly Haven modellerini indirir | Art/Models |

Not: scriptlerdeki çıktı yolları (OUT = ...) sizin bilgisayarınızdaki proje yoluna göre değiştirilmeli.
Sonra Unity'de BRAKEMAN > 1 - Sahneyi Kur.
