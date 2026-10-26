using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// YAĞMA YERLEŞİMLERİ (v3, Blender: Tools/Blender/town.py):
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

        res["koy"] = force || !Exists(VillagePath) ? BuildVillage() : Load(VillagePath);
        res["kasaba"] = force || !Exists(TownPath) ? BuildTown() : Load(TownPath);
        res["garnizon"] = force || !Exists(GarrisonPath) ? BuildGarrison() : Load(GarrisonPath);
        return res;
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

    // ------------------------------------------------------------------ KÖY (Hurda Köyü)
    static GameObject BuildVillage()
    {
        var root = new GameObject("Settlement_Koy");
        var t = root.transform;
        new GameObject("V3_Town").transform.SetParent(t, false);
        Ground(t, "TDirt", 7.8f, 44f);
        Strip(t, "Path", "TStoneDark", 7.8f, 8.9f);

        TownBuilding(t, "Village_House", "Köy Evi", LootKind.Karisik, -40f, 8f, 8f, 2.9f, new[] { LootKind.Karisik, LootKind.Komur }, 0.25f);
        TownBuilding(t, "Village_Barn", "Ahır", LootKind.Hurda, -24f, 10f, 12f, 3.6f, new[] { LootKind.Hurda, LootKind.Hurda, LootKind.Karisik }, 0.5f);
        TownBuilding(t, "Village_Kahve", "Köy Kahvesi", LootKind.Karisik, -7.5f, 9f, 9f, 3.0f, new[] { LootKind.Karisik, LootKind.Komur, LootKind.Karisik }, 0.9f);
        TownBuilding(t, "Village_Jandarma", "Jandarma", LootKind.Mermi, 8.5f, 8f, 10f, 3.0f, new[] { LootKind.Mermi, LootKind.Mermi, LootKind.Nadir }, 0.9f);
        TownBuilding(t, "Village_CoalShed", "Kömürlük", LootKind.Komur, 24f, 8f, 8f, 3.0f, new[] { LootKind.Komur, LootKind.Komur }, 0f, false);
        TownBuilding(t, "Village_House", "Muhtar Evi", LootKind.Karisik, 40f, 8f, 8f, 2.9f, new[] { LootKind.Karisik, LootKind.Nadir }, 0.7f);

        // arka sıra: kapalı evler, kuyu, saman, araba, çit, ağaçlar
        foreach (var (x, z, yaw) in new[] { (29f, -38f, 0f), (31f, -16f, 90f), (29f, 6f, 0f), (31f, 30f, 180f), (38f, -2f, 270f) })
            Deco(t, "Deco_House", x, z, yaw);
        Deco(t, "Prop_Well", 23.5f, 0.5f);
        Deco(t, "Prop_Hay", 23f, -30f); Deco(t, "Prop_Hay", 22.5f, 17f, 90f);
        Deco(t, "Prop_Cart", 23.5f, -13f, 30f);
        Deco(t, "Prop_Barrels", 22f, 31f);
        for (int k = 0; k < 6; k++) Deco(t, "Prop_Fence", 21.3f, -46f + k * 4.2f);
        for (int k = 0; k < 6; k++) Deco(t, "Prop_Fence", 21.3f, 20f + k * 4.2f);
        var rng = new System.Random(5);
        for (int k = 0; k < 16; k++)
        {
            float x = 34.5f + (float)rng.NextDouble() * 8f, z = -50f + k * 6.4f + (float)rng.NextDouble() * 2f;
            if (Mathf.Abs(z + 2f) < 5f) x = 43f;   // arka evin önü boş kalsın
            Deco(t, rng.NextDouble() < 0.5 ? "Prop_Tree" : "Prop_Pine", x, z, (float)rng.NextDouble() * 360f, false);
        }
        for (int k = 0; k < 4; k++) Deco(t, "Prop_Lamp", 8.4f, -32f + k * 21f, 0f, false);
        return SavePrefab(root, VillagePath);
    }

    // ------------------------------------------------------------------ KASABA (Maden Kasabası)
    static GameObject BuildTown()
    {
        var root = new GameObject("Settlement_Kasaba");
        var t = root.transform;
        new GameObject("V3_Town").transform.SetParent(t, false);
        Ground(t, "TConcrete", 7.8f, 44f);
        Strip(t, "Sidewalk", "TStone", 7.8f, 8.9f);
        Strip(t, "Street", "TStoneDark", 21.0f, 26.0f);

        TownBuilding(t, "Town_Karakol", "Karakol", LootKind.Mermi, -40f, 11f, 12f, 3.4f, new[] { LootKind.Mermi, LootKind.Mermi, LootKind.Nadir }, 0.95f);
        TownBuilding(t, "Town_Eczane", "Eczane", LootKind.Nadir, -24.5f, 10f, 10f, 3.3f, new[] { LootKind.Nadir, LootKind.Karisik }, 0.4f);
        TownBuilding(t, "Town_Market", "Bakkal", LootKind.Karisik, -10f, 10f, 12f, 3.3f, new[] { LootKind.Karisik, LootKind.Karisik, LootKind.Mermi }, 0.85f);
        TownBuilding(t, "Town_Garage", "Tamirhane", LootKind.Hurda, 7f, 11f, 14f, 4.0f, new[] { LootKind.Hurda, LootKind.Hurda, LootKind.Hurda }, 0.5f);
        TownBuilding(t, "Town_Lokanta", "Lokanta", LootKind.Karisik, 23f, 10f, 10f, 3.3f, new[] { LootKind.Karisik, LootKind.Komur }, 0.85f);
        TownBuilding(t, "Town_Mine", "Maden Ocağı", LootKind.Komur, 40f, 10f, 12f, 4.0f, new[] { LootKind.Komur, LootKind.Komur, LootKind.Komur }, 0.6f, false);

        // sokağın karşısı: 2-3 katlı bloklar, su kulesi
        Deco(t, "Deco_BlockA", 30.5f, -38f);
        Deco(t, "Deco_BlockB", 30.5f, -25f);
        Deco(t, "Deco_BlockA", 30.5f, -12f);
        Deco(t, "Deco_House", 30f, 1f);
        Deco(t, "Deco_BlockB", 30.5f, 14f);
        Deco(t, "Deco_WaterTower", 31f, 30f);
        Deco(t, "Deco_BlockA", 30.5f, 44f);
        // sokak: lambalar, enkaz arabalar, bank, varil, moloz
        for (int k = 0; k < 5; k++) { Deco(t, "Prop_Lamp", 8.4f, -40f + k * 20f, 0f, false); Deco(t, "Prop_Lamp", 25.6f, -30f + k * 20f, 0f, false); }
        Deco(t, "Prop_Car", 23.2f, -18f, 8f); Deco(t, "Prop_Car", 23.6f, 31f, -12f); Deco(t, "Prop_Car", 22.8f, 3f, 180f);
        Deco(t, "Prop_Bench", 21.5f, -32f, 180f); Deco(t, "Prop_Bench", 21.5f, 15f, 180f);
        Deco(t, "Prop_Barrels", 21.6f, -3f); Deco(t, "Prop_Barrels", 21.6f, 37f);
        Deco(t, "Prop_Rubble", 24f, -44f); Deco(t, "Prop_Rubble", 24.5f, 22f);
        var rng = new System.Random(9);
        for (int k = 0; k < 8; k++) Deco(t, "Prop_Pine", 38f + (float)rng.NextDouble() * 5f, -48f + k * 13f, 0f, false);
        return SavePrefab(root, TownPath);
    }

    // ------------------------------------------------------------------ GARNİZON (Eski Garnizon)
    static GameObject BuildGarrison()
    {
        var root = new GameObject("Settlement_Garnizon");
        var t = root.transform;
        new GameObject("V3_Town").transform.SetParent(t, false);
        Ground(t, "TDirt", 7.8f, 44f);
        Strip(t, "Parade", "TConcrete", 21.5f, 27.5f);

        TownBuilding(t, "Garrison_Barracks", "Koğuş", LootKind.Karisik, -38f, 10f, 14f, 3.2f, new[] { LootKind.Karisik, LootKind.Mermi, LootKind.Komur }, 0.9f);
        TownBuilding(t, "Garrison_Armory", "Cephanelik", LootKind.Mermi, -21f, 9f, 10f, 3.2f, new[] { LootKind.Mermi, LootKind.Mermi, LootKind.Nadir }, 0.95f);
        TownBuilding(t, "Town_Eczane", "Revir", LootKind.Nadir, -7f, 10f, 10f, 3.3f, new[] { LootKind.Nadir, LootKind.Nadir }, 0.6f);
        TownBuilding(t, "Town_Garage", "Garaj", LootKind.Hurda, 9.5f, 11f, 14f, 4.0f, new[] { LootKind.Hurda, LootKind.Hurda, LootKind.Hurda }, 0.6f);
        TownBuilding(t, "Garrison_Barracks", "Subay Koğuşu", LootKind.Karisik, 26.5f, 10f, 14f, 3.2f, new[] { LootKind.Karisik, LootKind.Mermi }, 0.9f);
        TownBuilding(t, "Village_CoalShed", "Kömür Deposu", LootKind.Komur, 42f, 8f, 8f, 3.0f, new[] { LootKind.Komur, LootKind.Komur }, 0f, false);

        Deco(t, "Deco_Watchtower", 24.5f, -47f); Deco(t, "Deco_Watchtower", 24.5f, 47f); Deco(t, "Deco_Watchtower", 39f, 0f);
        Deco(t, "Deco_BlockA", 33f, -30f, 0f); Deco(t, "Deco_BlockA", 33f, 22f, 0f);
        foreach (float sz in new[] { -28.5f, -14f, 0.2f, 18f, 35.8f }) Deco(t, "Prop_Sandbags", 8.5f, sz);   // binaların arasında siper
        for (int k = 0; k < 4; k++) Deco(t, "Prop_Sandbags", 28.5f, -10f + k * 4f);
        Deco(t, "Prop_Car", 24f, -12f, 90f); Deco(t, "Prop_Car", 25f, 34f, 70f);
        Deco(t, "Prop_Barrels", 22f, -26f); Deco(t, "Prop_Barrels", 22.5f, 18f); Deco(t, "Prop_Rubble", 25f, 4f);
        for (int k = 0; k < 12; k++) Deco(t, "Prop_Fence", 42.5f, -48f + k * 8.4f);
        for (int k = 0; k < 4; k++) Deco(t, "Prop_Lamp", 8.4f, -30f + k * 20f, 0f, false);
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
