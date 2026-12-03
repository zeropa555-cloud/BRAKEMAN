// ============================================================================
// BRAKEMAN: Son Sefer · BrakemanSceneBuilder.Sites.cs
// Mekanik: Editör aracı: yeni yağma noktası tiplerini (Yanan Köy, Askerî Tren Enkazı, Sahra
//          Hastanesi) kurar.
// Neden:   Her seferde rastgele seçilecek yerleşimleri hazırlamak için.
// ============================================================================

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// YENİ YAĞMA NOKTASI TİPLERİ (Blender: Tools/Blender/sites.py) — her seferde rastgele (LootSites):
///   Yanan Köy (Settlement_Yangin), Askerî Tren Enkazı (Settlement_Enkaz), Sahra Hastanesi (Settlement_Revir).
/// Her yağma durağının altına asıl yerleşim (Variant_0) + bu üçü (Variant_1..3, kapalı) konur.
/// Prefablar bir kere kurulur; sonra binaları / sandıkları / ateşleri elle düzenleyebilirsin.
/// Sıfırdan kurmak için prefabı sil ve "Sahneyi Kur"a bas.
/// </summary>
public static partial class BrakemanSceneBuilder
{
    const string BurningPath = PrefabDir + "/Settlement_Yangin.prefab";
    const string WreckPath = PrefabDir + "/Settlement_Enkaz.prefab";
    const string HospitalPath = PrefabDir + "/Settlement_Revir.prefab";

    static readonly (int id, string name, string note)[] SiteDefs =
    {
        (1, "Yanan Köy", "Köy hâlâ yanıyor — sağlam kalan evde ganimet bol, yanık evlerde pusu var."),
        (2, "Askerî Tren Enkazı", "Raydan çıkmış askerî tren: cephane vagonu ve komuta vagonu dolu, tenderde kömür var."),
        (3, "Sahra Hastanesi", "Terk edilmiş sahra hastanesi: çadırlarda nadir parça, muhafız koğuşunda mermi."),
    };

    /// <summary>Üç yeni yerleşim (yoksa kurulur). Modeller yoksa boş döner (sadece asıl yerleşimler).</summary>
    static Dictionary<int, GameObject> BuildSitePrefabs(bool force)
    {
        var res = new Dictionary<int, GameObject>();
        if (Load($"{TownDir}/Burnt_House.fbx") == null)
        {
            Debug.LogWarning("BRAKEMAN: yeni yağma modelleri yok (Blender'da sites.py çalıştır) — sadece asıl yerleşimler.");
            return res;
        }
        res[1] = force || !Exists(BurningPath) ? BuildBurningVillage() : Load(BurningPath);
        res[2] = force || !Exists(WreckPath) ? BuildTrainWreck() : Load(WreckPath);
        res[3] = force || !Exists(HospitalPath) ? BuildFieldHospital() : Load(HospitalPath);
        return res;
    }

    /// <summary>Yağma durağına: asıl yerleşim (açık) + yeni tipler (kapalı), her biri SiteVariant kökünde.</summary>
    static void PlaceSiteVariants(Transform station, GameObject main, Dictionary<int, GameObject> sites)
    {
        var v0 = new GameObject("Variant_0");
        v0.transform.SetParent(station, false);
        v0.AddComponent<SiteVariant>().id = 0;
        if (main != null) PrefabUtility.InstantiatePrefab(main, v0.transform);
        foreach (var d in SiteDefs)
        {
            if (!sites.TryGetValue(d.id, out var prefab) || prefab == null) continue;
            var go = new GameObject("Variant_" + d.id + "_" + d.name);
            go.transform.SetParent(station, false);
            var sv = go.AddComponent<SiteVariant>();
            sv.id = d.id; sv.siteName = d.name; sv.arrivalNote = d.note;
            PrefabUtility.InstantiatePrefab(prefab, go.transform);
            go.SetActive(false);
        }
    }

    // ------------------------------------------------------------------ yardımcılar
    /// <summary>Açısı elle verilen girilebilir bina.</summary>
    static Transform SiteHouse(Transform parent, string file, string zoneName, LootKind kind, float x, float z, float yaw,
                               float D, float L, float H, LootKind[] crates, float lurk, bool enclosed = true)
    {
        var zt = TownBuilding(parent, file, zoneName, kind, 0f, D, L, H, crates, lurk, enclosed);
        zt.localPosition = new Vector3(x, 1f, z);
        zt.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return zt;
    }

    static void Fire(Transform t, float x, float z, float size, bool smokeOnly = false, float y = 1f)
    {
        var go = new GameObject(smokeOnly ? "Smoke" : "Fire");
        go.transform.SetParent(t, false);
        go.transform.localPosition = new Vector3(x, y, z);
        var f = go.AddComponent<SiteFire>();
        f.size = size; f.smokeOnly = smokeOnly;
    }

    static void DecoAt(Transform t, string file, float x, float z, float yaw, bool collide = true)
        => TownModel(file, t, new Vector3(x, 1f, z), yaw, collide);

    static void Scatter(Transform t, int seed, string[] files, int count, float x0, float x1, float z0, float z1, List<Vector3> busy, float r = 3f)
    {
        var rng = new System.Random(seed);
        int placed = 0;
        for (int tries = 0; placed < count && tries < count * 30; tries++)
        {
            float x = x0 + (float)rng.NextDouble() * (x1 - x0), z = z0 + (float)rng.NextDouble() * (z1 - z0);
            bool ok = true;
            foreach (var b in busy) if (new Vector2(b.x - x, b.z - z).magnitude < b.y) { ok = false; break; }
            if (!ok) continue;
            Deco(t, files[rng.Next(files.Length)], x, z, (float)rng.NextDouble() * 360f, false);
            busy.Add(new Vector3(x, r, z));
            placed++;
        }
    }

    static void HouseList(Transform t, List<Vector3> busy, float cx, float cz,
        (string f, string n, LootKind k, float x, float z, float D, float L, float H, LootKind[] c, float lurk, bool enc)[] list, string pathMat)
    {
        foreach (var h in list)
        {
            TownHouse(t, h.f, h.n, h.k, h.x, h.z, cx, cz, h.D, h.L, h.H, h.c, h.lurk, h.enc);
            busy.Add(new Vector3(h.x, Mathf.Max(h.D, h.L) * 0.75f + 2f, h.z));
            float yaw = FaceYaw(h.x, h.z, cx, cz) * Mathf.Deg2Rad;
            float dx = -Mathf.Cos(yaw), dz = Mathf.Sin(yaw);
            float sx = h.x + dx * (h.D * 0.5f + 1f), sz = h.z + dz * (h.D * 0.5f + 1f);
            Vector2 dir = new Vector2(cx - sx, cz - sz); float len = Mathf.Max(0f, dir.magnitude - 9f);
            dir.Normalize();
            if (len > 1f) { PathSeg(t, pathMat, sx, sz, sx + dir.x * len, sz + dir.y * len, 1.8f); BusyLine(busy, sx, sz, sx + dir.x * len, sz + dir.y * len, 3f); }
        }
    }

    // ------------------------------------------------------------------ YANAN KÖY
    static GameObject BuildBurningVillage()
    {
        var root = new GameObject("Settlement_Yangin");
        var t = root.transform;
        new GameObject("V1_Site").transform.SetParent(t, false);
        Box("Ground_TDirt", t, new Vector3(60f, 0.5f, 0f), new Vector3(104f, 1f, 190f), TownMat("TDirt") ?? M["Platform"]);
        float cx = 58f, cz = 0f;
        var busy = new List<Vector3>();
        PathSeg(t, "TAsh", 8.5f, 0f, cx - 8f, 0f, 3.2f); BusyLine(busy, 8.5f, 0f, cx, 0f, 4f);
        Box("Square", t, new Vector3(cx, 1.006f, cz), new Vector3(16f, 0.02f, 16f), TownMat("TAsh") ?? M["Platform"], false);
        busy.Add(new Vector3(cx, 11f, cz));
        // yanık lekeleri
        foreach (var (x, z, w) in new[] { (34f, -30f, 18f), (54f, -46f, 20f), (86f, 22f, 16f), (40f, 40f, 22f), (96f, -40f, 18f) })
            Box("Scorch", t, new Vector3(x, 1.004f, z), new Vector3(w, 0.02f, w * 0.8f), TownMat("TAsh") ?? M["Platform"], false);

        HouseList(t, busy, cx, cz, new (string, string, LootKind, float, float, float, float, float, LootKind[], float, bool)[]
        {
            ("Burnt_House", "Yanık Ev", LootKind.Karisik, 32f, -28f, 8f, 8f, 2.9f, new[] { LootKind.Karisik, LootKind.Komur }, 0.6f, true),
            ("Burnt_Barn", "Yanık Ahır", LootKind.Hurda, 54f, -46f, 10f, 12f, 3.6f, new[] { LootKind.Hurda, LootKind.Hurda, LootKind.Karisik }, 0.7f, true),
            ("Village_House", "Sağlam Kalan Ev", LootKind.Nadir, 80f, -20f, 8f, 8f, 2.9f, new[] { LootKind.Nadir, LootKind.Karisik, LootKind.Mermi }, 0.95f, true),
            ("Burnt_House", "Muhtar Evi", LootKind.Karisik, 84f, 24f, 8f, 8f, 2.9f, new[] { LootKind.Karisik, LootKind.Komur }, 0.6f, true),
            ("Village_CoalShed", "Kömürlük", LootKind.Komur, 36f, 30f, 8f, 8f, 3.0f, new[] { LootKind.Komur, LootKind.Komur }, 0f, false),
            ("Village_Jandarma", "Jandarma", LootKind.Mermi, 58f, 48f, 8f, 10f, 3.0f, new[] { LootKind.Mermi, LootKind.Mermi }, 0.9f, true),
        }, "TAsh");
        // ateşler: yanık evlerin yan şeritlerinde, harabelerde, avluda
        Fire(t, 30f, -32f, 0.9f); Fire(t, 50f, -50f, 1.3f); Fire(t, 58f, -40f, 1.0f); Fire(t, 86f, 28f, 0.9f);
        foreach (var (x, z) in new[] { (100f, -36f), (98f, 42f), (26f, 62f), (78f, -64f), (22f, -62f) })
        {
            DecoYaw(t, "Burnt_Ruin", x, z, cx, cz); busy.Add(new Vector3(x, 7f, z));
            Fire(t, x, z, 1.6f);
        }
        Deco(t, "Prop_Well", cx, cz); busy.Add(new Vector3(cx, 3f, cz));
        Deco(t, "Prop_BurntCart", 47f, 8f, 30f); Deco(t, "Prop_BurntCart", 72f, -6f, 120f);
        Deco(t, "Prop_Embers", 66f, 8f, 0f, false); Fire(t, 66f, 8f, 0.7f);
        Deco(t, "Prop_Embers", 44f, -12f, 40f, false); Fire(t, 44f, -12f, 0.6f);
        Deco(t, "Prop_Barrels", 70f, -12f);
        foreach (var (x, z) in new[] { (47f, 8f), (72f, -6f), (66f, 8f), (44f, -12f), (70f, -12f) }) busy.Add(new Vector3(x, 3f, z));
        for (int k = 0; k < 6; k++) Deco(t, "Prop_Fence", 42f + k * 4.2f, -60f, 90f);
        for (int k = 0; k < 3; k++) Deco(t, "Prop_Lamp", 14f + k * 12f, 2.4f, 0f, false);
        Scatter(t, 41, new[] { "Prop_BurntTree", "Prop_BurntTree", "Prop_Tree" }, 40, 16f, 110f, -92f, 92f, busy);
        Fire(t, 30f, 80f, 2.2f, true); Fire(t, 100f, -80f, 2.4f, true);   // uzakta tüten dumanlar
        return SavePrefab(root, BurningPath);
    }

    // ------------------------------------------------------------------ ASKERÎ TREN ENKAZI
    static GameObject BuildTrainWreck()
    {
        var root = new GameObject("Settlement_Enkaz");
        var t = root.transform;
        new GameObject("V1_Site").transform.SetParent(t, false);
        Box("Ground_TDirt", t, new Vector3(60f, 0.5f, 0f), new Vector3(104f, 1f, 190f), TownMat("TDirt") ?? M["Platform"]);
        var busy = new List<Vector3>();
        // eski askerî hat: enkazın yattığı traversler
        for (int k = 0; k < 34; k++)
        {
            float z = -80f + k * 4.8f, x = 46f + z * 0.12f;
            Box("Sleeper", t, new Vector3(x + Random.Range(-0.6f, 0.6f), 1.05f, z), new Vector3(2.6f, 0.12f, 0.3f), TownMat("TWoodDark") ?? M["Wood"], false)
                .transform.localRotation = Quaternion.Euler(0f, Random.Range(-14f, 14f), 0f);
        }
        PathSeg(t, "TDirt", 8.5f, 0f, 40f, 0f, 3.6f); BusyLine(busy, 8.5f, 0f, 40f, 0f, 4f);
        // vagon zinciri (kuzeyden güneye, savrulmuş)
        DecoAt(t, "Wreck_Loco", 36f, -72f, 22f); busy.Add(new Vector3(36f, 9f, -72f));
        Fire(t, 34f, -76f, 1.4f); Fire(t, 30f, -66f, 1.8f, true);
        SiteHouse(t, "Wreck_Tender", "Kömür Tenderi", LootKind.Komur, 44f, -54f, 18f, 8f, 8f, 3f, new[] { LootKind.Komur, LootKind.Komur, LootKind.Komur }, 0.2f, false);
        SiteHouse(t, "Wreck_Boxcar", "Cephane Vagonu", LootKind.Mermi, 48f, -30f, 9f, 3.6f, 12f, 2.9f, new[] { LootKind.Mermi, LootKind.Mermi, LootKind.Nadir }, 0.9f);
        SiteHouse(t, "Wreck_CommandCar", "Komuta Vagonu", LootKind.Nadir, 52f, -6f, -4f, 3.6f, 14f, 2.8f, new[] { LootKind.Nadir, LootKind.Karisik, LootKind.Mermi }, 0.95f);
        SiteHouse(t, "Wreck_Flatcar", "Devrik Platform", LootKind.Hurda, 60f, 18f, -18f, 10f, 12f, 3f, new[] { LootKind.Hurda, LootKind.Hurda, LootKind.Mermi }, 0.4f, false);
        SiteHouse(t, "Wreck_Boxcar", "Erzak Vagonu", LootKind.Karisik, 74f, 40f, 32f, 3.6f, 12f, 2.9f, new[] { LootKind.Karisik, LootKind.Komur, LootKind.Karisik }, 0.75f);
        SiteHouse(t, "Garrison_Armory", "Hat Bekçisi Kulübesi", LootKind.Mermi, 88f, -22f, 180f, 9f, 10f, 3.2f, new[] { LootKind.Mermi, LootKind.Karisik }, 0.85f);
        foreach (var (x, z) in new[] { (44f, -54f), (48f, -30f), (52f, -6f), (60f, 18f), (74f, 40f), (88f, -22f) }) busy.Add(new Vector3(x, 10f, z));
        Fire(t, 62f, 26f, 1.0f); Fire(t, 80f, 46f, 0.8f); Fire(t, 58f, 10f, 1.4f, true);
        // savrulmuş raylar, kontrol noktası, araçlar
        foreach (var (x, z, y) in new[] { (40f, -40f, 20f), (56f, 6f, -10f), (68f, 30f, 35f), (38f, 52f, 70f) })
        { DecoAt(t, "Prop_RailTwist", x, z, y, false); busy.Add(new Vector3(x, 4f, z)); }
        for (int k = 0; k < 3; k++) Deco(t, "Prop_Sandbags", 28f, -10f + k * 4.2f);
        Deco(t, "Deco_Watchtower", 26f, 18f); busy.Add(new Vector3(26f, 5f, 18f));
        Deco(t, "Prop_Car", 76f, -46f, 140f); Deco(t, "Prop_Barrels", 66f, -14f); Deco(t, "Prop_Barrels", 40f, 22f);
        Deco(t, "Prop_Rubble", 64f, -32f); Deco(t, "Prop_Rubble", 80f, 10f);
        foreach (var (x, z) in new[] { (76f, -46f), (66f, -14f), (40f, 22f), (64f, -32f), (80f, 10f) }) busy.Add(new Vector3(x, 3f, z));
        for (int k = 0; k < 4; k++) Deco(t, "Prop_Lamp", 14f + k * 7f, 2.6f, 0f, false);
        Trees(t, 23, 30, 16f, 112f, -92f, 92f, busy);
        return SavePrefab(root, WreckPath);
    }

    // ------------------------------------------------------------------ SAHRA HASTANESİ
    static GameObject BuildFieldHospital()
    {
        var root = new GameObject("Settlement_Revir");
        var t = root.transform;
        new GameObject("V1_Site").transform.SetParent(t, false);
        Box("Ground_TDirt", t, new Vector3(60f, 0.5f, 0f), new Vector3(104f, 1f, 190f), TownMat("TDirt") ?? M["Platform"]);
        float cx = 62f, cz = 0f;
        var busy = new List<Vector3>();
        PathSeg(t, "TConcrete", 8.5f, 0f, cx - 10f, 0f, 4f); BusyLine(busy, 8.5f, 0f, cx, 0f, 4f);
        Box("Yard", t, new Vector3(cx, 1.006f, cz), new Vector3(22f, 0.02f, 26f), TownMat("TConcrete") ?? M["Platform"], false);
        busy.Add(new Vector3(cx, 15f, cz));

        HouseList(t, busy, cx, cz, new (string, string, LootKind, float, float, float, float, float, LootKind[], float, bool)[]
        {
            ("Hosp_Tent", "Ameliyat Çadırı", LootKind.Nadir, 42f, -26f, 8f, 12f, 2.3f, new[] { LootKind.Nadir, LootKind.Nadir, LootKind.Karisik }, 0.8f, true),
            ("Hosp_Tent", "Hasta Koğuşu", LootKind.Karisik, 42f, 26f, 8f, 12f, 2.3f, new[] { LootKind.Karisik, LootKind.Karisik, LootKind.Nadir }, 0.95f, true),
            ("Hosp_TentSmall", "İlaç Deposu", LootKind.Nadir, 78f, -30f, 6f, 6f, 2.1f, new[] { LootKind.Nadir, LootKind.Karisik }, 0.5f, true),
            ("Hosp_TentSmall", "Erzak Çadırı", LootKind.Karisik, 80f, 30f, 6f, 6f, 2.1f, new[] { LootKind.Karisik, LootKind.Komur }, 0.4f, true),
            ("Garrison_Barracks", "Muhafız Koğuşu", LootKind.Mermi, 96f, 0f, 10f, 14f, 3.2f, new[] { LootKind.Mermi, LootKind.Mermi, LootKind.Karisik }, 0.9f, true),
            ("Village_CoalShed", "Jeneratör Kömürü", LootKind.Komur, 62f, -56f, 8f, 8f, 3.0f, new[] { LootKind.Komur, LootKind.Komur }, 0f, false),
        }, "TConcrete");
        Deco(t, "Prop_RedCrossFlag", cx, cz); busy.Add(new Vector3(cx, 2f, cz));
        DecoAt(t, "Hosp_Ambulance", 64f, 12f, 80f); DecoAt(t, "Hosp_Ambulance", 30f, -12f, 10f);
        foreach (var (x, z, y) in new[] { (56f, -8f, 20f), (68f, -9f, 90f), (54f, 8f, 160f) }) DecoAt(t, "Prop_Stretchers", x, z, y, false);
        foreach (var (x, z) in new[] { (70f, 6f), (52f, -14f), (86f, -14f), (88f, 16f) }) Deco(t, "Prop_MedCrates", x, z, 0f);
        foreach (var (x, z) in new[] { (64f, 12f), (30f, -12f), (70f, 6f), (52f, -14f), (86f, -14f), (88f, 16f) }) busy.Add(new Vector3(x, 4f, z));
        // kum torbası çevre (giriş x=24, z=0)
        for (float z = -50f; z <= 50f; z += 4.2f) if (Mathf.Abs(z) > 6f) Deco(t, "Prop_Sandbags", 24f, z);
        for (float x = 28f; x <= 104f; x += 8.4f) { Deco(t, "Prop_Sandbags", x, -66f, 90f); Deco(t, "Prop_Sandbags", x, 66f, 90f); }
        foreach (var (x, z) in new[] { (26f, -62f), (26f, 62f) }) { Deco(t, "Deco_Watchtower", x, z); busy.Add(new Vector3(x, 5f, z)); }
        for (int k = 0; k < 3; k++) Deco(t, "Prop_Lamp", 14f + k * 12f, 2.6f, 0f, false);
        for (int k = 0; k < 4; k++) Deco(t, "Prop_Lamp", cx - 9f + (k % 2) * 18f, (k < 2 ? -11f : 11f), 0f, false);
        Trees(t, 31, 34, 16f, 112f, -92f, 92f, busy);
        return SavePrefab(root, HospitalPath);
    }
}
