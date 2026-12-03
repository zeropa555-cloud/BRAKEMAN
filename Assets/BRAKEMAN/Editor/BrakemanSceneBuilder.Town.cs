// ============================================================================
// BRAKEMAN: Son Sefer · BrakemanSceneBuilder.Town.cs
// Mekanik: Editör aracı: yağma yerleşimlerini (Hurda Köyü, Maden Kasabası, Eski Garnizon) Blender
//          modelleriyle kurar.
// Neden:   Yerleşim tasarımını tekrar kurulabilir yapmak için.
// ============================================================================

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// YAĞMA YERLEŞİMLERİ (v4 — dağınık, duraktan 20-90 m içeride; Blender: Tools/Blender/town.py):
///   Köy (Hurda Köyü), Kasaba (Maden Kasabası), Garnizon (Eski Garnizon).
/// Her yerleşim: raya bakan bir sıra girilebilir bina (içleri eşyalı, sandıklar ortada, bazılarında pusuda zombi),
/// arkada sokak ve dekor binalar, ağaçlar, lambalar, araba enkazları.
/// Prefablar (Prefabs/Settlement_*) bir kere kurulur; yerlerini / sandıkları / pusu noktalarını elle değiştirebilirsin.
/// Sıfırdan kurmak için prefabı sil ve "Sahneyi Kur"a bas.
/// </summary>
public static partial class BrakemanSceneBuilder
{
    const string TownDir = RootDir + "/Art/Models/Town";
    const string VillagePath = PrefabDir + "/Settlement_Koy.prefab";
    const string TownPath = PrefabDir + "/Settlement_Kasaba.prefab";
    const string GarrisonPath = PrefabDir + "/Settlement_Garnizon.prefab";

    static readonly (string name, Color c, float metal, float smooth)[] TownMatDefs =
    {
        ("TStone", new Color(0.52f, 0.49f, 0.44f), 0f, 0.15f), ("TStoneDark", new Color(0.33f, 0.31f, 0.29f), 0f, 0.15f),
        ("TPlaster", new Color(0.82f, 0.76f, 0.64f), 0f, 0.1f), ("TPlasterGreen", new Color(0.5f, 0.6f, 0.45f), 0f, 0.1f),
        ("TPlasterBlue", new Color(0.48f, 0.58f, 0.68f), 0f, 0.1f), ("TPlasterPink", new Color(0.78f, 0.55f, 0.5f), 0f, 0.1f),
        ("TBrick", new Color(0.55f, 0.26f, 0.18f), 0f, 0.15f), ("TBrickDark", new Color(0.36f, 0.18f, 0.13f), 0f, 0.15f),
        ("TTimber", new Color(0.36f, 0.23f, 0.13f), 0f, 0.25f), ("TWood", new Color(0.55f, 0.37f, 0.2f), 0f, 0.3f),
        ("TWoodLight", new Color(0.72f, 0.55f, 0.34f), 0f, 0.3f), ("TWoodDark", new Color(0.36f, 0.23f, 0.12f), 0f, 0.3f),
        ("TWoodGrey", new Color(0.47f, 0.44f, 0.4f), 0f, 0.15f), ("TRoofTile", new Color(0.6f, 0.27f, 0.16f), 0f, 0.25f),
        ("TRoofTin", new Color(0.45f, 0.47f, 0.48f), 0.35f, 0.4f), ("TRoofSlate", new Color(0.26f, 0.27f, 0.3f), 0f, 0.3f),
        ("TFloorWood", new Color(0.48f, 0.33f, 0.19f), 0f, 0.3f), ("TFloorTile", new Color(0.68f, 0.66f, 0.6f), 0f, 0.45f),
        ("TConcrete", new Color(0.55f, 0.55f, 0.53f), 0f, 0.1f), ("TGlass", new Color(0.18f, 0.23f, 0.25f), 0.1f, 0.85f),
        ("TIron", new Color(0.26f, 0.26f, 0.27f), 0.4f, 0.45f), ("TRust", new Color(0.45f, 0.24f, 0.12f), 0.15f, 0.2f),
        ("TChrome", new Color(0.7f, 0.7f, 0.72f), 0.6f, 0.65f), ("TPaintRed", new Color(0.6f, 0.12f, 0.08f), 0f, 0.35f),
        ("TPaintBlue", new Color(0.17f, 0.3f, 0.52f), 0f, 0.35f), ("TPaintGreen", new Color(0.22f, 0.42f, 0.24f), 0f, 0.35f),
        ("TPaintYellow", new Color(0.85f, 0.65f, 0.15f), 0f, 0.35f), ("TPaintWhite", new Color(0.88f, 0.87f, 0.82f), 0f, 0.3f),
        ("TPaintBlack", new Color(0.08f, 0.08f, 0.09f), 0f, 0.4f), ("TFabricRed", new Color(0.55f, 0.14f, 0.12f), 0f, 0.1f),
        ("TFabricBlue", new Color(0.2f, 0.28f, 0.45f), 0f, 0.1f), ("TBedding", new Color(0.8f, 0.77f, 0.7f), 0f, 0.1f),
        ("TRug", new Color(0.55f, 0.2f, 0.15f), 0f, 0.05f), ("THay", new Color(0.78f, 0.65f, 0.3f), 0f, 0.05f),
        ("TLeaf", new Color(0.27f, 0.4f, 0.18f), 0f, 0.15f), ("TLeafDark", new Color(0.16f, 0.28f, 0.16f), 0f, 0.15f),
        ("TBark", new Color(0.3f, 0.21f, 0.14f), 0f, 0.1f), ("TDirt", new Color(0.36f, 0.29f, 0.2f), 0f, 0.05f),
        ("TSandbag", new Color(0.6f, 0.53f, 0.38f), 0f, 0.05f), ("TOlive", new Color(0.3f, 0.33f, 0.18f), 0f, 0.2f),
        ("TBrass", new Color(0.75f, 0.56f, 0.22f), 0.55f, 0.55f), ("TGlowWarm", new Color(1f, 0.75f, 0.4f), 0f, 0.5f),
        ("TPaper", new Color(0.88f, 0.85f, 0.76f), 0f, 0.1f), ("TCoal", new Color(0.09f, 0.09f, 0.09f), 0f, 0.3f),
        ("TBottle", new Color(0.25f, 0.5f, 0.35f), 0f, 0.8f), ("TCardboard", new Color(0.62f, 0.48f, 0.3f), 0f, 0.05f),
        // yeni yağma tipleri (Blender: sites.py)
        ("TCharred", new Color(0.07f, 0.065f, 0.06f), 0f, 0.05f), ("TAsh", new Color(0.3f, 0.29f, 0.27f), 0f, 0.03f),
        ("TEmber", new Color(1f, 0.35f, 0.08f), 0f, 0.4f), ("TCanvas", new Color(0.66f, 0.63f, 0.52f), 0f, 0.08f),
        ("TCanvasOlive", new Color(0.36f, 0.38f, 0.24f), 0f, 0.08f),
    };

    static Material TownMat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Props/Town_{name}.mat");

    /// <summary>Üç yerleşim prefabı (yoksa kurulur). Modeller yoksa null döner (eski yerleşim kullanılır).</summary>
    static Dictionary<string, GameObject> BuildTownPrefabs(bool force)
    {
        var res = new Dictionary<string, GameObject>();
        if (Load($"{TownDir}/Village_House.fbx") == null)
        {
            Debug.LogWarning("BRAKEMAN: şehir modelleri yok (Blender'da town.py çalıştır) — eski yerleşim kullanılıyor.");
            return res;
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { TownDir }))
            SetupImportMats(AssetDatabase.GUIDToAssetPath(guid), TownMatDefs, "Town");
        TameGlow($"{MatDir}/Props/Town_TGlowWarm.mat", new Color(1f, 0.75f, 0.4f), 2.2f);
        TameGlow($"{MatDir}/Props/Town_TEmber.mat", new Color(1f, 0.35f, 0.08f), 3f);

        // v4: dağınık yerleşim. Eski otomatik (V3) prefablar bir kez yeniden kurulur; V4 ve sonrası elle düzenlenebilir.
        res["koy"] = NeedTown(force, VillagePath) ? BuildVillage() : Load(VillagePath);
        res["kasaba"] = NeedTown(force, TownPath) ? BuildTown() : Load(TownPath);
        res["garnizon"] = NeedTown(force, GarrisonPath) ? BuildGarrison() : Load(GarrisonPath);
        return res;
    }

    static bool NeedTown(bool force, string path)
    {
        if (force || !Exists(path)) return true;
        var g = Load(path);
        return g != null && g.transform.Find("V4_Town") == null && g.transform.Find("V3_Town") != null;
    }

    static GameObject SettlementFor(string stationName, Dictionary<string, GameObject> towns, GameObject fallback)
    {
        string n = stationName.ToLowerInvariant();
        GameObject g = null;
        if (n.Contains("köy") || n.Contains("koy")) towns.TryGetValue("koy", out g);
        else if (n.Contains("garnizon")) towns.TryGetValue("garnizon", out g);
        else towns.TryGetValue("kasaba", out g);
        return g != null ? g : fallback;
    }

    // ------------------------------------------------------------------ yardımcılar
    /// <summary>Blender modeli: kök + MeshCollider (duvarlar, eşyalar: içinden geçilmez).</summary>
    static GameObject TownModel(string file, Transform parent, Vector3 pos, float yaw = 0f, bool collide = true, string name = null)
    {
        var asset = Load($"{TownDir}/{file}.fbx");
        if (asset == null) return null;
        var g = AddModel(asset, parent, name ?? file, pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
        foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
        {
            if (collide)
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
            var r = mf.GetComponent<Renderer>();
            if (r != null) r.shadowCastingMode = ShadowCastingMode.TwoSided;   // ince duvarlardan ışık sızmasın
        }
        return g;
    }

    /// <summary>
    /// Girilebilen bina = LootZone (kapı -x, raya bakar) + model + iç ışık + sandıklar (orta şeritte) + pusu noktası.
    /// Bina yerel: x -D/2 (ön) .. +D/2 (arka), z ray boyunca.
    /// </summary>
    static Transform TownBuilding(Transform parent, string file, string zoneName, LootKind kind, float z, float D, float L, float H,
                                  LootKind[] crates, float lurkChance, bool enclosed = true)
    {
        float cx = 9.0f + D * 0.5f;   // ön yüz x = 9 (peronun hemen arkası)
        var zt = Zone(parent, zoneName, kind, new Vector3(cx, 1f, z), new Vector2(D, L));
        zt.GetComponent<LootZone>().enclosed = enclosed;
        TownModel(file, zt, Vector3.zero, 0f, true, "Model");
        if (enclosed)
            PointLight(zt, new Vector3(0f, H - 0.75f, 0f), new Color(1f, 0.74f, 0.45f), Mathf.Max(D, L) * 0.75f, 0.9f);
        Box("Step", zt, new Vector3(-D * 0.5f - 0.45f, 0.04f, 0f), new Vector3(0.9f, 0.08f, 2.2f), M["Platform"], false);

        float hx = D * 0.5f;
        var spots = enclosed
            ? new[] { new Vector3(hx - 1.5f, 0f, 1.3f), new Vector3(-0.6f, 0f, -1.4f), new Vector3(hx - 1.5f, 0f, -1.3f) }
            : new[] { new Vector3(0.6f, 0f, 1.6f), new Vector3(1.8f, 0f, -1.6f), new Vector3(-0.8f, 0f, -1.5f) };
        for (int i = 0; i < crates.Length && i < spots.Length; i++) LootCrateAt(zt, crates[i], spots[i]);

        if (lurkChance > 0f)
        {
            var ls = new GameObject("LurkerSpot");
            ls.transform.SetParent(zt, false);
            ls.transform.localPosition = new Vector3(enclosed ? hx - 1.2f : 1.0f, 0.06f, 0f);
            ls.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);   // kapıya bakar
            ls.AddComponent<LurkerSpot>().chance = lurkChance;
        }
        return zt;
    }

    static void Ground(Transform t, string matName, float x0, float x1, float zLen = 104f)
    {
        var m = TownMat(matName) ?? M["Platform"];
        Box("Ground_" + matName, t, new Vector3((x0 + x1) * 0.5f, 0.5f, 0f), new Vector3(x1 - x0, 1f, zLen), m);
    }

    static void Strip(Transform t, string name, string matName, float x0, float x1, float zLen = 104f)
    {
        var m = TownMat(matName) ?? M["Platform"];
        Box(name, t, new Vector3((x0 + x1) * 0.5f, 1.005f, 0f), new Vector3(x1 - x0, 0.02f, zLen), m, false);
    }

    static void Deco(Transform t, string file, float x, float z, float yaw = 0f, bool collide = true)
        => TownModel(file, t, new Vector3(x, 1f, z), yaw, collide);

    // ------------------------------------------------------------------ v4: dağınık yerleşim yardımcıları
    /// <summary>Kapısı (yerel -x) c noktasına bakan açı, 15°'ye yuvarlanmış.</summary>
    static float FaceYaw(float x, float z, float cx, float cz)
    {
        float yaw = Mathf.Atan2(cz - z, -(cx - x)) * Mathf.Rad2Deg;
        return Mathf.Round(yaw / 15f) * 15f;
    }

    /// <summary>Herhangi bir yerde, kapısı (cx,cz)'ye bakan girilebilir bina.</summary>
    static Transform TownHouse(Transform parent, string file, string zoneName, LootKind kind, float x, float z, float cx, float cz,
                               float D, float L, float H, LootKind[] crates, float lurkChance, bool enclosed = true)
    {
        var zt = TownBuilding(parent, file, zoneName, kind, 0f, D, L, H, crates, lurkChance, enclosed);
        zt.localPosition = new Vector3(x, 1f, z);
        zt.localRotation = Quaternion.Euler(0f, FaceYaw(x, z, cx, cz), 0f);
        return zt;
    }

    /// <summary>İki nokta arasında toprak / taş yol şeridi.</summary>
    static void PathSeg(Transform t, string matName, float x0, float z0, float x1, float z1, float w)
    {
        var m = TownMat(matName) ?? M["Platform"];
        var a = new Vector3(x0, 1.006f, z0); var b = new Vector3(x1, 1.006f, z1);
        var g = Box("Path", t, (a + b) * 0.5f, new Vector3(w, 0.02f, Vector3.Distance(a, b) + w * 0.5f), m, false);
        g.transform.localRotation = Quaternion.LookRotation(b - a);
    }

    static void DecoYaw(Transform t, string file, float x, float z, float cx, float cz, bool collide = true)
        => TownModel(file, t, new Vector3(x, 1f, z), FaceYaw(x, z, cx, cz), collide);

    /// <summary>Boş yerlere rastgele ağaç (binalara ve yollara değmeden).</summary>
    static void Trees(Transform t, int seed, int count, float x0, float x1, float z0, float z1, List<Vector3> busy)
    {
        var rng = new System.Random(seed);
        int placed = 0;
        for (int tries = 0; placed < count && tries < count * 30; tries++)
        {
            float x = x0 + (float)rng.NextDouble() * (x1 - x0), z = z0 + (float)rng.NextDouble() * (z1 - z0);
            bool ok = true;
            foreach (var b in busy) if (new Vector2(b.x - x, b.z - z).magnitude < b.y) { ok = false; break; }
            if (!ok) continue;
            Deco(t, rng.NextDouble() < 0.5 ? "Prop_Tree" : "Prop_Pine", x, z, (float)rng.NextDouble() * 360f, false);
            busy.Add(new Vector3(x, 3f, z));
            placed++;
        }
    }

    /// <summary>Yol boyunca ağaç gelmesin: (x, yarıçap, z) çemberleri.</summary>
    static void BusyLine(List<Vector3> busy, float x0, float z0, float x1, float z1, float r)
    {
        int n = Mathf.CeilToInt(Vector2.Distance(new Vector2(x0, z0), new Vector2(x1, z1)) / (r * 0.8f)) + 1;
        for (int i = 0; i <= n; i++) { float k = i / (float)n; busy.Add(new Vector3(Mathf.Lerp(x0, x1, k), r, Mathf.Lerp(z0, z1, k))); }
    }

    // ------------------------------------------------------------------ KÖY (Hurda Köyü) — kuyunun etrafına dağılmış evler
    static GameObject BuildVillage()
    {
        var root = new GameObject("Settlement_Koy");
        var t = root.transform;
        new GameObject("V4_Town").transform.SetParent(t, false);
        Box("Ground_TDirt", t, new Vector3(60f, 0.5f, 0f), new Vector3(104f, 1f, 190f), TownMat("TDirt") ?? M["Platform"]);
        float cx = 58f, cz = 0f;
        var busy = new List<Vector3>();
        // peron → köy meydanı yolu + meydan halkası
        PathSeg(t, "TStoneDark", 8.5f, 0f, cx - 9f, 0f, 3.2f); BusyLine(busy, 8.5f, 0f, cx, 0f, 4f);
        for (int k = 0; k < 8; k++)
        {
            float a0 = k * Mathf.PI / 4f, a1 = (k + 1) * Mathf.PI / 4f;
            PathSeg(t, "TStoneDark", cx + Mathf.Cos(a0) * 11f, Mathf.Sin(a0) * 11f, cx + Mathf.Cos(a1) * 11f, Mathf.Sin(a1) * 11f, 2.6f);
        }
        busy.Add(new Vector3(cx, 14f, cz));

        (string f, string n, LootKind k, float x, float z, float D, float L, float H, LootKind[] c, float lurk, bool enc)[] houses =
        {
            ("Village_House", "Köy Evi", LootKind.Karisik, 32f, -30f, 8f, 8f, 2.9f, new[] { LootKind.Karisik, LootKind.Komur }, 0.25f, true),
            ("Village_Barn", "Ahır", LootKind.Hurda, 52f, -46f, 10f, 12f, 3.6f, new[] { LootKind.Hurda, LootKind.Hurda, LootKind.Karisik }, 0.5f, true),
            ("Village_Kahve", "Köy Kahvesi", LootKind.Karisik, 76f, -22f, 9f, 9f, 3.0f, new[] { LootKind.Karisik, LootKind.Komur, LootKind.Karisik }, 0.9f, true),
            ("Village_Jandarma", "Jandarma", LootKind.Mermi, 74f, 26f, 8f, 10f, 3.0f, new[] { LootKind.Mermi, LootKind.Mermi, LootKind.Nadir }, 0.9f, true),
            ("Village_CoalShed", "Kömürlük", LootKind.Komur, 38f, 28f, 8f, 8f, 3.0f, new[] { LootKind.Komur, LootKind.Komur }, 0f, false),
            ("Village_House", "Muhtar Evi", LootKind.Karisik, 94f, 0f, 8f, 8f, 2.9f, new[] { LootKind.Karisik, LootKind.Nadir }, 0.7f, true),
        };
        foreach (var h in houses)
        {
            TownHouse(t, h.f, h.n, h.k, h.x, h.z, cx, cz, h.D, h.L, h.H, h.c, h.lurk, h.enc);
            busy.Add(new Vector3(h.x, Mathf.Max(h.D, h.L) * 0.75f + 2f, h.z));
            // binanın kapısından meydana patika
            float yaw = FaceYaw(h.x, h.z, cx, cz) * Mathf.Deg2Rad;
            float dx = -Mathf.Cos(yaw), dz = Mathf.Sin(yaw);
            float sx = h.x + dx * (h.D * 0.5f + 1f), sz = h.z + dz * (h.D * 0.5f + 1f);
            Vector2 dir = new Vector2(cx - sx, cz - sz); float len = Mathf.Max(0f, dir.magnitude - 11f);
            dir.Normalize();
            if (len > 1f) { PathSeg(t, "TStoneDark", sx, sz, sx + dir.x * len, sz + dir.y * len, 1.8f); BusyLine(busy, sx, sz, sx + dir.x * len, sz + dir.y * len, 3f); }
        }
        // kapalı evler, kuyu, saman, araba, çit, çamaşır vs.
        foreach (var (x, z) in new[] { (100f, -38f), (98f, 40f), (28f, 62f), (78f, -64f), (20f, -62f), (56f, 60f) })
        {
            DecoYaw(t, "Deco_House", x, z, cx, cz); busy.Add(new Vector3(x, 8f, z));
        }
        Deco(t, "Prop_Well", cx, cz);
        Deco(t, "Prop_Hay", 60f, -36f); Deco(t, "Prop_Hay", 45f, -50f, 90f); Deco(t, "Prop_Hay", 86f, 34f);
        Deco(t, "Prop_Cart", 47f, 8f, 30f); Deco(t, "Prop_Cart", 84f, -8f, 120f);
        Deco(t, "Prop_Barrels", 70f, 6f); Deco(t, "Prop_Barrels", 30f, -18f);
        foreach (var (x, z) in new[] { (60f, -36f), (45f, -50f), (86f, 34f), (47f, 8f), (84f, -8f), (70f, 6f), (30f, -18f) }) busy.Add(new Vector3(x, 3f, z));
        for (int k = 0; k < 7; k++) Deco(t, "Prop_Fence", 42f + k * 4.2f, -58f, 90f);
        for (int k = 0; k < 6; k++) Deco(t, "Prop_Fence", 64f, 40f + k * 4.2f);
        for (int k = 0; k < 4; k++) Deco(t, "Prop_Lamp", 14f + k * 10f, 2.4f, 0f, false);
        Trees(t, 5, 46, 16f, 110f, -92f, 92f, busy);
        return SavePrefab(root, VillagePath);
    }

    // ------------------------------------------------------------------ KASABA (Maden Kasabası) — sokaklara dizili dükkânlar
    static GameObject BuildTown()
    {
        var root = new GameObject("Settlement_Kasaba");
        var t = root.transform;
        new GameObject("V4_Town").transform.SetParent(t, false);
        Box("Ground_TConcrete", t, new Vector3(60f, 0.5f, 0f), new Vector3(104f, 1f, 190f), TownMat("TConcrete") ?? M["Platform"]);
        var busy = new List<Vector3>();
        // ana cadde (peron → doğu) ve çapraz cadde (x = 58)
        PathSeg(t, "TStoneDark", 8.5f, 0f, 104f, 0f, 6f); BusyLine(busy, 8.5f, 0f, 104f, 0f, 5f);
        PathSeg(t, "TStoneDark", 58f, -80f, 58f, 80f, 6f); BusyLine(busy, 58f, -80f, 58f, 80f, 5f);
        PathSeg(t, "TStoneDark", 58f, -46f, 100f, -46f, 4f); BusyLine(busy, 58f, -46f, 100f, -46f, 4f);

        (string f, string n, LootKind k, float x, float z, float fx, float fz, float D, float L, float H, LootKind[] c, float lurk, bool enc)[] shops =
        {
            ("Town_Karakol", "Karakol", LootKind.Mermi, 30f, -17f, 30f, 0f, 11f, 12f, 3.4f, new[] { LootKind.Mermi, LootKind.Mermi, LootKind.Nadir }, 0.95f, true),
            ("Town_Eczane", "Eczane", LootKind.Nadir, 42f, 16f, 42f, 0f, 10f, 10f, 3.3f, new[] { LootKind.Nadir, LootKind.Karisik }, 0.4f, true),
            ("Town_Market", "Bakkal", LootKind.Karisik, 76f, -17f, 76f, 0f, 10f, 12f, 3.3f, new[] { LootKind.Karisik, LootKind.Karisik, LootKind.Mermi }, 0.85f, true),
            ("Town_Garage", "Tamirhane", LootKind.Hurda, 78f, 19f, 78f, 0f, 11f, 14f, 4.0f, new[] { LootKind.Hurda, LootKind.Hurda, LootKind.Hurda }, 0.5f, true),
            ("Town_Lokanta", "Lokanta", LootKind.Karisik, 42f, -48f, 58f, -48f, 10f, 10f, 3.3f, new[] { LootKind.Karisik, LootKind.Komur }, 0.85f, true),
            ("Town_Mine", "Maden Ocağı", LootKind.Komur, 86f, 58f, 58f, 58f, 10f, 12f, 4.0f, new[] { LootKind.Komur, LootKind.Komur, LootKind.Komur }, 0.6f, false),
        };
        foreach (var h in shops)
        {
            TownHouse(t, h.f, h.n, h.k, h.x, h.z, h.fx, h.fz, h.D, h.L, h.H, h.c, h.lurk, h.enc);
            busy.Add(new Vector3(h.x, Mathf.Max(h.D, h.L) * 0.75f + 2f, h.z));
        }
        PathSeg(t, "TStoneDark", 58f, 58f, 78f, 58f, 4f); BusyLine(busy, 58f, 58f, 78f, 58f, 4f);
        // bloklar, su kulesi
        foreach (var (f, x, z, fx, fz) in new[] {
            ("Deco_BlockA", 24f, 18f, 24f, 0f), ("Deco_BlockB", 96f, -17f, 96f, 0f), ("Deco_BlockA", 96f, 18f, 96f, 0f),
            ("Deco_BlockB", 72f, -62f, 72f, -46f), ("Deco_BlockA", 42f, 44f, 58f, 44f), ("Deco_House", 74f, 40f, 58f, 40f),
            ("Deco_BlockB", 42f, -72f, 58f, -72f) })
        { DecoYaw(t, f, x, z, fx, fz); busy.Add(new Vector3(x, 9f, z)); }
        Deco(t, "Deco_WaterTower", 98f, -66f); busy.Add(new Vector3(98f, 6f, -66f));
        // sokak: lambalar, enkaz arabalar, bank, varil, moloz
        for (int k = 0; k < 5; k++) Deco(t, "Prop_Lamp", 18f + k * 20f, 3.6f, 0f, false);
        for (int k = 0; k < 4; k++) Deco(t, "Prop_Lamp", 61.6f, -64f + k * 40f, 0f, false);
        Deco(t, "Prop_Car", 50f, 1.5f, 8f); Deco(t, "Prop_Car", 88f, -1.5f, 190f); Deco(t, "Prop_Car", 59.5f, 30f, 95f); Deco(t, "Prop_Car", 57f, -28f, 80f);
        Deco(t, "Prop_Bench", 66f, 3.8f, 180f); Deco(t, "Prop_Bench", 34f, -3.8f);
        Deco(t, "Prop_Barrels", 62f, -10f); Deco(t, "Prop_Barrels", 88f, 10f);
        Deco(t, "Prop_Rubble", 70f, 0.5f); Deco(t, "Prop_Rubble", 57f, 52f);
        Trees(t, 9, 22, 14f, 110f, -92f, 92f, busy);
        return SavePrefab(root, TownPath);
    }

    // ------------------------------------------------------------------ GARNİZON (Eski Garnizon) — çitle çevrili kışla, gözetleme kuleleri
    static GameObject BuildGarrison()
    {
        var root = new GameObject("Settlement_Garnizon");
        var t = root.transform;
        new GameObject("V4_Town").transform.SetParent(t, false);
        Box("Ground_TDirt", t, new Vector3(60f, 0.5f, 0f), new Vector3(104f, 1f, 190f), TownMat("TDirt") ?? M["Platform"]);
        float cx = 66f, cz = 0f;
        var busy = new List<Vector3>();
        PathSeg(t, "TConcrete", 8.5f, 0f, 36f, 0f, 4f); BusyLine(busy, 8.5f, 0f, 36f, 0f, 4f);
        Box("Parade", t, new Vector3(cx, 1.006f, cz), new Vector3(30f, 0.02f, 40f), TownMat("TConcrete") ?? M["Platform"], false);
        busy.Add(new Vector3(cx, 22f, cz));

        (string f, string n, LootKind k, float x, float z, float D, float L, float H, LootKind[] c, float lurk, bool enc)[] blds =
        {
            ("Garrison_Barracks", "Koğuş", LootKind.Karisik, 50f, -36f, 10f, 14f, 3.2f, new[] { LootKind.Karisik, LootKind.Mermi, LootKind.Komur }, 0.9f, true),
            ("Garrison_Armory", "Cephanelik", LootKind.Mermi, 84f, -36f, 9f, 10f, 3.2f, new[] { LootKind.Mermi, LootKind.Mermi, LootKind.Nadir }, 0.95f, true),
            ("Town_Eczane", "Revir", LootKind.Nadir, 94f, 4f, 10f, 10f, 3.3f, new[] { LootKind.Nadir, LootKind.Nadir }, 0.6f, true),
            ("Town_Garage", "Garaj", LootKind.Hurda, 84f, 38f, 11f, 14f, 4.0f, new[] { LootKind.Hurda, LootKind.Hurda, LootKind.Hurda }, 0.6f, true),
            ("Garrison_Barracks", "Subay Koğuşu", LootKind.Karisik, 50f, 38f, 10f, 14f, 3.2f, new[] { LootKind.Karisik, LootKind.Mermi }, 0.9f, true),
            ("Village_CoalShed", "Kömür Deposu", LootKind.Komur, 42f, 12f, 8f, 8f, 3.0f, new[] { LootKind.Komur, LootKind.Komur }, 0f, false),
        };
        foreach (var h in blds)
        {
            TownHouse(t, h.f, h.n, h.k, h.x, h.z, cx, cz, h.D, h.L, h.H, h.c, h.lurk, h.enc);
            busy.Add(new Vector3(h.x, Mathf.Max(h.D, h.L) * 0.75f + 2f, h.z));
        }
        // çevre çiti (kapı: x = 32, z = 0) ve kuleler
        for (float z = -54f; z <= 54f; z += 4.2f) if (Mathf.Abs(z) > 5f) Deco(t, "Prop_Fence", 32f, z);
        for (float z = -54f; z <= 54f; z += 4.2f) Deco(t, "Prop_Fence", 106f, z);
        for (float x = 34f; x <= 104f; x += 4.2f) { Deco(t, "Prop_Fence", x, -56f, 90f); Deco(t, "Prop_Fence", x, 56f, 90f); }
        foreach (var (x, z) in new[] { (36f, -52f), (102f, -52f), (36f, 52f), (102f, 52f) }) { Deco(t, "Deco_Watchtower", x, z); busy.Add(new Vector3(x, 5f, z)); }
        foreach (float gz in new[] { -7f, 7f }) Deco(t, "Prop_Sandbags", 34.5f, gz);
        for (int k = 0; k < 3; k++) Deco(t, "Prop_Sandbags", 70f, -12f + k * 4f);
        Deco(t, "Deco_BlockA", 118f, -24f, 0f); Deco(t, "Deco_BlockA", 118f, 30f, 0f);
        Deco(t, "Prop_Car", 60f, 16f, 90f); Deco(t, "Prop_Car", 74f, -18f, 70f);
        Deco(t, "Prop_Barrels", 44f, -20f); Deco(t, "Prop_Barrels", 98f, 22f); Deco(t, "Prop_Rubble", 66f, 28f);
        for (int k = 0; k < 4; k++) Deco(t, "Prop_Lamp", 14f + k * 6f, 2.6f, 0f, false);
        Trees(t, 13, 26, 14f, 30f, -92f, 92f, busy);
        Trees(t, 17, 14, 108f, 112f, -92f, 92f, busy);
        return SavePrefab(root, GarrisonPath);
    }

    // ------------------------------------------------------------------ LOKOMOTİF DUMANI (Blender: smoke.py)
    /// <summary>Bacaya duman: Locomotive/SmokeStack (elle taşınabilir) + TrainSmoke. Varsa dokunmaz.</summary>
    static void UpgradeLocoSmoke()
    {
        string fbx = FxDir + "/Fx_Smoke.fbx";
        var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
        if (imp != null && !imp.isReadable) { imp.isReadable = true; imp.SaveAndReimport(); }   // parçacık mesh'i okunabilir olmalı
        var meshes = new List<Mesh>();
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
            if (o is Mesh m && m.name.StartsWith("Smoke_Puff")) meshes.Add(m);
        meshes.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            var lever = root.GetComponentInChildren<TrainLever>(true);
            Transform loco = lever != null ? lever.transform.parent : root.transform.Find("Locomotive");
            if (loco == null) return;
            bool changed = false;
            var stack = loco.Find("SmokeStack");
            if (stack == null)
            {
                stack = new GameObject("SmokeStack").transform;
                stack.SetParent(loco, false);
                stack.localPosition = new Vector3(0f, FloorY + 3.45f, 5.6f);   // baca ağzı (modele göre elle ayarla)
                changed = true;
            }
            var ts = loco.GetComponent<TrainSmoke>();
            if (ts == null) { ts = loco.gameObject.AddComponent<TrainSmoke>(); changed = true; }
            if (ts.stack == null) { ts.stack = stack; changed = true; }
            if ((ts.puffMeshes == null || ts.puffMeshes.Length == 0) && meshes.Count > 0) { ts.puffMeshes = meshes.ToArray(); changed = true; }
            if (changed) PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
