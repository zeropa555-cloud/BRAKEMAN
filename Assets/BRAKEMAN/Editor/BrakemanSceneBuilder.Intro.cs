// ============================================================================
// BRAKEMAN: Son Sefer · BrakemanSceneBuilder.Intro.cs
// Mekanik: Editör aracı: açılış sahnesi setini (telsiz odası, siste kasaba, peron, depo) haritanın
//          uzağına kurar.
// Neden:   Intro'yu oyun sahnesiyle aynı dosyada ama ayrı bir yerde tutmak için.
// ============================================================================

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// AÇILIŞ SAHNESİ SETİ (Prefabs/IntroSet): haritanın çok uzağında (x = -700) duran, sadece intro'da açılan set.
///  Telsiz odası · siste kasaba · peron + zombiler · lokomotif deposu · ekip · kalkış · sis duvarı.
/// Blender: Tools/Blender/intro.py (depo, telsiz odası, sinyal, peron) + town.py modelleri. Ses: Resources/Intro.
/// Bir kere kurulur; çekim noktalarını (Shots/ShotN/From, To, Look) ve oyuncuları elle ayarlayabilirsin.
/// Sıfırdan kurmak için prefabı sil.
/// </summary>
public static partial class BrakemanSceneBuilder
{
    const string IntroPath = PrefabDir + "/IntroSet.prefab";
    const string IntroDir = RootDir + "/Art/Models/Intro";
    static readonly Vector3 IntroOrigin = new Vector3(-700f, 0f, 0f);

    static GameObject IntroModel(string dirFile, Transform parent, Vector3 pos, float yaw = 0f, string name = null)
    {
        var asset = Load(dirFile);
        if (asset == null) return null;
        var g = AddModel(asset, parent, name ?? asset.name, pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.TwoSided;
        return g;
    }

    /// <summary>Kopyayı sadece görüntüye indir: bütün betikler, ağ bileşenleri, çarpışmalar, sesler silinir.</summary>
    static void StripToVisual(GameObject go)
    {
        for (int pass = 0; pass < 6; pass++)
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && !(mb is Unity.Netcode.NetworkObject) && !IsRequired(mb)) Object.DestroyImmediate(mb);
        foreach (var no in go.GetComponentsInChildren<Unity.Netcode.NetworkObject>(true)) Object.DestroyImmediate(no);
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var c in go.GetComponentsInChildren<CharacterController>(true)) Object.DestroyImmediate(c);
        foreach (var c in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
        foreach (var c in go.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(c);
    }

    // aynı objedeki başka bir script [RequireComponent] ile buna bağlıysa önce o silinmeli
    static bool IsRequired(Component c)
    {
        var t = c.GetType();
        foreach (var other in c.GetComponents<MonoBehaviour>())
        {
            if (other == null || other == c) continue;
            foreach (RequireComponent rc in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                if ((rc.m_Type0 != null && rc.m_Type0.IsAssignableFrom(t)) ||
                    (rc.m_Type1 != null && rc.m_Type1.IsAssignableFrom(t)) ||
                    (rc.m_Type2 != null && rc.m_Type2.IsAssignableFrom(t)))
                    return true;
        }
        return false;
    }

    static GameObject CopyActor(GameObject src, Transform parent, string name, Vector3 pos, float yaw)
    {
        if (src == null) return null;
        var g = Object.Instantiate(src, parent, false);
        g.name = name;
        g.SetActive(true);
        StripToVisual(g);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return g;
    }

    static Light IntroLight(Transform parent, string name, Vector3 pos, Color c, float range, float intensity)
    {
        var l = PointLight(parent, pos, c, range, intensity);
        l.gameObject.name = name;
        return l;
    }

    static Transform Shot(Transform shots, int n, Vector3 from, Vector3 to, Vector3 look)
    {
        var s = new GameObject("Shot" + n).transform;
        s.SetParent(shots, false);
        foreach (var (nm, p) in new[] { ("From", from), ("To", to), ("Look", look) })
        {
            var c = new GameObject(nm).transform;
            c.SetParent(s, false);
            c.localPosition = p;
        }
        return s;
    }

    static void SetupIntroAudio()
    {
        const string p = RootDir + "/Resources/Intro/intro_audio.ogg";
        var imp = AssetImporter.GetAtPath(p) as AudioImporter;
        if (imp == null) return;
        var s = imp.defaultSampleSettings;
        if (s.loadType != AudioClipLoadType.Streaming)
        {
            s.loadType = AudioClipLoadType.Streaming;   // 77 sn: belleğe açılmasın, akıtılsın
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
        }
    }

    /// <summary>Intro setini kur (yoksa) ve sahneye koy.</summary>
    static void PlaceIntro(GameObject player, GameObject creature, GameObject train)
    {
        SetupIntroAudio();
        // V1/V2 setleri otomatik kurulumdu (elle düzenlenmedi) — kamera açısı düzeltmesi için bir kez yeniden kur
        if (Exists(IntroPath) && Load(IntroPath) is GameObject old && (old.transform.Find("V1_Intro") != null || old.transform.Find("V2_Intro") != null))
            AssetDatabase.DeleteAsset(IntroPath);
        GameObject prefab = Exists(IntroPath) ? Load(IntroPath) : BuildIntroSet(player, creature, train);
        if (prefab == null) return;
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.transform.position = IntroOrigin;
    }

    static GameObject BuildIntroSet(GameObject player, GameObject creature, GameObject train)
    {
        if (Load($"{IntroDir}/Intro_Depot.fbx") == null)
        {
            Debug.LogWarning("BRAKEMAN: intro modelleri yok (Blender'da intro.py çalıştır) — intro kurulmadı.");
            return null;
        }
        foreach (var f in new[] { "Intro_Depot", "Intro_RadioRoom", "Intro_Signal", "Intro_Platform" })
            SetupImportMats($"{IntroDir}/{f}.fbx", TownMatDefs, "Town");

        var root = new GameObject("IntroSet");
        var dir = root.AddComponent<IntroDirector>();
        var content = new GameObject("Content").transform;
        content.SetParent(root.transform, false);
        var shots = new GameObject("Shots").transform;
        shots.SetParent(root.transform, false);
        dir.content = content;

        // ---- zemin + ray
        Box("Ground", content, new Vector3(0f, -0.5f, 190f), new Vector3(170f, 1f, 540f), M["Ground"], false);
        var tile = TrackTileModel();
        for (int i = 0; i < 13; i++)
        {
            if (tile != null) AddModel(tile, content, "Track_" + i, new Vector3(0f, 0f, -40f + i * 40f), Quaternion.identity, Vector3.one);
            else Box("Track_" + i, content, new Vector3(0f, 0.1f, -40f + i * 40f), new Vector3(3.4f, 0.2f, 40f), M["Ballast"], false);
        }

        // ---- dekor tren (oyundaki trenin görüntü kopyası)
        Transform loco = null;
        if (train != null)
        {
            var tr = (GameObject)PrefabUtility.InstantiatePrefab(train);
            PrefabUtility.UnpackPrefabInstance(tr, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            StripToVisual(tr);
            tr.name = "PropTrain";
            tr.transform.SetParent(content, false);
            tr.transform.localPosition = Vector3.zero;
            dir.propTrain = tr.transform;
            loco = tr.transform.Find("Locomotive");
            if (loco != null)
            {
                var look = new GameObject("LookFront").transform;
                look.SetParent(loco, false);
                look.localPosition = new Vector3(0f, 2.4f, 8f);
                dir.trainLook = look;
                var stack = loco.Find("SmokeStack");
                var ts = loco.gameObject.AddComponent<TrainSmoke>();
                ts.stack = stack;
                var meshes = new List<Mesh>();
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(FxDir + "/Fx_Smoke.fbx"))
                    if (o is Mesh m && m.name.StartsWith("Smoke_Puff")) meshes.Add(m);
                ts.puffMeshes = meshes.ToArray();
                dir.smoke = ts;
                var fb = loco.Find("Firebox");
                Vector3 fpos = fb != null ? loco.InverseTransformPoint(fb.position) + new Vector3(0f, 0.2f, -0.6f) : new Vector3(0f, FloorY + 0.8f, -3.0f);
                dir.fireLight = IntroLight(loco, "FireLight", fpos, new Color(1f, 0.5f, 0.15f), 7f, 1f);
            }
        }
        float locoZ = loco != null ? loco.localPosition.z : 46.5f;

        // ---- lokomotif deposu (loko önü kapıdan 3 m içeride)
        float depotZ = locoZ + 7f - 14f + 3f;
        IntroModel($"{IntroDir}/Intro_Depot.fbx", content, new Vector3(0f, 0f, depotZ), 0f, "Depot");
        for (int k = 0; k < 5; k++)
            IntroLight(content, "DepotLamp", new Vector3(k % 2 == 1 ? -2.6f : 2.6f, 5.25f, depotZ - 11f + k * 5.5f), new Color(1f, 0.72f, 0.42f), 9f, 1.5f);

        // ---- oyuncular: ekip (Player prefabındaki rol modelleri) ve zombiler (Creature prefabı)
        var ca = player != null ? player.GetComponent<CharacterAnimator>() : null;
        GameObject Role(int r) => ca != null && ca.roleModels != null && r < ca.roleModels.Length ? ca.roleModels[r] : null;
        var fireman = CopyActor(Role((int)PlayerRole.Atesci), content, "Fireman", new Vector3(-0.45f, FloorY, locoZ - 4.1f), 0f);
        if (fireman != null) dir.fireman = fireman.GetComponentInChildren<Animator>();
        var crew = new List<Transform>();
        int[] crewRoles = { (int)PlayerRole.Makinist, (int)PlayerRole.Makasci, (int)PlayerRole.Nisanci, (int)PlayerRole.Asci };
        for (int i = 0; i < crewRoles.Length; i++)
        {
            var c = CopyActor(Role(crewRoles[i]), content, "Crew_" + i, new Vector3(i % 2 == 0 ? -2.45f : -3.25f, 0f, 7.5f - i * 1.6f), 0f);
            if (c != null) crew.Add(c.transform);
        }
        dir.crew = crew.ToArray();

        var cra = creature != null ? creature.GetComponent<CreatureAnimator>() : null;
        var walkers = new List<Transform>();
        float platZ = 330f;
        if (cra != null && cra.zombieModels != null && cra.zombieModels.Length > 0)
        {
            Vector3[] zp = { new Vector3(3.4f, 1.0f, platZ + 0f), new Vector3(5.0f, 1.0f, platZ + 4f), new Vector3(-0.7f, 0f, platZ + 7f) };
            for (int i = 0; i < zp.Length; i++)
            {
                var z = CopyActor(cra.zombieModels[i % cra.zombieModels.Length], content, "Zombie_" + i, zp[i], 180f + (i - 1) * 12f);
                if (z != null) walkers.Add(z.transform);
            }
        }
        if (cra != null && cra.wolfModel != null)
            CopyActor(cra.wolfModel, content, "Wolf", new Vector3(1.2f, 0f, platZ - 3f), 200f);
        dir.walkers = walkers.ToArray();

        // ---- siste kasaba (Shot2)
        var flicker = new List<Light>();
        Deco(content, "Village_House", -11f, 170f, 180f); Deco(content, "Deco_House", -12f, 193f, 180f);
        Deco(content, "Deco_BlockA", -15f, 215f, 180f);
        Deco(content, "Village_Kahve", 11.5f, 180f, 0f); Deco(content, "Deco_House", 11f, 203f, 0f); Deco(content, "Village_Barn", 13f, 226f, 0f);
        foreach (var (x, z) in new[] { (-20f, 158f), (19f, 163f), (-22f, 235f), (21f, 242f), (-6.5f, 248f) })
            Deco(content, "Prop_Tree", x, z, x * 7f, false);
        Deco(content, "Prop_Fence", -6f, 186f, 0f, false); Deco(content, "Prop_Fence", 6f, 214f, 0f, false);
        Deco(content, "Prop_Lamp", -4f, 178f, 180f, false); Deco(content, "Prop_Lamp", 4f, 201f, 0f, false);
        // TownModel/Deco y=1 avlu yüksekliğine koyar; burada zemin 0 → aşağı al
        foreach (Transform c in content) if (c.position.z > 140f && c.position.z < 260f && Mathf.Approximately(c.localPosition.y, 1f)) c.localPosition -= Vector3.up;
        flicker.Add(IntroLight(content, "TownLamp", new Vector3(-3.25f, 3.84f, 178f), new Color(1f, 0.75f, 0.45f), 10f, 1.6f));
        IntroLight(content, "TownLamp2", new Vector3(3.25f, 3.84f, 201f), new Color(1f, 0.75f, 0.45f), 10f, 1.4f);
        var townFog = new GameObject("TownFog").transform; townFog.SetParent(content, false); townFog.localPosition = new Vector3(0f, 2f, 205f);
        dir.townFog = townFog;

        // ---- terk edilmiş peron (Shot3)
        IntroModel($"{IntroDir}/Intro_Platform.fbx", content, new Vector3(4.3f, 0f, platZ), 0f, "Platform");
        IntroModel($"{IntroDir}/Intro_Signal.fbx", content, new Vector3(-2.6f, 0f, platZ - 18f), 0f, "Signal");
        IntroLight(content, "SignalRed", new Vector3(-2.9f, 4.95f, platZ - 18f), new Color(1f, 0.1f, 0.05f), 7f, 2f);
        Deco(content, "Prop_Lamp", 5.9f, platZ - 6f, 0f, false);
        foreach (Transform c in content) if (c.name == "Prop_Lamp" && Mathf.Abs(c.position.z - (platZ - 6f)) < 0.1f) c.localPosition = new Vector3(5.9f, 1f, platZ - 6f);
        flicker.Add(IntroLight(content, "PlatformLamp", new Vector3(5.15f, 4.84f, platZ - 6f), new Color(0.85f, 0.9f, 1f), 11f, 1.8f));
        var platFog = new GameObject("PlatformFog").transform; platFog.SetParent(content, false); platFog.localPosition = new Vector3(2f, 1.5f, platZ + 18f);
        dir.platformFog = platFog;
        dir.flickerLights = flicker.ToArray();

        // ---- telsiz odası (Shot1) — setin kenarında
        var room = new Vector3(60f, 0f, 0f);
        IntroModel($"{IntroDir}/Intro_RadioRoom.fbx", content, room, 0f, "RadioRoom");
        IntroLight(content, "RadioDial", room + new Vector3(0.9f, 1.0f, -0.27f), new Color(1f, 0.72f, 0.35f), 1.6f, 1.4f);
        IntroLight(content, "OilLamp", room + new Vector3(0.95f, 1.05f, -0.9f), new Color(1f, 0.7f, 0.4f), 4f, 1.6f);
        IntroLight(content, "WindowFog", room + new Vector3(1.4f, 1.6f, 0.2f), new Color(0.6f, 0.68f, 0.8f), 4f, 0.5f);

        // ---- sis duvarı (Shot6-7: treni kovalar)
        var wall = new GameObject("FogWall").transform; wall.SetParent(content, false); wall.localPosition = new Vector3(0f, 5f, depotZ - 20f);
        dir.fogWall = wall;

        // ---- çekimler (kamera yolları; elle ayarlanabilir)
        float cab = locoZ - 6.3f;
        var list = new List<Transform>
        {
            Shot(shots, 1, room + new Vector3(-0.75f, 1.55f, -1.35f), room + new Vector3(-0.3f, 1.38f, -1.0f), room + new Vector3(1.0f, 1.02f, -0.2f)),
            Shot(shots, 2, new Vector3(1.8f, 1.4f, 148f), new Vector3(1.8f, 1.7f, 160f), new Vector3(0f, 2.5f, 215f)),
            Shot(shots, 3, new Vector3(0.3f, 1.8f, platZ - 24f), new Vector3(0.3f, 1.7f, platZ - 16f), new Vector3(2.0f, 1.6f, platZ + 15f)),
            Shot(shots, 4, new Vector3(0.75f, FloorY + 1.45f, cab), new Vector3(0.5f, FloorY + 1.25f, cab + 0.8f), new Vector3(0f, FloorY + 0.6f, locoZ - 2.3f)),
            Shot(shots, 5, new Vector3(-4.3f, 1.45f, depotZ - 15.5f), new Vector3(-4.0f, 1.4f, depotZ - 17f), new Vector3(-2.8f, 1.25f, 12f)),
            Shot(shots, 6, new Vector3(5.5f, 1.6f, depotZ + 36f), new Vector3(6.0f, 1.7f, depotZ + 33.5f), new Vector3(0f, 2.5f, depotZ + 14f)),
            Shot(shots, 7, new Vector3(-28f, 18f, depotZ + 18f), new Vector3(-34f, 24f, depotZ + 52f), new Vector3(0f, 3f, depotZ + 40f)),
        };
        dir.shots = list.ToArray();
        new GameObject("V3_Intro").transform.SetParent(root.transform, false);
        return SavePrefab(root, IntroPath);
    }
}
