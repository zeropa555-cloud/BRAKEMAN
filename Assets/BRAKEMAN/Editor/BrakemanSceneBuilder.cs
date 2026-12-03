// ============================================================================
// BRAKEMAN: Son Sefer · BrakemanSceneBuilder.cs
// Mekanik: Editör aracı (BRAKEMAN > Sahneyi Kur): malzemeleri, prefabları (Player, TrainNet, Train,
//          Station), ağ ayarlarını ve oyun sahnesini kodla kurar.
// Neden:   Takımda herkes aynı sahneyle çalışsın; var olan prefablara dokunmaz, elle yapılan
//          ayarlar korunur.
// ============================================================================

using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Menü: BRAKEMAN > 1 - Sahneyi Kur
/// Malzemeleri, prefabları (Player, TrainNet, Train, Station), ağ ayarlarını ve oyun sahnesini kodla kurar.
/// Var olan prefablara DOKUNMAZ (elle yaptığın ayarlar korunur). Sıfırlamak için menüdeki 2. seçenek.
/// </summary>
public static partial class BrakemanSceneBuilder
{
    const string RootDir = "Assets/BRAKEMAN";
    const string MatDir = RootDir + "/Materials";
    const string PrefabDir = RootDir + "/Prefabs";
    const string SceneDir = RootDir + "/Scenes";
    const string ScenePath = SceneDir + "/Brakeman.unity";
    const string PlayerPath = PrefabDir + "/Player.prefab";
    const string TrainNetPath = PrefabDir + "/TrainNet.prefab";
    const string TrainPath = PrefabDir + "/Train.prefab";
    const string StationPath = PrefabDir + "/Station.prefab";
    const string SettlementPath = PrefabDir + "/Settlement.prefab";
    const string BotPath = PrefabDir + "/Bot.prefab";
    const string CreaturePath = PrefabDir + "/Creature.prefab";
    const string PrefabListPath = PrefabDir + "/BrakemanNetworkPrefabs.asset";

    // Tren ölçüleri
    const float FloorY = 1.2f;   // vagon zemininin üstü
    const float Width = 3f;
    const float WallH = 2.6f;
    const float T = 0.15f;       // duvar kalınlığı
    const float DoorW = 1.1f;
    const float DoorH = 2.15f;

    static readonly Dictionary<string, Material> M = new Dictionary<string, Material>();

    [MenuItem("BRAKEMAN/1 - Sahneyi Kur", priority = 1)]
    static void BuildMenu() => Build(false);

    [MenuItem("BRAKEMAN/2 - Prefablari Sifirla ve Sahneyi Kur", priority = 2)]
    static void RebuildMenu()
    {
        if (EditorUtility.DisplayDialog("BRAKEMAN",
                "Player, TrainNet, Train ve Station prefabları silinip baştan yapılacak.\nElle yaptığın değişiklikler gider. Emin misin?",
                "Evet, sıfırla", "Vazgeç"))
            Build(true);
    }

    // =====================================================================
    static void Build(bool force)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        trackTileChecked = false; trackTileCache = null;

        EnsureFolder(RootDir);
        EnsureFolder(MatDir);
        EnsureFolder(PrefabDir);
        EnsureFolder(SceneDir);
        AssetDatabase.Refresh(); // Blender'ın indirdiği assetler içe aktarılsın

        CreateMaterials();
        ApplyArtToMaterials();
        ConfigureUiTextures();

        GameObject player = force || !Exists(PlayerPath) ? BuildPlayerPrefab() : Load(PlayerPath);
        GameObject trainNet = force || !Exists(TrainNetPath) ? BuildTrainNetPrefab() : Load(TrainNetPath);
        GameObject train = force || !Exists(TrainPath) ? BuildTrainPrefab() : Load(TrainPath);
        GameObject station = force || !Exists(StationPath) ? BuildStationPrefab() : Load(StationPath);
        // Yağma yerleşimi: bir kere kurulur, sonra elle düzenleyebilirsin (Prefabs/Settlement)
        GameObject settlement = force || !Exists(SettlementPath) || Load(SettlementPath).transform.Find("V2_Buildings") == null
            ? BuildSettlementPrefab() : Load(SettlementPath);
        // Yeni yerleşimler (Blender town.py): köy / kasaba / garnizon — istasyon adına göre seçilir
        var towns = BuildTownPrefabs(force);
        // Yeni yağma tipleri (Blender sites.py): her seferde rastgele seçilir (LootSites)
        var sites = BuildSitePrefabs(force);
        GameObject bot = force || !Exists(BotPath) ? BuildBotPrefab() : Load(BotPath);
        GameObject creature = force || !Exists(CreaturePath) ? BuildCreaturePrefab() : Load(CreaturePath);

        // Var olan prefablara eksik parçaları ekle (elle yaptığın ayarlara dokunmaz)
        UpgradeTrainNet(bot, creature);
        UpgradeTrain();
        UpgradeStation();
        UpgradeTrainModels();
        UpgradeTrainDetails();
        UpgradeCharacters();
        UpgradePassengers();
        UpgradeWeapons();
        UpgradeMelee();
        UpgradeGear();
        UpgradeCoal();
        UpgradeCab();
        UpgradeCabShell();
        UpgradeWagonShell();
        UpgradeDiningCar();      // yemekli vagon (dış detaylardan önce: yeni bağlantı da modelini alsın)
        UpgradeKitchenFit();     // mutfak eşyaları duvardan/pencere pervazından ayrılır
        UpgradeExterior();
        UpgradeMissions();
        UpgradeFx();
        UpgradeFlareGun();
        UpgradeKitchenGear();
        UpgradeShopStall();
        UpgradeTurrets();
        UpgradeArmsDealer();
        UpgradeLocoSmoke();
        player = Load(PlayerPath);
        bot = Load(BotPath);
        creature = Load(CreaturePath);
        trainNet = Load(TrainNetPath);
        train = Load(TrainPath);
        station = Load(StationPath);

        var prefabList = BuildPrefabList(player, trainNet, bot, creature);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        SetupLighting();

        // ---- Zemin (sabit, sadece çarpışma + renk) ----
        var groundGo = Box("Ground", null, new Vector3(0f, -0.5f, 0f), new Vector3(800f, 1f, 3000f), M["Ground"]);
        ApplyBoxUV(groundGo.transform);

        // ---- Tren (sabit) ----
        var trainInst = (GameObject)PrefabUtility.InstantiatePrefab(train);
        trainInst.transform.position = Vector3.zero;

        // ---- Kayan dünya ----
        var world = new GameObject("World");
        var scroller = world.AddComponent<WorldScroller>();
        var track = new GameObject("Track");
        track.transform.SetParent(world.transform, false);
        const int tileCount = 16;
        const float tileLen = 40f;
        var tiles = new Transform[tileCount];
        for (int i = 0; i < tileCount; i++) tiles[i] = BuildTile(track.transform, i, tileLen);
        scroller.tileLength = tileLen;
        scroller.tilesBehind = 240f;
        scroller.tiles = tiles;

        // Rota: ana hatta güvenli bölgeler; aralarda YAN KOLDA yağma yerleşimleri.
        // Yerleşime ancak Makasçı kavşakta SOL kola saparsa uğranır (kavşak 300 m önce).
        // Yağmada sis gelmeye devam eder, yaratıklar trene saldırır: biri treni korumalı.
        var stationDefs = new (string name, float dist, bool safe, bool optional)[]
        {
            ("Hurda Köyü", 560f, false, true),
            ("Kül Kavşağı", 950f, true, false),
            ("Maden Kasabası", 1400f, false, true),
            ("Demir Sığınak", 1800f, true, false),
            ("Eski Garnizon", 2250f, false, true),
            ("Son Durak", 2800f, true, false)
        };
        var stations = new Station[stationDefs.Length];
        for (int i = 0; i < stationDefs.Length; i++)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(station, world.transform);
            inst.name = "Station_" + (i + 1);
            inst.transform.localPosition = new Vector3(0f, 0f, stationDefs[i].dist);
            var s = inst.GetComponent<Station>();
            s.stationName = stationDefs[i].name;
            s.distance = stationDefs[i].dist;
            s.safeZone = stationDefs[i].safe;
            s.optional = stationDefs[i].optional;
            var settle = SettlementFor(stationDefs[i].name, towns, settlement);
            if (!stationDefs[i].safe && sites.Count > 0)
                PlaceSiteVariants(inst.transform, settle, sites);
            else if (!stationDefs[i].safe && settle != null)
                PrefabUtility.InstantiatePrefab(settle, inst.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(s);
            stations[i] = s;
        }
        scroller.stations = stations;
        scroller.ground = groundGo.transform;

        // ---- Menü kamerası ----
        var camGo = new GameObject("MenuCamera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = RenderSettings.fogColor;
        cam.fieldOfView = 55f;
        cam.farClipPlane = 800f;
        camGo.AddComponent<AudioListener>();
        camGo.transform.position = new Vector3(13f, 4.5f, 33f);
        camGo.transform.LookAt(new Vector3(0f, 2f, 8f));

        // ---- NetworkManager ----
        var nmGo = new GameObject("NetworkManager");
        var nm = nmGo.AddComponent<NetworkManager>();
        var transport = nmGo.AddComponent<UnityTransport>();
        if (nm.NetworkConfig == null) nm.NetworkConfig = new NetworkConfig();
        nm.NetworkConfig.NetworkTransport = transport;
        nm.NetworkConfig.PlayerPrefab = player;
        nm.NetworkConfig.ConnectionApproval = true;
        nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
        nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabList);
        EditorUtility.SetDirty(nm);

        // ---- Oyun yöneticileri ----
        var gameGo = new GameObject("Game");
        var boot = gameGo.AddComponent<GameBootstrap>();
        boot.trainNetPrefab = trainNet;
        boot.menuCamera = cam;
        gameGo.AddComponent<BrakemanNetwork>();
        gameGo.AddComponent<GameUI>();

        // Açılış sahnesi (intro) seti: haritanın uzağında, sadece oyun açılınca oynar
        PlaceIntro(player, creature, train);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.runInBackground = true;
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("BRAKEMAN",
            "Sahne hazır: " + ScenePath +
            "\n\nPlay'e bas → LAN Sunucu Kur.\n2 oyunculu test için: Window > Multiplayer > Multiplayer Play Mode.",
            "Tamam");
    }

    // =====================================================================
    // Işık / atmosfer
    // =====================================================================
    static void SetupLighting()
    {
        var moonGo = new GameObject("Ay Isigi");
        var moon = moonGo.AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.55f, 0.62f, 0.8f);
        moon.intensity = 0.35f;
        moon.shadows = LightShadows.Soft;
        moonGo.transform.rotation = Quaternion.Euler(35f, -140f, 0f);

        RenderSettings.sun = moon;
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.07f, 0.075f, 0.085f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.018f;
        RenderSettings.fogColor = new Color(0.11f, 0.125f, 0.12f);
    }

    // =====================================================================
    // Malzemeler
    // =====================================================================
    static void CreateMaterials()
    {
        M.Clear();
        Mat("Ground", new Color(0.13f, 0.12f, 0.10f), 0f, 0.05f);
        Mat("Ballast", new Color(0.22f, 0.21f, 0.20f), 0f, 0.1f);
        Mat("Sleeper", new Color(0.18f, 0.12f, 0.08f), 0f, 0.1f);
        Mat("Rail", new Color(0.45f, 0.45f, 0.48f), 0.8f, 0.5f);
        Mat("WagonBody", new Color(0.32f, 0.14f, 0.10f), 0.3f, 0.3f);
        Mat("WagonDark", new Color(0.08f, 0.08f, 0.09f), 0.5f, 0.3f);
        Mat("Floor", new Color(0.25f, 0.17f, 0.10f), 0f, 0.2f);
        Mat("Roof", new Color(0.20f, 0.20f, 0.21f), 0.4f, 0.3f);
        Mat("Loco", new Color(0.09f, 0.09f, 0.10f), 0.7f, 0.45f);
        Mat("Brass", new Color(0.70f, 0.55f, 0.20f), 0.9f, 0.6f);
        Mat("Lever", new Color(0.85f, 0.65f, 0.10f), 0.3f, 0.5f);
        Mat("Ladder", new Color(0.35f, 0.35f, 0.35f), 0.7f, 0.4f);
        Mat("Platform", new Color(0.30f, 0.30f, 0.30f), 0f, 0.15f);
        Mat("Building", new Color(0.22f, 0.20f, 0.18f), 0f, 0.1f);
        Mat("Wood", new Color(0.30f, 0.20f, 0.12f), 0f, 0.15f);
        Mat("Tree", new Color(0.12f, 0.10f, 0.08f), 0f, 0.05f);
        Mat("Rock", new Color(0.20f, 0.20f, 0.20f), 0f, 0.1f);
        Mat("Passenger", new Color(0.35f, 0.30f, 0.28f), 0f, 0.2f);
        Mat("Player", Color.white, 0f, 0.3f);
        Mat("Bot", new Color(0.5f, 0.52f, 0.56f), 0.6f, 0.45f);
        Mat("Valve", new Color(0.7f, 0.08f, 0.06f), 0.5f, 0.4f);
        Mat("Creature", new Color(0.035f, 0.035f, 0.04f), 0.2f, 0.65f);
        Mat("Switch", new Color(0.15f, 0.45f, 0.2f), 0.4f, 0.4f);
        Mat("Glow", new Color(1f, 0.85f, 0.6f), 0f, 0.5f, new Color(3f, 2.3f, 1.4f));
        Mat("Fire", new Color(1f, 0.4f, 0.1f), 0f, 0.5f, new Color(4f, 1.4f, 0.3f));
        Mat("TailLight", new Color(0.8f, 0.05f, 0.05f), 0f, 0.5f, new Color(3f, 0.1f, 0.1f));
        Mat("Stripe_Doktor", new Color(0.85f, 0.85f, 0.85f), 0f, 0.4f);
        Mat("Stripe_Tamirci", new Color(0.90f, 0.50f, 0.10f), 0f, 0.4f);
        Mat("Stripe_Gozcu", new Color(0.20f, 0.50f, 0.90f), 0f, 0.4f);
        Mat("Stripe_Silahci", new Color(0.60f, 0.10f, 0.10f), 0f, 0.4f);
        Mat("Stripe_Madenci", new Color(0.45f, 0.45f, 0.15f), 0f, 0.4f);
        // Yerleşim binaları
        Mat("PoliceWall", new Color(0.55f, 0.58f, 0.62f), 0f, 0.15f);
        Mat("PoliceBlue", new Color(0.12f, 0.22f, 0.5f), 0.2f, 0.35f);
        Mat("SirenRed", new Color(0.9f, 0.1f, 0.08f), 0f, 0.5f, new Color(3f, 0.2f, 0.15f));
        Mat("SirenBlue", new Color(0.1f, 0.25f, 0.95f), 0f, 0.5f, new Color(0.2f, 0.6f, 3f));
        Mat("FireRed", new Color(0.62f, 0.08f, 0.06f), 0.3f, 0.45f);
        Mat("Brick", new Color(0.38f, 0.17f, 0.12f), 0f, 0.1f);
        Mat("SchoolWall", new Color(0.72f, 0.66f, 0.52f), 0f, 0.12f);
        Mat("SchoolYellow", new Color(0.85f, 0.65f, 0.12f), 0f, 0.3f);
        Mat("HouseWall", new Color(0.42f, 0.33f, 0.24f), 0f, 0.1f);
        Mat("HouseWall2", new Color(0.36f, 0.42f, 0.38f), 0f, 0.1f);
        Mat("WindowDark", new Color(0.05f, 0.07f, 0.08f), 0.6f, 0.85f);
        AssetDatabase.SaveAssets();
    }

    static void Mat(string name, Color c, float metallic, float smoothness, Color? emission = null)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(shader);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            AssetDatabase.CreateAsset(m, path);
        }
        M[name] = m;
    }

    // =====================================================================
    // Prefablar
    // =====================================================================
    static GameObject BuildPlayerPrefab()
    {
        var root = new GameObject("Player");

        var cc = root.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.stepOffset = 0.4f;
        cc.slopeLimit = 50f;
        cc.skinWidth = 0.04f;

        root.AddComponent<NetworkObject>();
        root.AddComponent<TrainRelativeSync>(); // trenin ekseninde ağ senkronu

        var pc = root.AddComponent<PlayerController>();

        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.GetComponent<Renderer>().sharedMaterial = M["Player"];

        Box("Visor", root.transform, new Vector3(0f, 1.55f, 0.28f), new Vector3(0.45f, 0.12f, 0.15f), M["WagonDark"], false);

        var camRoot = new GameObject("CameraRoot").transform;
        camRoot.SetParent(root.transform, false);
        camRoot.localPosition = new Vector3(0f, 1.62f, 0f);

        var camGo = new GameObject("Camera");
        camGo.transform.SetParent(camRoot, false);
        var cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 800f;
        cam.fieldOfView = 75f;
        cam.enabled = false;
        var listener = camGo.AddComponent<AudioListener>();
        listener.enabled = false;

        var flashGo = new GameObject("Flashlight");
        flashGo.transform.SetParent(camGo.transform, false);
        flashGo.transform.localPosition = new Vector3(0.2f, -0.15f, 0.1f);
        var flash = flashGo.AddComponent<Light>();
        flash.type = LightType.Spot;
        flash.range = 20f;
        flash.spotAngle = 55f;
        flash.intensity = 3f;
        flash.color = new Color(1f, 0.93f, 0.8f);
        flash.shadows = LightShadows.None;
        flash.enabled = false;

        pc.cameraRoot = camRoot;
        pc.playerCamera = cam;
        pc.audioListener = listener;
        pc.flashlight = flash;
        pc.bodyRenderers = new[] { body.GetComponent<Renderer>() };

        return SavePrefab(root, PlayerPath);
    }

    static GameObject BuildTrainNetPrefab()
    {
        var root = new GameObject("TrainNet");
        root.AddComponent<NetworkObject>();
        root.AddComponent<TrainController>();
        return SavePrefab(root, TrainNetPath);
    }

    static NetworkPrefabsList BuildPrefabList(params GameObject[] prefabs)
    {
        var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabListPath);
        if (list == null)
        {
            list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            AssetDatabase.CreateAsset(list, PrefabListPath);
        }
        foreach (var p in prefabs)
        {
            bool found = false;
            foreach (var np in list.PrefabList)
                if (np.Prefab == p) { found = true; break; }
            if (!found) list.Add(new NetworkPrefab { Prefab = p });
        }
        EditorUtility.SetDirty(list);
        AssetDatabase.SaveAssets();
        return list;
    }

    // ---------------------------------------------------------------------
    // BOT
    // ---------------------------------------------------------------------
    static GameObject BuildBotPrefab()
    {
        var root = new GameObject("Bot");

        var cc = root.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.stepOffset = 0.4f;
        cc.skinWidth = 0.04f;

        root.AddComponent<NetworkObject>();
        root.AddComponent<TrainRelativeSync>(); // trenin ekseninde ağ senkronu

        var bc = root.AddComponent<BotController>();

        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.GetComponent<Renderer>().sharedMaterial = M["Bot"];

        Box("Visor", root.transform, new Vector3(0f, 1.55f, 0.28f), new Vector3(0.5f, 0.1f, 0.15f), M["Glow"], false);

        var coal = Box("CoalLoad", root.transform, new Vector3(0.3f, 1.05f, 0.35f), new Vector3(0.25f, 0.1f, 0.35f), M["Tree"], false);
        coal.SetActive(false);

        var labelGo = new GameObject("Label");
        labelGo.transform.SetParent(root.transform, false);
        labelGo.transform.localPosition = new Vector3(0f, 2.3f, 0f);
        var tm = labelGo.AddComponent<TextMesh>();
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.font = font;
        tm.text = "BOT";
        tm.fontSize = 48;
        tm.characterSize = 0.05f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(1f, 0.72f, 0.35f);
        labelGo.GetComponent<MeshRenderer>().sharedMaterial = font.material;

        bc.label = tm;
        bc.coalLoad = coal;

        return SavePrefab(root, BotPath);
    }

    // ---------------------------------------------------------------------
    // YÜKSELTME: var olan prefablara eksik parçaları ekler
    // ---------------------------------------------------------------------
    static void UpgradeTrainNet(GameObject bot, GameObject creature)
    {
        var root = PrefabUtility.LoadPrefabContents(TrainNetPath);
        try
        {
            Ensure<Boiler>(root);
            var rm = Ensure<RoleManager>(root);
            rm.botPrefab = bot;
            Ensure<TrainDamage>(root);
            Ensure<SwitchSystem>(root);
            var armory = Ensure<Armory>(root);
            // uçan kurşun + boş kovan (Blender: ammo.py)
            string bulletPath = RootDir + "/Art/Models/Weapons/Ammo_Bullet.fbx", casingPath = RootDir + "/Art/Models/Weapons/Ammo_Casing.fbx";
            var ammoDefs = new (string name, Color c, float metal, float smooth)[]
            {
                ("ABrass", new Color(0.82f, 0.62f, 0.26f), 0.95f, 0.7f),
                ("ACopper", new Color(0.72f, 0.4f, 0.2f), 0.95f, 0.65f),
                ("ALead", new Color(0.4f, 0.4f, 0.42f), 0.6f, 0.5f),
                ("APrimer", new Color(0.35f, 0.28f, 0.16f), 0.9f, 0.6f),
            };
            if (Load(bulletPath) != null) { SetupImportMats(bulletPath, ammoDefs, "Ammo"); armory.bulletModel = Load(bulletPath); }
            if (Load(casingPath) != null) { SetupImportMats(casingPath, ammoDefs, "Ammo"); armory.casingModel = Load(casingPath); }
            var cd = Ensure<CreatureDirector>(root);
            cd.creaturePrefab = creature;
            Ensure<FogSystem>(root);
            Ensure<Supplies>(root);
            Ensure<EventDirector>(root);
            Ensure<RandomEvents>(root);
            Ensure<Economy>(root);
            var kit = Ensure<Kitchen>(root);
            {
                string kd = RootDir + "/Art/Models/Kitchen";
                if (Load($"{kd}/Dish_Cay.fbx") != null)
                {
                    foreach (var n in new[] { "Dish_Cay", "Dish_Sandvic", "Dish_Menemen", "Dish_Kofte" }) SetupImportMats($"{kd}/{n}.fbx", KitchenMatDefs, "Kitchen");
                    if (kit.cayModel == null) kit.cayModel = Load($"{kd}/Dish_Cay.fbx");
                    if (kit.sandvicModel == null) kit.sandvicModel = Load($"{kd}/Dish_Sandvic.fbx");
                    if (kit.menemenModel == null) kit.menemenModel = Load($"{kd}/Dish_Menemen.fbx");
                    if (kit.kofteModel == null) kit.kofteModel = Load($"{kd}/Dish_Kofte.fbx");
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, TrainNetPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void UpgradeTrain()
    {
        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            var lever = root.GetComponentInChildren<TrainLever>(true);
            Transform loco = lever != null ? lever.transform.parent : root.transform.Find("Locomotive");
            if (loco == null)
            {
                Debug.LogWarning("[BRAKEMAN] Train prefabında Locomotive bulunamadı, yükseltme atlandı.");
                return;
            }
            const float cz1 = -2f, cz0 = -7f;

            // Gaz kolu → bot noktası
            if (lever != null && lever.botStand == null)
                lever.botStand = Stand(loco, "BotStand_Makinist", new Vector3(0.7f, FloorY + 0.02f, -4.0f), lever.transform.localPosition);

            // Ocak
            var fire = loco.Find("Firebox");
            if (fire == null)
                fire = Box("Firebox", loco, new Vector3(0f, FloorY + 0.6f, cz1 - 0.5f), new Vector3(1.3f, 1.2f, 0.7f), M["WagonDark"]).transform;
            var fb = Ensure<Firebox>(fire.gameObject);
            if (fb.botStand == null)
                fb.botStand = Stand(loco, "BotStand_Atesci_Ocak", new Vector3(0f, FloorY + 0.02f, -3.45f), fire.localPosition);
            if (fb.fireLight == null) fb.fireLight = NearestLight(loco, fire.position);

            // Kömür kutusu
            var coal = loco.Find("CoalBin");
            if (coal == null)
                coal = Box("CoalBin", loco, new Vector3(-0.95f, FloorY + 0.4f, cz0 + 1.3f), new Vector3(0.9f, 0.8f, 1.6f), M["WagonDark"]).transform;
            var cb = Ensure<CoalBin>(coal.gameObject);
            if (cb.botStand == null)
                cb.botStand = Stand(loco, "BotStand_Atesci_Komur", new Vector3(-0.1f, FloorY + 0.02f, coal.localPosition.z), coal.localPosition);

            // Buhar valfi ve korna
            if (loco.GetComponentInChildren<SteamValve>(true) == null) BuildValve(loco, new Vector3(-0.9f, FloorY + 1.5f, cz1 - T - 0.07f));
            if (loco.GetComponentInChildren<HornCord>(true) == null) BuildHorn(loco, new Vector3(0.45f, FloorY + 2.0f, -3.4f));

            // Tamir panelleri (her vagonun içinde, ön duvarın sağında)
            foreach (var w in root.GetComponentsInChildren<Wagon>(true))
            {
                if (w.GetComponentInChildren<RepairPanel>(true) != null) continue;
                float half = 6f;
                var floor = w.transform.Find("Floor");
                if (floor != null) half = floor.localScale.z / 2f;
                var panelPos = new Vector3(0.95f, FloorY + 1.25f, half - T - 0.04f);
                var panel = Box("RepairPanel", w.transform, panelPos, new Vector3(0.45f, 0.5f, 0.06f), M["Lever"]);
                Box("RepairLight", panel.transform, new Vector3(0f, 0.35f, -0.6f), new Vector3(0.3f, 0.15f, 0.5f), M["Glow"], false);
                var rp = panel.AddComponent<RepairPanel>();
                rp.wagonIndex = w.index;
                rp.botStand = Stand(w.transform, "BotStand_Tamir", new Vector3(0.5f, FloorY + 0.02f, half - 0.85f), panelPos);
            }

            // Yan kapılara basamak (yerden trene çıkabilmek için)
            foreach (var w in root.GetComponentsInChildren<Wagon>(true))
            {
                if (w.transform.Find("DoorStep") != null) continue;
                foreach (float sd in new[] { -1f, 1f })
                {
                    Box("DoorStep", w.transform, new Vector3(sd * 1.8f, 0.85f, 0f), new Vector3(0.3f, 0.1f, 1.1f), M["WagonDark"]);
                    Box("DoorStep", w.transform, new Vector3(sd * 2.1f, 0.55f, 0f), new Vector3(0.3f, 0.1f, 1.1f), M["WagonDark"]);
                    Box("DoorStep", w.transform, new Vector3(sd * 2.4f, 0.25f, 0f), new Vector3(0.3f, 0.1f, 1.1f), M["WagonDark"]);
                }
            }

            // Makas kolu: lokomotif ile 1. vagon arasındaki bağlantıda
            if (root.GetComponentInChildren<SwitchLever>(true) == null)
            {
                Transform front = null;
                foreach (Transform c in root.transform)
                    if (c.name.StartsWith("Coupling") && (front == null || c.localPosition.z > front.localPosition.z)) front = c;
                if (front != null) BuildSwitchLever(front);
            }

            // Mermi sandığı: 4. vagonun çatısında
            if (root.GetComponentInChildren<AmmoCrate>(true) == null)
            {
                Wagon w4 = null;
                foreach (var w in root.GetComponentsInChildren<Wagon>(true)) if (w.index == 3) w4 = w;
                if (w4 != null) BuildAmmoCrate(w4.transform);
            }

            ApplyBoxUV(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void UpgradeStation()
    {
        var root = PrefabUtility.LoadPrefabContents(StationPath);
        try
        {
            var t = root.transform;

            // Var olan kasalar → ganimet sandığı
            foreach (Transform c in t)
                if (c.name == "Crate") Ensure<LootCrate>(c.gameObject);

            // Ek sandıklar + platformun en ucunda nadir metal sandık
            if (t.Find("Crate_Extra") == null)
            {
                foreach (var pos in new[] { new Vector3(6.8f, 1.45f, 40f), new Vector3(4.0f, 1.45f, -30f), new Vector3(7.3f, 1.45f, 10f) })
                {
                    var c = Box("Crate_Extra", t, pos, Vector3.one * 0.9f, M["Wood"]);
                    c.AddComponent<LootCrate>();
                }
                var metal = Box("MetalCrate", t, new Vector3(7.0f, 1.5f, 46f), new Vector3(1.0f, 1.0f, 0.8f), M["Ladder"]);
                Box("Stripe", metal.transform, new Vector3(0f, 0.2f, 0f), new Vector3(1.02f, 0.15f, 1.02f), M["Lever"], false);
                metal.AddComponent<LootCrate>().rare = true;
            }

            // Atölye tezgahı
            if (root.GetComponentInChildren<UpgradeBench>(true) == null)
            {
                var bench = new GameObject("Workbench");
                bench.transform.SetParent(t, false);
                bench.transform.localPosition = new Vector3(6.2f, 1.0f, -8f);
                var bt = bench.transform;
                Box("Top", bt, new Vector3(0f, 0.95f, 0f), new Vector3(1.0f, 0.1f, 2.2f), M["Wood"]);
                foreach (float lx in new[] { -0.4f, 0.4f })
                    foreach (float lz in new[] { -1f, 1f })
                        Box("Leg", bt, new Vector3(lx, 0.45f, lz), new Vector3(0.1f, 0.9f, 0.1f), M["Wood"], false);
                Box("Vise", bt, new Vector3(0f, 1.1f, 0.7f), new Vector3(0.25f, 0.2f, 0.35f), M["Ladder"], false);
                Box("Tools", bt, new Vector3(0.1f, 1.05f, -0.5f), new Vector3(0.5f, 0.08f, 0.6f), M["Valve"], false);
                var lamp = new GameObject("BenchLight");
                lamp.transform.SetParent(bt, false);
                lamp.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                var l = lamp.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.6f, 0.85f, 1f);
                l.range = 5f;
                l.intensity = 1.5f;
                l.shadows = LightShadows.None;
                var bc = bench.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.center = new Vector3(0f, 0.8f, 0f);
                bc.size = new Vector3(1.2f, 1.6f, 2.4f);
                bench.AddComponent<UpgradeBench>();
            }

            AddStationProps(root.transform);
            ApplyBoxUV(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, StationPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void BuildSwitchLever(Transform coupling)
    {
        var go = new GameObject("SwitchLever");
        go.transform.SetParent(coupling, false);
        go.transform.localPosition = new Vector3(-1.05f, FloorY, 0f);
        var t = go.transform;
        Box("Base", t, new Vector3(0f, 0.45f, 0f), new Vector3(0.28f, 0.9f, 0.28f), M["Switch"]);
        var pivot = new GameObject("Pivot").transform;
        pivot.SetParent(t, false);
        pivot.localPosition = new Vector3(0f, 0.9f, 0f);
        Box("Handle", pivot, new Vector3(0f, 0.35f, 0f), new Vector3(0.07f, 0.7f, 0.07f), M["Switch"], false);
        Box("Knob", pivot, new Vector3(0f, 0.72f, 0f), new Vector3(0.15f, 0.15f, 0.15f), M["Glow"], false);
        var bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.center = new Vector3(0f, 1f, 0f);
        bc.size = new Vector3(0.6f, 1.6f, 0.6f);
        var sl = go.AddComponent<SwitchLever>();
        sl.handle = pivot;
        sl.botStand = Stand(coupling, "BotStand_Makasci", new Vector3(-0.45f, FloorY + 0.02f, 0f), go.transform.localPosition);
    }

    static void BuildAmmoCrate(Transform wagon)
    {
        const float roof = FloorY + WallH + T;
        var crate = Box("AmmoCrate", wagon, new Vector3(0.85f, roof + 0.25f, -3f), new Vector3(0.7f, 0.5f, 0.5f), M["Wood"]);
        Box("Lid", crate.transform, new Vector3(0f, 0.55f, 0f), new Vector3(1.05f, 0.12f, 1.05f), M["Valve"], false);
        var ac = crate.AddComponent<AmmoCrate>();
        ac.botStand = Stand(wagon, "BotStand_Nisanci_Mermi", new Vector3(0.05f, roof + 0.02f, -3f), crate.transform.localPosition);
    }

    static GameObject BuildCreaturePrefab()
    {
        var root = new GameObject("Creature");
        root.AddComponent<NetworkObject>();
        root.AddComponent<TrainRelativeSync>(); // trenin ekseninde ağ senkronu
        root.AddComponent<CreatureController>();

        var col = root.AddComponent<CapsuleCollider>();
        col.direction = 2;
        col.center = new Vector3(0f, 0.55f, 0.1f);
        col.radius = 0.5f;
        col.height = 1.8f;

        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        body.transform.localScale = new Vector3(0.75f, 0.75f, 0.55f);
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.GetComponent<Renderer>().sharedMaterial = M["Creature"];

        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head";
        head.transform.SetParent(root.transform, false);
        head.transform.localPosition = new Vector3(0f, 0.75f, 0.8f);
        head.transform.localScale = new Vector3(0.5f, 0.42f, 0.55f);
        Object.DestroyImmediate(head.GetComponent<Collider>());
        head.GetComponent<Renderer>().sharedMaterial = M["Creature"];

        foreach (float s in new[] { -1f, 1f })
        {
            var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.name = "Eye";
            eye.transform.SetParent(root.transform, false);
            eye.transform.localPosition = new Vector3(s * 0.12f, 0.82f, 1.05f);
            eye.transform.localScale = Vector3.one * 0.09f;
            Object.DestroyImmediate(eye.GetComponent<Collider>());
            eye.GetComponent<Renderer>().sharedMaterial = M["TailLight"];
        }

        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -0.45f, 0.45f })
            {
                var leg = Box("Leg", root.transform, new Vector3(sx * 0.38f, 0.25f, sz), new Vector3(0.1f, 0.55f, 0.1f), M["Creature"], false);
                leg.transform.localRotation = Quaternion.Euler(0f, 0f, sx * 25f);
            }

        var eyeLight = new GameObject("EyeGlow");
        eyeLight.transform.SetParent(root.transform, false);
        eyeLight.transform.localPosition = new Vector3(0f, 0.85f, 1.25f);
        var l = eyeLight.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.1f, 0.05f);
        l.range = 2.5f;
        l.intensity = 1.5f;
        l.shadows = LightShadows.None;

        return SavePrefab(root, CreaturePath);
    }

    // =====================================================================
    // GÖRSEL KATMAN (6. aşama): Poly Haven kaplamaları + modeller, metre ölçülü kutu UV'leri
    // =====================================================================
    const string ArtDir = RootDir + "/Art";

    struct TexInfo
    {
        public string id;
        public Color tint;
        public float smooth, metal;
        public TexInfo(string id, Color tint, float smooth, float metal) { this.id = id; this.tint = tint; this.smooth = smooth; this.metal = metal; }
    }

    static readonly Dictionary<string, TexInfo> TexMap = new Dictionary<string, TexInfo>
    {
        { "WagonBody", new TexInfo("rusty_metal_02", new Color(0.6f, 0.5f, 0.45f), 0.25f, 0.3f) },
        { "WagonDark", new TexInfo("metal_plate_02", new Color(0.35f, 0.35f, 0.38f), 0.35f, 0.6f) },
        { "Loco", new TexInfo("metal_plate_02", new Color(0.3f, 0.3f, 0.34f), 0.45f, 0.7f) },
        { "Roof", new TexInfo("corrugated_iron_02", new Color(0.45f, 0.44f, 0.43f), 0.3f, 0.5f) },
        { "Floor", new TexInfo("brown_planks_05", Color.white, 0.2f, 0f) },
        { "Wood", new TexInfo("brown_planks_05", new Color(0.9f, 0.85f, 0.8f), 0.2f, 0f) },
        { "Sleeper", new TexInfo("dark_planks", new Color(0.5f, 0.45f, 0.4f), 0.1f, 0f) },
        { "Ballast", new TexInfo("gravel", new Color(0.45f, 0.45f, 0.45f), 0.1f, 0f) },
        { "Ground", new TexInfo("burned_ground_01", new Color(0.85f, 0.85f, 0.85f), 0.05f, 0f) },
        { "Platform", new TexInfo("chipped_concrete", new Color(0.6f, 0.6f, 0.6f), 0.15f, 0f) },
        { "Rock", new TexInfo("dark_rock", Color.white, 0.1f, 0f) },
        { "Building", new TexInfo("concrete_block_wall", new Color(0.7f, 0.68f, 0.65f), 0.1f, 0f) },
        { "Ladder", new TexInfo("rusty_metal_02", new Color(0.6f, 0.6f, 0.6f), 0.3f, 0.6f) },
    };

    static Texture2D LoadTex(string path, bool normal)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return null;
        if (normal && imp.textureType != TextureImporterType.NormalMap)
        {
            imp.textureType = TextureImporterType.NormalMap;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void ApplyArtToMaterials()
    {
        foreach (var kv in TexMap)
        {
            if (!M.TryGetValue(kv.Key, out var m) || m == null) continue;
            var info = kv.Value;
            var albedo = LoadTex($"{ArtDir}/Textures/{info.id}/albedo.jpg", false);
            if (albedo == null) continue; // kaplama yoksa düz renk kalsın
            var normal = LoadTex($"{ArtDir}/Textures/{info.id}/normal.jpg", true);
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", info.tint);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Smoothness", info.smooth);
            m.SetFloat("_Metallic", info.metal);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
        }
        AssetDatabase.SaveAssets();
    }

    /// <summary>Küp yerine, kaplaması 2 m'de bir tekrar eden (gerilmeyen) kutu.</summary>
    static Mesh BoxUV(Vector3 scale)
    {
        scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        string key = $"{scale.x:0.##}_{scale.y:0.##}_{scale.z:0.##}".Replace(',', '.');
        string dir = ArtDir + "/Generated";
        EnsureFolder(dir);
        string path = $"{dir}/BoxUV_{key}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (var n in normals)
        {
            Vector3 u, v;
            if (n.x != 0f) { u = Vector3.forward; v = Vector3.up; }
            else if (n.y != 0f) { u = Vector3.right; v = Vector3.forward; }
            else { u = Vector3.right; v = Vector3.up; }
            float su = Vector3.Scale(u, scale).magnitude, sv = Vector3.Scale(v, scale).magnitude;
            int start = verts.Count;
            Vector2[] corners = { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.5f, 0.5f) };
            foreach (var c in corners)
            {
                verts.Add(n * 0.5f + u * c.x + v * c.y);
                uvs.Add(new Vector2((c.x + 0.5f) * su * 0.5f, (c.y + 0.5f) * sv * 0.5f));
            }
            Vector3 a = verts[start], b = verts[start + 1], cc = verts[start + 2];
            bool ok = Vector3.Dot(Vector3.Cross(b - a, cc - a), n) > 0f;
            if (ok) tris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            else tris.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
        }
        var mesh = new Mesh { name = "BoxUV_" + key };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static void ApplyBoxUV(Transform root)
    {
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var m = mf.sharedMesh;
            if (m == null) continue;
            if (m.name != "Cube" && !m.name.StartsWith("BoxUV_")) continue;
            if (mf.GetComponentInParent<Animator>() != null) continue;
            mf.sharedMesh = BoxUV(mf.transform.lossyScale);
        }
    }

    static GameObject ModelAsset(string id) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtDir}/Models/{id}/{id}.fbx");

    /// <summary>Modelin kendi kaplamalarıyla URP malzemesi.</summary>
    static Material ModelMat(string id)
    {
        string path = $"{ArtDir}/Models/{id}/{id}_URP.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        var albedo = LoadTex($"{ArtDir}/Models/{id}/textures/{id}_diff_1k.jpg", false);
        var normal = LoadTex($"{ArtDir}/Models/{id}/textures/{id}_nor_gl_1k.exr", true)
                     ?? LoadTex($"{ArtDir}/Models/{id}/textures/{id}_nor_gl_1k.jpg", true);
        if (albedo != null) m.SetTexture("_BaseMap", albedo);
        if (normal != null)
        {
            m.SetTexture("_BumpMap", normal);
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.85f));
        m.SetFloat("_Smoothness", 0.2f);
        m.SetFloat("_Metallic", 0f);
        m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    /// <summary>
    /// Modeli yerleştir: hedef boyuta (yükseklik ya da en büyük kenar) ölçekle,
    /// tabanı localPos'a otursun. Model yoksa null döner (eski küp görünüm kalır).
    /// </summary>
    static GameObject PlaceModel(string id, Transform parent, Vector3 localPos, float targetSize, bool byHeight, float yaw)
    {
        var asset = ModelAsset(id);
        if (asset == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        go.name = "Model_" + id;
        go.transform.SetParent(parent, false);
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one;
        go.transform.localPosition = Vector3.zero;

        var mat = ModelMat(id);
        var rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) { Object.DestroyImmediate(go); return null; }
        foreach (var r in rends)
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }

        Bounds b = MeshWorldBounds(go);
        float size = byHeight ? b.size.y : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        float parentScale = parent.lossyScale.x;
        float k = targetSize / Mathf.Max(0.001f, size) / Mathf.Max(0.001f, parentScale);
        go.transform.localScale = Vector3.one * k;

        b = MeshWorldBounds(go);
        Vector3 want = parent.TransformPoint(localPos);
        if (byHeight) want.y -= targetSize * 0.03f; // kökler toprağa biraz gömülsün
        Vector3 have = new Vector3(b.center.x, b.min.y, b.center.z);
        go.transform.position += want - have;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        return go;
    }

    /// <summary>
    /// Sınırları mesh verisinden ve güncel dönüşüm matrisinden hesaplar
    /// (Renderer.bounds editörde ölçek değişince bayat kalabiliyor).
    /// </summary>
    static Bounds MeshWorldBounds(GameObject go)
    {
        bool any = false;
        var b = new Bounds(go.transform.position, Vector3.zero);
        void Add(Mesh mesh, Matrix4x4 m)
        {
            if (mesh == null) return;
            var mb = mesh.bounds;
            Vector3 c = mb.center, e = mb.extents;
            for (int i = 0; i < 8; i++)
            {
                var corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                var w = m.MultiplyPoint3x4(corner);
                if (!any) { b = new Bounds(w, Vector3.zero); any = true; }
                else b.Encapsulate(w);
            }
        }
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) Add(mf.sharedMesh, mf.transform.localToWorldMatrix);
        foreach (var sk in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Add(sk.sharedMesh, sk.transform.localToWorldMatrix);
        return b;
    }

    /// <summary>İstasyon: kasalara, banka ve tezgaha gerçek modeller.</summary>
    static void AddStationProps(Transform station)
    {
        if (ModelAsset("wooden_crate_02") == null) return;

        // Bir seferlik: eski (yanlış oturmuş) modelleri kaldırıp yeniden yerleştir
        if (station.Find("ArtV2") == null)
        {
            var old = new List<GameObject>();
            foreach (var t in station.GetComponentsInChildren<Transform>(true))
                if (t != station && t.name.StartsWith("Model_")) old.Add(t.gameObject);
            foreach (var o in old) if (o != null) Object.DestroyImmediate(o);
            new GameObject("ArtV2").transform.SetParent(station, false);
        }
        foreach (var crate in station.GetComponentsInChildren<LootCrate>(true))
        {
            var t = crate.transform;
            bool has = false;
            foreach (Transform c in t) if (c.name.StartsWith("Model_")) has = true;
            if (has) continue;
            string id = crate.rare ? "old_military_crate" : "wooden_crate_02";
            float size = crate.rare ? 1.1f : 0.95f;
            Vector3 bottom = t.localPosition - new Vector3(0f, t.localScale.y * 0.5f, 0f);
            var model = PlaceModel(id, station, bottom, size, false, Random.Range(0f, 360f));
            if (model == null) continue;
            model.transform.SetParent(t, true);
            var mr = crate.GetComponent<MeshRenderer>();
            if (mr != null) mr.enabled = false;
        }

        var bench = station.Find("Bench");
        if (bench != null && bench.Find("Model_painted_wooden_bench") == null)
        {
            var model = PlaceModel("painted_wooden_bench", station, bench.localPosition - new Vector3(0f, 0.25f, 0f), 2.2f, false, 90f);
            if (model != null)
            {
                model.transform.SetParent(bench, true);
                var mr = bench.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
            }
        }

        var wb = station.Find("Workbench");
        if (wb != null && wb.Find("Model_metal_toolbox") == null)
        {
            PlaceModel("metal_toolbox", wb, new Vector3(0.1f, 1.0f, -0.5f), 0.55f, false, 90f);
            PlaceModel("bench_vice_01", wb, new Vector3(0f, 1.0f, 0.7f), 0.35f, false, 90f);
            foreach (var n in new[] { "Tools", "Vise" })
            {
                var o = wb.Find(n);
                if (o != null) o.gameObject.SetActive(false);
            }
        }

        if (station.Find("Model_barrel_03") == null)
        {
            PlaceModel("barrel_03", station, new Vector3(7.3f, 1.0f, -28f), 0.95f, true, 0f);
            PlaceModel("barrel_03", station, new Vector3(3.8f, 1.0f, 35f), 0.95f, true, 40f);
        }
    }

    /// <summary>Arayüz görselleri: mipmap yok, sıkıştırma yok (keskin ikonlar), şeffaflık doğru.</summary>
    static void ConfigureUiTextures()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { RootDir + "/Resources/UI" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            bool tiled = path.EndsWith("grain.png") || path.EndsWith("stripes.png");
            bool changed = imp.mipmapEnabled || imp.textureCompression != TextureImporterCompression.Uncompressed
                           || !imp.alphaIsTransparency || imp.npotScale != TextureImporterNPOTScale.None
                           || imp.wrapMode != (tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp);
            if (!changed) continue;
            imp.textureType = TextureImporterType.Default;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.alphaIsTransparency = true;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.wrapMode = tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.SaveAndReimport();
        }
    }

    // =====================================================================
    // TREN MODELLERİ (Blender'da kodla yapıldı: tools/train_model.py)
    // =====================================================================
    const string TrainModelDir = ArtDir + "/Models/Train";

    static Material TrainMat(string name, Material src, Color tint, float metal, float smooth)
    {
        string mp = $"{MatDir}/Train_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (m == null)
        {
            m = src != null ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, mp);
        }
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material TrainMatFor(string importedName)
    {
        string n = importedName ?? "";
        if (n.StartsWith("Paint")) return TrainMat("Paint", M["WagonBody"], new Color(0.34f, 0.42f, 0.36f), 0.35f, 0.3f);
        if (n.StartsWith("Brass")) return M["Brass"];
        if (n.StartsWith("Red")) return TrainMat("Red", M["WagonBody"], new Color(0.62f, 0.16f, 0.1f), 0.25f, 0.3f);
        if (n.StartsWith("Steel")) return TrainMat("Steel", null, new Color(0.3f, 0.29f, 0.28f), 0.85f, 0.5f);
        if (n.StartsWith("Lamp")) return M["Glow"];
        return TrainMat("Iron", M["WagonDark"], new Color(0.16f, 0.16f, 0.17f), 0.6f, 0.35f);
    }

    /// <summary>Statik modelin ön yönü: üst bant (baca/kubbe) merkezden hangi yana kaymış.</summary>
    static float GuessYawStatic(GameObject go, float band)
    {
        var pts = new List<Vector3>();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            foreach (var v in mf.sharedMesh.vertices) pts.Add(go.transform.InverseTransformPoint(mf.transform.TransformPoint(v)));
        }
        if (pts.Count == 0) return 0f;
        float minY = float.MaxValue, maxY = float.MinValue;
        Vector3 c = Vector3.zero;
        foreach (var p in pts) { minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); c += p; }
        c /= pts.Count;
        Vector3 f = Vector3.zero; int n = 0;
        foreach (var p in pts) if (p.y > maxY - (maxY - minY) * band) { f += p; n++; }
        if (n == 0) return 0f;
        Vector3 d = f / n - c; d.y = 0f;
        if (d.sqrMagnitude < 1e-4f) return 0f;
        return -Mathf.Round(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg / 90f) * 90f;
    }

    /// <summary>Modeli ebeveynin yerel uzayında verilen kutuya (min/max) oturtur.</summary>
    static GameObject PlaceFitted(string fbx, Transform parent, string name, Vector3 wantMin, Vector3 wantMax, bool frontByTop)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (asset == null) return null;
        var holder = new GameObject(name).transform;
        holder.SetParent(parent, false);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        go.transform.SetParent(holder, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            var outM = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++) outM[i] = TrainMatFor(mats[i] != null ? mats[i].name : "");
            r.sharedMaterials = outM;
            r.shadowCastingMode = ShadowCastingMode.On;
        }

        Bounds Local()
        {
            var b = MeshWorldBounds(go);
            var mn = holder.InverseTransformPoint(b.min);
            var mx = holder.InverseTransformPoint(b.max);
            var lb = new Bounds((mn + mx) / 2f, Vector3.zero);
            lb.Encapsulate(mn); lb.Encapsulate(mx);
            return lb;
        }

        var bb = Local();
        if (bb.size.x > bb.size.z * 1.2f) go.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * go.transform.localRotation;
        if (frontByTop)
        {
            float yaw = GuessYawStatic(go, 0.08f);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.localRotation;
        }
        bb = Local();
        float wantLen = wantMax.z - wantMin.z;
        if (bb.size.z > 0.01f && Mathf.Abs(bb.size.z - wantLen) / wantLen > 0.03f)
            go.transform.localScale *= wantLen / bb.size.z;
        bb = Local();
        go.transform.localPosition += new Vector3(-bb.center.x, wantMin.y - bb.min.y, wantMax.z - bb.max.z);
        return holder.gameObject;
    }

    static void HideRenderers(Transform t, params string[] names)
    {
        foreach (Transform c in t)
            if (System.Array.IndexOf(names, c.name) >= 0)
            {
                var r = c.GetComponent<Renderer>();
                if (r != null) r.enabled = false; // çarpışma kalır, görüntü modelden gelir
            }
    }

    /// <summary>Lokomotif ön gövdesi + her vagonun alt takımı (bir kez eklenir; elle ayarların korunur).</summary>
    static void UpgradeTrainModels()
    {
        string locoFbx = TrainModelDir + "/LocoBody.fbx", wagFbx = TrainModelDir + "/WagonUnder.fbx";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(locoFbx) == null) return;
        foreach (var path in new[] { locoFbx, wagFbx })
        {
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) continue;
            bool ch = false;
            if (!imp.isReadable) { imp.isReadable = true; ch = true; }
            if (!imp.bakeAxisConversion) { imp.bakeAxisConversion = true; ch = true; }
            if (imp.importAnimation) { imp.importAnimation = false; ch = true; }
            if (imp.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription) { imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; ch = true; }
            if (ch) imp.SaveAndReimport();
        }

        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            var lever = root.GetComponentInChildren<TrainLever>(true);
            Transform loco = lever != null ? lever.transform.parent : root.transform.Find("Locomotive");
            if (loco != null && loco.Find("Model_LocoBody") == null)
            {
                var m = PlaceFitted(locoFbx, loco, "Model_LocoBody", new Vector3(-1.65f, 0.33f, -7.2f), new Vector3(1.65f, 4.65f, 8.32f), true);
                if (m != null) HideRenderers(loco, "Boiler", "Smokebox", "Chimney", "Dome", "Band", "Wheel", "Cowcatcher", "Headlamp", "Frame", "Buffer");
            }
            foreach (var w in root.GetComponentsInChildren<Wagon>(true))
            {
                if (w.transform.Find("Model_WagonUnder") != null) continue;
                var m = PlaceFitted(wagFbx, w.transform, "Model_WagonUnder", new Vector3(-1.585f, 0.30f, -6.39f), new Vector3(1.585f, 3.8f, 6.39f), false);
                if (m != null) HideRenderers(w.transform, "Frame", "Bogie", "Wheel");
            }
            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // =====================================================================
    // CAMLAR + SÜRGÜLÜ KAPILAR (vagonlar ve lokomotif kabini)
    // =====================================================================
    static Material GlassMat()
    {
        string mp = MatDir + "/Glass.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, mp);
        }
        m.SetFloat("_Surface", 1f);   // şeffaf
        m.SetFloat("_Blend", 0f);     // alfa
        m.SetFloat("_Cull", 0f);      // iki yüz
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        m.SetColor("_BaseColor", new Color(0.55f, 0.66f, 0.68f, 0.22f)); // hafif kirli, yeşilimsi cam
        m.SetFloat("_Smoothness", 0.92f);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject GlassQuad(Transform parent, string name, Vector3 localPos, Quaternion rot, Vector2 size, Material glass, bool breakable)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.name = name;
        q.transform.SetParent(parent, false);
        q.transform.localPosition = localPos;
        q.transform.localRotation = rot;
        q.transform.localScale = new Vector3(size.x, size.y, 1f);
        var r = q.GetComponent<Renderer>();
        r.sharedMaterial = glass;
        r.shadowCastingMode = ShadowCastingMode.Off;
        if (breakable) q.AddComponent<WindowPane>();
        return q;
    }

    /// <summary>İki kanatlı sürgülü kapı; kanatlar duvarın içine kayar. alongZ: yan kapı (z boyunca kayar).</summary>
    static void BuildSlidingDoor(Transform parent, Vector3 basePos, bool alongZ, Material glass)
    {
        var door = new GameObject("Door").transform;
        door.SetParent(parent, false);
        door.localPosition = basePos;
        var ad = door.gameObject.AddComponent<AutoDoor>();
        Vector3 axis = alongZ ? Vector3.forward : Vector3.right;
        ad.slideAxis = axis;
        float leafW = DoorW / 2f - 0.01f, h = DoorH - 0.02f;
        ad.openDistance = leafW - 0.04f;

        Vector3 Size(float w, float hh, float th) => alongZ ? new Vector3(th, hh, w) : new Vector3(w, hh, th);
        Quaternion glassRot = alongZ ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;

        for (int k = 0; k < 2; k++)
        {
            float side = k == 0 ? -1f : 1f;
            var leaf = new GameObject(k == 0 ? "LeafL" : "LeafR").transform;
            leaf.SetParent(door, false);
            leaf.localPosition = axis * side * (leafW / 2f + 0.005f);
            const float lowH = 1.2f, rail = 0.1f, stile = 0.09f;
            Box("Lower", leaf, new Vector3(0f, lowH / 2f, 0f), Size(leafW, lowH, 0.06f), M["WagonDark"], false);
            Box("Top", leaf, new Vector3(0f, h - rail / 2f, 0f), Size(leafW, rail, 0.06f), M["WagonDark"], false);
            foreach (float e in new[] { -1f, 1f })
                Box("Stile", leaf, axis * e * (leafW / 2f - stile / 2f) + new Vector3(0f, (lowH + h - rail) / 2f, 0f), Size(stile, h - rail - lowH, 0.06f), M["WagonDark"], false);
            Box("Handle", leaf, axis * -side * (leafW / 2f - 0.16f) + new Vector3(0f, 1.05f, 0f), Size(0.04f, 0.22f, 0.1f), M["Brass"], false);
            GlassQuad(leaf, "DoorGlass", new Vector3(0f, (lowH + h - rail) / 2f, 0f), glassRot,
                new Vector2(leafW - stile * 2f, h - rail - lowH), glass, false);
            if (k == 0) ad.leftPanel = leaf; else ad.rightPanel = leaf;
        }
        ApplyBoxUV(door);
    }

    static void AddWindowsAndDoors(Transform host, bool isWagon, Material glass)
    {
        var det = new GameObject("Details").transform;
        det.SetParent(host, false);

        // Pencere boşlukları: aynı duvardaki ardışık sütunların arası
        var groups = new Dictionary<int, List<Transform>>();
        foreach (Transform c in host)
            if (c.name == "Pillar")
            {
                int key = c.localPosition.x < 0f ? -1 : 1;
                if (!groups.TryGetValue(key, out var l)) groups[key] = l = new List<Transform>();
                l.Add(c);
            }
        int n = 0;
        foreach (var kv in groups)
        {
            var list = kv.Value;
            list.Sort((a, b) => a.localPosition.z.CompareTo(b.localPosition.z));
            for (int i = 0; i + 1 < list.Count; i++)
            {
                float z0 = list[i].localPosition.z + list[i].localScale.z / 2f;
                float z1 = list[i + 1].localPosition.z - list[i + 1].localScale.z / 2f;
                float len = z1 - z0, mid = (z0 + z1) / 2f;
                if (len < 0.2f || len > 2.6f) continue;
                if (isWagon && Mathf.Abs(mid) < DoorW / 2f + 0.2f) continue; // yan kapı boşluğu
                var p = list[i];
                GlassQuad(det, "Glass_" + (n++), new Vector3(p.localPosition.x, p.localPosition.y, mid),
                    Quaternion.Euler(0f, 90f, 0f), new Vector2(len + 0.02f, p.localScale.y + 0.02f), glass, isWagon);
            }
        }

        // Kapılar: yan kapı üstlüğü (DoorTop) ve uç kapı üstlüğü (EndTop) olan her yere
        foreach (Transform c in host)
        {
            if (c.name == "DoorTop") BuildSlidingDoor(det, new Vector3(c.localPosition.x, FloorY, c.localPosition.z), true, glass);
            else if (c.name == "EndTop") BuildSlidingDoor(det, new Vector3(0f, FloorY, c.localPosition.z), false, glass);
        }
    }

    static void UpgradeTrainDetails()
    {
        var glass = GlassMat();
        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            var lever = root.GetComponentInChildren<TrainLever>(true);
            Transform loco = lever != null ? lever.transform.parent : root.transform.Find("Locomotive");
            if (loco != null && loco.Find("Details") == null) AddWindowsAndDoors(loco, false, glass);
            foreach (var w in root.GetComponentsInChildren<Wagon>(true))
            {
                if (w.transform.Find("Details") == null) AddWindowsAndDoors(w.transform, true, glass);
                Ensure<WagonGlass>(w.gameObject);
            }
            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // =====================================================================
    // YOLCULAR: kapsül yerine oturan karakterler (UACP)
    // =====================================================================
    // Oturuş pozu kodla kurulur (UACP'de banka oturma animasyonu yok, SitDown yere oturuyor):
    // Idle pozu alınır, uyluklar öne 90°, baldırlar aşağı 90° kırılır, kalça bankın üstüne oturtulur.
    // Poz prefaba kaydedilir; Animator kapalı, o yüzden sahnede de böyle durur.
    static Transform FindBone(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    static void Bend(Transform bone, Vector3 axis, float deg)
    {
        if (bone != null) bone.rotation = Quaternion.AngleAxis(deg, axis) * bone.rotation;
    }

    const string PassengerGearDir = CharDir + "/PassengerGear";
    const string PassengerPropDir = ArtDir + "/Models/Passenger";

    static readonly (string name, Color c, float metal, float smooth)[] PassengerMatDefs =
    {
        ("PWoolMustard", new Color(0.5f, 0.36f, 0.1f), 0f, 0.08f),
        ("PWoolWine", new Color(0.38f, 0.08f, 0.1f), 0f, 0.08f),
        ("PWoolMoss", new Color(0.2f, 0.26f, 0.13f), 0f, 0.08f),
        ("PWoolSlate", new Color(0.2f, 0.23f, 0.28f), 0f, 0.08f),
        ("PFelt", new Color(0.09f, 0.08f, 0.08f), 0f, 0.15f),
        ("PBandage", new Color(0.75f, 0.71f, 0.62f), 0f, 0.1f),
        ("PBlood", new Color(0.4f, 0.04f, 0.04f), 0f, 0.4f),
        ("PPaper", new Color(0.72f, 0.66f, 0.5f), 0f, 0.1f),
        ("PLeather", new Color(0.3f, 0.16f, 0.08f), 0f, 0.4f),
        ("PLeatherDark", new Color(0.13f, 0.08f, 0.05f), 0f, 0.35f),
        ("PBrass", new Color(0.72f, 0.55f, 0.25f), 0.9f, 0.6f),
        ("PCloth", new Color(0.42f, 0.35f, 0.24f), 0f, 0.05f),
        ("PPatch", new Color(0.28f, 0.3f, 0.38f), 0f, 0.05f),
        ("PFur", new Color(0.45f, 0.28f, 0.14f), 0f, 0.05f),
        ("PButton", new Color(0.03f, 0.03f, 0.03f), 0.2f, 0.7f),
        ("PWicker", new Color(0.5f, 0.35f, 0.17f), 0f, 0.15f),
        ("PMetal", new Color(0.2f, 0.2f, 0.22f), 0.8f, 0.5f),
        ("PGlow", new Color(1f, 0.7f, 0.35f), 0f, 0.7f),
        ("PBird", new Color(0.85f, 0.68f, 0.18f), 0f, 0.3f),
    };

    /// <summary>Yolcuya göçmen eşyaları: kafaya bir şey (çoğu zaman), bazen atkı, bazen etiket/çanta/battaniye.</summary>
    static void AttachPassengerGear(Transform inst, string charName, System.Random rng)
    {
        string fbx = $"{PassengerGearDir}/PGear_{charName}.fbx";
        if (Load(fbx) == null) return;
        SetupImportMats(fbx, PassengerMatDefs, "Passenger");
        var asset = Load(fbx);
        var J = ReadGearBones(System.IO.Path.Combine(Application.dataPath, $"BRAKEMAN/Art/Characters/PassengerGear/PGear_{charName}.json"));

        string[] heads = { "cap", "beanie", "bowler", "hood", "bandage" };
        var keep = new HashSet<string>();
        bool ownHat = charName == "OldClassy_Male";   // kendi şapkası var
        double hr = rng.NextDouble();
        if (!ownHat && hr < 0.75) keep.Add(heads[rng.Next(heads.Length)]);
        else if (ownHat && hr < 0.3) keep.Add("bandage");
        if (rng.NextDouble() < 0.4) keep.Add("muffler");
        double b = rng.NextDouble();
        if (b < 0.35) keep.Add("tag"); else if (b < 0.6) keep.Add("satchel"); else if (b < 0.8 && !keep.Contains("muffler")) keep.Add("shawl");
        if (keep.Count == 0) keep.Add("tag");

        var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var saved = new List<(Transform t, Vector3 p, Quaternion r)>();
        if (smr != null && smr.sharedMesh != null && smr.bones != null && smr.sharedMesh.bindposes.Length == smr.bones.Length)
        {
            var order = new List<int>();
            for (int i = 0; i < smr.bones.Length; i++) if (smr.bones[i] != null) order.Add(i);
            int Depth(Transform t) { int d = 0; while (t != null) { d++; t = t.parent; } return d; }
            order.Sort((x, y) => Depth(smr.bones[x]).CompareTo(Depth(smr.bones[y])));
            foreach (int i in order) saved.Add((smr.bones[i], smr.bones[i].localPosition, smr.bones[i].localRotation));
            foreach (int i in order)
            {
                Matrix4x4 mm = smr.transform.localToWorldMatrix * smr.sharedMesh.bindposes[i].inverse;
                smr.bones[i].SetPositionAndRotation(mm.GetColumn(3), mm.rotation);
            }
        }
        try
        {
            Transform hips = FindBone(inst, "Hips"), head = FindBone(inst, "Head"), fl = FindBone(inst, "Fist.L"), fr = FindBone(inst, "Fist.R");
            if (hips == null || head == null || fl == null || fr == null || !J.ContainsKey("Hips") || !J.ContainsKey("Head")
                || !J.ContainsKey("Fist.L") || !J.ContainsKey("Fist.R")) return;
            Vector3 hj = J["Hips"], tj = J["Head"];
            float sc = (head.position - hips.position).magnitude / Mathf.Max(1e-5f, (tj - hj).magnitude);
            Quaternion Frame(Vector3 h, Vector3 t, Vector3 l, Vector3 r)
            {
                Vector3 up = (t - h).normalized;
                Vector3 lat = Vector3.ProjectOnPlane(r - l, up).normalized;
                return Quaternion.LookRotation(Vector3.Cross(lat, up), up);
            }
            Quaternion R = Frame(hips.position, head.position, fl.position, fr.position) * Quaternion.Inverse(Frame(hj, tj, J["Fist.L"], J["Fist.R"]));

            var gear = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(gear, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            gear.transform.SetParent(inst, false);
            gear.transform.rotation = R;
            gear.transform.localScale = Vector3.one * (sc / Mathf.Max(1e-5f, inst.lossyScale.x));
            gear.transform.position = hips.position - R * (hj * sc);
            foreach (var c in gear.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            var parts = new List<Transform>();
            foreach (Transform c in gear.transform) parts.Add(c);
            foreach (var p in parts)
            {
                var seg = p.name.Split(new[] { "__" }, System.StringSplitOptions.None);
                if (seg.Length < 3) continue;
                int us = seg[2].LastIndexOf('_');
                string key = us > 0 ? seg[2].Substring(0, us) : seg[2];
                if (!keep.Contains(key)) continue;
                var bone = FindBone(inst, seg[1]);
                p.SetParent(bone != null ? bone : inst, true);
                foreach (var r in p.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.On;
            }
            Object.DestroyImmediate(gear);
        }
        finally
        {
            foreach (var sv in saved) { sv.t.localPosition = sv.p; sv.t.localRotation = sv.r; }
        }
    }

    /// <summary>
    /// Pozlanmış karakterin mesh'ini pişirip oturak kutusunun içinde kalan köşelere bakar:
    /// uyluk/kalça oturağa gömülüyse yolcu yukarı alınır, baldır/ayak gömülüyse diz açılır.
    /// Oturak kutusu (vagon yerel): duvardan uzaklık 0.74..1.35, yükseklik zemin..oturak üstü.
    /// </summary>
    static void FixLegsByMesh(Wagon w, GameObject go, float side, Vector3 right, float seatTop, System.Action snapFeet)
    {
        var smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr == null || smr.sharedMesh == null || smr.bones == null) return;
        var bw = smr.sharedMesh.boneWeights;
        if (bw == null || bw.Length != smr.sharedMesh.vertexCount) return;

        // her köşenin baskın kemiği
        var cls = new int[bw.Length]; // 0 diğer, 1 uyluk/kalça, 2 sol baldır+ayak, 3 sağ baldır+ayak
        for (int i = 0; i < bw.Length; i++)
        {
            int bi = bw[i].boneIndex0;
            var b = bi >= 0 && bi < smr.bones.Length ? smr.bones[bi] : null;
            string n = b != null ? b.name : "";
            if (n.StartsWith("UpperLeg") || n == "Hips") cls[i] = 1;
            else if (n == "LowerLeg.L" || n.StartsWith("Foot.L") || n.StartsWith("Toe.L")) cls[i] = 2;
            else if (n == "LowerLeg.R" || n.StartsWith("Foot.R") || n.StartsWith("Toe.R")) cls[i] = 3;
        }
        var baked = new Mesh();
        var wt = w.transform;
        const float front = 0.74f;

        Vector3[] Bake()
        {
            snapFeet?.Invoke();
            smr.BakeMesh(baked, true);
            var v = baked.vertices;
            var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            for (int i = 0; i < v.Length; i++) v[i] = wt.InverseTransformPoint(m.MultiplyPoint3x4(v[i]));
            return v; // vagon yerel
        }

        // 1) kalça/uyluk oturağın içindeyse yukarı al
        var verts = Bake();
        float sink = 0f;
        for (int i = 0; i < verts.Length; i++)
            if (cls[i] == 1 && side * verts[i].x > front + 0.03f && side * verts[i].x < 1.2f)
                sink = Mathf.Max(sink, seatTop - verts[i].y);
        if (sink > 0f) go.transform.position += wt.up * Mathf.Min(sink + 0.005f, 0.08f);

        // 2) baldır/ayak oturağın önüne gömülüyse: önce yolcuyu kenara doğru kaydır (bacaklar doğal sarkar),
        //    kalça oturakta kalsın diye en fazla 0.3 m; yetmezse dizleri biraz (en fazla 25°) aç.
        Vector3 aisleW = wt.TransformDirection(new Vector3(-side, 0f, 0f)).normalized;
        float shifted = 0f, cap = 0.3f;
        var uL = FindBone(go.transform, "UpperLeg.L"); var uR = FindBone(go.transform, "UpperLeg.R");
        if (uL != null && uR != null)   // kalça ekseni oturak ön kenarına 0.12 m'den fazla yaklaşmasın
            cap = Mathf.Clamp(side * wt.InverseTransformPoint((uL.position + uR.position) * 0.5f).x - (front + 0.12f), 0f, 0.3f);
        float Need()
        {
            var v = Bake();
            float n = 0f;
            for (int i = 0; i < v.Length; i++)
                if ((cls[i] == 2 || cls[i] == 3) && v[i].y < seatTop - 0.005f && v[i].y > FloorY + 0.01f)
                    n = Mathf.Max(n, side * v[i].x - (front - 0.015f));
            return n;
        }
        for (int it = 0; it < 4; it++)
        {
            float n = Need();
            if (n <= 0.002f || shifted >= cap) break;
            float d = Mathf.Min(n, cap - shifted);
            go.transform.position += aisleW * d;
            shifted += d;
        }
        var loL = FindBone(go.transform, "LowerLeg.L"); var loR = FindBone(go.transform, "LowerLeg.R");
        for (int it = 0; it < 5 && Need() > 0.002f; it++)
        {
            Bend(loL, right, -5f);
            Bend(loR, right, -5f);
        }
        Object.DestroyImmediate(baked);
    }

    // =====================================================================
    // YOLCU POZU: sahnede elle ayarladığın bir yolcunun duruşunu kaydedip hepsine uygula
    // =====================================================================
    [System.Serializable] class PoseBone { public string name; public Vector3 pos; public Quaternion rot; }
    [System.Serializable] class PassengerPose { public Vector3 modelPos; public Quaternion modelRot; public List<PoseBone> bones = new List<PoseBone>(); }

    static string PassengerPosePath => System.IO.Path.Combine(Application.dataPath, "BRAKEMAN/Settings/PassengerPose.json");

    static PassengerPose LoadPassengerPose()
    {
        if (!System.IO.File.Exists(PassengerPosePath)) return null;
        var p = JsonUtility.FromJson<PassengerPose>(System.IO.File.ReadAllText(PassengerPosePath));
        return p != null && p.bones != null && p.bones.Count > 0 ? p : null;
    }

    static bool IsIkTarget(string n) => n.StartsWith("Foot.") || n.StartsWith("PoleTarget.");

    static Transform PassengerModel(Transform passenger)
    {
        var ms = passenger.Find("ModelSeat");
        return ms != null && ms.childCount > 0 ? ms.GetChild(0) : null;
    }

    /// <summary>Yolcunun standart oturma çerçevesi: bankta (x=±1, zemin), yüzü koridora. Elle kaydırılmış olsa da aynı.</summary>
    static Matrix4x4 SeatFrame(Transform passenger)
    {
        var wt = passenger.parent;
        float side = Mathf.Sign(passenger.localPosition.x);
        if (side == 0f) side = 1f;
        Vector3 lp = new Vector3(side * 1.0f, FloorY, passenger.localPosition.z);
        Quaternion lr = Quaternion.Euler(0f, side > 0f ? -90f : 90f, 0f);
        return wt != null ? Matrix4x4.TRS(wt.TransformPoint(lp), wt.rotation * lr, Vector3.one) : Matrix4x4.TRS(lp, lr, Vector3.one);
    }

    static void ApplyPassengerPose(Transform passenger, Transform inst, PassengerPose p)
    {
        var f = SeatFrame(passenger);   // yolcunun kendi kaydırması değil, bankın standart yeri esas
        inst.SetPositionAndRotation(f.MultiplyPoint3x4(p.modelPos), f.rotation * p.modelRot);
        var arm = FindBone(inst, "CharacterArmature");
        if (arm == null) return;
        var map = new Dictionary<string, Transform>();
        foreach (var t in arm.GetComponentsInChildren<Transform>(true))
            if (!t.name.StartsWith("G__") && !map.ContainsKey(t.name)) map[t.name] = t;
        foreach (var b in p.bones)
        {
            if (!map.TryGetValue(b.name, out var t)) continue;
            t.localRotation = b.rot;
            if (IsIkTarget(b.name)) t.localPosition = b.pos;   // ayak/diz hedefleri yer olarak da kopyalanır
        }
    }

    [MenuItem("BRAKEMAN/Yolcu Pozunu Herkese Uygula", priority = 20)]
    static void CopyPassengerPoseToAll()
    {
        // örnek: seçili yolcu (ya da içindeki bir kemik), yoksa sahnede "Passenger benim"
        Transform refP = null;
        for (var t = Selection.activeTransform; t != null; t = t.parent)
            if (t.name.StartsWith("Passenger")) { refP = t; break; }
        if (refP == null)
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                if (t.name == "Passenger benim") { refP = t; break; }
        var inst = refP != null ? PassengerModel(refP) : null;
        var arm = inst != null ? FindBone(inst, "CharacterArmature") : null;
        if (arm == null)
        {
            EditorUtility.DisplayDialog("BRAKEMAN", "Örnek yolcu bulunamadı. Hierarchy'de ayarladığın yolcuyu seç (ya da adı \"Passenger benim\" olsun) ve tekrar dene.", "Tamam");
            return;
        }

        var pose = new PassengerPose
        {
            // oturma yeri dahil: örnek yolcuyu (Passenger'ı) kaydırdıysan o kayma da kopyalanır
            modelPos = SeatFrame(refP).inverse.MultiplyPoint3x4(inst.position),
            modelRot = Quaternion.Inverse(SeatFrame(refP).rotation) * inst.rotation,
        };
        foreach (var t in arm.GetComponentsInChildren<Transform>(true))
            if (!t.name.StartsWith("G__")) pose.bones.Add(new PoseBone { name = t.name, pos = t.localPosition, rot = t.localRotation });
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PassengerPosePath));
        System.IO.File.WriteAllText(PassengerPosePath, JsonUtility.ToJson(pose, true));

        // Tren prefabındaki bütün yolculara uygula
        int n = 0;
        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            foreach (var w in root.GetComponentsInChildren<Wagon>(true))
                foreach (Transform c in w.transform)
                {
                    if (!c.name.StartsWith("Passenger")) continue;
                    var mi = PassengerModel(c);
                    if (mi == null) continue;
                    ApplyPassengerPose(c, mi, pose);
                    n++;
                }
            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        // sahnedeki trende de (prefab üstüne elle değişiklik varsa diye) doğrudan uygula
        foreach (var w in Object.FindObjectsByType<Wagon>(FindObjectsInactive.Include))
            foreach (Transform c in w.transform)
            {
                if (!c.name.StartsWith("Passenger") || c == refP) continue;
                var mi = PassengerModel(c);
                if (mi == null) continue;
                Undo.RegisterFullObjectHierarchyUndo(mi.gameObject, "Yolcu pozu");
                ApplyPassengerPose(c, mi, pose);
            }
        AssetDatabase.Refresh();
        Debug.Log($"BRAKEMAN: yolcu pozu kaydedildi ve {n} yolcuya uygulandı ({refP.name} örnek alındı). Sahneyi Kur da artık bu pozu kullanır.");
    }

    static void PlacePassengerProp(Wagon w, Transform seat, float side, System.Random rng)
    {
        if (rng.NextDouble() > 0.65) return;
        string[] under = { "Prop_Suitcase", "Prop_Bundle" };
        string[] beside = { "Prop_Teddy", "Prop_Lantern", "Prop_Basket", "Prop_Birdcage", "Prop_Bundle" };
        bool onFloor = rng.NextDouble() < 0.4;
        string name = onFloor ? under[rng.Next(under.Length)] : beside[rng.Next(beside.Length)];
        string path = $"{PassengerPropDir}/{name}.fbx";
        if (Load(path) == null) return;
        SetupImportMats(path, PassengerMatDefs, "Passenger");
        TameGlow($"{MatDir}/Props/Passenger_PGlow.mat", new Color(1f, 0.62f, 0.3f), 1.3f);

        // yolcunun oturduğu bankın merkezi
        float pz = seat.localPosition.z, bz = pz;
        float best = float.MaxValue;
        foreach (Transform c in w.transform)
            if (c.name == "Bench" && Mathf.Sign(c.localPosition.x) == side && Mathf.Abs(c.localPosition.z - pz) < best)
            { best = Mathf.Abs(c.localPosition.z - pz); bz = c.localPosition.z; }

        Vector3 lp;
        if (onFloor)
            lp = new Vector3(side * 1.02f, FloorY + 0.005f, bz + (float)(rng.NextDouble() - 0.5) * 0.4f);
        else
        {
            float dz = pz >= bz ? -0.42f : 0.42f;                // yolcunun boş tarafı
            lp = new Vector3(side * 1.0f, FloorY + 0.5f, Mathf.Clamp(pz + dz, bz - 0.5f, bz + 0.5f));
        }
        float yaw = (side > 0f ? 0f : 180f) + (float)(rng.NextDouble() - 0.5) * (onFloor ? 20f : 40f);
        var g = AddModel(Load(path), seat, "PropModel", Vector3.zero, Quaternion.identity, Vector3.one);
        g.transform.position = w.transform.TransformPoint(lp);
        g.transform.rotation = w.transform.rotation * Quaternion.Euler(0f, yaw, 0f);
        if (name == "Prop_Lantern")
        {
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(g.transform, false);
            l.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            l.type = LightType.Point; l.range = 1.6f; l.intensity = 0.8f; l.color = new Color(1f, 0.7f, 0.38f);
            l.shadows = LightShadows.None;
        }
    }

    static void UpgradePassengers()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(UacpAnimSource) == null) return;
        var idle = FirstClip(UacpAnimSource, "Idle");
        string[] pool = { "Casual_Male", "Casual_Female", "Casual2_Male", "Casual2_Female", "Casual3_Male",
                          "Casual3_Female", "OldClassy_Male", "OldClassy_Female", "Suit_Male", "Suit_Female", "Casual_Bald" };
        string[] doctors = { "Doctor_Male_Young", "Doctor_Female_Young", "Doctor_Male_Old" };
        const float seatTop = FloorY + 0.5f;

        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            foreach (var w in root.GetComponentsInChildren<Wagon>(true))
            {
                var seats = new List<Transform>();
                foreach (Transform c in w.transform) if (c.name == "Passenger") seats.Add(c);
                int k = 0;
                foreach (var seat in seats)
                {
                    k++;
                    var old = seat.Find("ModelSit"); // ilk sürüm ters bakıyordu: yeniden kur
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                    var done = seat.Find("ModelSeat");
                    var oldIdle = done != null ? done.GetComponent<PassengerIdle>() : null;
                    if (done != null && (oldIdle == null || oldIdle.buildVersion < PassengerIdle.CurrentBuild))
                    {
                        // eski sürüm (hareketsiz, bacaklar bankın içinde): yeniden kur
                        Object.DestroyImmediate(done.gameObject);
                        done = null;
                    }
                    if (done != null)
                    {
                        // yapılmış: yeri/pozu elle ayarın korunur, sadece renkler yeniden
                        if (done.childCount > 0)
                        {
                            var inst = done.GetChild(0).gameObject;
                            var srcAsset = PrefabUtility.GetCorrespondingObjectFromSource(inst);
                            if (srcAsset != null) ApplyUacpColors(inst, srcAsset.name);
                        }
                        continue;
                    }
                    var rng = new System.Random(w.index * 97 + k * 13 + 5);
                    string pick = w.type == WagonType.Doktor && rng.Next(3) > 0
                        ? doctors[rng.Next(doctors.Length)] : pool[rng.Next(pool.Length)];
                    string fbx = $"{UacpDir}/{pick}.fbx";
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(fbx) == null) continue;

                    for (int i = seat.childCount - 1; i >= 0; i--) Object.DestroyImmediate(seat.GetChild(i).gameObject);
                    float side = Mathf.Sign(seat.localPosition.x);
                    seat.localPosition = new Vector3(side * 1.0f, FloorY, seat.localPosition.z);
                    seat.localRotation = Quaternion.Euler(0f, side > 0f ? -90f : 90f, 0f); // yüzü koridora

                    var m = PlaceCharacter(fbx, seat, 1.72f + (float)rng.NextDouble() * 0.12f, true, false, 0.04f, null, null, 0f, "ModelSeat");
                    if (m == null) continue;
                    var go = m.transform.GetChild(0).gameObject;
                    ApplyUacpColors(go, pick);
                    AttachPassengerGear(go.transform, pick, rng);
                    var an = go.GetComponent<Animator>();
                    if (an != null) { an.runtimeAnimatorController = null; an.enabled = false; }

                    // 1) ayakta duruş (T-poz değil)
                    if (idle != null) idle.SampleAnimation(go, 0f);

                    // 1b) yüzünü koridora çevir: modelin gerçek önü = ayak ucunun baktığı yön
                    Vector3 aisle = w.transform.TransformDirection(new Vector3(-side, 0f, 0f)).normalized;
                    var fL = FindBone(go.transform, "Foot.L"); var tL = FindBone(go.transform, "Foot.L_end");
                    var fR = FindBone(go.transform, "Foot.R"); var tR = FindBone(go.transform, "Foot.R_end");
                    if (fL != null && tL != null && fR != null && tR != null)
                    {
                        Vector3 toe = (tL.position - fL.position) + (tR.position - fR.position);
                        toe.y = 0f;
                        if (toe.sqrMagnitude > 1e-6f)
                        {
                            float ang = Vector3.SignedAngle(toe.normalized, aisle, Vector3.up);
                            go.transform.RotateAround(seat.position, Vector3.up, ang);
                        }
                    }

                    // Elle ayarlanmış örnek poz varsa (BRAKEMAN > Yolcu Pozunu Herkese Uygula) onu kullan
                    var savedPose = LoadPassengerPose();
                    if (savedPose != null)
                    {
                        ApplyPassengerPose(seat, go.transform, savedPose);
                        goto posed;
                    }

                    // 1c) bu iskelette ayaklar IK kemiği (Foot.L/R bacağın çocuğu değil, kökte duruyor):
                    //     bacak kırılınca ayak yerinde kalıp baldırı çubuk gibi uzatıyordu. Ayak bileğinin
                    //     baldıra göre yeri kaydedilir, her kırılıştan sonra ayak oraya taşınır (taban düz kalır).
                    var feet = new List<(Transform foot, Transform lo, Vector3 off, Quaternion rot)>();
                    foreach (var sfx in new[] { "L", "R" })
                    {
                        var lo0 = FindBone(go.transform, "LowerLeg." + sfx);
                        var ft0 = FindBone(go.transform, "Foot." + sfx);
                        if (lo0 != null && ft0 != null && !ft0.IsChildOf(lo0))
                            feet.Add((ft0, lo0, lo0.InverseTransformPoint(ft0.position), ft0.rotation));
                    }
                    System.Action snapFeet = () =>
                    {
                        foreach (var f in feet) f.foot.SetPositionAndRotation(f.lo.TransformPoint(f.off), f.rot);
                    };

                    // 2) bacakları kır (eksenler modelin kendi önüne göre)
                    Vector3 fwd = aisle;
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                    float spread = 6f + (float)rng.NextDouble() * 6f;
                    foreach (var sfx in new[] { "L", "R" })
                    {
                        var up = FindBone(go.transform, "UpperLeg." + sfx);
                        var lo = FindBone(go.transform, "LowerLeg." + sfx);
                        Bend(up, right, -76f);                       // uyluk öne (hafif aşağı eğik: diz ezilmesin)
                        Bend(up, Vector3.up, sfx == "L" ? -spread : spread); // dizler hafif açık
                        Bend(lo, right, 58f);                        // baldır aşağı, biraz önde (diz ~60°: mesh incelmez)
                    }
                    snapFeet();
                    // kollar kucağa doğru
                    foreach (var sfx in new[] { "L", "R" })
                    {
                        Bend(FindBone(go.transform, "UpperArm." + sfx), right, -18f);
                        Bend(FindBone(go.transform, "LowerArm." + sfx), right, -45f);
                    }

                    // 3) kalçayı bankın üstüne oturt
                    var ul = FindBone(go.transform, "UpperLeg.L");
                    var ur = FindBone(go.transform, "UpperLeg.R");
                    if (ul != null && ur != null)
                    {
                        Vector3 hip = (ul.position + ur.position) * 0.5f;
                        // uyluk kalınlığı kadar yukarı, bankın ortasından biraz koridora doğru
                        Vector3 target = w.transform.TransformPoint(new Vector3(side * 1.12f, seatTop + 0.09f, seat.localPosition.z));
                        go.transform.position += target - hip;
                        snapFeet();

                        // bacaklar oturağın içine girmesin:
                        // a) dizler oturağın ön kenarını geçmiyorsa yolcu öne (kenara doğru) kayar (kalça oturakta kalır)
                        const float edge = 0.74f;   // oturak ön kenarı (vagon ekseninden uzaklık)
                        float Wall(Vector3 p) => side * w.transform.InverseTransformPoint(p).x; // büyük = duvara yakın
                        Vector3 aisleW = w.transform.TransformDirection(new Vector3(-side, 0f, 0f)).normalized;
                        var kL = FindBone(go.transform, "LowerLeg.L"); var kR = FindBone(go.transform, "LowerLeg.R");
                        if (kL != null && kR != null)
                        {
                            float kneeWall = Mathf.Max(Wall(kL.position), Wall(kR.position));
                            float need = kneeWall - (edge - 0.04f);
                            if (need > 0f) go.transform.position += aisleW * Mathf.Min(need, 0.24f);
                            snapFeet();
                        }
                        // ayak yerin içine girerse baldırları biraz öne aç
                        foreach (var sfx in new[] { "L", "R" })
                        {
                            var lo = FindBone(go.transform, "LowerLeg." + sfx);
                            var foot = FindBone(go.transform, "Foot." + sfx);
                            if (lo == null || foot == null) continue;
                            float floorW = w.transform.TransformPoint(new Vector3(0f, FloorY + 0.03f, 0f)).y;
                            for (int it = 0; it < 6 && foot.position.y < floorW; it++) { Bend(lo, right, -8f); snapFeet(); }
                        }
                    }

                    // oturma idle'ı (nefes, bakınma, uyuklama...)
                    // c) son kontrol gerçek mesh üzerinden: bacak/ayak köşeleri oturağın içinde kalmasın
                    FixLegsByMesh(w, go, side, right, seatTop, snapFeet);
                    snapFeet();

                posed:;
                    var idleC = m.AddComponent<PassengerIdle>();
                    idleC.buildVersion = PassengerIdle.CurrentBuild;
                    idleC.seed = w.index * 131 + k * 17;
                    double md = rng.NextDouble();
                    idleC.mood = md < 0.5 ? PassengerIdle.Mood.Bakinan : md < 0.78 ? PassengerIdle.Mood.Uyuklayan : PassengerIdle.Mood.Huzursuz;

                    // yanında bir eşya (bavul bankın altında, diğerleri yanındaki boş yerde)
                    PlacePassengerProp(w, seat, side, rng);
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }


    // =====================================================================
    // YAĞMA YERLEŞİMİ (Prefabs/Settlement): istasyonun yanında küçük terk edilmiş yerleşim.
    // Bölgeler: Kömür Deposu, Hurdalık, Cephanelik, Atölye Harabesi. Her bölgenin sandıkları
    // kendi türünü verir. Bir kere kurulur; yerini / boyunu elle değiştirebilirsin, harita uyar.
    // =====================================================================
    static GameObject BuildSettlementPrefab()
    {
        var root = new GameObject("Settlement");
        var t = root.transform;
        new GameObject("V2_Buildings").transform.SetParent(t, false); // sürüm işareti

        // Platformun arkasında geniş avlu (platformla aynı yükseklik) + çit
        Box("Yard", t, new Vector3(14.6f, 0.5f, 0f), new Vector3(13.6f, 1f, 100f), M["Platform"]);
        for (int k = 0; k < 10; k++)
            Box("Fence", t, new Vector3(21.3f, 1.5f, -45f + k * 10f), new Vector3(0.12f, 1f, 9.4f), M["Wood"]);

        // ---------------- POLİS KARAKOLU ----------------
        var pol = Building(t, "Polis Karakolu", LootKind.Mermi, new Vector3(14.5f, 1f, -42f), 11f, 12f, M["PoliceWall"], M["Roof"], M["PoliceBlue"], 1.6f);
        Box("SirenR", pol, new Vector3(-4.6f, 3.45f, -1f), new Vector3(0.3f, 0.25f, 0.5f), M["SirenRed"], false);
        Box("SirenB", pol, new Vector3(-4.6f, 3.45f, 1f), new Vector3(0.3f, 0.25f, 0.5f), M["SirenBlue"], false);
        Desk(pol, new Vector3(-1.8f, 0f, -3.4f), 90f);
        Desk(pol, new Vector3(-1.8f, 0f, 3.4f), 90f);
        for (int k = 0; k < 5; k++) // dolap sırası
            Box("Locker", pol, new Vector3(5.05f, 1f, -5.2f + k * 0.62f), new Vector3(0.5f, 2f, 0.58f), M["PoliceBlue"]);
        // nezarethane (parmaklıklı)
        for (int k = 0; k < 9; k++)
            Cyl("Bar", pol, new Vector3(2.0f + k * 0.38f, 1.25f, 2.2f), Vector3.zero, 0.06f, 2.5f, M["Ladder"], false);
        Box("BarsCol", pol, new Vector3(3.6f, 1.25f, 2.2f), new Vector3(3.3f, 2.5f, 0.1f), M["Ladder"]).GetComponent<Renderer>().enabled = false;
        Box("CellBench", pol, new Vector3(4.6f, 0.25f, 4.2f), new Vector3(0.6f, 0.5f, 2.6f), M["Wood"]);
        LootCrateAt(pol, LootKind.Mermi, new Vector3(4.2f, 0f, -1.6f));
        LootCrateAt(pol, LootKind.Mermi, new Vector3(0.6f, 0f, -4.8f));
        LootCrateAt(pol, LootKind.Nadir, new Vector3(0.4f, 0f, 0.6f));

        // ---------------- EV 1 ----------------
        var ev1 = Building(t, "Ahşap Ev", LootKind.Karisik, new Vector3(13.5f, 1f, -28f), 9f, 9f, M["HouseWall"], M["Roof"], M["Wood"], 1.4f, true);
        HouseInterior(ev1, 9f, 9f, false);
        LootCrateAt(ev1, LootKind.Komur, new Vector3(1.6f, 0f, -3.3f));
        LootCrateAt(ev1, LootKind.Karisik, new Vector3(-1.6f, 0f, 3.1f));

        // ---------------- İTFAİYE ----------------
        var fire = Building(t, "İtfaiye", LootKind.Hurda, new Vector3(14.5f, 1f, -14f), 11f, 14f, M["Brick"], M["Roof"], M["FireRed"], 4.6f);
        FireTruck(fire, new Vector3(0.2f, 0f, -0.2f));
        foreach (float rz in new[] { -4.5f, 4.8f }) // hortum makaraları
        {
            Cyl("HoseReel", fire, new Vector3(5.15f, 1.6f, rz), new Vector3(0f, 0f, 90f), 0.9f, 0.3f, M["FireRed"], false);
            Cyl("Hose", fire, new Vector3(5.15f, 1.6f, rz), new Vector3(0f, 0f, 90f), 0.6f, 0.34f, M["Lever"], false);
        }
        Box("ToolWall", fire, new Vector3(5.3f, 1.6f, 0f), new Vector3(0.06f, 1.4f, 3.5f), M["Wood"], false);
        LootCrateAt(fire, LootKind.Hurda, new Vector3(3.9f, 0f, -5.6f));
        LootCrateAt(fire, LootKind.Hurda, new Vector3(3.9f, 0f, 5.8f));
        LootCrateAt(fire, LootKind.Nadir, new Vector3(-3.6f, 0f, 5.9f));

        // ---------------- OKUL ----------------
        var school = Building(t, "Okul", LootKind.Karisik, new Vector3(14.5f, 1f, 3f), 11f, 16f, M["SchoolWall"], M["Roof"], M["SchoolYellow"], 1.8f);
        Box("Blackboard", school, new Vector3(5.28f, 1.7f, 0f), new Vector3(0.06f, 1.2f, 4f), M["Switch"], false);
        Box("BoardFrame", school, new Vector3(5.31f, 1.7f, 0f), new Vector3(0.04f, 1.35f, 4.15f), M["Wood"], false);
        Desk(school, new Vector3(3.8f, 0f, 0f), -90f);
        for (int r = 0; r < 3; r++)
            foreach (float cz in new[] { -5f, -2.8f, 2.8f, 5f })
                SchoolDesk(school, new Vector3(-2.6f + r * 1.9f, 0f, cz));
        Cyl("FlagPole", school, new Vector3(-6.4f, 3f, -7.2f), Vector3.zero, 0.1f, 6f, M["Ladder"], true);
        Box("Flag", school, new Vector3(-6.4f, 5.4f, -6.6f), new Vector3(0.03f, 0.7f, 1.1f), M["FireRed"], false);
        Cyl("Clock", school, new Vector3(-5.62f, 2.5f, 0f), new Vector3(0f, 0f, 90f), 0.7f, 0.06f, M["SchoolYellow"], false);
        LootCrateAt(school, LootKind.Hurda, new Vector3(-3.6f, 0f, -6.8f));
        LootCrateAt(school, LootKind.Komur, new Vector3(4.2f, 0f, -6.6f));
        LootCrateAt(school, LootKind.Karisik, new Vector3(4.2f, 0f, 6.6f));

        // ---------------- EV 2 ----------------
        var ev2 = Building(t, "Yeşil Ev", LootKind.Karisik, new Vector3(13.5f, 1f, 18.5f), 9f, 9f, M["HouseWall2"], M["Roof"], M["Wood"], 1.4f, true);
        HouseInterior(ev2, 9f, 9f, true);
        LootCrateAt(ev2, LootKind.Karisik, new Vector3(1.6f, 0f, 3.3f));
        LootCrateAt(ev2, LootKind.Mermi, new Vector3(-1.6f, 0f, -3.1f));

        // ---------------- BAKKAL ----------------
        var shop = Building(t, "Bakkal", LootKind.Karisik, new Vector3(13.5f, 1f, 31f), 9f, 10f, M["Brick"], M["Roof"], M["Stripe_Tamirci"], 1.6f);
        foreach (float sz in new[] { -2.6f, 0.6f })
            Shelf(shop, new Vector3(1.5f, 0f, sz), 4.2f);
        Box("Counter", shop, new Vector3(-2.4f, 0.5f, 3.3f), new Vector3(1.6f, 1f, 0.6f), M["Wood"]);
        LootCrateAt(shop, LootKind.Karisik, new Vector3(3.3f, 0f, 3.7f));
        LootCrateAt(shop, LootKind.Hurda, new Vector3(-2.2f, 0f, -3.6f));

        // ---------------- KÖMÜR AMBARI (açık sundurma) ----------------
        var coal = Zone(t, "Kömür Ambarı", LootKind.Komur, new Vector3(13.5f, 1f, 43f), new Vector2(8f, 8f));
        Shelter(coal, 8f, M["Building"]);
        LootCrateAt(coal, LootKind.Komur, new Vector3(-1.2f, 0f, -2f));
        LootCrateAt(coal, LootKind.Komur, new Vector3(0.9f, 0f, 1.8f));

        return SavePrefab(root, SettlementPath);
    }

    /// <summary>
    /// İçine girilebilen bina: önü (raya bakan taraf, -x) kapılı; arka ve yan duvarlar, çatı, iç ışık.
    /// Kök = LootZone (zemin hizasında), içerik bina yereline göre (x: -derinlik/2 ön .. +derinlik/2 arka).
    /// </summary>
    static Transform Building(Transform parent, string name, LootKind kind, Vector3 center, float depth, float len,
                              Material wall, Material roof, Material accent, float doorW, bool pitched = false)
    {
        var z = Zone(parent, name, kind, center, new Vector2(depth, len));
        z.GetComponent<LootZone>().enclosed = true; // botlar kapıdan girip çıkar
        const float h = 3.2f, th = 0.2f;
        float hx = depth * 0.5f, hz = len * 0.5f;
        Box("Floor", z, new Vector3(0f, 0.03f, 0f), new Vector3(depth, 0.06f, len), M["Floor"], false);
        Box("WallBack", z, new Vector3(hx - th * 0.5f, h * 0.5f, 0f), new Vector3(th, h, len), wall);
        Box("WallL", z, new Vector3(0f, h * 0.5f, -hz + th * 0.5f), new Vector3(depth, h, th), wall);
        Box("WallR", z, new Vector3(0f, h * 0.5f, hz - th * 0.5f), new Vector3(depth, h, th), wall);
        float seg = (len - doorW) * 0.5f;
        Box("WallF1", z, new Vector3(-hx + th * 0.5f, h * 0.5f, -hz + seg * 0.5f), new Vector3(th, h, seg), wall);
        Box("WallF2", z, new Vector3(-hx + th * 0.5f, h * 0.5f, hz - seg * 0.5f), new Vector3(th, h, seg), wall);
        Box("Lintel", z, new Vector3(-hx + th * 0.5f, h - 0.4f, 0f), new Vector3(th, 0.8f, doorW), wall);
        // pencereler (ön ve arka)
        foreach (float s in new[] { -1f, 1f })
        {
            float wz = s * (doorW * 0.5f + seg * 0.5f);
            float ww = Mathf.Min(1.6f, seg * 0.55f);
            Box("Window", z, new Vector3(-hx - 0.01f, 1.8f, wz), new Vector3(0.05f, 0.9f, ww), M["WindowDark"], false);
            Box("WindowSill", z, new Vector3(-hx - 0.06f, 1.3f, wz), new Vector3(0.12f, 0.08f, ww + 0.2f), accent, false);
            Box("WindowIn", z, new Vector3(-hx + th + 0.01f, 1.8f, wz), new Vector3(0.05f, 0.9f, ww), M["WindowDark"], false);
        }
        // kapı kanadı (açık durur)
        Box("DoorLeaf", z, new Vector3(-hx + 0.25f + Mathf.Min(doorW, 1.6f) * 0.5f, 1.2f, -doorW * 0.5f - 0.03f),
            new Vector3(Mathf.Min(doorW, 1.6f), 2.4f, 0.06f), M["WagonDark"], false);
        // çatı
        if (pitched)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var slab = Box("Roof", z, new Vector3(s * hx * 0.5f, h + 0.75f, 0f), new Vector3(hx * 1.12f, 0.15f, len + 0.5f), roof, false);
                slab.transform.localRotation = Quaternion.Euler(0f, 0f, -s * 18f);
            }
            Box("Ceiling", z, new Vector3(0f, h + 0.05f, 0f), new Vector3(depth, 0.1f, len), M["Wood"], false);
            Box("Chimney", z, new Vector3(1.8f, h + 1.2f, -hz + 1.2f), new Vector3(0.6f, 1.6f, 0.6f), M["Brick"], false);
        }
        else
        {
            Box("Roof", z, new Vector3(0f, h + 0.1f, 0f), new Vector3(depth + 0.4f, 0.2f, len + 0.4f), roof, false);
            Box("Parapet", z, new Vector3(-hx - 0.1f, h + 0.35f, 0f), new Vector3(0.2f, 0.5f, len + 0.4f), wall, false);
        }
        // renkli bant (binanın kimliği: polis mavi, itfaiye kırmızı, okul sarı)
        Box("Band", z, new Vector3(-hx - 0.03f, h - 0.15f, 0f), new Vector3(0.05f, 0.3f, len), accent, false);
        Box("Step", z, new Vector3(-hx - 0.4f, 0.04f, 0f), new Vector3(0.8f, 0.08f, doorW + 0.4f), M["Platform"], false);
        PointLight(z, new Vector3(0f, h - 0.5f, 0f), new Color(1f, 0.78f, 0.5f), Mathf.Max(depth, len) * 0.8f, 1.3f);
        return z;
    }

    static void Desk(Transform p, Vector3 pos, float yaw)
    {
        var d = new GameObject("Desk").transform;
        d.SetParent(p, false);
        d.localPosition = pos;
        d.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Box("Top", d, new Vector3(0f, 0.75f, 0f), new Vector3(1.6f, 0.06f, 0.8f), M["Wood"]);
        Box("Side", d, new Vector3(-0.7f, 0.37f, 0f), new Vector3(0.06f, 0.74f, 0.75f), M["Wood"], false);
        Box("Side", d, new Vector3(0.7f, 0.37f, 0f), new Vector3(0.06f, 0.74f, 0.75f), M["Wood"], false);
        Box("Papers", d, new Vector3(0.3f, 0.8f, 0.1f), new Vector3(0.35f, 0.03f, 0.25f), M["SchoolWall"], false);
        Chair(d, new Vector3(0f, 0f, -0.75f), 0f);
    }

    static void Chair(Transform p, Vector3 pos, float yaw)
    {
        var c = new GameObject("Chair").transform;
        c.SetParent(p, false);
        c.localPosition = pos;
        c.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Box("Seat", c, new Vector3(0f, 0.45f, 0f), new Vector3(0.45f, 0.05f, 0.45f), M["Wood"], false);
        Box("Back", c, new Vector3(0f, 0.7f, -0.2f), new Vector3(0.45f, 0.5f, 0.05f), M["Wood"], false);
        foreach (float lx in new[] { -0.19f, 0.19f })
            foreach (float lz in new[] { -0.19f, 0.19f })
                Box("Leg", c, new Vector3(lx, 0.22f, lz), new Vector3(0.04f, 0.44f, 0.04f), M["Ladder"], false);
    }

    static void SchoolDesk(Transform p, Vector3 pos)
    {
        var d = new GameObject("SchoolDesk").transform;
        d.SetParent(p, false);
        d.localPosition = pos;
        Box("Top", d, new Vector3(0f, 0.7f, 0f), new Vector3(0.6f, 0.05f, 1.1f), M["Wood"], false);
        foreach (float lz in new[] { -0.5f, 0.5f })
            Box("Leg", d, new Vector3(0f, 0.35f, lz), new Vector3(0.05f, 0.7f, 0.05f), M["Ladder"], false);
        Box("Book", d, new Vector3(0.05f, 0.74f, 0.2f), new Vector3(0.22f, 0.04f, 0.3f), M["FireRed"], false);
        foreach (float cz in new[] { -0.28f, 0.28f })
            Chair(d, new Vector3(-0.55f, 0f, cz), 90f);
    }

    static void Shelf(Transform p, Vector3 pos, float len)
    {
        var s = new GameObject("Shelf").transform;
        s.SetParent(p, false);
        s.localPosition = pos;
        Box("Frame", s, new Vector3(0f, 0.9f, 0f), new Vector3(len, 1.8f, 0.5f), M["Ladder"]).GetComponent<Renderer>().enabled = false;
        foreach (float y in new[] { 0.1f, 0.7f, 1.3f, 1.8f })
            Box("Board", s, new Vector3(0f, y, 0f), new Vector3(len, 0.04f, 0.5f), M["Wood"], false);
        foreach (float x in new[] { -len * 0.5f, len * 0.5f })
            Box("Upright", s, new Vector3(x, 0.9f, 0f), new Vector3(0.05f, 1.8f, 0.5f), M["Ladder"], false);
        var rng = new System.Random((int)(pos.z * 100f));
        Material[] goods = { M["FireRed"], M["SchoolYellow"], M["PoliceBlue"], M["Wood"], M["Switch"] };
        foreach (float y in new[] { 0.12f, 0.72f, 1.32f })
            for (float x = -len * 0.5f + 0.25f; x < len * 0.5f - 0.2f; x += 0.3f + (float)rng.NextDouble() * 0.25f)
            {
                if (rng.NextDouble() < 0.3) continue;
                float hh = 0.15f + (float)rng.NextDouble() * 0.25f;
                Box("Goods", s, new Vector3(x, y + hh * 0.5f + 0.02f, ((float)rng.NextDouble() - 0.5f) * 0.2f),
                    new Vector3(0.18f, hh, 0.2f), goods[rng.Next(goods.Length)], false);
            }
    }

    /// <summary>Ev içi: yatak, masa + sandalyeler, dolap, soba (bacası çatıda).</summary>
    static void HouseInterior(Transform z, float depth, float len, bool mirror)
    {
        float m = mirror ? -1f : 1f;
        // yatak (arka köşe)
        Box("BedFrame", z, new Vector3(2.9f, 0.25f, m * 2.6f), new Vector3(2f, 0.5f, 1.2f), M["Wood"]);
        Box("Mattress", z, new Vector3(2.9f, 0.55f, m * 2.6f), new Vector3(1.9f, 0.15f, 1.1f), M["SchoolWall"], false);
        Box("Pillow", z, new Vector3(3.6f, 0.68f, m * 2.6f), new Vector3(0.4f, 0.12f, 0.8f), M["HouseWall2"], false);
        Box("Blanket", z, new Vector3(2.6f, 0.64f, m * 2.6f), new Vector3(1.2f, 0.05f, 1.12f), M["FireRed"], false);
        // masa + sandalyeler
        Box("TableTop", z, new Vector3(0.2f, 0.75f, -m * 0.6f), new Vector3(1.4f, 0.06f, 0.9f), M["Wood"]);
        foreach (float lx in new[] { -0.6f, 0.6f })
            foreach (float lz in new[] { -0.38f, 0.38f })
                Box("Leg", z, new Vector3(0.2f + lx, 0.37f, -m * 0.6f + lz), new Vector3(0.06f, 0.74f, 0.06f), M["Wood"], false);
        Chair(z, new Vector3(0.2f, 0f, -m * 1.3f), mirror ? 180f : 0f);
        Chair(z, new Vector3(-0.8f, 0f, -m * 0.6f), 90f);
        Box("Plate", z, new Vector3(0.2f, 0.79f, -m * 0.7f), new Vector3(0.25f, 0.02f, 0.25f), M["SchoolWall"], false);
        // dolap
        Box("Wardrobe", z, new Vector3(3.95f, 1.05f, -m * 0.3f), new Vector3(0.6f, 2.1f, 1.3f), M["Wood"]);
        // soba + baca
        Box("Stove", z, new Vector3(2.9f, 0.45f, -m * 3.6f), new Vector3(0.8f, 0.9f, 0.8f), M["Loco"]);
        Cyl("StovePipe", z, new Vector3(2.9f, 2.1f, -m * 3.6f), Vector3.zero, 0.18f, 2.4f, M["Loco"], false);
        // halı
        Box("Rug", z, new Vector3(-1.2f, 0.07f, m * 1.2f), new Vector3(2.2f, 0.02f, 1.6f), M["Stripe_Silahci"], false);
    }

    static void FireTruck(Transform p, Vector3 pos)
    {
        var tr = new GameObject("FireTruck").transform;
        tr.SetParent(p, false);
        tr.localPosition = pos;
        Box("Body", tr, new Vector3(0f, 1.15f, -0.8f), new Vector3(2.2f, 1.5f, 4.4f), M["FireRed"]);
        Box("Cab", tr, new Vector3(0f, 1.25f, 2.3f), new Vector3(2.2f, 1.7f, 1.8f), M["FireRed"]);
        Box("Windshield", tr, new Vector3(0f, 1.6f, 3.21f), new Vector3(1.9f, 0.7f, 0.04f), M["WindowDark"], false);
        Box("Ladder", tr, new Vector3(0f, 2.0f, -0.6f), new Vector3(0.6f, 0.12f, 4.6f), M["Ladder"], false);
        Box("Stripe", tr, new Vector3(0f, 0.95f, 0f), new Vector3(2.22f, 0.12f, 6.2f), M["Lever"], false);
        Box("LightBar", tr, new Vector3(0f, 2.15f, 2.6f), new Vector3(1.2f, 0.12f, 0.25f), M["SirenRed"], false);
        foreach (float wz in new[] { -2.2f, -0.6f, 2.4f })
            foreach (float s in new[] { -1f, 1f })
                Cyl("Wheel", tr, new Vector3(s * 1.0f, 0.42f, wz), new Vector3(0f, 0f, 90f), 0.84f, 0.3f, M["WagonDark"], false);
    }

    static Transform Zone(Transform parent, string name, LootKind kind, Vector3 pos, Vector2 size)
    {
        var go = new GameObject("Zone_" + name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var z = go.AddComponent<LootZone>();
        z.zoneName = name;
        z.kind = kind;
        z.size = size;
        return go.transform;
    }

    /// <summary>Arkası duvar, önü (raya bakan taraf) açık çatılı sundurma.</summary>
    static void Shelter(Transform zone, float len, Material wall)
    {
        Box("BackWall", zone, new Vector3(3.8f, 1.5f, 0f), new Vector3(0.25f, 3f, len), wall);
        Box("Roof", zone, new Vector3(0f, 3.1f, 0f), new Vector3(8.2f, 0.15f, len + 0.4f), M["Roof"]);
        foreach (float pz in new[] { -len * 0.5f + 0.2f, len * 0.5f - 0.2f })
            Box("Post", zone, new Vector3(-3.8f, 1.5f, pz), new Vector3(0.2f, 3f, 0.2f), M["Wood"]);
    }

    /// <summary>Türüne göre görünen ganimet sandığı (kök = çarpışma + LootCrate, görsel çocuklarda).</summary>
    static void LootCrateAt(Transform zone, LootKind kind, Vector3 pos)
    {
        var go = new GameObject("Crate_" + kind);
        go.transform.SetParent(zone, false);
        float h = kind == LootKind.Hurda ? 1.1f : 0.9f;
        go.transform.localPosition = pos + new Vector3(0f, h * 0.5f, 0f);
        var col = go.AddComponent<BoxCollider>();
        col.size = kind == LootKind.Hurda ? new Vector3(1.4f, h, 1.4f) : new Vector3(1f, h, 1f);
        var lc = go.AddComponent<LootCrate>();
        lc.kind = kind;
        lc.rare = kind == LootKind.Nadir;
        var ct = go.transform;
        Vector3 bottom = new Vector3(0f, -h * 0.5f, 0f);
        float yaw = Random.Range(0f, 360f);
        switch (kind)
        {
            case LootKind.Komur:
                if (PlaceModel("wooden_crate_02", ct, bottom, 0.95f, false, yaw) == null)
                    Box("Box", ct, Vector3.zero, new Vector3(0.95f, 0.9f, 0.95f), M["Wood"], false);
                for (int k = 0; k < 6; k++)
                    Box("Coal", ct, new Vector3(Random.Range(-0.3f, 0.3f), 0.47f, Random.Range(-0.3f, 0.3f)),
                        Vector3.one * Random.Range(0.14f, 0.24f), M["Loco"], false).transform.localRotation = Random.rotation;
                break;
            case LootKind.Hurda:
                if (PlaceModel("barrel_03", ct, bottom + new Vector3(0.35f, 0f, 0.3f), 0.95f, true, yaw) == null)
                    Box("Barrel", ct, new Vector3(0.35f, -0.1f, 0.3f), new Vector3(0.6f, 0.9f, 0.6f), M["Ladder"], false);
                for (int k = 0; k < 5; k++)
                {
                    var p = Box("Scrap", ct, new Vector3(Random.Range(-0.5f, 0.3f), -0.35f + k * 0.12f, Random.Range(-0.5f, 0.1f)),
                        new Vector3(Random.Range(0.3f, 0.8f), 0.08f, Random.Range(0.2f, 0.6f)), k % 2 == 0 ? M["WagonBody"] : M["Ladder"], false);
                    p.transform.localRotation = Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(0f, 360f), Random.Range(-25f, 25f));
                }
                break;
            case LootKind.Mermi:
                if (PlaceModel("old_military_crate", ct, bottom, 1.0f, false, yaw) == null)
                    Box("Box", ct, Vector3.zero, new Vector3(1f, 0.7f, 0.7f), M["Switch"], false);
                Box("Stripe", ct, new Vector3(0f, 0.46f, 0f), new Vector3(0.5f, 0.02f, 0.12f), M["Lever"], false);
                break;
            case LootKind.Karisik:
                if (PlaceModel("wooden_crate_02", ct, bottom, 0.9f, false, yaw) == null)
                    Box("Box", ct, Vector3.zero, new Vector3(0.9f, 0.85f, 0.9f), M["Wood"], false);
                break;
            default: // Nadir
                Box("Metal", ct, new Vector3(0f, -0.05f, 0f), new Vector3(1f, 0.8f, 0.8f), M["Ladder"], false);
                Box("Stripe", ct, new Vector3(0f, 0.15f, 0f), new Vector3(1.02f, 0.15f, 0.82f), M["Lever"], false);
                break;
        }
    }

    // =====================================================================
    // SİLAH: Blender'da modellenen tüfek (Art/Models/Weapons/Rifle.fbx)
    //  - Birinci şahıs: Nişancı'nın kamerasında (PlayerController.rifleModel)
    //  - Üçüncü şahıs: Nişancı karakterinin sağ elinde (Fist.R > Rifle_TP, elle ayarlanabilir)
    //  - Tüfek sade başlar; Att_Scope / Att_Mag / Att_Brake parçaları atölye geliştirmesiyle görünür
    // =====================================================================
    const string RiflePath = RootDir + "/Art/Models/Weapons/Rifle.fbx";

    static void SetupRifleImport()
    {
        var imp = AssetImporter.GetAtPath(RiflePath) as ModelImporter;
        if (imp == null) return;
        var defs = new (string name, Color c, float metal, float smooth)[]
        {
            ("Gunmetal", new Color(0.09f, 0.09f, 0.1f), 0.85f, 0.55f),
            ("Steel", new Color(0.42f, 0.41f, 0.4f), 0.9f, 0.6f),
            ("Brass", new Color(0.78f, 0.6f, 0.28f), 0.95f, 0.65f),
            ("Wood", new Color(0.36f, 0.19f, 0.09f), 0f, 0.45f),
            ("Tape", new Color(0.62f, 0.57f, 0.46f), 0f, 0.05f),
            ("Leather", new Color(0.28f, 0.15f, 0.08f), 0f, 0.3f),
            ("Lens", new Color(0.08f, 0.18f, 0.22f), 0.3f, 0.95f),
            ("Rust", new Color(0.45f, 0.22f, 0.1f), 0.4f, 0.2f),
            ("Bore", new Color(0.01f, 0.01f, 0.01f), 0f, 0f),
            ("Lead", new Color(0.35f, 0.35f, 0.37f), 0.6f, 0.4f),
        };
        EnsureFolder(MatDir + "/Weapons");
        bool changed = imp.materialImportMode != ModelImporterMaterialImportMode.ImportStandard;
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        foreach (var d in defs)
        {
            string mp = $"{MatDir}/Weapons/Weapon_{d.name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, mp);
            }
            m.SetColor("_BaseColor", d.c);
            m.SetFloat("_Metallic", d.metal);
            m.SetFloat("_Smoothness", d.smooth);
            EditorUtility.SetDirty(m);
            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), d.name);
            var map = imp.GetExternalObjectMap();
            if (!map.TryGetValue(id, out var cur) || cur != m) { imp.AddRemap(id, m); changed = true; }
        }
        AssetDatabase.SaveAssets();
        if (changed) imp.SaveAndReimport();
    }

    // =====================================================================
    // YAKIN DÖVÜŞ ALETLERİ (Blender: melee.py): kürek / İngiliz anahtarı / levye / süngü
    // Birinci şahıs modeller PlayerController'a verilir; üçüncü şahısta sağ ele (Melee_TP),
    // Nişancı'da tüfeğin namlusuna (Bayonet_TP). Bir kez eklenir; elle ayarın korunur.
    // =====================================================================
    const string MeleeDir = RootDir + "/Art/Models/Weapons";

    static void UpgradeMelee()
    {
        string[] files = { "Melee_Shovel", "Melee_Wrench", "Melee_Crowbar", "Melee_Bayonet" };
        if (Load($"{MeleeDir}/Melee_Shovel.fbx") == null) { Debug.LogWarning("BRAKEMAN: yakın dövüş modelleri yok (Blender'da melee.py çalıştır)."); return; }
        var defs = new (string name, Color c, float metal, float smooth)[]
        {
            ("MSteel", new Color(0.45f, 0.44f, 0.42f), 0.9f, 0.6f),
            ("MIron", new Color(0.1f, 0.1f, 0.11f), 0.75f, 0.45f),
            ("MSoot", new Color(0.05f, 0.045f, 0.04f), 0.2f, 0.1f),
            ("MRust", new Color(0.36f, 0.14f, 0.06f), 0.4f, 0.15f),
            ("MWood", new Color(0.32f, 0.17f, 0.07f), 0f, 0.35f),
            ("MWoodDark", new Color(0.16f, 0.08f, 0.04f), 0f, 0.3f),
            ("MTape", new Color(0.62f, 0.56f, 0.45f), 0f, 0.05f),
            ("MLeather", new Color(0.24f, 0.13f, 0.07f), 0f, 0.3f),
            ("MRedPaint", new Color(0.55f, 0.09f, 0.06f), 0.2f, 0.45f),
            ("MBrass", new Color(0.78f, 0.6f, 0.28f), 0.95f, 0.65f),
            ("MRag", new Color(0.42f, 0.09f, 0.07f), 0f, 0.05f),
            ("MGroove", new Color(0.03f, 0.03f, 0.03f), 0.5f, 0.4f),
        };
        var models = new Dictionary<string, GameObject>();
        foreach (var f in files)
        {
            string path = $"{MeleeDir}/{f}.fbx";
            if (Load(path) == null) continue;
            SetupImportMats(path, defs, "Melee");
            models[f] = Load(path);
        }
        GameObject M_(string n) => models.TryGetValue(n, out var g) ? g : null;

        // rol -> elindeki alet
        var roleTool = new Dictionary<PlayerRole, string>
        {
            { PlayerRole.Makinist, "Melee_Wrench" }, { PlayerRole.Atesci, "Melee_Shovel" }, { PlayerRole.Makasci, "Melee_Crowbar" },
        };

        foreach (var path in new[] { PlayerPath, BotPath })
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var pc = root.GetComponent<PlayerController>();
                if (pc != null)
                {
                    pc.shovelModel = M_("Melee_Shovel");
                    pc.wrenchModel = M_("Melee_Wrench");
                    pc.crowbarModel = M_("Melee_Crowbar");
                    pc.bayonetModel = M_("Melee_Bayonet");
                    string handPath = $"{MeleeDir}/FP_Hand.fbx";
                    if (Load(handPath) != null)
                    {
                        SetupImportMats(handPath, new (string name, Color c, float metal, float smooth)[]
                        {
                            ("HGlove", new Color(0.3f, 0.17f, 0.08f), 0f, 0.4f),
                            ("HGloveDark", new Color(0.15f, 0.08f, 0.04f), 0f, 0.35f),
                            ("HSleeve", new Color(0.12f, 0.13f, 0.14f), 0f, 0.1f),
                            ("HCuff", new Color(0.42f, 0.09f, 0.07f), 0f, 0.1f),
                        }, "Hand");
                        pc.handModel = Load(handPath);
                    }
                }
                Ensure<MeleeVisualTP>(root);

                var ca = root.GetComponent<CharacterAnimator>();
                if (ca != null && ca.roleModels != null)
                {
                    foreach (var kv in roleTool)
                    {
                        int ri = (int)kv.Key;
                        var holder = ri < ca.roleModels.Length ? ca.roleModels[ri] : null;
                        var asset = M_(kv.Value);
                        if (holder == null || asset == null) continue;
                        var fist = FindBone(holder.transform, "Fist.R");
                        if (fist == null || FindBone(fist, "Melee_TP") != null) continue;
                        var end = FindBone(fist, "Fist.R_end");
                        var lower = FindBone(holder.transform, "LowerArm.R");
                        Vector3 dir = end != null ? end.position - fist.position
                                    : lower != null ? fist.position - lower.position : root.transform.forward;
                        if (dir.sqrMagnitude < 1e-6f) dir = root.transform.forward;
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                        inst.name = "Melee_TP";
                        inst.transform.SetParent(fist, false);
                        inst.transform.position = fist.position;
                        inst.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                        inst.transform.localScale = Vector3.one * (1f / Mathf.Max(0.0001f, fist.lossyScale.x));
                        foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    }

                    // Nişancı: elde bıçak olarak süngü (2 ile çıkar)
                    var nisH = (int)PlayerRole.Nisanci < ca.roleModels.Length ? ca.roleModels[(int)PlayerRole.Nisanci] : null;
                    var nisFist = nisH != null ? FindBone(nisH.transform, "Fist.R") : null;
                    if (nisFist != null && M_("Melee_Bayonet") != null && FindBone(nisFist, "Knife_TP") == null)
                    {
                        var end = FindBone(nisFist, "Fist.R_end");
                        var lower = FindBone(nisH.transform, "LowerArm.R");
                        Vector3 dir = end != null ? end.position - nisFist.position
                                    : lower != null ? nisFist.position - lower.position : root.transform.forward;
                        if (dir.sqrMagnitude < 1e-6f) dir = root.transform.forward;
                        var kn = (GameObject)PrefabUtility.InstantiatePrefab(M_("Melee_Bayonet"));
                        kn.name = "Knife_TP";
                        kn.transform.SetParent(nisFist, false);
                        kn.transform.position = nisFist.position;
                        kn.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                        kn.transform.localScale = Vector3.one * (1f / Mathf.Max(0.0001f, nisFist.lossyScale.x));
                        foreach (var c in kn.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                        kn.SetActive(false);
                    }

                    // Nişancı: tüfeğin namlusundaki süngü (B ile takılınca görünür)
                    var nis = (int)PlayerRole.Nisanci < ca.roleModels.Length ? ca.roleModels[(int)PlayerRole.Nisanci] : null;
                    var rifleTp = nis != null ? FindBone(nis.transform, "Rifle_TP") : null;
                    var bay = M_("Melee_Bayonet");
                    if (rifleTp != null && bay != null && FindBone(rifleTp, "Bayonet_TP") == null)
                    {
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(bay);
                        inst.name = "Bayonet_TP";
                        inst.transform.SetParent(rifleTp, false);
                        inst.transform.localPosition = PlayerController.BayonetMount;
                        inst.transform.localRotation = Quaternion.identity;
                        inst.transform.localScale = Vector3.one;
                        foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                        inst.SetActive(false);
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    static void UpgradeWeapons()
    {
        if (Load(RiflePath) == null) { Debug.LogWarning("BRAKEMAN: Rifle.fbx yok (Blender'da rifle.py çalıştır)."); return; }
        SetupRifleImport();
        var rifle = Load(RiflePath);

        foreach (var path in new[] { PlayerPath, BotPath })
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var pc = root.GetComponent<PlayerController>();
                if (pc != null) pc.rifleModel = rifle;

                var ca = root.GetComponent<CharacterAnimator>();
                var nis = ca != null && ca.roleModels != null && ca.roleModels.Length > (int)PlayerRole.Nisanci
                    ? ca.roleModels[(int)PlayerRole.Nisanci] : null;
                if (nis != null)
                {
                    var fist = FindBone(nis.transform, "Fist.R");
                    if (fist != null && FindBone(fist, "Rifle_TP") == null)
                    {
                        var end = FindBone(fist, "Fist.R_end");
                        var lower = FindBone(nis.transform, "LowerArm.R");
                        Vector3 dir = end != null ? end.position - fist.position
                                    : lower != null ? fist.position - lower.position : root.transform.forward;
                        if (dir.sqrMagnitude < 1e-6f) dir = root.transform.forward;
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(rifle);
                        inst.name = "Rifle_TP";
                        inst.transform.SetParent(fist, false);
                        inst.transform.position = fist.position;
                        inst.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                        inst.transform.localScale = Vector3.one * (0.8f / Mathf.Max(0.0001f, fist.lossyScale.x));
                        foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    }
                    var tp = fist != null ? FindBone(fist, "Rifle_TP") : null;
                    if (tp != null) Ensure<RifleParts>(tp.gameObject); // parçalar geliştirmeyle takılır
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    // =====================================================================
    // KÖMÜR: Blender'da modellenen kova (taşınan) + yığın (kömürlük)
    // =====================================================================
    const string CoalDir = RootDir + "/Art/Models/Coal";

    static void SetupImportMats(string fbx, (string name, Color c, float metal, float smooth)[] defs, string prefix)
    {
        var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
        if (imp == null) return;
        EnsureFolder(MatDir + "/Props");
        bool changed = imp.materialImportMode != ModelImporterMaterialImportMode.ImportStandard;
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        foreach (var d in defs)
        {
            string mp = $"{MatDir}/Props/{prefix}_{d.name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, mp);
            }
            m.SetColor("_BaseColor", d.c);
            m.SetFloat("_Metallic", d.metal);
            m.SetFloat("_Smoothness", d.smooth);
            if (d.name.Contains("Glow") || d.name == "FireDeep")
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", d.c * (d.name == "FireDeep" ? 1.5f : 3.5f));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(m);
            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), d.name);
            if (!imp.GetExternalObjectMap().TryGetValue(id, out var cur) || cur != m) { imp.AddRemap(id, m); changed = true; }
        }
        AssetDatabase.SaveAssets();
        if (changed) imp.SaveAndReimport();
    }

    /// <summary>Kömür kutusu / ocak: nişan alması kolay olsun diye biraz büyük görünmez tetik alanı.</summary>
    static void AddReachTriggers()
    {
        var troot = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            var targets = new List<Component>();
            targets.AddRange(troot.GetComponentsInChildren<CoalBin>(true));
            targets.AddRange(troot.GetComponentsInChildren<Firebox>(true));
            foreach (var c in targets)
            {
                if (c.transform.Find("Reach") != null) continue;
                var go = new GameObject("Reach");
                go.transform.SetParent(c.transform, false);
                var bc = go.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(1.4f, 1.6f, 1.3f); // kutunun kendi ölçüsüne göre (yerel)
                bc.center = new Vector3(0f, 0.2f, 0f);
            }
            PrefabUtility.SaveAsPrefabAsset(troot, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(troot); }
    }

    static void UpgradeCoal()
    {
        AddReachTriggers();
        string bucketPath = CoalDir + "/CoalBucket.fbx", pilePath = CoalDir + "/CoalPile.fbx";
        if (Load(bucketPath) == null) { Debug.LogWarning("BRAKEMAN: CoalBucket.fbx yok (Blender'da coal.py çalıştır)."); return; }
        var defs = new (string name, Color c, float metal, float smooth)[]
        {
            ("Coal", new Color(0.03f, 0.03f, 0.033f), 0.25f, 0.72f),
            ("CoalDull", new Color(0.055f, 0.05f, 0.048f), 0f, 0.25f),
            ("BucketIron", new Color(0.17f, 0.15f, 0.14f), 0.65f, 0.45f),
            ("BucketRust", new Color(0.36f, 0.16f, 0.07f), 0.3f, 0.15f),
            ("Grip", new Color(0.32f, 0.17f, 0.08f), 0f, 0.4f),
        };
        SetupImportMats(bucketPath, defs, "Coal");
        SetupImportMats(pilePath, defs, "Coal");
        var bucket = Load(bucketPath);
        var pile = Load(pilePath);

        // Oyuncu: kova modeli (çalışma anında elde / kamerada oluşturulur)
        var proot = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var pc = proot.GetComponent<PlayerController>();
            if (pc != null) pc.coalModel = bucket;
            PrefabUtility.SaveAsPrefabAsset(proot, PlayerPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(proot); }

        // Bot: eski siyah kutu yerine kova, iki elin arasında
        var broot = PrefabUtility.LoadPrefabContents(BotPath);
        try
        {
            var load = broot.transform.Find("CoalLoad");
            if (load != null && load.Find("Bucket") == null)
            {
                load.localScale = Vector3.one;
                var mr = load.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
                var b = (GameObject)PrefabUtility.InstantiatePrefab(bucket);
                b.name = "Bucket";
                b.transform.SetParent(load, false);
                foreach (var c in b.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }
            if (load != null) Ensure<CarryAnchor>(load.gameObject);
            PrefabUtility.SaveAsPrefabAsset(broot, BotPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(broot); }

        // Kömürlük: Blender'da yapılan ahşap kömür sandığı (kürek saplı) kutunun yerine
        string bunkerPath = CoalDir + "/CoalBunker.fbx";
        if (Load(bunkerPath) != null)
        {
            SetupImportMats(bunkerPath, new (string name, Color c, float metal, float smooth)[]
            {
                defs[0], defs[1], defs[2], defs[3], defs[4],
                ("BinWood", new Color(0.3f, 0.18f, 0.1f), 0f, 0.2f),
                ("BinWoodDark", new Color(0.19f, 0.11f, 0.06f), 0f, 0.15f),
                ("Brass", new Color(0.78f, 0.6f, 0.28f), 0.95f, 0.65f),
            }, "Coal");
            var bunker = Load(bunkerPath);
            var troot = PrefabUtility.LoadPrefabContents(TrainPath);
            try
            {
                foreach (var cbin in troot.GetComponentsInChildren<CoalBin>(true))
                {
                    var t = cbin.transform;
                    var par = t.parent;
                    if (par.Find("Model_CoalBunker") != null) continue;
                    var b = (GameObject)PrefabUtility.InstantiatePrefab(bunker);
                    b.name = "Model_CoalBunker";
                    b.transform.SetParent(par, false);
                    b.transform.localPosition = t.localPosition - new Vector3(0f, t.localScale.y * 0.5f, 0f);
                    // model 0.9 x 0.8 x 1.6, önü +x (koridor); kutu koridorun solundaysa olduğu gibi, sağındaysa çevir
                    b.transform.localRotation = t.localPosition.x < 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                    b.transform.localScale = new Vector3(t.localScale.x / 0.9f, t.localScale.y / 0.8f, t.localScale.z / 1.6f);
                    foreach (var c in b.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    var r = t.GetComponent<Renderer>();
                    if (r != null) r.enabled = false;
                    var oldPile = par.Find("Model_CoalPile");
                    if (oldPile != null) oldPile.gameObject.SetActive(false);
                }
                PrefabUtility.SaveAsPrefabAsset(troot, TrainPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(troot); }
            pile = null; // yığın artık sandığın içinde
        }

        // Kömürlük: düz siyah plaka yerine kömür yığını
        if (pile != null)
        {
            var troot = PrefabUtility.LoadPrefabContents(TrainPath);
            try
            {
                foreach (var t in troot.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != "Coal" || t.parent == null || t.parent.Find("CoalBin") == null) continue;
                    if (t.parent.Find("Model_CoalPile") != null) continue;
                    var p = (GameObject)PrefabUtility.InstantiatePrefab(pile);
                    p.name = "Model_CoalPile";
                    p.transform.SetParent(t.parent, false);
                    p.transform.localPosition = t.localPosition - new Vector3(0f, t.localScale.y * 0.5f, 0f);
                    p.transform.localScale = new Vector3(t.localScale.x / 0.88f, 1.15f, t.localScale.z / 1.52f);
                    foreach (var c in p.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    var r = t.GetComponent<Renderer>();
                    if (r != null) r.enabled = false;
                }
                PrefabUtility.SaveAsPrefabAsset(troot, TrainPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(troot); }
        }
    }

    // =====================================================================
    // KABİN: Blender'da yapılan ocak, gaz kolu, makas kolu, buhar valfi ve kabin eşyaları
    // (eski kutuların görüntüsü gizlenir, çarpışma ve etkileşim aynen kalır)
    // =====================================================================
    const string CabDir = RootDir + "/Art/Models/Cab";

    static void HideRenderer(Transform t)
    {
        if (t == null) return;
        var r = t.GetComponent<Renderer>();
        if (r != null) r.enabled = false;
    }

    static GameObject AddModel(GameObject asset, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale)
    {
        var g = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = rot;
        g.transform.localScale = scale;
        foreach (var c in g.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        return g;
    }

    static void UpgradeCab()
    {
        string[] names = { "Firebox", "LeverBase", "SwitchBase", "LeverHandle", "ValveWheel", "ValvePipe", "CabProps" };
        if (Load($"{CabDir}/Firebox.fbx") == null) { Debug.LogWarning("BRAKEMAN: kabin modelleri yok (Blender'da cab.py çalıştır)."); return; }
        var defs = new (string name, Color c, float metal, float smooth)[]
        {
            ("CastIron", new Color(0.1f, 0.1f, 0.11f), 0.7f, 0.45f),
            ("Steel", new Color(0.42f, 0.41f, 0.4f), 0.9f, 0.6f),
            ("Brass", new Color(0.78f, 0.6f, 0.28f), 0.95f, 0.65f),
            ("RedPaint", new Color(0.55f, 0.1f, 0.06f), 0.2f, 0.5f),
            ("FireGlow", new Color(1f, 0.5f, 0.15f), 0f, 0.5f),
            ("FireDeep", new Color(0.8f, 0.2f, 0.04f), 0f, 0.4f),
            ("GaugeFace", new Color(0.88f, 0.85f, 0.76f), 0f, 0.55f),
            ("Glass", new Color(0.55f, 0.7f, 0.75f), 0f, 0.95f),
            ("Water", new Color(0.18f, 0.38f, 0.5f), 0f, 0.9f),
            ("Wood", new Color(0.33f, 0.17f, 0.08f), 0f, 0.45f),
            ("SwitchGreen", new Color(0.1f, 0.3f, 0.14f), 0.3f, 0.5f),
            ("WhitePaint", new Color(0.85f, 0.85f, 0.8f), 0f, 0.45f),
            ("LanternGlow", new Color(1f, 0.82f, 0.5f), 0f, 0.7f),
            ("Rust", new Color(0.36f, 0.16f, 0.07f), 0.3f, 0.15f),
            ("Leather", new Color(0.28f, 0.15f, 0.08f), 0f, 0.3f),
            ("BucketIron", new Color(0.17f, 0.15f, 0.14f), 0.65f, 0.45f),
        };
        var A = new Dictionary<string, GameObject>();
        foreach (var n in names)
        {
            string path = $"{CabDir}/{n}.fbx";
            if (Load(path) == null) continue;
            SetupImportMats(path, defs, "Cab");
            A[n] = Load(path);
        }

        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            // Ocak
            foreach (var fb in root.GetComponentsInChildren<Firebox>(true))
            {
                var t = fb.transform;
                if (!A.ContainsKey("Firebox") || t.parent.Find("Model_Firebox") != null) continue;
                AddModel(A["Firebox"], t.parent, "Model_Firebox", t.localPosition - new Vector3(0f, t.localScale.y * 0.5f, 0f),
                    Quaternion.identity, new Vector3(t.localScale.x / 1.3f, t.localScale.y / 1.2f, t.localScale.z / 0.7f));
                HideRenderer(t);
                HideRenderer(t.parent.Find("FireGlow"));
            }
            // Gaz kolu
            foreach (var tl in root.GetComponentsInChildren<TrainLever>(true))
            {
                if (!A.ContainsKey("LeverBase") || tl.transform.Find("Model_LeverBase") != null) continue;
                AddModel(A["LeverBase"], tl.transform, "Model_LeverBase", Vector3.zero, Quaternion.identity, Vector3.one);
                HideRenderer(tl.transform.Find("Base"));
                if (tl.handle != null && A.ContainsKey("LeverHandle"))
                {
                    AddModel(A["LeverHandle"], tl.handle, "Model_LeverHandle", Vector3.zero, Quaternion.identity, Vector3.one);
                    HideRenderer(tl.handle.Find("Handle"));
                    HideRenderer(tl.handle.Find("Knob"));
                }
            }
            // Makas kolu
            foreach (var sl in root.GetComponentsInChildren<SwitchLever>(true))
            {
                if (!A.ContainsKey("SwitchBase") || sl.transform.Find("Model_SwitchBase") != null) continue;
                AddModel(A["SwitchBase"], sl.transform, "Model_SwitchBase", Vector3.zero, Quaternion.identity, Vector3.one);
                HideRenderer(sl.transform.Find("Base"));
                if (sl.handle != null && A.ContainsKey("LeverHandle"))
                {
                    AddModel(A["LeverHandle"], sl.handle, "Model_LeverHandle", Vector3.zero, Quaternion.identity, Vector3.one);
                    HideRenderer(sl.handle.Find("Handle"));
                    HideRenderer(sl.handle.Find("Knob"));
                }
            }
            // Buhar valfi: çark dönen bir tutucuya, boru sabit
            foreach (var v in root.GetComponentsInChildren<SteamValve>(true))
            {
                if (!A.ContainsKey("ValveWheel") || v.transform.Find("WheelModel") != null || v.wheel == null) continue;
                var holder = new GameObject("WheelModel").transform;
                holder.SetParent(v.transform, false);
                holder.localPosition = v.wheel.localPosition;
                holder.localRotation = v.wheel.localRotation;
                AddModel(A["ValveWheel"], holder, "Model_ValveWheel", Vector3.zero, Quaternion.identity, Vector3.one);
                foreach (var r in v.wheel.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                HideRenderer(v.transform.Find("Pipe"));
                if (A.ContainsKey("ValvePipe"))
                    AddModel(A["ValvePipe"], v.transform, "Model_ValvePipe", Vector3.zero, Quaternion.identity, Vector3.one);
                v.wheel = holder;
            }
            // Kabin eşyaları (lokomotif yerel koordinatında) + fener ışığı
            var loco = root.GetComponentInChildren<Firebox>(true)?.transform.parent;
            if (loco != null && A.ContainsKey("CabProps") && loco.Find("Model_CabProps") == null)
            {
                var props = AddModel(A["CabProps"], loco, "Model_CabProps", Vector3.zero, Quaternion.identity, Vector3.one);
                PointLight(props.transform, new Vector3(1.25f, FloorY + 1.52f, -4.6f), new Color(1f, 0.75f, 0.45f), 5f, 1.1f);
            }
            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // =====================================================================
    // ROL EŞYALARI (Blender: gear.py): her rolün karakterine özel kıyafet/eşya.
    // Eşyalar "G__<Kemik>__nn" objeleri; karakterin kemiklerine takılır, her animasyonla birlikte oynar.
    // Blender ile Unity arasındaki ölçek/dönüş, kemik konumlarından (Hips, Head, Fist.L/R) hesaplanır.
    // =====================================================================
    const string GearDir = CharDir + "/Gear";

    static Dictionary<string, Vector3> ReadGearBones(string jsonPath)
    {
        var d = new Dictionary<string, Vector3>();
        if (!System.IO.File.Exists(jsonPath)) return d;
        string txt = System.IO.File.ReadAllText(jsonPath);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(txt,
                     "\"([A-Za-z.]+)\"\\s*:\\s*\\[\\s*([-0-9.eE]+)\\s*,\\s*([-0-9.eE]+)\\s*,\\s*([-0-9.eE]+)\\s*\\]"))
            d[m.Groups[1].Value] = new Vector3(float.Parse(m.Groups[2].Value, inv), float.Parse(m.Groups[3].Value, inv), float.Parse(m.Groups[4].Value, inv));
        return d;
    }

    static void UpgradeGear()
    {
        string[] roleChars = { "Casual_Male", "Worker_Male", "Casual_Bald", "Worker_Female", "Soldier_Male", "Casual2_Male" };
        var defs = new (string name, Color c, float metal, float smooth)[]
        {
            ("GearLeather", new Color(0.24f, 0.14f, 0.08f), 0f, 0.35f),
            ("GearLeatherDark", new Color(0.13f, 0.08f, 0.05f), 0f, 0.3f),
            ("GearCloth", new Color(0.13f, 0.13f, 0.15f), 0f, 0.1f),
            ("GearRed", new Color(0.5f, 0.09f, 0.07f), 0f, 0.2f),
            ("GearBrass", new Color(0.72f, 0.55f, 0.25f), 0.9f, 0.6f),
            ("GearMetal", new Color(0.3f, 0.3f, 0.32f), 0.85f, 0.5f),
            ("GearLens", new Color(0.09f, 0.2f, 0.18f), 0.3f, 0.95f),
            ("GearSoot", new Color(0.05f, 0.05f, 0.05f), 0f, 0.05f),
            ("GearCanvas", new Color(0.3f, 0.27f, 0.18f), 0f, 0.1f),
            ("GearLamp", new Color(1f, 0.78f, 0.42f), 0f, 0.7f),
            ("GearWhite", new Color(0.88f, 0.86f, 0.8f), 0f, 0.2f),
        };
        var assets = new Dictionary<string, GameObject>();
        foreach (var c in roleChars)
        {
            string fbx = $"{GearDir}/Gear_{c}.fbx";
            if (Load(fbx) == null) continue;
            SetupImportMats(fbx, defs, "Gear");
            assets[c] = Load(fbx);
        }
        if (assets.Count == 0) { Debug.LogWarning("BRAKEMAN: rol eşyaları yok (Blender'da gear.py çalıştır)."); return; }

        foreach (var path in new[] { PlayerPath, BotPath })
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var ca = root.GetComponent<CharacterAnimator>();
                if (ca == null || ca.roleModels == null) continue;
                for (int i = 0; i < ca.roleModels.Length && i < roleChars.Length; i++)
                {
                    var holder = ca.roleModels[i];
                    if (holder == null || !assets.ContainsKey(roleChars[i]) || holder.transform.childCount == 0) continue;
                    var inst = holder.transform.GetChild(0);
                    bool has = false;
                    foreach (var t in inst.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("G__")) { has = true; break; }
                    if (has) continue; // takılmış: elle ayarın korunur
                    AttachGear(inst, roleChars[i], assets[roleChars[i]]);
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }


    /// <summary>Blender gear.py eşyalarını bir karakter örneğinin kemiklerine tak (bir kere).</summary>
    static void AttachGear(Transform inst, string charName, GameObject asset)
    {
        foreach (var t in inst.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("G__")) return;

        // Kemikleri bağlama (bind) pozuna al: Blender'daki dinlenme pozuyla birebir aynı olsun.
        // (Prefabtaki varsayılan duruş bir animasyon karesi olabilir.) İş bitince geri yüklenir.
        var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var saved = new List<(Transform t, Vector3 p, Quaternion r)>();
        if (smr != null && smr.sharedMesh != null && smr.bones != null && smr.sharedMesh.bindposes.Length == smr.bones.Length)
        {
            var order = new List<int>();
            for (int b = 0; b < smr.bones.Length; b++) if (smr.bones[b] != null) order.Add(b);
            int Depth(Transform t) { int d = 0; while (t != null) { d++; t = t.parent; } return d; }
            order.Sort((x, y) => Depth(smr.bones[x]).CompareTo(Depth(smr.bones[y])));
            foreach (int b in order) saved.Add((smr.bones[b], smr.bones[b].localPosition, smr.bones[b].localRotation));
            foreach (int b in order)
            {
                Matrix4x4 m = smr.transform.localToWorldMatrix * smr.sharedMesh.bindposes[b].inverse;
                smr.bones[b].SetPositionAndRotation(m.GetColumn(3), m.rotation);
            }
        }

        var J = ReadGearBones(System.IO.Path.Combine(Application.dataPath, $"BRAKEMAN/Art/Characters/Gear/Gear_{charName}.json"));
        Transform hips = FindBone(inst, "Hips"), head = FindBone(inst, "Head"), fl = FindBone(inst, "Fist.L"), fr = FindBone(inst, "Fist.R");
        if (hips == null || head == null || fl == null || fr == null || !J.ContainsKey("Hips") || !J.ContainsKey("Head")
            || !J.ContainsKey("Fist.L") || !J.ContainsKey("Fist.R"))
        {
            Debug.LogWarning($"BRAKEMAN: {charName} kemikleri bulunamadı.");
            foreach (var sv in saved) { sv.t.localPosition = sv.p; sv.t.localRotation = sv.r; }
            return;
        }

        // Blender (json) uzayından karakterin dünyasına: ölçek + dönüş + öteleme
        Vector3 hj = J["Hips"], tj = J["Head"];
        float sc = (head.position - hips.position).magnitude / Mathf.Max(1e-5f, (tj - hj).magnitude);
        Quaternion Frame(Vector3 h, Vector3 t, Vector3 l, Vector3 r)
        {
            Vector3 up = (t - h).normalized;
            Vector3 lat = Vector3.ProjectOnPlane(r - l, up).normalized;
            return Quaternion.LookRotation(Vector3.Cross(lat, up), up);
        }
        Quaternion R = Frame(hips.position, head.position, fl.position, fr.position)
                       * Quaternion.Inverse(Frame(hj, tj, J["Fist.L"], J["Fist.R"])); // bind pozda (T) eller yanda

        var gear = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        PrefabUtility.UnpackPrefabInstance(gear, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        gear.transform.SetParent(inst, false);
        gear.transform.rotation = R;
        gear.transform.localScale = Vector3.one * (sc / Mathf.Max(1e-5f, inst.lossyScale.x));
        gear.transform.position = hips.position - R * (hj * sc);
        foreach (var c in gear.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        var parts = new List<Transform>();
        foreach (Transform c in gear.transform) parts.Add(c);
        foreach (var p in parts)
        {
            var seg = p.name.Split(new[] { "__" }, System.StringSplitOptions.None);
            var bone = seg.Length >= 3 ? FindBone(inst, seg[1]) : null;
            p.SetParent(bone != null ? bone : inst, true);
            foreach (var r in p.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.On;
        }
        Object.DestroyImmediate(gear);
        // kemikleri eski duruşuna döndür (eşyalar kemiklerle birlikte gider)
        foreach (var sv in saved) { sv.t.localPosition = sv.p; sv.t.localRotation = sv.r; }
    }

    // =====================================================================
    // SÜRÜCÜ KABİNİ (Blender: cabshell.py): sıfırdan duvar/pencere/çatı, eskisinden geniş (iç ~3.4 m).
    // Eski kutu duvarların görüntüsü ve çarpışması kapanır, yeni geniş çarpışmalar eklenir.
    // =====================================================================
    static void UpgradeCabShell()
    {
        string path = $"{CabDir}/CabShell.fbx";
        if (Load(path) == null) { Debug.LogWarning("BRAKEMAN: CabShell.fbx yok (Blender'da cabshell.py çalıştır)."); return; }
        SetupImportMats(path, new (string name, Color c, float metal, float smooth)[]
        {
            ("CabPaint", new Color(0.12f, 0.2f, 0.15f), 0.3f, 0.5f),
            ("Brass", new Color(0.78f, 0.6f, 0.28f), 0.95f, 0.65f),
            ("RedPaint", new Color(0.55f, 0.1f, 0.06f), 0.2f, 0.5f),
            ("CabWood", new Color(0.3f, 0.17f, 0.09f), 0f, 0.25f),
            ("CabWoodDark", new Color(0.18f, 0.1f, 0.05f), 0f, 0.2f),
            ("CabCream", new Color(0.5f, 0.45f, 0.34f), 0f, 0.15f),
            ("CastIron", new Color(0.1f, 0.1f, 0.11f), 0.7f, 0.45f),
            ("Steel", new Color(0.42f, 0.41f, 0.4f), 0.9f, 0.6f),
            ("CabFloor", new Color(0.24f, 0.15f, 0.08f), 0f, 0.2f),
            ("FloorPlate", new Color(0.22f, 0.22f, 0.23f), 0.8f, 0.5f),
            ("CabGlass", new Color(0.12f, 0.18f, 0.2f), 0.2f, 0.95f),
        }, "Cab");
        var shellAsset = Load(path);

        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            var lever = root.GetComponentInChildren<TrainLever>(true);
            Transform loco = lever != null ? lever.transform.parent : root.transform.Find("Locomotive");
            if (loco == null) return;
            var cabHave = loco.Find("Model_CabShell");
            if (cabHave != null)
            {
                foreach (var r in cabHave.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.TwoSided;
                PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
                return;
            }

            AddModel(shellAsset, loco, "Model_CabShell", Vector3.zero, Quaternion.identity, Vector3.one);

            // eski dar kabin: görüntü + çarpışma kapanır
            var oldNames = new HashSet<string> { "Pillar", "WallLow", "WallHigh", "EndL", "EndR", "EndTop", "CabRoof", "CabFront" };
            foreach (Transform c in loco)
            {
                if (!oldNames.Contains(c.name)) continue;
                var r = c.GetComponent<Renderer>(); if (r != null) r.enabled = false;
                var col = c.GetComponent<Collider>(); if (col != null) col.enabled = false;
            }
            // eski camlar (yeni kabinde pencereler açık); arka sürgülü kapı kalır
            var det = loco.Find("Details");
            if (det != null)
                foreach (Transform c in det)
                    if (c.name.StartsWith("Glass")) c.gameObject.SetActive(false);

            // yeni geniş çarpışmalar
            const float F = FloorY, TOP = FloorY + 2.75f, ZR = -6.925f, ZF = -2.075f, XW = 1.75f;
            float zc = (ZR + ZF) / 2f, zl = ZF - ZR;
            var cols = new GameObject("CabColliders").transform;
            cols.SetParent(loco, false);
            void Col(Vector3 c, Vector3 size)
            {
                var g = new GameObject("Col");
                g.transform.SetParent(cols, false);
                g.transform.localPosition = c;
                g.AddComponent<BoxCollider>().size = size;
            }
            foreach (float s in new[] { -1f, 1f })
            {
                Col(new Vector3(s * XW, (F + TOP) / 2f, zc), new Vector3(0.1f, TOP - F, zl));                       // yan duvar
                Col(new Vector3(s * (0.55f + (XW + 0.05f - 0.55f) / 2f), (F + TOP) / 2f, ZR), new Vector3(XW + 0.05f - 0.55f, TOP - F, 0.15f)); // arka panel
            }
            Col(new Vector3(0f, (F + 2.15f + TOP) / 2f, ZR), new Vector3(1.1f, TOP - F - 2.15f, 0.15f));            // kapı üstü
            Col(new Vector3(0f, (F + TOP) / 2f, ZF), new Vector3(XW * 2f + 0.1f, TOP - F, 0.15f));                  // ön duvar
            Col(new Vector3(0f, TOP + 0.15f, zc), new Vector3(XW * 2f + 0.4f, 0.3f, zl + 0.35f));                   // çatı
            Col(new Vector3(0f, F - 0.15f, zc), new Vector3(XW * 2f, 0.3f, zl));                                    // geniş zemin

            // kabin eşyaları duvarla birlikte dışarı kaydı: fenerin ışığını da taşı
            var props = loco.Find("Model_CabProps");
            if (props != null)
                foreach (var l in props.GetComponentsInChildren<Light>(true))
                    l.transform.localPosition = new Vector3(1.55f, FloorY + 1.52f, -4.6f);

            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // =====================================================================
    // YOLCU VAGONU: Blender gövdesi (WagonShell) + yolcu sıraları (WagonSeat)
    // Eski kutuların görüntüsü kapanır, çarpışmaları kalır (ölçüler birebir aynı).
    // Kırılan camlar, sürgülü kapılar, yolcular, merdiven aynen kalır. Bir kez eklenir; elle ayarın korunur.
    // =====================================================================
    const string WagonDir = RootDir + "/Art/Models/Wagon";

    /// <summary>
    /// Ay ışığı vagonun içine sızmasın: yeni gövde ince (çatı 5 cm) ve gölge "normal bias"ı ince
    /// parçaları küçültüp ışığı içeri kaçırıyordu — zeminde testere dişi gibi titreyen ışık lekeleri.
    /// Eski kalın kutular (çatı, duvarlar, zemin) görünmez ama sadece GÖLGE düşürür; gövde iki yüzlü gölge verir.
    /// </summary>
    static void WagonShadowCasters(Transform wagon, Transform shell)
    {
        var names = new HashSet<string> { "Floor", "Roof", "WallLow", "WallHigh", "Pillar", "DoorTop", "EndL", "EndR", "EndTop" };
        foreach (Transform c in wagon)
        {
            if (!names.Contains(c.name)) continue;
            var r = c.GetComponent<Renderer>();
            if (r == null) continue;
            r.enabled = true;
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }
        foreach (var r in shell.GetComponentsInChildren<Renderer>(true))
            r.shadowCastingMode = ShadowCastingMode.TwoSided;
    }

    /// <summary>Parlayan malzemeyi yumuşat (bloom'da bembeyaz patlamasın).</summary>
    static void TameGlow(string matPath, Color c, float strength)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null) return;
        m.SetColor("_BaseColor", c * 0.8f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * strength);
        EditorUtility.SetDirty(m);
    }

    static void UpgradeWagonShell()
    {
        string shellPath = $"{WagonDir}/WagonShell.fbx", seatPath = $"{WagonDir}/WagonSeat.fbx";
        if (Load(shellPath) == null) { Debug.LogWarning("BRAKEMAN: WagonShell.fbx yok (Blender'da wagon.py çalıştır)."); return; }
        var defs = new (string name, Color c, float metal, float smooth)[]
        {
            ("WagonPaint", new Color(0.1f, 0.2f, 0.16f), 0.25f, 0.5f),
            ("WagonCreamOut", new Color(0.56f, 0.5f, 0.37f), 0.05f, 0.35f),
            ("WagonStripe", new Color(0.7f, 0.55f, 0.2f), 0.2f, 0.5f),
            ("WagonTrim", new Color(0.08f, 0.08f, 0.085f), 0.7f, 0.45f),
            ("Brass", new Color(0.78f, 0.6f, 0.28f), 0.95f, 0.65f),
            ("WagonRoof", new Color(0.1f, 0.1f, 0.11f), 0.3f, 0.25f),
            ("WagonWood", new Color(0.33f, 0.19f, 0.09f), 0f, 0.4f),
            ("WagonWoodDark", new Color(0.18f, 0.1f, 0.05f), 0f, 0.35f),
            ("WagonCream", new Color(0.6f, 0.54f, 0.42f), 0f, 0.25f),
            ("WagonFloor", new Color(0.24f, 0.15f, 0.08f), 0f, 0.2f),
            ("WagonFloorAlt", new Color(0.19f, 0.11f, 0.06f), 0f, 0.15f),
            ("WagonCarpet", new Color(0.36f, 0.08f, 0.06f), 0f, 0.05f),
            ("WagonGlow", new Color(1f, 0.72f, 0.4f), 0f, 0.6f),
            ("Leather", new Color(0.34f, 0.17f, 0.08f), 0f, 0.45f),
            ("LeatherDark", new Color(0.16f, 0.08f, 0.05f), 0f, 0.4f),
            ("RackNet", new Color(0.07f, 0.065f, 0.06f), 0.2f, 0.2f),
            ("WagonPoster", new Color(0.5f, 0.4f, 0.25f), 0f, 0.1f),
            ("SeatLeather", new Color(0.13f, 0.26f, 0.17f), 0f, 0.55f),
            ("CastIron", new Color(0.1f, 0.1f, 0.11f), 0.7f, 0.45f),
        };
        SetupImportMats(shellPath, defs, "Wagon");
        if (Load(seatPath) != null) SetupImportMats(seatPath, defs, "Wagon");
        // lamba camları: göz alan beyaz leke olmasın, sıcak ve loş parlasın
        TameGlow($"{MatDir}/Props/Wagon_WagonGlow.mat", new Color(1f, 0.62f, 0.3f), 1.1f);
        var shell = Load(shellPath);
        var seatAsset = Load(seatPath);

        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            foreach (var w in root.GetComponentsInChildren<Wagon>(true))
            {
                var t = w.transform;
                var have = t.Find("Model_WagonShell");
                if (have != null) { WagonShadowCasters(t, have); continue; }

                var m = AddModel(shell, t, "Model_WagonShell", Vector3.zero, Quaternion.identity, Vector3.one);

                // rol rengi kuşak: vagon tipinin şerit malzemesi
                if (!M.TryGetValue("Stripe_" + w.type, out var stripe) || stripe == null)
                    stripe = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Stripe_{w.type}.mat");
                if (stripe != null)
                    foreach (var r in m.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        bool ch = false;
                        for (int i = 0; i < mats.Length; i++)
                            if (mats[i] != null && mats[i].name.Contains("WagonStripe")) { mats[i] = stripe; ch = true; }
                        if (ch) r.sharedMaterials = mats;
                    }

                // eski kutular: görüntü kapanır, çarpışma kalır
                HideRenderers(t, "Floor", "Roof", "WallLow", "WallHigh", "Pillar", "DoorTop", "EndL", "EndR", "EndTop", "Bench", "Bulb", "Stripe");

                WagonShadowCasters(t, m.transform);

                // yolcu sıraları: her bankın yerine (sırt duvara, yüz koridora)
                var benches = new List<Transform>();
                foreach (Transform c in t) if (c.name == "Bench") benches.Add(c);
                if (seatAsset != null)
                    foreach (var c in benches)
                    {
                        float side = Mathf.Sign(c.localPosition.x);
                        AddModel(seatAsset, t, "Model_Seat", new Vector3(c.localPosition.x, FloorY, c.localPosition.z),
                            Quaternion.Euler(0f, side > 0f ? 0f : 180f, 0f), Vector3.one);
                    }

                // üç tavan lambası: ortadaki zaten var, öndeki/arkadaki eklenir
                foreach (float lz in new[] { -3.6f, 3.6f })
                {
                    var l = PointLight(t, new Vector3(0f, FloorY + 2.25f, lz), new Color(1f, 0.72f, 0.42f), 6f, 1.0f);
                    l.name = "LampLight";
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // =====================================================================
    // TRENİN DIŞI (Blender: exterior.py): çatı merdivenleri, vagon arası geçitler,
    // son vagonun arka balkonu, çatıdaki mermi sandığı. Eski kutuların görüntüsü kapanır,
    // çarpışma/etkileşim aynen kalır. Bir kez eklenir; elle ayarın korunur.
    // =====================================================================
    const string ExteriorDir = RootDir + "/Art/Models/Exterior";

    // =====================================================================
    // GİZLİ GÖREV: saklanma yerleri, VIP büfesi, gizli bölme (Blender: mission.py)
    // Her parça bir kere eklenir; yerlerini Train prefabında elle oynatabilirsin.
    // =====================================================================
    const string MissionDir = RootDir + "/Art/Models/Mission";
    const int SpotsPerWagon = 6;

    static void UpgradeMissions()
    {
        var defs = new (string name, Color c, float metal, float smooth)[]
        {
            ("MTin", new Color(0.36f, 0.37f, 0.34f), 0.85f, 0.5f),
            ("MCross", new Color(0.62f, 0.07f, 0.05f), 0.1f, 0.45f),
            ("MGlass", new Color(0.62f, 0.76f, 0.74f), 0f, 0.92f),
            ("MVialGlow", new Color(0.35f, 0.95f, 0.25f), 0f, 0.6f),
            ("MPaper", new Color(0.47f, 0.33f, 0.19f), 0f, 0.15f),
            ("MTwine", new Color(0.7f, 0.6f, 0.42f), 0f, 0.1f),
            ("MWax", new Color(0.5f, 0.05f, 0.05f), 0f, 0.6f),
            ("MLabel", new Color(0.82f, 0.78f, 0.65f), 0f, 0.2f),
            ("MWood", new Color(0.28f, 0.17f, 0.09f), 0f, 0.4f),
            ("MWoodLight", new Color(0.42f, 0.28f, 0.15f), 0f, 0.35f),
            ("MIron", new Color(0.12f, 0.12f, 0.13f), 0.8f, 0.5f),
            ("MBrass", new Color(0.78f, 0.58f, 0.25f), 0.95f, 0.7f),
            ("MTea", new Color(0.55f, 0.12f, 0.03f), 0f, 0.85f),
            ("MBread", new Color(0.72f, 0.48f, 0.22f), 0f, 0.2f),
            ("MCheese", new Color(0.92f, 0.9f, 0.8f), 0f, 0.3f),
            ("MPlate", new Color(0.9f, 0.88f, 0.84f), 0f, 0.7f),
            ("MPorcelain", new Color(0.88f, 0.86f, 0.8f), 0f, 0.7f),
            ("MOlive", new Color(0.08f, 0.06f, 0.05f), 0f, 0.7f),
            ("MSpoon", new Color(0.75f, 0.75f, 0.75f), 1f, 0.75f),
            ("MBlanket", new Color(0.45f, 0.07f, 0.07f), 0f, 0.05f),
            ("MBlanketStripe", new Color(0.85f, 0.7f, 0.35f), 0f, 0.1f),
            ("MMarkGlow", new Color(1f, 0.75f, 0.25f), 0.6f, 0.75f),
        };
        string[] files = { "Mission_Vial", "Mission_Package", "Mission_Hatch", "VipBuffet", "Mission_Food", "Mission_Tea", "Mission_Blanket", "Mission_VipMark" };
        bool haveModels = Load($"{MissionDir}/VipBuffet.fbx") != null;
        if (haveModels)
        {
            foreach (var f in files)
                if (Load($"{MissionDir}/{f}.fbx") != null) SetupImportMats($"{MissionDir}/{f}.fbx", defs, "Mission");
        }
        else Debug.LogWarning("BRAKEMAN: gizli görev modelleri yok (Blender'da mission.py çalıştır) — yedek kutular kullanılacak.");
        GameObject M_(string n) => Load($"{MissionDir}/{n}.fbx");

        // --- TrainNet: SecretMission + modeller ---
        var net = PrefabUtility.LoadPrefabContents(TrainNetPath);
        try
        {
            var sm = Ensure<SecretMission>(net);
            if (sm.vialModel == null) sm.vialModel = M_("Mission_Vial");
            if (sm.packageModel == null) sm.packageModel = M_("Mission_Package");
            if (sm.foodModel == null) sm.foodModel = M_("Mission_Food");
            if (sm.teaModel == null) sm.teaModel = M_("Mission_Tea");
            if (sm.blanketModel == null) sm.blanketModel = M_("Mission_Blanket");
            if (sm.vipMarkModel == null) sm.vipMarkModel = M_("Mission_VipMark");
            PrefabUtility.SaveAsPrefabAsset(net, TrainNetPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(net); }

        // --- Train: saklanma yerleri, büfe, gizli bölme ---
        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            foreach (var w in root.GetComponentsInChildren<Wagon>(true))
            {
                float half = 6f;
                var floor = w.transform.Find("Floor");
                if (floor != null) half = floor.localScale.z / 2f;

                // saklanma yerleri: 4 köşe + yan kapıların yanı (1. vagonun ön sol köşesi büfenin)
                if (w.transform.Find("MissionSpots") == null)
                {
                    var holder = new GameObject("MissionSpots").transform;
                    holder.SetParent(w.transform, false);
                    var pts = new[]
                    {
                        new Vector3(-1.15f, FloorY, half - 0.45f), new Vector3(1.15f, FloorY, half - 0.45f),
                        new Vector3(-1.15f, FloorY, -half + 0.45f), new Vector3(1.15f, FloorY, -half + 0.45f),
                        new Vector3(1.15f, FloorY, 0.95f), new Vector3(-1.15f, FloorY, -0.95f),
                    };
                    for (int k = 0; k < SpotsPerWagon; k++)
                    {
                        if (w.index == 0 && k == 0) continue;   // büfe burada
                        var sp = new GameObject($"Spot_{k + 1}");
                        sp.transform.SetParent(holder, false);
                        sp.transform.localPosition = pts[k];
                        sp.transform.localRotation = Quaternion.Euler(0f, 25f * k, 0f);
                        var ms = sp.AddComponent<MissionSpot>();
                        ms.id = w.index * SpotsPerWagon + k;
                        ms.wagonIndex = w.index;
                    }
                }

                // VIP büfesi: 1. vagonun ön sol köşesi, yüzü koridora
                if (w.index == 0 && w.GetComponentInChildren<VipBuffet>(true) == null)
                {
                    var b = new GameObject("VipBuffet");
                    b.transform.SetParent(w.transform, false);
                    b.transform.localPosition = new Vector3(-1.08f, FloorY, half - 0.52f);
                    var bc = b.AddComponent<BoxCollider>();
                    bc.size = new Vector3(0.62f, 0.95f, 0.7f);
                    bc.center = new Vector3(0f, 0.475f, 0f);
                    b.AddComponent<VipBuffet>();
                    if (M_("VipBuffet") != null) AddModel(M_("VipBuffet"), b.transform, "Model_Buffet", Vector3.zero, Quaternion.identity, Vector3.one);
                    else Box("BuffetBox", b.transform, new Vector3(0f, 0.475f, 0f), new Vector3(0.62f, 0.95f, 0.7f), M["Wood"], false);
                }

                // Kaçakçının gizli bölmesi: 3. vagonun koridorunda, sıraların arasında gevşek bir tahta
                if (w.index == 2 && w.GetComponentInChildren<MissionStash>(true) == null)
                {
                    var h = new GameObject("MissionStash");
                    h.transform.SetParent(w.transform, false);
                    h.transform.localPosition = new Vector3(0f, FloorY + 0.003f, -half + 2.5f);
                    h.AddComponent<MissionStash>();
                    if (M_("Mission_Hatch") != null) AddModel(M_("Mission_Hatch"), h.transform, "Model_Hatch", Vector3.zero, Quaternion.identity, Vector3.one);
                    else Box("HatchBox", h.transform, new Vector3(0f, 0.012f, 0f), new Vector3(0.68f, 0.024f, 0.68f), M["Wood"], false);
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // =====================================================================
    // EFEKTLER: vagon kopma kıvılcımı + kırık parçalar (Blender: fx.py)
    // =====================================================================
    const string FxDir = RootDir + "/Art/Models/Fx";

    static void UpgradeFx()
    {
        var defs = new (string name, Color c, float metal, float smooth)[]
        {
            ("FxIron", new Color(0.13f, 0.13f, 0.14f), 0.8f, 0.5f),
            ("FxRust", new Color(0.36f, 0.15f, 0.07f), 0.4f, 0.2f),
            ("FxSteel", new Color(0.5f, 0.5f, 0.5f), 0.9f, 0.65f),
            ("FxWood", new Color(0.36f, 0.22f, 0.11f), 0f, 0.2f),
            ("FxSparkGlow", new Color(1f, 0.62f, 0.18f), 0f, 0.5f),
        };
        string[] debrisNames = { "Fx_Debris_Hook", "Fx_Debris_Link", "Fx_Debris_Bolt", "Fx_Debris_Plate", "Fx_Debris_Splinter" };
        bool have = Load($"{FxDir}/Fx_Spark.fbx") != null;
        if (!have) Debug.LogWarning("BRAKEMAN: efekt modelleri yok (Blender'da fx.py çalıştır) — yedek kıvılcım/parça kullanılacak.");
        else
        {
            SetupImportMats($"{FxDir}/Fx_Spark.fbx", defs, "Fx");
            foreach (var n in debrisNames) if (Load($"{FxDir}/{n}.fbx") != null) SetupImportMats($"{FxDir}/{n}.fbx", defs, "Fx");
        }

        // kıvılcım malzemesi: parçacık rengini alan, parlak (bloom'da yanar)
        EnsureFolder(MatDir + "/Fx");
        string sparkMatPath = MatDir + "/Fx/Fx_Spark.mat";
        var sparkMat = AssetDatabase.LoadAssetAtPath<Material>(sparkMatPath);
        if (sparkMat == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh != null)
            {
                sparkMat = new Material(sh);
                sparkMat.SetColor("_BaseColor", new Color(3f, 3f, 3f, 1f));
                AssetDatabase.CreateAsset(sparkMat, sparkMatPath);
            }
        }

        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            var fx = Ensure<TrainFx>(root);
            if (fx.sparkMaterial == null) fx.sparkMaterial = sparkMat;
            if (fx.sparkMesh == null && have)
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"{FxDir}/Fx_Spark.fbx"))
                    if (o is Mesh m) { fx.sparkMesh = m; break; }
            if ((fx.debris == null || fx.debris.Length == 0) && have)
            {
                var list = new List<GameObject>();
                foreach (var n in debrisNames) { var g = Load($"{FxDir}/{n}.fbx"); if (g != null) list.Add(g); }
                fx.debris = list.ToArray();
            }
            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // =====================================================================
    // İŞARET FİŞEĞİ TABANCASI (Blender: flaregun.py) — Nişancı'nın birinci şahıs görüntüsü
    // =====================================================================
    static void UpgradeFlareGun()
    {
        string gunPath = RootDir + "/Art/Models/Weapons/FlareGun.fbx", shellPath = RootDir + "/Art/Models/Weapons/Flare_Shell.fbx";
        if (Load(gunPath) == null) { Debug.LogWarning("BRAKEMAN: fişek tabancası yok (Blender'da flaregun.py çalıştır)."); return; }
        var defs = new (string name, Color c, float metal, float smooth)[]
        {
            ("FGOrange", new Color(0.85f, 0.3f, 0.05f), 0.1f, 0.55f),
            ("FGGrip", new Color(0.06f, 0.055f, 0.05f), 0f, 0.25f),
            ("FGSteel", new Color(0.34f, 0.34f, 0.35f), 0.9f, 0.65f),
            ("FGBore", new Color(0.02f, 0.02f, 0.02f), 0.5f, 0.4f),
            ("FGShellRed", new Color(0.6f, 0.05f, 0.04f), 0f, 0.3f),
            ("FGBrass", new Color(0.78f, 0.58f, 0.25f), 0.95f, 0.7f),
            ("FGShellCap", new Color(0.85f, 0.82f, 0.75f), 0f, 0.4f),
        };
        SetupImportMats(gunPath, defs, "Flare");
        if (Load(shellPath) != null) SetupImportMats(shellPath, defs, "Flare");
        var root = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var pc = root.GetComponent<PlayerController>();
            if (pc != null)
            {
                if (pc.flareGunModel == null) pc.flareGunModel = Load(gunPath);
                if (pc.flareShellModel == null) pc.flareShellModel = Load(shellPath);
            }
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // =====================================================================
    // YEMEKLİ VAGON (Blender: kitchen.py): lokomotifle 1. vagon arasına eklenir. 1. vagonun kopyası
    // (aynı gövde) alınır, içi boşaltılır, mutfak kurulur; lokomotif öne kaydırılır. Bir kere yapılır.
    // =====================================================================
    const string KitchenDir = RootDir + "/Art/Models/Kitchen";
    static readonly (string name, Color c, float metal, float smooth)[] KitchenMatDefs =
    {
        ("KIron", new Color(0.24f, 0.23f, 0.22f), 0.35f, 0.35f), ("KSteel", new Color(0.58f, 0.58f, 0.6f), 0.5f, 0.5f),
        ("KBrass", new Color(0.8f, 0.6f, 0.26f), 0.6f, 0.55f), ("KCopper", new Color(0.68f, 0.37f, 0.2f), 0.6f, 0.5f),
        ("KWood", new Color(0.56f, 0.37f, 0.2f), 0f, 0.35f), ("KWoodLight", new Color(0.74f, 0.57f, 0.36f), 0f, 0.3f),
        ("KWoodDark", new Color(0.4f, 0.25f, 0.13f), 0f, 0.35f), ("KTile", new Color(0.76f, 0.73f, 0.63f), 0f, 0.65f),
        ("KPlate", new Color(0.9f, 0.88f, 0.83f), 0f, 0.7f), ("KGlass", new Color(0.62f, 0.76f, 0.74f), 0f, 0.92f),
        ("KTea", new Color(0.55f, 0.12f, 0.03f), 0f, 0.85f), ("KBread", new Color(0.72f, 0.46f, 0.2f), 0f, 0.2f),
        ("KCheese", new Color(0.93f, 0.9f, 0.78f), 0f, 0.4f), ("KEgg", new Color(0.95f, 0.75f, 0.15f), 0f, 0.5f),
        ("KEggWhite", new Color(0.95f, 0.93f, 0.88f), 0f, 0.5f), ("KTomato", new Color(0.7f, 0.08f, 0.04f), 0f, 0.6f),
        ("KPepper", new Color(0.15f, 0.45f, 0.08f), 0f, 0.55f), ("KMeat", new Color(0.35f, 0.14f, 0.07f), 0f, 0.3f),
        ("KOnion", new Color(0.75f, 0.6f, 0.45f), 0f, 0.5f), ("KSack", new Color(0.55f, 0.45f, 0.3f), 0f, 0.05f),
        ("KJar", new Color(0.55f, 0.6f, 0.5f), 0f, 0.85f), ("KRedPaint", new Color(0.55f, 0.07f, 0.05f), 0.2f, 0.45f),
        ("KCanvas", new Color(0.82f, 0.76f, 0.6f), 0f, 0.1f), ("KCanvasRed", new Color(0.55f, 0.08f, 0.06f), 0f, 0.1f),
        ("KCoal", new Color(0.07f, 0.07f, 0.07f), 0.1f, 0.2f), ("KFireGlow", new Color(1f, 0.45f, 0.12f), 0f, 0.5f),
        ("KLampGlow", new Color(1f, 0.72f, 0.35f), 0f, 0.6f), ("KGold", new Color(0.92f, 0.7f, 0.25f), 0.65f, 0.6f),
        ("KOlive", new Color(0.18f, 0.21f, 0.1f), 0f, 0.2f), ("KPanInside", new Color(0.13f, 0.12f, 0.12f), 0.3f, 0.45f),
        ("KGrip", new Color(0.08f, 0.07f, 0.06f), 0f, 0.1f),
    };

    /// <summary>Model + sınırlarına oturan çarpışma kutusu (+ isteğe bağlı mutfak tezgahı).</summary>
    static Transform AddKitchenProp(Transform parent, string file, string name, Vector3 pos, float yaw)
    {
        var asset = Load($"{KitchenDir}/{file}.fbx");
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        if (asset == null) return go.transform;
        var m = AddModel(asset, go.transform, "Model", Vector3.zero, Quaternion.identity, Vector3.one);
        var rs = m.GetComponentsInChildren<Renderer>(true);
        if (rs.Length > 0)
        {
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var bc = go.AddComponent<BoxCollider>();
            Vector3 c = go.transform.InverseTransformPoint(b.center);
            Vector3 e = go.transform.InverseTransformVector(b.size);
            bc.center = c;
            bc.size = new Vector3(Mathf.Abs(e.x), Mathf.Min(Mathf.Abs(e.y), 1.4f), Mathf.Abs(e.z));
            if (Mathf.Abs(e.y) > 1.4f) bc.center = new Vector3(c.x, 0.7f, c.z);
        }
        return go.transform;
    }

    /// <summary>Mutfak eşyaları duvardan bu kadar içeride: arkaları duvara/süpürgeliğe gömülmesin,
    /// pencere pervazı rafı (duvardan 9 cm içeri çıkar) dolabın/tezgahın içinden geçmesin.</summary>
    const float KitchenInset = 0.12f;

    /// <summary>
    /// Eski kurulumda eşyalar duvara sıfır duruyordu: arkaları duvarın içine 1 cm giriyor, pervaz rafı erzak
    /// dolabının ve servis tezgahının içinden geçiyordu; görünmez kalın gölge duvarına da yapışık olduklarından
    /// üstlerinde kara gölge lekeleri çıkıyordu. Hâlâ eski (builder'ın koyduğu) yerdeyse içeri alınır —
    /// elle oynattığın eşyaya dokunulmaz.
    /// </summary>
    static void UpgradeKitchenFit()
    {
        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            var dc = root.GetComponentInChildren<DiningCar>(true);
            if (dc == null) return;
            const float wallIn = 1.35f;
            var fix = new (string name, float oldX, float newX)[]
            {
                ("Stove", -wallIn + 0.33f, -wallIn + 0.33f + KitchenInset),
                ("Counter", -wallIn + 0.3f, -wallIn + 0.3f + KitchenInset),
                ("Pantry", wallIn - 0.23f, wallIn - 0.23f - KitchenInset),
                ("Samovar", wallIn - 0.25f, wallIn - 0.25f - KitchenInset),
                ("ServingPass", wallIn - 0.3f, wallIn - 0.3f - KitchenInset),
            };
            int moved = 0;
            foreach (var f in fix)
            {
                var t = dc.transform.Find(f.name);
                if (t == null || Mathf.Abs(t.localPosition.x - f.oldX) > 0.005f) continue;
                var p = t.localPosition; p.x = f.newX; t.localPosition = p;
                moved++;
            }
            if (moved == 0) return;
            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
            Debug.Log($"BRAKEMAN: {moved} mutfak eşyası duvardan {KitchenInset * 100f:0} cm içeri alındı.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void UpgradeDiningCar()
    {
        if (Load($"{KitchenDir}/Kitchen_Stove.fbx") == null) { Debug.LogWarning("BRAKEMAN: mutfak modelleri yok (Blender'da kitchen.py çalıştır)."); return; }
        foreach (var f in new[] { "Kitchen_Stove", "Kitchen_Counter", "Kitchen_Samovar", "Kitchen_Pantry", "Kitchen_Pass", "Dining_Table" })
            SetupImportMats($"{KitchenDir}/{f}.fbx", KitchenMatDefs, "Kitchen");

        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            if (root.GetComponentInChildren<DiningCar>(true) != null) return;   // zaten var: elle ayarların korunur
            var tb = root.GetComponent<TrainBody>();
            Wagon w0 = null;
            foreach (var w in root.GetComponentsInChildren<Wagon>(true)) if (w.index == 0) w0 = w;
            if (tb == null || w0 == null) { Debug.LogWarning("BRAKEMAN: yemekli vagon için 1. vagon bulunamadı."); return; }
            float half = 6f;
            var floor = w0.transform.Find("Floor");
            if (floor != null) half = floor.localScale.z / 2f;
            float wagonFront = w0.transform.localPosition.z + half;
            const float gap = 1.5f;
            float shift = half * 2f + gap;

            // lokomotif + öndeki bağlantı öne kayar
            foreach (Transform c in root.transform)
                if (c.localPosition.z > wagonFront + 0.01f) c.localPosition += new Vector3(0f, 0f, shift);
            tb.frontZ += shift;

            // 1. vagonun kopyası → yemekli vagon
            var car = Object.Instantiate(w0.gameObject, root.transform);
            car.name = "DiningCar";
            car.transform.localPosition = new Vector3(w0.transform.localPosition.x, w0.transform.localPosition.y, wagonFront + gap + half);
            foreach (var g in car.GetComponentsInChildren<WagonGlass>(true)) Object.DestroyImmediate(g);
            foreach (var g in car.GetComponentsInChildren<Wagon>(true)) Object.DestroyImmediate(g);
            var kill = new List<GameObject>();
            foreach (Transform c in car.transform)
            {
                string n = c.name;
                if (n.StartsWith("Passenger") || n.StartsWith("Bench") || n.StartsWith("Model_Seat") || n.StartsWith("RepairPanel")
                    || n.StartsWith("BotStand") || n == "MissionSpots" || n == "VipBuffet" || n == "MissionStash" || n.StartsWith("AmmoCrate")
                    || n.StartsWith("Spawn"))
                    kill.Add(c.gameObject);
            }
            foreach (var k in kill) Object.DestroyImmediate(k);
            foreach (var c in car.GetComponentsInChildren<MonoBehaviour>(true))
                if (c != null && c.gameObject != car) if (c is RepairPanel || c is MissionSpot || c is VipBuffet || c is MissionStash || c is AmmoCrate || c is PassengerIdle)
                    Object.DestroyImmediate(c.gameObject);

            // vagonla arasına yeni bağlantı
            BuildCoupling(root.transform, wagonFront + gap, gap);

            // mutfak (ön yarı) + masalar (arka yarı); sol duvar x<0, sağ duvar x>0, ön (lokomotif) +z
            var dc = car.AddComponent<DiningCar>();
            var t = car.transform;
            const float wallIn = 1.35f;
            dc.stove = AddKitchenProp(t, "Kitchen_Stove", "Stove", new Vector3(-wallIn + 0.33f + KitchenInset, FloorY, half - 1.4f), 0f);
            dc.board = AddKitchenProp(t, "Kitchen_Counter", "Counter", new Vector3(-wallIn + 0.3f + KitchenInset, FloorY, half - 2.95f), 0f);
            dc.pantry = AddKitchenProp(t, "Kitchen_Pantry", "Pantry", new Vector3(wallIn - 0.23f - KitchenInset, FloorY, half - 1.1f), 180f);
            dc.samovar = AddKitchenProp(t, "Kitchen_Samovar", "Samovar", new Vector3(wallIn - 0.25f - KitchenInset, FloorY, half - 2.4f), 180f);
            dc.pass = AddKitchenProp(t, "Kitchen_Pass", "ServingPass", new Vector3(wallIn - 0.3f - KitchenInset, FloorY, half - 4.0f), 180f);
            AddKitchenProp(t, "Dining_Table", "Table_1", new Vector3(-0.95f, FloorY, -2.4f), 0f);
            AddKitchenProp(t, "Dining_Table", "Table_2", new Vector3(0.95f, FloorY, -4.2f), 180f);
            dc.stove.gameObject.AddComponent<KitchenStation>().type = KitchenStationType.Ocak;
            dc.board.gameObject.AddComponent<KitchenStation>().type = KitchenStationType.Tahta;
            dc.samovar.gameObject.AddComponent<KitchenStation>().type = KitchenStationType.Semaver;
            dc.pantry.gameObject.AddComponent<KitchenStation>().type = KitchenStationType.Erzak;
            dc.cookStand = Stand(t, "BotStand_Asci", new Vector3(-0.2f, FloorY + 0.02f, half - 1.4f), dc.stove.localPosition);
            dc.passStand = Stand(t, "BotStand_Servis", new Vector3(0.3f, FloorY + 0.02f, half - 4.0f), dc.pass.localPosition);

            // tabela lambası (sıcak ışık)
            var lamp = new GameObject("KitchenLight");
            lamp.transform.SetParent(t, false);
            lamp.transform.localPosition = new Vector3(0f, FloorY + 2.2f, half - 2.5f);
            var l = lamp.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.7f, 0.4f);
            l.range = 6f;
            l.intensity = 1.2f;
            l.shadows = LightShadows.None;

            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
            Debug.Log("BRAKEMAN: yemekli vagon eklendi (lokomotif " + shift + " m öne alındı).");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // Aşçı'nın tavası (FP + elinde), yangın baltası (FP + herkesin elinde, gizli)
    static void UpgradeKitchenGear()
    {
        string panPath = $"{MeleeDir}/Melee_Pan.fbx", axePath = $"{MeleeDir}/Melee_Axe.fbx";
        if (Load(panPath) == null) return;
        SetupImportMats(panPath, KitchenMatDefs, "Kitchen");
        SetupImportMats(axePath, KitchenMatDefs, "Kitchen");
        var pan = Load(panPath);
        var axe = Load(axePath);
        foreach (var path in new[] { PlayerPath, BotPath })
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var pc = root.GetComponent<PlayerController>();
                if (pc != null) { pc.panModel = pan; pc.axeModel = axe; }
                var ca = root.GetComponent<CharacterAnimator>();
                if (ca != null && ca.roleModels != null)
                    for (int i = 0; i < ca.roleModels.Length; i++)
                    {
                        var holder = ca.roleModels[i];
                        var fist = holder != null ? FindBone(holder.transform, "Fist.R") : null;
                        if (fist == null) continue;
                        var end = FindBone(fist, "Fist.R_end");
                        var lower = FindBone(holder.transform, "LowerArm.R");
                        Vector3 dir = end != null ? end.position - fist.position : lower != null ? fist.position - lower.position : root.transform.forward;
                        if (dir.sqrMagnitude < 1e-6f) dir = root.transform.forward;
                        void Attach(GameObject asset, string nm, bool active)
                        {
                            if (asset == null || FindBone(fist, nm) != null) return;
                            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                            inst.name = nm;
                            inst.transform.SetParent(fist, false);
                            inst.transform.position = fist.position;
                            inst.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                            inst.transform.localScale = Vector3.one * (1f / Mathf.Max(0.0001f, fist.lossyScale.x));
                            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                            inst.SetActive(active);
                        }
                        if (i == (int)PlayerRole.Asci) Attach(pan, "Melee_TP", true);
                        Attach(axe, "Axe_TP", false);
                    }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    // İstasyonlarda tüccar tezgahı (peronda, trene dönük)
    static void UpgradeShopStall()
    {
        string stall = $"{KitchenDir}/Shop_Stall.fbx";
        if (Load(stall) == null) return;
        SetupImportMats(stall, KitchenMatDefs, "Kitchen");
        var root = PrefabUtility.LoadPrefabContents(StationPath);
        try
        {
            if (root.GetComponentInChildren<ShopStall>(true) != null) return;
            var go = new GameObject("ShopStall");
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(6.9f, 1.0f, 20f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var m = AddModel(Load(stall), go.transform, "Model", Vector3.zero, Quaternion.identity, Vector3.one);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.55f, 0f);
            bc.size = new Vector3(1.15f, 1.1f, 2.45f);
            go.AddComponent<ShopStall>();
            var lamp = new GameObject("StallLight");
            lamp.transform.SetParent(go.transform, false);
            lamp.transform.localPosition = new Vector3(0.75f, 1.9f, -1.15f);
            var l = lamp.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.72f, 0.4f);
            l.range = 6f;
            l.intensity = 1.6f;
            l.shadows = LightShadows.None;
            PrefabUtility.SaveAsPrefabAsset(root, StationPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // =====================================================================
    // ÇATI TARETLERİ (Blender: turret.py) + SİLAHÇI NPC'si ve tezgahı
    // =====================================================================
    const string TurretDir = RootDir + "/Art/Models/Turret";
    static readonly (string name, Color c, float metal, float smooth)[] TurretMatDefs =
    {
        ("TGunmetal", new Color(0.14f, 0.15f, 0.16f), 0.85f, 0.6f), ("TDark", new Color(0.05f, 0.05f, 0.055f), 0.7f, 0.5f),
        ("TOlive", new Color(0.22f, 0.25f, 0.13f), 0.3f, 0.4f), ("TRust", new Color(0.36f, 0.15f, 0.07f), 0.4f, 0.2f),
        ("TBrass", new Color(0.75f, 0.55f, 0.22f), 0.95f, 0.7f), ("TSandbag", new Color(0.45f, 0.38f, 0.25f), 0f, 0.05f),
        ("TStripe", new Color(0.82f, 0.62f, 0.14f), 0.2f, 0.5f), ("TWood", new Color(0.32f, 0.18f, 0.09f), 0f, 0.4f),
        ("TWoodLight", new Color(0.5f, 0.34f, 0.18f), 0f, 0.35f), ("TCanvas", new Color(0.3f, 0.28f, 0.18f), 0f, 0.1f),
        ("TLensGlow", new Color(1f, 0.92f, 0.7f), 0f, 0.8f), ("TRedPaint", new Color(0.55f, 0.07f, 0.05f), 0.2f, 0.45f),
    };

    static void UpgradeTurrets()
    {
        string[] files = { "Turret_Base", "Turret_Head_L1", "Turret_Head_L2", "Turret_Head_L3", "Turret_Spin_L3", "Turret_Kit", "Arms_Stall" };
        bool have = Load($"{TurretDir}/Turret_Base.fbx") != null;
        if (!have) Debug.LogWarning("BRAKEMAN: taret modelleri yok (Blender'da turret.py çalıştır) — yedek kutular kullanılacak.");
        else foreach (var f in files) if (Load($"{TurretDir}/{f}.fbx") != null) SetupImportMats($"{TurretDir}/{f}.fbx", TurretMatDefs, "Turret");

        var net = PrefabUtility.LoadPrefabContents(TrainNetPath);
        try
        {
            var ts = Ensure<TurretSystem>(net);
            if (have)
            {
                if (ts.baseModel == null) ts.baseModel = Load($"{TurretDir}/Turret_Base.fbx");
                if (ts.headL1 == null) ts.headL1 = Load($"{TurretDir}/Turret_Head_L1.fbx");
                if (ts.headL2 == null) ts.headL2 = Load($"{TurretDir}/Turret_Head_L2.fbx");
                if (ts.headL3 == null) ts.headL3 = Load($"{TurretDir}/Turret_Head_L3.fbx");
                if (ts.spinL3 == null) ts.spinL3 = Load($"{TurretDir}/Turret_Spin_L3.fbx");
            }
            PrefabUtility.SaveAsPrefabAsset(net, TrainNetPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(net); }

        // her vagonun çatısında bir taret yeri (sol önde; mermi sandığı sağ arkada, Nişancı'nın yeri ortada)
        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            const float roof = FloorY + WallH + T;
            foreach (var w in root.GetComponentsInChildren<Wagon>(true))
            {
                if (w.GetComponentInChildren<TurretMount>(true) != null) continue;
                var go = new GameObject("TurretMount");
                go.transform.SetParent(w.transform, false);
                go.transform.localPosition = new Vector3(-0.6f, roof, 0.4f);
                var b = go.AddComponent<BoxCollider>();
                b.isTrigger = true;
                b.size = new Vector3(1.0f, 0.9f, 1.0f);
                b.center = new Vector3(0f, 0.45f, 0f);
                var tm = go.AddComponent<TurretMount>();
                tm.wagonIndex = w.index;
                tm.botStand = Stand(w.transform, "BotStand_Taret", new Vector3(0.35f, roof + 0.02f, 0.4f), go.transform.localPosition);
            }
            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void UpgradeArmsDealer()
    {
        string stall = $"{TurretDir}/Arms_Stall.fbx";
        if (Load(stall) == null) return;
        var root = PrefabUtility.LoadPrefabContents(StationPath);
        try
        {
            foreach (var s in root.GetComponentsInChildren<ShopStall>(true)) if (s.arms) return;   // zaten var
            var go = new GameObject("ArmsStall");
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(6.9f, 1.0f, -20f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            AddModel(Load(stall), go.transform, "Model", Vector3.zero, Quaternion.identity, Vector3.one);
            var kit = Load($"{TurretDir}/Turret_Kit.fbx");
            if (kit != null) AddModel(kit, go.transform, "Kit", new Vector3(0.2f, 0f, 1.8f), Quaternion.Euler(0f, 20f, 0f), Vector3.one);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.55f, 0f);
            bc.size = new Vector3(1.1f, 1.1f, 2.65f);
            go.AddComponent<ShopStall>().arms = true;
            var lamp = new GameObject("StallLight");
            lamp.transform.SetParent(go.transform, false);
            lamp.transform.localPosition = new Vector3(0.3f, 2.3f, 0f);
            var l = lamp.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.75f, 0.45f);
            l.range = 6f;
            l.intensity = 1.6f;
            l.shadows = LightShadows.None;

            // silahçı: tezgahın arkasında, trene bakar (Quaternius karakteri + gear.py "Silahci" eşyaları)
            string npcChar = "OldClassy_Male";
            var ctrl = BuildUacpController();
            var holder = PlaceCharacter($"{UacpDir}/{npcChar}.fbx", root.transform, 1.8f, true, false, 0.04f, null, ctrl, 0f, "ArmsDealer");
            if (holder != null)
            {
                holder.transform.localPosition = new Vector3(7.95f, 1.0f, -20f);
                holder.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                var inst = holder.transform.GetChild(0);
                ApplyUacpColors(inst.gameObject, npcChar);
                string gearPath = $"{GearDir}/Gear_{npcChar}.fbx";
                if (Load(gearPath) != null)
                {
                    SetupImportMats(gearPath, new (string name, Color c, float metal, float smooth)[]
                    {
                        ("GearLeather", new Color(0.24f, 0.14f, 0.08f), 0f, 0.35f), ("GearLeatherDark", new Color(0.13f, 0.08f, 0.05f), 0f, 0.3f),
                        ("GearCloth", new Color(0.13f, 0.13f, 0.15f), 0f, 0.1f), ("GearRed", new Color(0.5f, 0.09f, 0.07f), 0f, 0.2f),
                        ("GearBrass", new Color(0.72f, 0.55f, 0.25f), 0.9f, 0.6f), ("GearMetal", new Color(0.3f, 0.3f, 0.32f), 0.85f, 0.5f),
                        ("GearLens", new Color(0.09f, 0.2f, 0.18f), 0.3f, 0.95f), ("GearSoot", new Color(0.05f, 0.05f, 0.05f), 0f, 0.05f),
                        ("GearCanvas", new Color(0.3f, 0.27f, 0.18f), 0f, 0.1f), ("GearLamp", new Color(1f, 0.78f, 0.42f), 0f, 0.7f),
                        ("GearWhite", new Color(0.88f, 0.86f, 0.8f), 0f, 0.2f),
                    }, "Gear");
                    AttachGear(inst, npcChar, Load(gearPath));
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, StationPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void UpgradeExterior()
    {
        string[] files = { "Ext_Ladder", "Ext_Coupling", "Ext_RearPlatform", "Ext_AmmoCrate", "Ext_DoorStep" };
        if (Load($"{ExteriorDir}/Ext_Ladder.fbx") == null) { Debug.LogWarning("BRAKEMAN: dış detay modelleri yok (Blender'da exterior.py çalıştır)."); return; }
        var defs = new (string name, Color c, float metal, float smooth)[]
        {
            ("XIron", new Color(0.1f, 0.1f, 0.11f), 0.75f, 0.45f),
            ("XSteel", new Color(0.42f, 0.41f, 0.4f), 0.9f, 0.55f),
            ("XTread", new Color(0.24f, 0.24f, 0.25f), 0.85f, 0.5f),
            ("XRust", new Color(0.36f, 0.14f, 0.06f), 0.4f, 0.15f),
            ("XBrass", new Color(0.78f, 0.6f, 0.28f), 0.95f, 0.65f),
            ("XPaint", new Color(0.1f, 0.2f, 0.16f), 0.25f, 0.5f),
            ("XRed", new Color(0.55f, 0.09f, 0.06f), 0.2f, 0.45f),
            ("XHose", new Color(0.06f, 0.06f, 0.06f), 0f, 0.3f),
            ("XWood", new Color(0.32f, 0.18f, 0.08f), 0f, 0.35f),
            ("XOlive", new Color(0.19f, 0.22f, 0.11f), 0f, 0.25f),
            ("XStencil", new Color(0.7f, 0.58f, 0.18f), 0f, 0.2f),
            ("XRope", new Color(0.55f, 0.45f, 0.28f), 0f, 0.05f),
            ("XCanvas", new Color(0.3f, 0.28f, 0.2f), 0f, 0.05f),
            ("XTailGlow", new Color(1f, 0.12f, 0.05f), 0f, 0.6f),
            ("XLampGlow", new Color(1f, 0.6f, 0.28f), 0f, 0.6f),
            ("XWhite", new Color(0.78f, 0.75f, 0.68f), 0f, 0.3f),
            ("XLead", new Color(0.4f, 0.4f, 0.42f), 0.6f, 0.5f),
            ("XStrap", new Color(0.18f, 0.12f, 0.06f), 0f, 0.3f),
        };
        var A = new Dictionary<string, GameObject>();
        foreach (var f in files)
        {
            string path = $"{ExteriorDir}/{f}.fbx";
            if (Load(path) == null) continue;
            SetupImportMats(path, defs, "Ext");
            A[f] = Load(path);
        }
        TameGlow($"{MatDir}/Props/Ext_XTailGlow.mat", new Color(1f, 0.12f, 0.05f), 1.6f);

        var root = PrefabUtility.LoadPrefabContents(TrainPath);
        try
        {
            // merdivenler (vagonların arka duvarında)
            if (A.TryGetValue("Ext_Ladder", out var lad))
                foreach (var l in root.GetComponentsInChildren<Ladder>(true))
                {
                    // lokomotif kabininin çatısı vagonlardan ~30 cm yüksek: merdiven modeli de o kadar yukarıda
                    bool cab = l.GetComponentInParent<Wagon>() == null;
                    var have = l.transform.Find("Model_Ladder");
                    if (have != null)
                    {
                        if (cab && have.localPosition.y < 0.01f) have.localPosition = new Vector3(0f, 0.3f, 0f);
                        continue;
                    }
                    AddModel(lad, l.transform, "Model_Ladder", new Vector3(0f, cab ? 0.3f : 0f, 0f), Quaternion.identity, Vector3.one);
                    HideRenderers(l.transform, "Rail", "Rung");
                }

            foreach (Transform c in root.transform)
            {
                // vagon arası geçitler (makas kolu olan ilk geçit dahil; kol yerinde kalır)
                if (c.name.StartsWith("Coupling") && A.TryGetValue("Ext_Coupling", out var cp) && c.Find("Model_Coupling") == null)
                {
                    AddModel(cp, c, "Model_Coupling", Vector3.zero, Quaternion.identity, Vector3.one);
                    HideRenderers(c, "Plate", "Railing", "Coupler");
                }
                // son vagonun arka balkonu
                if (c.name.StartsWith("RearPlatform") && A.TryGetValue("Ext_RearPlatform", out var rp) && c.Find("Model_RearPlatform") == null)
                {
                    AddModel(rp, c, "Model_RearPlatform", Vector3.zero, Quaternion.identity, Vector3.one);
                    HideRenderers(c, "Plate", "Railing", "RailingBack", "TailLight");
                }
            }

            // yan kapı basamakları (iki yan; kutular çarpışma için kalır)
            if (A.TryGetValue("Ext_DoorStep", out var ds))
                foreach (var w in root.GetComponentsInChildren<Wagon>(true))
                {
                    if (w.transform.Find("DoorStep") == null || w.transform.Find("Model_DoorStep") != null) continue;
                    AddModel(ds, w.transform, "Model_DoorStep", Vector3.zero, Quaternion.identity, Vector3.one);
                    AddModel(ds, w.transform, "Model_DoorStep", Vector3.zero, Quaternion.Euler(0f, 180f, 0f), Vector3.one);
                    HideRenderers(w.transform, "DoorStep");
                }

            // çatıdaki mermi sandığı: sandık kutusu (etkileşim + çarpışma) kalır, görüntü modelden
            if (A.TryGetValue("Ext_AmmoCrate", out var ac))
                foreach (var crate in root.GetComponentsInChildren<AmmoCrate>(true))
                {
                    var wagon = crate.transform.parent;
                    if (wagon == null || wagon.Find("Model_AmmoCrate") != null) continue;
                    AddModel(ac, wagon, "Model_AmmoCrate", crate.transform.localPosition, crate.transform.localRotation, Vector3.one);
                    HideRenderer(crate.transform);
                    HideRenderer(crate.transform.Find("Lid"));
                }

            PrefabUtility.SaveAsPrefabAsset(root, TrainPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static T Ensure<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        if (c == null) c = go.AddComponent<T>();
        return c;
    }

    static Transform Stand(Transform parent, string name, Vector3 localPos, Vector3 lookAtLocal)
    {
        var existing = parent.Find(name);
        var t = existing != null ? existing : new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        Vector3 dir = lookAtLocal - localPos;
        dir.y = 0f;
        t.localRotation = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : Quaternion.identity;
        return t;
    }

    static Light NearestLight(Transform root, Vector3 worldPos)
    {
        Light best = null;
        float bestD = float.MaxValue;
        foreach (var l in root.GetComponentsInChildren<Light>(true))
        {
            if (l.type != LightType.Point) continue;
            float d = (l.transform.position - worldPos).sqrMagnitude;
            if (d < bestD) { bestD = d; best = l; }
        }
        return best;
    }

    static void BuildValve(Transform loco, Vector3 localPos)
    {
        var go = new GameObject("SteamValve");
        go.transform.SetParent(loco, false);
        go.transform.localPosition = localPos;
        var t = go.transform;
        Box("Pipe", t, new Vector3(0f, 0.55f, 0.02f), new Vector3(0.08f, 1.1f, 0.08f), M["Ladder"], false);
        var wheel = Cyl("Wheel", t, Vector3.zero, new Vector3(90f, 0f, 0f), 0.45f, 0.05f, M["Valve"], true);
        Box("SpokeA", wheel.transform, Vector3.zero, new Vector3(0.9f, 1.2f, 0.12f), M["Valve"], false);
        Box("SpokeB", wheel.transform, Vector3.zero, new Vector3(0.12f, 1.2f, 0.9f), M["Valve"], false);
        var v = go.AddComponent<SteamValve>();
        v.wheel = wheel.transform;
    }

    static void BuildHorn(Transform loco, Vector3 localPos)
    {
        var go = new GameObject("HornCord");
        go.transform.SetParent(loco, false);
        go.transform.localPosition = localPos;
        var t = go.transform;
        Box("Cord", t, new Vector3(0f, 0.15f, 0f), new Vector3(0.025f, 0.7f, 0.025f), M["Wood"], false);
        var handle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        handle.name = "Handle";
        handle.transform.SetParent(t, false);
        handle.transform.localPosition = new Vector3(0f, -0.22f, 0f);
        handle.transform.localScale = Vector3.one * 0.09f;
        Object.DestroyImmediate(handle.GetComponent<Collider>());
        handle.GetComponent<Renderer>().sharedMaterial = M["Lever"];
        var bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.center = new Vector3(0f, 0.05f, 0f);
        bc.size = new Vector3(0.3f, 0.9f, 0.3f);
        go.AddComponent<HornCord>();
    }

    // ---------------------------------------------------------------------
    // TREN: Lokomotif + 5 vagon + arka platform. Ön uç z=40.
    // ---------------------------------------------------------------------
    static GameObject BuildTrainPrefab()
    {
        var root = new GameObject("Train");
        var body = root.AddComponent<TrainBody>();

        float z = 40f;
        BuildLocomotive(root.transform, z);
        z -= 14f;

        var types = new[] { WagonType.Gozcu, WagonType.Madenci, WagonType.Doktor, WagonType.Tamirci, WagonType.Silahci };
        var wagons = new List<Wagon>();
        Transform[] spawns = null;
        for (int i = 0; i < types.Length; i++)
        {
            BuildCoupling(root.transform, z, 1.5f);
            z -= 1.5f;
            var w = BuildWagon(root.transform, z, 12f, i, types[i]);
            wagons.Add(w);
            if (i == 0) spawns = CreateSpawns(w.transform);
            z -= 12f;
        }
        BuildRearPlatform(root.transform, z, 1.6f);

        body.frontZ = 40f;
        body.rearZ = z - 1.6f;
        body.wagons = wagons.ToArray();
        body.spawnPoints = spawns;

        return SavePrefab(root, TrainPath);
    }

    static Transform[] CreateSpawns(Transform wagon)
    {
        var arr = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            var s = new GameObject("Spawn_" + (i + 1)).transform;
            s.SetParent(wagon, false);
            s.localPosition = new Vector3(0f, FloorY + 0.05f, 4.2f - i * 2.3f);
            s.localRotation = Quaternion.identity;
            arr[i] = s;
        }
        return arr;
    }

    static void BuildLocomotive(Transform parent, float zFront)
    {
        var go = new GameObject("Locomotive");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0f, zFront - 7f);
        var t = go.transform;

        // Taban
        Box("Deck", t, new Vector3(0f, FloorY - 0.15f, 0f), new Vector3(Width, 0.3f, 14f), M["Loco"]);
        Box("Frame", t, new Vector3(0f, 0.8f, 0f), new Vector3(Width - 0.6f, 0.3f, 13.4f), M["WagonDark"], false);

        // Kabin: z -7 .. -2
        const float cz0 = -7f, cz1 = -2f;
        float czc = (cz0 + cz1) / 2f;
        Box("CabRoof", t, new Vector3(0f, FloorY + WallH + T / 2f, czc), new Vector3(Width + 0.4f, T, 5.4f), M["Roof"]);
        foreach (float s in new[] { -1f, 1f })
            SideWall(t, s * (Width / 2f - T / 2f), cz0, cz1, M["Loco"]);
        EndWall(t, cz0 + T / 2f, M["Loco"]);
        Box("CabFront", t, new Vector3(0f, FloorY + WallH / 2f, cz1 - T / 2f), new Vector3(Width, WallH, T), M["Loco"]);

        // Ocak (ateşçi için)
        Box("Firebox", t, new Vector3(0f, FloorY + 0.6f, cz1 - 0.5f), new Vector3(1.3f, 1.2f, 0.7f), M["WagonDark"]);
        Box("FireGlow", t, new Vector3(0f, FloorY + 0.55f, cz1 - 0.86f), new Vector3(0.55f, 0.35f, 0.02f), M["Fire"], false);
        PointLight(t, new Vector3(0f, FloorY + 0.9f, cz1 - 1.4f), new Color(1f, 0.45f, 0.15f), 6f, 1.6f);

        // Kömür kutusu
        Box("CoalBin", t, new Vector3(-0.95f, FloorY + 0.4f, cz0 + 1.3f), new Vector3(0.9f, 0.8f, 1.6f), M["WagonDark"]);
        Box("Coal", t, new Vector3(-0.95f, FloorY + 0.82f, cz0 + 1.3f), new Vector3(0.8f, 0.06f, 1.5f), M["Tree"], false);

        // Kol
        BuildLever(t, new Vector3(0.95f, FloorY, cz1 - 1.1f));
        Box("Gauge", t, new Vector3(-0.6f, FloorY + 1.7f, cz1 - T - 0.02f), new Vector3(0.3f, 0.3f, 0.04f), M["Glow"], false);

        // Kazan
        Cyl("Boiler", t, new Vector3(0f, FloorY + 1.25f, 2f), new Vector3(90f, 0f, 0f), 2.1f, 8f, M["Loco"], true);
        Cyl("Smokebox", t, new Vector3(0f, FloorY + 1.25f, 6.5f), new Vector3(90f, 0f, 0f), 2.2f, 1f, M["WagonDark"], true);
        Cyl("Chimney", t, new Vector3(0f, FloorY + 2.6f, 5.6f), Vector3.zero, 0.55f, 1.3f, M["WagonDark"], true);
        Cyl("Dome", t, new Vector3(0f, FloorY + 2.3f, 2.5f), Vector3.zero, 0.75f, 0.5f, M["Brass"], true);
        for (float bz = -1f; bz < 6f; bz += 2f)
            Cyl("Band", t, new Vector3(0f, FloorY + 1.25f, bz), new Vector3(90f, 0f, 0f), 2.15f, 0.08f, M["Brass"], false);

        // Ön
        Box("Buffer", t, new Vector3(0f, FloorY - 0.2f, 7.1f), new Vector3(Width, 0.5f, 0.3f), M["WagonDark"]);
        var cow = Box("Cowcatcher", t, new Vector3(0f, 0.65f, 7.45f), new Vector3(Width - 0.3f, 0.6f, 0.9f), M["Rail"], false);
        cow.transform.localRotation = Quaternion.Euler(-30f, 0f, 0f);
        Cyl("Headlamp", t, new Vector3(0f, FloorY + 1.95f, 7.05f), new Vector3(90f, 0f, 0f), 0.5f, 0.3f, M["Glow"], false);
        var hlGo = new GameObject("Headlight");
        hlGo.transform.SetParent(t, false);
        hlGo.transform.localPosition = new Vector3(0f, FloorY + 1.95f, 7.3f);
        hlGo.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
        var hl = hlGo.AddComponent<Light>();
        hl.type = LightType.Spot;
        hl.range = 70f;
        hl.spotAngle = 55f;
        hl.intensity = 8f;
        hl.color = new Color(1f, 0.9f, 0.7f);
        hl.shadows = LightShadows.Hard;

        // Tekerlekler
        foreach (float wz in new[] { -5.5f, -3.5f, 0.5f, 2.5f, 4.5f })
            foreach (float s in new[] { -1f, 1f })
                Cyl("Wheel", t, new Vector3(s * 0.72f, 0.85f, wz), new Vector3(0f, 0f, 90f), 1.0f, 0.15f, M["Rail"], false);

        BuildLadder(t, cz0 - 0.06f);
    }

    static void BuildLever(Transform parent, Vector3 localPos)
    {
        var lever = new GameObject("TrainLever");
        lever.transform.SetParent(parent, false);
        lever.transform.localPosition = localPos;
        var lt = lever.transform;

        Box("Base", lt, new Vector3(0f, 0.45f, 0f), new Vector3(0.3f, 0.9f, 0.3f), M["WagonDark"]);
        var pivot = new GameObject("Pivot").transform;
        pivot.SetParent(lt, false);
        pivot.localPosition = new Vector3(0f, 0.9f, 0f);
        Box("Handle", pivot, new Vector3(0f, 0.35f, 0f), new Vector3(0.07f, 0.7f, 0.07f), M["Lever"], false);
        Box("Knob", pivot, new Vector3(0f, 0.72f, 0f), new Vector3(0.14f, 0.14f, 0.14f), M["Lever"], false);

        // Kolay nişan için büyük tetikleyici
        var bc = lever.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.center = new Vector3(0f, 1f, 0f);
        bc.size = new Vector3(0.6f, 1.6f, 0.6f);

        var tl = lever.AddComponent<TrainLever>();
        tl.handle = pivot;
    }

    static Wagon BuildWagon(Transform parent, float zFront, float len, int index, WagonType type)
    {
        var go = new GameObject($"Wagon_{index + 1}_{type}");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0f, zFront - len / 2f);
        var t = go.transform;
        float half = len / 2f;

        var w = go.AddComponent<Wagon>();
        w.type = type;
        w.index = index;

        Box("Floor", t, new Vector3(0f, FloorY - 0.15f, 0f), new Vector3(Width, 0.3f, len), M["Floor"]);
        Box("Roof", t, new Vector3(0f, FloorY + WallH + T / 2f, 0f), new Vector3(Width + 0.25f, T, len + 0.1f), M["Roof"]);

        foreach (float s in new[] { -1f, 1f })
        {
            float x = s * (Width / 2f - T / 2f);
            SideWall(t, x, -half, -DoorW / 2f, M["WagonBody"]);
            SideWall(t, x, DoorW / 2f, half, M["WagonBody"]);
            Box("DoorTop", t, new Vector3(x, FloorY + DoorH + (WallH - DoorH) / 2f, 0f), new Vector3(T, WallH - DoorH, DoorW), M["WagonBody"]);
            Box("Stripe", t, new Vector3(s * (Width / 2f + 0.13f), FloorY + WallH - 0.05f, 0f), new Vector3(0.05f, 0.2f, len), M["Stripe_" + type], false);
        }
        EndWall(t, half - T / 2f, M["WagonBody"]);
        EndWall(t, -half + T / 2f, M["WagonBody"]);

        Undercarriage(t, len);

        // Banklar + yolcular
        var rng = new System.Random(77 + index);
        for (float bz = -half + 1.4f; bz <= half - 1.4f; bz += 2.2f)
        {
            if (Mathf.Abs(bz) < 1.3f) continue; // yan kapının önü boş
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Bench", t, new Vector3(s * 1.05f, FloorY + 0.25f, bz), new Vector3(0.7f, 0.5f, 1.4f), M["Wood"]);
                if (rng.NextDouble() < 0.55)
                    Passenger(t, new Vector3(s * 1.05f, FloorY + 0.5f, bz + (float)(rng.NextDouble() - 0.5) * 0.6f));
            }
        }

        // Lamba
        Box("Bulb", t, new Vector3(0f, FloorY + WallH - 0.1f, 0f), new Vector3(0.25f, 0.12f, 0.25f), M["Glow"], false);
        PointLight(t, new Vector3(0f, FloorY + WallH - 0.35f, 0f), new Color(1f, 0.72f, 0.42f), 9f, 1.4f);

        BuildLadder(t, -half - 0.06f);
        return w;
    }

    /// <summary>Pencereli yan duvar parçası (z0..z1).</summary>
    static void SideWall(Transform t, float x, float z0, float z1, Material m)
    {
        float len = z1 - z0;
        float zc = (z0 + z1) / 2f;
        const float lowTop = 1f, highBottom = 1.95f, pillarW = 0.5f;

        Box("WallLow", t, new Vector3(x, FloorY + lowTop / 2f, zc), new Vector3(T, lowTop, len), m);
        Box("WallHigh", t, new Vector3(x, FloorY + (highBottom + WallH) / 2f, zc), new Vector3(T, WallH - highBottom, len), m);

        int n = Mathf.Max(2, Mathf.RoundToInt(len / 1.9f) + 1);
        for (int k = 0; k < n; k++)
        {
            float pz = Mathf.Lerp(z0 + pillarW / 2f, z1 - pillarW / 2f, (float)k / (n - 1));
            Box("Pillar", t, new Vector3(x, FloorY + (lowTop + highBottom) / 2f, pz), new Vector3(T, highBottom - lowTop, pillarW), m);
        }
    }

    /// <summary>Ortasında kapı olan uç duvar.</summary>
    static void EndWall(Transform t, float z, Material m)
    {
        float side = (Width - DoorW) / 2f;
        Box("EndL", t, new Vector3(-(DoorW / 2f + side / 2f), FloorY + WallH / 2f, z), new Vector3(side, WallH, T), m);
        Box("EndR", t, new Vector3(DoorW / 2f + side / 2f, FloorY + WallH / 2f, z), new Vector3(side, WallH, T), m);
        Box("EndTop", t, new Vector3(0f, FloorY + DoorH + (WallH - DoorH) / 2f, z), new Vector3(DoorW, WallH - DoorH, T), m);
    }

    static void Undercarriage(Transform t, float len)
    {
        Box("Frame", t, new Vector3(0f, 0.84f, 0f), new Vector3(Width - 0.5f, 0.12f, len - 0.6f), M["WagonDark"], false);
        foreach (float bz in new[] { -len / 2f + 2f, len / 2f - 2f })
        {
            Box("Bogie", t, new Vector3(0f, 0.72f, bz), new Vector3(1.9f, 0.3f, 2.2f), M["WagonDark"], false);
            foreach (float wz in new[] { bz - 0.75f, bz + 0.75f })
                foreach (float s in new[] { -1f, 1f })
                    Cyl("Wheel", t, new Vector3(s * 0.72f, 0.8f, wz), new Vector3(0f, 0f, 90f), 0.9f, 0.12f, M["Rail"], false);
        }
    }

    static void Passenger(Transform t, Vector3 seat)
    {
        var p = new GameObject("Passenger").transform;
        p.SetParent(t, false);
        p.localPosition = seat;
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(p, false);
        body.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        body.transform.localScale = new Vector3(0.45f, 0.4f, 0.4f);
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.GetComponent<Renderer>().sharedMaterial = M["Passenger"];
        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head";
        head.transform.SetParent(p, false);
        head.transform.localPosition = new Vector3(0f, 0.95f, 0f);
        head.transform.localScale = Vector3.one * 0.28f;
        Object.DestroyImmediate(head.GetComponent<Collider>());
        head.GetComponent<Renderer>().sharedMaterial = M["Passenger"];
    }

    /// <summary>Vagonun arka duvarının dışına (aradaki boşluğa bakan) merdiven.</summary>
    static void BuildLadder(Transform t, float zOut)
    {
        var lad = new GameObject("Ladder");
        lad.transform.SetParent(t, false);
        lad.transform.localPosition = new Vector3(0.9f, 0f, zOut);
        var lt = lad.transform;

        float top = FloorY + WallH + 0.7f;
        float h = top - FloorY;
        foreach (float s in new[] { -0.22f, 0.22f })
            Box("Rail", lt, new Vector3(s, FloorY + h / 2f, -0.04f), new Vector3(0.05f, h, 0.05f), M["Ladder"], false);
        for (float y = FloorY + 0.35f; y < top - 0.2f; y += 0.35f)
            Box("Rung", lt, new Vector3(0f, y, -0.04f), new Vector3(0.44f, 0.04f, 0.04f), M["Ladder"], false);

        var bc = lad.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.center = new Vector3(0f, FloorY + (WallH + 1.3f) / 2f, -0.3f);
        bc.size = new Vector3(0.6f, WallH + 1.3f, 0.7f);
        lad.AddComponent<Ladder>();
    }

    static void BuildCoupling(Transform parent, float zTop, float gap)
    {
        var c = new GameObject("Coupling");
        c.transform.SetParent(parent, false);
        c.transform.localPosition = new Vector3(0f, 0f, zTop - gap / 2f);
        var t = c.transform;
        Box("Plate", t, new Vector3(0f, FloorY - 0.1f, 0f), new Vector3(2.8f, 0.2f, gap + 0.2f), M["WagonDark"]);
        foreach (float s in new[] { -1f, 1f })
            Box("Railing", t, new Vector3(s * 1.38f, FloorY + 0.5f, 0f), new Vector3(0.06f, 1f, gap), M["Ladder"]);
        Box("Coupler", t, new Vector3(0f, 0.85f, 0f), new Vector3(0.3f, 0.25f, gap + 0.4f), M["WagonDark"], false);
    }

    static void BuildRearPlatform(Transform parent, float zTop, float len)
    {
        var r = new GameObject("RearPlatform");
        r.transform.SetParent(parent, false);
        r.transform.localPosition = new Vector3(0f, 0f, zTop - len / 2f);
        var t = r.transform;
        Box("Plate", t, new Vector3(0f, FloorY - 0.1f, 0f), new Vector3(Width, 0.2f, len), M["WagonDark"]);
        foreach (float s in new[] { -1f, 1f })
            Box("Railing", t, new Vector3(s * (Width / 2f - 0.03f), FloorY + 0.5f, 0f), new Vector3(0.06f, 1f, len), M["Ladder"]);
        Box("RailingBack", t, new Vector3(0f, FloorY + 0.5f, -len / 2f + 0.03f), new Vector3(Width, 1f, 0.06f), M["Ladder"]);
        foreach (float s in new[] { -1f, 1f })
            Box("TailLight", t, new Vector3(s * 1.2f, FloorY - 0.25f, -len / 2f - 0.02f), new Vector3(0.2f, 0.2f, 0.05f), M["TailLight"], false);
        PointLight(t, new Vector3(0f, FloorY + 0.3f, -len / 2f - 0.5f), new Color(1f, 0.1f, 0.05f), 6f, 1f);
    }

    // ---------------------------------------------------------------------
    // İSTASYON (sağ tarafta platform, x 1.8 .. 7.8)
    // ---------------------------------------------------------------------
    static GameObject BuildStationPrefab()
    {
        var root = new GameObject("Station");
        var st = root.AddComponent<Station>();
        st.platformLength = 100f;
        var rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        var t = root.transform;

        Box("Platform", t, new Vector3(4.8f, 0.5f, 0f), new Vector3(6f, 1f, 100f), M["Platform"]);
        Box("EdgeLine", t, new Vector3(2.0f, 1.005f, 0f), new Vector3(0.25f, 0.01f, 100f), M["Lever"], false);

        // Sundurma
        foreach (float pz in new[] { -12f, -4f, 4f, 12f })
            Box("Post", t, new Vector3(6.9f, 2.5f, pz), new Vector3(0.2f, 3f, 0.2f), M["Wood"]);
        Box("ShelterRoof", t, new Vector3(5.6f, 4.05f, 0f), new Vector3(3.6f, 0.15f, 28f), M["Roof"]);
        Box("Bench", t, new Vector3(6.4f, 1.25f, 0f), new Vector3(0.6f, 0.5f, 4f), M["Wood"]);

        // Bina
        Box("Building", t, new Vector3(12.5f, 2.5f, 8f), new Vector3(8f, 5f, 14f), M["Building"]);
        Box("BuildingRoof", t, new Vector3(12.5f, 5.15f, 8f), new Vector3(8.6f, 0.3f, 14.6f), M["Roof"]);
        Box("Door", t, new Vector3(8.47f, 1.1f, 8f), new Vector3(0.05f, 2.2f, 1.4f), M["WagonDark"], false);
        Box("Window1", t, new Vector3(8.47f, 3f, 3.5f), new Vector3(0.05f, 1f, 1.4f), M["Glow"], false);
        Box("Window2", t, new Vector3(8.47f, 3f, 12.5f), new Vector3(0.05f, 1f, 1.4f), M["WagonDark"], false);

        // Lamba direkleri
        foreach (float lz in new[] { -35f, 0f, 35f })
        {
            Cyl("LampPole", t, new Vector3(2.7f, 3f, lz), Vector3.zero, 0.15f, 4f, M["WagonDark"], true);
            Box("LampHead", t, new Vector3(2.7f, 5.05f, lz), new Vector3(0.5f, 0.15f, 0.5f), M["Glow"], false);
            PointLight(t, new Vector3(2.7f, 4.7f, lz), new Color(1f, 0.78f, 0.5f), 15f, 2.2f);
        }

        // Kasalar (4. aşamada toplanabilir ganimet olacak)
        var crates = new[]
        {
            new Vector3(6.5f, 1.45f, -25f), new Vector3(7.2f, 1.45f, -23.8f), new Vector3(6.8f, 2.35f, -24.4f),
            new Vector3(5.5f, 1.45f, 22f), new Vector3(7f, 1.45f, 30f), new Vector3(3.6f, 1.45f, -42f)
        };
        foreach (var c in crates) Box("Crate", t, c, Vector3.one * 0.9f, M["Wood"]);

        // Tabela
        Box("SignPostA", t, new Vector3(7.4f, 2.2f, -19.5f), new Vector3(0.12f, 2.4f, 0.12f), M["Wood"]);
        Box("SignPostB", t, new Vector3(7.4f, 2.2f, -16.5f), new Vector3(0.12f, 2.4f, 0.12f), M["Wood"]);
        Box("SignBoard", t, new Vector3(7.4f, 3.3f, -18f), new Vector3(0.1f, 0.8f, 3.4f), M["Building"]);

        return SavePrefab(root, StationPath);
    }

    // ---------------------------------------------------------------------
    // RAY PARÇASI (kayan dünya)
    // ---------------------------------------------------------------------
    static GameObject trackTileCache;
    static bool trackTileChecked;

    /// <summary>40 m'lik Blender ray parçası (balast, traversler, raylar). Yoksa eski kutular kullanılır.</summary>
    static GameObject TrackTileModel()
    {
        if (trackTileChecked) return trackTileCache;
        trackTileChecked = true;
        string path = $"{ExteriorDir}/Ext_TrackTile.fbx";
        if (Load(path) == null) return null;
        SetupImportMats(path, new (string name, Color c, float metal, float smooth)[]
        {
            ("XBallast", new Color(0.17f, 0.165f, 0.155f), 0f, 0.05f),
            ("XStone", new Color(0.28f, 0.27f, 0.25f), 0f, 0.1f),
            ("XSleeper", new Color(0.2f, 0.13f, 0.08f), 0f, 0.1f),
            ("XSleeperDark", new Color(0.1f, 0.07f, 0.05f), 0f, 0.1f),
            ("XRailBody", new Color(0.3f, 0.17f, 0.09f), 0.5f, 0.2f),
            ("XRailTop", new Color(0.6f, 0.6f, 0.62f), 0.95f, 0.75f),
            ("XIron", new Color(0.1f, 0.1f, 0.11f), 0.75f, 0.45f),
            ("XSteel", new Color(0.42f, 0.41f, 0.4f), 0.9f, 0.55f),
        }, "Ext");
        trackTileCache = Load(path);
        return trackTileCache;
    }

    static Transform BuildTile(Transform parent, int i, float L)
    {
        var tile = new GameObject("Tile_" + i).transform;
        tile.SetParent(parent, false);
        tile.localPosition = new Vector3(0f, 0f, i * L);

        var trackModel = Mathf.Approximately(L, 40f) ? TrackTileModel() : null;
        if (trackModel != null)
            AddModel(trackModel, tile, "Model_Track", Vector3.zero, Quaternion.identity, Vector3.one); // Blender: exterior.py
        else
        {
            Box("Ballast", tile, new Vector3(0f, 0.1f, 0f), new Vector3(3.4f, 0.2f, L), M["Ballast"], false);
            foreach (float s in new[] { -1f, 1f })
                Box("Rail", tile, new Vector3(s * 0.72f, 0.275f, 0f), new Vector3(0.08f, 0.15f, L), M["Rail"], false);
            for (int k = 0; k < (int)L; k++)
                Box("Sleeper", tile, new Vector3(0f, 0.22f, -L / 2f + 0.5f + k), new Vector3(2.4f, 0.08f, 0.25f), M["Sleeper"], false);
        }

        var rng = new System.Random(1234 + i * 31);

        // Telgraf direği
        Cyl("Pole", tile, new Vector3(-4.5f, 3.5f, 0f), Vector3.zero, 0.25f, 7f, M["Wood"], false);
        Box("Cross", tile, new Vector3(-4.5f, 6.6f, 0f), new Vector3(1.6f, 0.12f, 0.12f), M["Wood"], false);

        // Kuru ağaçlar (sağ taraf istasyon binasıyla çakışmasın diye uzakta)
        int trees = 1 + rng.Next(4);
        for (int k = 0; k < trees; k++)
        {
            bool left = rng.Next(2) == 0;
            float x = left ? -(10f + (float)rng.NextDouble() * 42f) : 18f + (float)rng.NextDouble() * 35f;
            float z = ((float)rng.NextDouble() - 0.5f) * L;
            float h = 4f + (float)rng.NextDouble() * 5f;
            // Dik kuru ağaç modelleri (Quaternius, CC0). Yatık kütükler kaldırıldı.
            bool birch = rng.Next(2) == 0;
            float tyaw = (float)rng.NextDouble() * 360f;
            int variant = 1 + rng.Next(10);
            float th = birch ? h + 2f : h + 1f;
            // Ağaçlar kaldırıldı (kullanıcı isteği). Tohum sırası bozulmasın diye değerler yine çekiliyor.
            if (EnableTrees && PlaceTree(birch ? "DeadBirch_" + variant : "DeadTree_" + variant, tile, new Vector3(x, 0f, z), th, tyaw, birch) == null)
                DeadTree(tile, new Vector3(x, 0f, z), h, rng);
        }

        // Kayalar
        int rocks = rng.Next(3);
        for (int k = 0; k < rocks; k++)
        {
            bool left = rng.Next(2) == 0;
            float x = left ? -(5f + (float)rng.NextDouble() * 35f) : 18f + (float)rng.NextDouble() * 25f;
            float sc = 0.6f + (float)rng.NextDouble() * 1.6f;
            float rz = ((float)rng.NextDouble() - 0.5f) * L;
            float ryaw = (float)rng.NextDouble() * 360f;
            string rockId = k == 0 ? "boulder_01" : "rock_07";
            if (PlaceModel(rockId, tile, new Vector3(x, 0f, rz), sc * 1.3f, false, ryaw) == null)
            {
                var rock = Box("Rock", tile, new Vector3(x, sc * 0.3f, rz), new Vector3(sc, sc * 0.7f, sc * 1.2f), M["Rock"], false);
                rock.transform.localRotation = Quaternion.Euler(15f, ryaw, 10f);
            }
        }

        // Hurda araba
        if (i % 5 == 2)
        {
            var car = new GameObject("Wreck").transform;
            car.SetParent(tile, false);
            car.localPosition = new Vector3(-(8f + (float)rng.NextDouble() * 10f), 0f, ((float)rng.NextDouble() - 0.5f) * L * 0.6f);
            car.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 8f);
            if (PlaceModel("covered_car", car, Vector3.zero, 4.3f, false, 0f) == null)
            {
                Box("Hull", car, new Vector3(0f, 0.6f, 0f), new Vector3(1.9f, 0.9f, 4.2f), M["WagonBody"], false);
                Box("Cabin", car, new Vector3(0f, 1.3f, -0.3f), new Vector3(1.7f, 0.6f, 2f), M["WagonDark"], false);
            }
        }

        // Kütük / varil
        if (i % 3 == 1)
            PlaceModel(i % 2 == 0 ? "tree_stump_01" : "barrel_03", tile,
                new Vector3(-(5.5f + (float)rng.NextDouble() * 6f), 0f, ((float)rng.NextDouble() - 0.5f) * L), 1.0f, true, (float)rng.NextDouble() * 360f);

        // Yıkık duvar
        if (i % 7 == 4)
            Box("RuinWall", tile, new Vector3(-20f, 1.5f, 5f), new Vector3(0.5f, 3f, 8f), M["Building"], false);

        ApplyBoxUV(tile);
        return tile;
    }

    // ---------------- Dik kuru ağaçlar (Quaternius LowPoly Textured Trees, CC0) ----------------
    const string TreeDir = ArtDir + "/Trees";
    static readonly bool EnableTrees = false; // ağaç istenirse true yap

    static Material TreeMat(bool birch)
    {
        string name = birch ? "Tree_DeadBirch" : "Tree_Dead";
        string mp = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, mp);
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TreeDir}/{(birch ? "Birch_Bark_Dead" : "Bark_Dead")}.png");
        if (tex != null) m.SetTexture("_BaseMap", tex);
        // kıyamet sonrası: kurum kaplı, soluk
        m.SetColor("_BaseColor", birch ? new Color(0.45f, 0.44f, 0.42f) : new Color(0.38f, 0.34f, 0.31f));
        m.SetFloat("_Smoothness", 0.05f);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Ağacı tam dik yerleştirir: hedef boya ölçekler, gövde dibini yere oturtup biraz gömer.</summary>
    static GameObject PlaceTree(string id, Transform parent, Vector3 localPos, float height, float yaw, bool birch)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{TreeDir}/{id}.fbx");
        if (asset == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        go.name = "Tree_" + id;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one;

        var mat = TreeMat(birch);
        var rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) { Object.DestroyImmediate(go); return null; }
        foreach (var r in rends)
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        Bounds b = MeshWorldBounds(go);
        float k = height / Mathf.Max(0.001f, b.size.y) / Mathf.Max(0.001f, parent.lossyScale.x);
        go.transform.localScale = go.transform.localScale * k;

        // Gövde dibi: en alttaki noktalar (dallar yana yayılsa da gövde orijinde)
        b = MeshWorldBounds(go);
        Vector3 want = parent.TransformPoint(localPos);
        go.transform.position += new Vector3(want.x - go.transform.position.x, want.y - b.min.y - height * 0.02f, want.z - go.transform.position.z);
        return go;
    }

    static void DeadTree(Transform p, Vector3 pos, float h, System.Random rng)
    {
        var tr = new GameObject("DeadTree").transform;
        tr.SetParent(p, false);
        tr.localPosition = pos;
        tr.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 10f);

        float d = 0.25f + (float)rng.NextDouble() * 0.25f;
        Cyl("Trunk", tr, new Vector3(0f, h / 2f, 0f), Vector3.zero, d, h, M["Tree"], false);

        int branches = 2 + rng.Next(3);
        for (int k = 0; k < branches; k++)
        {
            float y = h * (0.45f + (float)rng.NextDouble() * 0.45f);
            float bl = 1f + (float)rng.NextDouble() * 2f;
            var q = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * Quaternion.Euler(0f, 0f, 40f + (float)rng.NextDouble() * 30f);
            var br = Cyl("Branch", tr, Vector3.zero, Vector3.zero, d * 0.4f, bl, M["Tree"], false);
            br.transform.localRotation = q;
            br.transform.localPosition = new Vector3(0f, y, 0f) + q * Vector3.up * (bl / 2f);
        }
    }

    // =====================================================================
    // Yardımcılar
    // =====================================================================
    static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject Cyl(string name, Transform parent, Vector3 localPos, Vector3 euler, float diameter, float length, Material mat, bool collider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = new Vector3(diameter, length / 2f, diameter);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static Light PointLight(Transform parent, Vector3 localPos, Color color, float range, float intensity)
    {
        var go = new GameObject("PointLight");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        return l;
    }

    static GameObject SavePrefab(GameObject root, string path)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static bool Exists(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
    static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        string name = path.Substring(slash + 1);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    // =====================================================================
    // KARAKTERLER: Quaternius "Animated Human" (oyuncu/bot) + "Wolf" (yaratık), CC0
    // =====================================================================
    const string CharDir = ArtDir + "/Characters";
    const string HumanFbx = CharDir + "/Human.fbx";
    const string WolfFbx = CharDir + "/Wolf.fbx";

    static readonly string[] HumanLoops = { "Idle", "Walk", "Run", "Working" };
    static readonly string[] WolfLoops = { "Idle", "Walking" };

    static string ClipShort(string n)
    {
        int i = n.LastIndexOf('|');
        return i >= 0 ? n.Substring(i + 1) : n;
    }

    /// <summary>FBX içe aktarma: Generic animasyon, döngüler, okunabilir mesh.</summary>
    static void SetupCharacterImport(string path, string[] loops, bool keepMaterials = false)
    {
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp == null) return;
        bool changed = false;
        if (imp.animationType != ModelImporterAnimationType.Generic) { imp.animationType = ModelImporterAnimationType.Generic; changed = true; }
        if (!imp.importAnimation) { imp.importAnimation = true; changed = true; }
        if (!imp.bakeAxisConversion) { imp.bakeAxisConversion = true; changed = true; }
        if (!imp.isReadable) { imp.isReadable = true; changed = true; }
        var wantMat = keepMaterials ? ModelImporterMaterialImportMode.ImportViaMaterialDescription : ModelImporterMaterialImportMode.None;
        if (imp.materialImportMode != wantMat) { imp.materialImportMode = wantMat; changed = true; }

        var clips = imp.clipAnimations;
        if (clips == null || clips.Length == 0) clips = imp.defaultClipAnimations;
        foreach (var c in clips)
        {
            bool loop = System.Array.IndexOf(loops, ClipShort(c.name)) >= 0;
            if (c.loopTime != loop) { c.loopTime = loop; changed = true; }
            if (c.keepOriginalPositionY == false && loop) { c.keepOriginalPositionY = true; changed = true; }
        }
        if (changed)
        {
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
        }
    }

    static AnimationClip FindClip(string fbx, string shortName)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
            if (o is AnimationClip c && !c.name.StartsWith("__preview__") && ClipShort(c.name) == shortName)
                return c;
        return null;
    }

    static RuntimeAnimatorController BuildHumanController()
    {
        string path = CharDir + "/HumanAnimator.controller";
        var existing = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
        if (existing != null) return existing;

        var idle = FindClip(HumanFbx, "Idle");
        var walk = FindClip(HumanFbx, "Walk");
        var run = FindClip(HumanFbx, "Run");
        var work = FindClip(HumanFbx, "Working");
        var punch = FindClip(HumanFbx, "Punch");
        var death = FindClip(HumanFbx, "Death");
        if (idle == null || walk == null) { Debug.LogWarning("BRAKEMAN: Human animasyonları bulunamadı."); return null; }

        var ac = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter("Working", AnimatorControllerParameterType.Bool);
        ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);
        ac.AddParameter("Punch", AnimatorControllerParameterType.Trigger);
        var sm = ac.layers[0].stateMachine;

        var loco = ac.CreateBlendTreeInController("Locomotion", out var tree);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 3f);
        tree.AddChild(run != null ? run : walk, 6.5f);
        sm.defaultState = loco;

        UnityEditor.Animations.AnimatorState workS = null;
        if (work != null)
        {
            workS = sm.AddState("Working");
            workS.motion = work;
            var t1 = loco.AddTransition(workS);
            t1.hasExitTime = false; t1.duration = 0.2f;
            t1.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Working");
            var t2 = workS.AddTransition(loco);
            t2.hasExitTime = false; t2.duration = 0.2f;
            t2.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0, "Working");
        }
        if (punch != null)
        {
            var p = sm.AddState("Punch");
            p.motion = punch;
            p.speed = 1.6f;
            var t = sm.AddAnyStateTransition(p);
            t.hasExitTime = false; t.duration = 0.05f; t.canTransitionToSelf = true;
            t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Punch");
            t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0, "Dead");
            var back = p.AddTransition(loco);
            back.hasExitTime = true; back.exitTime = 0.85f; back.duration = 0.15f;
        }
        if (death != null)
        {
            var d = sm.AddState("Death");
            d.motion = death;
            var t = sm.AddAnyStateTransition(d);
            t.hasExitTime = false; t.duration = 0.1f; t.canTransitionToSelf = false;
            t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Dead");
            var back = d.AddTransition(loco);
            back.hasExitTime = false; back.duration = 0.2f;
            back.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0, "Dead");
        }
        AssetDatabase.SaveAssets();
        return ac;
    }

    static RuntimeAnimatorController BuildWolfController()
    {
        string path = CharDir + "/WolfAnimator.controller";
        var existing = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
        if (existing != null) return existing;
        var idle = FindClip(WolfFbx, "Idle");
        var walk = FindClip(WolfFbx, "Walking");
        if (walk == null) { Debug.LogWarning("BRAKEMAN: Wolf animasyonları bulunamadı."); return null; }

        var ac = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter("AnimSpeed", AnimatorControllerParameterType.Float);
        var sm = ac.layers[0].stateMachine;
        var st = ac.CreateBlendTreeInController("Move", out var tree);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(idle != null ? idle : walk, 0f);
        tree.AddChild(walk, 1f);
        st.speedParameter = "AnimSpeed";
        st.speedParameterActive = true;
        sm.defaultState = st;
        AssetDatabase.SaveAssets();
        return ac;
    }

    static Material[] HumanSkins()
    {
        string[] names = { "ClothedLightSkin", "ClothedDarkSkin", "ClothedLightSkin1", "ClothedDarkSkin1", "ClothedLightSkin2", "ClothedDarkSkin2" };
        var list = new List<Material>();
        foreach (var n in names)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CharDir}/HumanTextures/{n}.png");
            if (tex == null) continue;
            string mp = $"{MatDir}/Human_{n}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, mp);
            }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(0.8f, 0.78f, 0.75f)); // kıyamet sonrası: biraz soluk
            m.SetFloat("_Smoothness", 0.12f);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            list.Add(m);
        }
        return list.ToArray();
    }

    static Material CreatureSkin()
    {
        string mp = MatDir + "/WolfCreature.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", new Color(0.05f, 0.045f, 0.05f));
        m.SetFloat("_Smoothness", 0.35f);
        m.SetFloat("_Metallic", 0f);
        AssetDatabase.CreateAsset(m, mp);
        return m;
    }

    /// <summary>
    /// Modelin ön yönünü tahmin eder: verilen yükseklik bandındaki (alt: ayak parmakları,
    /// üst: kurt başı/kulakları) noktaların ortalaması merkezden hangi yana kaymış.
    /// Dönüş: modeli +Z'ye çevirmek için gereken yaw (0/90/180/270).
    /// </summary>
    static float GuessYaw(GameObject go, bool useTop, float band)
    {
        var pts = new List<Vector3>();
        foreach (var sk in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var baked = new Mesh();
            sk.BakeMesh(baked, true);
            var m = Matrix4x4.TRS(sk.transform.position, sk.transform.rotation, Vector3.one);
            foreach (var v in baked.vertices) pts.Add(go.transform.InverseTransformPoint(m.MultiplyPoint3x4(v)));
            Object.DestroyImmediate(baked);
        }
        if (pts.Count == 0) return 0f;
        float minY = float.MaxValue, maxY = float.MinValue;
        Vector3 c = Vector3.zero;
        foreach (var p in pts) { minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); c += p; }
        c /= pts.Count;
        float h = maxY - minY;
        Vector3 f = Vector3.zero; int n = 0;
        foreach (var p in pts)
        {
            bool inBand = useTop ? p.y > maxY - h * band : p.y < minY + h * band;
            if (inBand) { f += p; n++; }
        }
        if (n == 0) return 0f;
        f /= n;
        Vector3 d = f - c; d.y = 0f;
        if (d.sqrMagnitude < 1e-6f) return 0f;
        float ang = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; // +Z'den sapma
        float snapped = Mathf.Round(ang / 90f) * 90f;
        return -snapped;
    }

    /// <summary>Karakter modelini ekler: boyuna göre ölçekler, tabanı y=0'a, merkezi kökün üstüne oturtur.</summary>
    static GameObject PlaceCharacter(string fbx, Transform parent, float targetSize, bool byHeight, bool yawFromTop, float band, Material[] mats, RuntimeAnimatorController ctrl, float zCenter, string holderName = "Model")
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (asset == null) return null;
        var holder = new GameObject(holderName).transform;
        holder.SetParent(parent, false);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        go.transform.SetParent(holder, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (mats != null)
            {
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = mats[0];
                r.sharedMaterials = arr;
            }
            r.shadowCastingMode = ShadowCastingMode.On;
        }
        foreach (var sk in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) sk.updateWhenOffscreen = true;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        // Yön
        float yaw = GuessYaw(go, yawFromTop, band);
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

        // Ölçek
        Bounds b = MeshWorldBounds(go);
        float size = byHeight ? b.size.y : b.size.z;
        float k = targetSize / Mathf.Max(0.001f, size) / Mathf.Max(0.001f, parent.lossyScale.x);
        go.transform.localScale = Vector3.one * k;

        // Konum
        b = MeshWorldBounds(go);
        Vector3 want = parent.TransformPoint(new Vector3(0f, 0f, zCenter));
        go.transform.position += want - new Vector3(b.center.x, b.min.y, b.center.z);

        var anim = go.GetComponent<Animator>();
        if (anim == null) anim = go.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return holder.gameObject;
    }

    const string UacpDir = CharDir + "/UACP";
    const string UacpAnimSource = UacpDir + "/Worker_Male.fbx";
    /// <summary>Blender'da yapılan eğilme klipleri (Tools/Blender/crouch.py): Crouch_Idle, Crouch_Walk.</summary>
    const string CrouchFbx = CharDir + "/Anims/Crouch.fbx";
    static readonly string[] CrouchLoops = { "Crouch_Idle", "Crouch_Walk" };

    /// <summary>Kontrolcüye "Crouch" parametresi + eğilme blend tree'si ekler (varsa dokunmaz).</summary>
    static void AddCrouchStates(UnityEditor.Animations.AnimatorController ac)
    {
        if (ac == null) return;
        foreach (var prm in ac.parameters) if (prm.name == "Crouch") return;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(CrouchFbx) == null) return;
        SetupCharacterImport(CrouchFbx, CrouchLoops);
        var cIdle = FindClip(CrouchFbx, "Crouch_Idle");
        var cWalk = FindClip(CrouchFbx, "Crouch_Walk");
        if (cIdle == null || cWalk == null) { Debug.LogWarning("BRAKEMAN: eğilme klipleri bulunamadı (Crouch.fbx)."); return; }

        var sm = ac.layers[0].stateMachine;
        UnityEditor.Animations.AnimatorState loco = null;
        foreach (var cs in sm.states) if (cs.state.name == "Locomotion") loco = cs.state;
        if (loco == null) return;

        ac.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
        var crouch = ac.CreateBlendTreeInController("Crouch", out var tree);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(cIdle, 0f);
        tree.AddChild(cWalk, 2.1f);   // eğilerek yürüme (oyuncu 2.1 m/sn)
        tree.AddChild(cWalk, 4.5f);
        var ch = tree.children; ch[2].timeScale = 1.7f; tree.children = ch;
        crouch.speedParameter = "MoveMul";
        crouch.speedParameterActive = true;

        var t1 = loco.AddTransition(crouch);
        t1.hasExitTime = false; t1.duration = 0.18f;
        t1.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Crouch");
        var t2 = crouch.AddTransition(loco);
        t2.hasExitTime = false; t2.duration = 0.2f;
        t2.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0, "Crouch");
        foreach (var cs in sm.states)
        {   // taşırken / çalışırken eğilirse de geçsin
            if (cs.state.name != "Carry" && cs.state.name != "Working") continue;
            var t = cs.state.AddTransition(crouch);
            t.hasExitTime = false; t.duration = 0.2f;
            t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Crouch");
        }
        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
        Debug.Log("BRAKEMAN: eğilme animasyonları kontrolcüye eklendi.");
    }
    static readonly string[] UacpLoops = { "Idle", "Walk", "Run", "Walk_Carry", "Run_Carry", "PickUp" };

    static AnimationClip FirstClip(string fbx, params string[] names)
    {
        foreach (var n in names) { var c = FindClip(fbx, n); if (c != null) return c; }
        return null;
    }

    /// <summary>Tüm UACP karakterleri aynı iskeleti kullanır: tek kontrolcü hepsine yeter.</summary>
    static RuntimeAnimatorController BuildUacpController()
    {
        string path = UacpDir + "/UacpAnimator.controller";
        var existing = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(path);
        if (existing != null)
        {
            bool upToDate = false;
            foreach (var prm in existing.parameters) if (prm.name == "MoveMul") upToDate = true;
            if (upToDate) { AddCrouchStates(existing); return existing; }
            AssetDatabase.DeleteAsset(path); // eski sürüm: yeniden kur
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(UacpAnimSource) == null) return null;

        var idle = FirstClip(UacpAnimSource, "Idle");
        var walk = FirstClip(UacpAnimSource, "Walk");
        var run = FirstClip(UacpAnimSource, "Run");
        var carryWalk = FirstClip(UacpAnimSource, "Walk_Carry");
        var work = FirstClip(UacpAnimSource, "Working", "PickUp");
        var punch = FirstClip(UacpAnimSource, "Punch");
        var shoot = FirstClip(UacpAnimSource, "Shoot_OneHanded");
        var death = FirstClip(UacpAnimSource, "Death", "Defeat");
        if (idle == null || walk == null) { Debug.LogWarning("BRAKEMAN: UACP animasyonları bulunamadı."); return null; }

        var ac = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter("Working", AnimatorControllerParameterType.Bool);
        ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);
        ac.AddParameter("Carry", AnimatorControllerParameterType.Bool);
        ac.AddParameter("Punch", AnimatorControllerParameterType.Trigger);
        ac.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
        ac.AddParameter("MoveMul", AnimatorControllerParameterType.Float);
        var ps = ac.parameters;
        for (int i = 0; i < ps.Length; i++) if (ps[i].name == "MoveMul") ps[i].defaultFloat = 1f;
        ac.parameters = ps;
        var sm = ac.layers[0].stateMachine;

        var loco = ac.CreateBlendTreeInController("Locomotion", out var tree);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 2.2f);   // sakin yürüyüş (bot 2.6 m/sn)
        tree.AddChild(run != null ? run : walk, 5f); // koşu (oyuncu 4.5-7)
        loco.speedParameter = "MoveMul";
        loco.speedParameterActive = true;
        if (run == null)
        {   // koşu yoksa yürüyüşü hızlı oynat
            var ch = tree.children; ch[2].timeScale = 2.2f; tree.children = ch;
        }
        sm.defaultState = loco;

        UnityEditor.Animations.AnimatorState Simple(string name, Motion m, UnityEditor.Animations.AnimatorState from, string param)
        {
            var st = sm.AddState(name);
            st.motion = m;
            var t1 = from.AddTransition(st);
            t1.hasExitTime = false; t1.duration = 0.2f;
            t1.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, param);
            var t2 = st.AddTransition(from);
            t2.hasExitTime = false; t2.duration = 0.2f;
            t2.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0, param);
            return st;
        }

        if (carryWalk != null)
        {
            var carryState = ac.CreateBlendTreeInController("Carry", out var ct);
            ct.blendParameter = "Speed";
            ct.useAutomaticThresholds = false;
            ct.AddChild(idle, 0f);
            ct.AddChild(carryWalk, 2.2f);
            ct.AddChild(carryWalk, 5f);
            carryState.speedParameter = "MoveMul";
            carryState.speedParameterActive = true;
            var ch = ct.children; ch[2].timeScale = 1.8f; ct.children = ch;
            var t1 = loco.AddTransition(carryState);
            t1.hasExitTime = false; t1.duration = 0.2f;
            t1.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Carry");
            var t2 = carryState.AddTransition(loco);
            t2.hasExitTime = false; t2.duration = 0.2f;
            t2.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0, "Carry");
        }
        if (work != null) Simple("Working", work, loco, "Working");

        void OneShot(string name, AnimationClip clip, string trig, float spd)
        {
            if (clip == null) return;
            var st = sm.AddState(name);
            st.motion = clip;
            st.speed = spd;
            var t = sm.AddAnyStateTransition(st);
            t.hasExitTime = false; t.duration = 0.05f; t.canTransitionToSelf = true;
            t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, trig);
            t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0, "Dead");
            var back = st.AddTransition(loco);
            back.hasExitTime = true; back.exitTime = 0.85f; back.duration = 0.15f;
        }
        OneShot("Punch", punch, "Punch", 1.4f);
        OneShot("Shoot", shoot, "Shoot", 1.2f);

        if (death != null)
        {
            var d = sm.AddState("Death");
            d.motion = death;
            var t = sm.AddAnyStateTransition(d);
            t.hasExitTime = false; t.duration = 0.1f; t.canTransitionToSelf = false;
            t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Dead");
            var back = d.AddTransition(loco);
            back.hasExitTime = false; back.duration = 0.2f;
            back.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0, "Dead");
        }
        AddCrouchStates(ac);
        AssetDatabase.SaveAssets();
        return ac;
    }

    static readonly Dictionary<string, Color> SkinTones = new Dictionary<string, Color>
    {
        { "Worker_Male", new Color(0.87f, 0.67f, 0.52f) },
        { "Casual_Bald", new Color(0.55f, 0.38f, 0.27f) },
        { "Worker_Female", new Color(0.93f, 0.76f, 0.63f) },
        { "Soldier_Male", new Color(0.72f, 0.52f, 0.38f) },
        { "Casual_Male", new Color(0.82f, 0.62f, 0.47f) },
        // yolcular: farklı tenler
        { "Casual_Female", new Color(0.95f, 0.78f, 0.66f) },
        { "Casual2_Male", new Color(0.62f, 0.43f, 0.3f) },
        { "Casual2_Female", new Color(0.86f, 0.66f, 0.5f) },
        { "Casual3_Male", new Color(0.42f, 0.28f, 0.2f) },
        { "Casual3_Female", new Color(0.74f, 0.54f, 0.4f) },
        { "OldClassy_Male", new Color(0.9f, 0.74f, 0.64f) },
        { "OldClassy_Female", new Color(0.92f, 0.78f, 0.7f) },
        { "Suit_Male", new Color(0.7f, 0.5f, 0.36f) },
        { "Suit_Female", new Color(0.48f, 0.32f, 0.22f) },
        { "Doctor_Male_Young", new Color(0.85f, 0.66f, 0.52f) },
        { "Doctor_Female_Young", new Color(0.66f, 0.47f, 0.34f) },
        { "Doctor_Male_Old", new Color(0.9f, 0.75f, 0.64f) },
    };

    /// <summary>
    /// UACP karakterlerinin FBX malzemeleri Unity'de siyah geliyordu: renkleri Blender'dan
    /// okunmuş colors.txt'den kendi URP malzemelerimizi yapıp yuva sırasına göre takıyoruz.
    /// Ten rengi karaktere göre seçiliyor (dosyadaki ten rengi bozuk, neredeyse siyah).
    /// </summary>
    static void ApplyUacpColors(GameObject model, string charName)
    {
        string txt = System.IO.Path.Combine(Application.dataPath, "BRAKEMAN/Art/Characters/UACP/colors.txt");
        if (!System.IO.File.Exists(txt)) return;
        var slots = new SortedDictionary<int, (string name, Color c)>();
        foreach (var line in System.IO.File.ReadAllLines(txt))
        {
            if (line.StartsWith("#")) continue;
            var parts = line.Split('|');
            if (parts.Length < 4 || parts[0] != charName) continue;
            var rgb = parts[3].Split(',');
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var lin = new Color(float.Parse(rgb[0], inv), float.Parse(rgb[1], inv), float.Parse(rgb[2], inv));
            slots[int.Parse(parts[1])] = (parts[2], lin.gamma);
        }
        if (slots.Count == 0) return;
        EnsureFolder(MatDir + "/Characters");
        // Unity'deki malzeme sırası Blender'dakiyle aynı olmayabilir: slotu malzeme ADINA göre eşle.
        // Adlar FBX'in kendisinden okunur (sahnedeki kopya daha önce boyanmış olabilir).
        var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{UacpDir}/{charName}.fbx");
        foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Material[] orig = r.sharedMaterials;
            if (src != null)
                foreach (var sr in src.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (sr.name == r.name) { orig = sr.sharedMaterials; break; }
            var mats = new Material[Mathf.Max(r.sharedMaterials.Length, 1)];
            for (int i = 0; i < mats.Length; i++)
            {
                (string name, Color c) sl = ("Slot" + i, Color.gray);
                bool found = false;
                if (i < orig.Length && orig[i] != null)
                {
                    string on = orig[i].name;
                    int dot = on.IndexOf('.'); if (dot > 0) on = on.Substring(0, dot);
                    foreach (var kv in slots)
                        if (string.Equals(kv.Value.name, on, System.StringComparison.OrdinalIgnoreCase)) { sl = kv.Value; found = true; break; }
                }
                if (!found && !slots.TryGetValue(i, out sl)) sl = ("Slot" + i, Color.gray);
                Color c = sl.c;
                if (charName.StartsWith("Zombie")) c = Color.Lerp(c, new Color(0.25f, 0.27f, 0.24f), 0.35f); // çürümüş, soluk
                else if (sl.name == "Skin") c = SkinTones.TryGetValue(charName, out var st) ? st : new Color(0.8f, 0.6f, 0.45f);
                else c = Color.Lerp(c, c * 1.25f, 0.5f); // karanlık sahnede biraz seçilsin
                string mp = $"{MatDir}/Characters/{charName}_{i}_{sl.name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (m == null)
                {
                    m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(m, mp);
                }
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", sl.name == "Helmet" || sl.name == "Hat" ? 0.35f : 0.12f);
                m.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(m);
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }

    /// <summary>NetworkTransform → TrainRelativeSync (tren gerçekten hareket ediyor).</summary>
    static void SwapToTrainSync(GameObject root)
    {
        foreach (var nt in root.GetComponents<Unity.Netcode.Components.NetworkTransform>())
            Object.DestroyImmediate(nt, true);
        Ensure<TrainRelativeSync>(root);
    }

    /// <summary>Player/Bot/Creature prefablarına modelleri ekler (Model zaten varsa dokunmaz).</summary>
    static void UpgradeCharacters()
    {
        SetupCharacterImport(WolfFbx, WolfLoops);
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { UacpDir }))
            SetupCharacterImport(AssetDatabase.GUIDToAssetPath(guid), UacpLoops, true);
        var wolfCtrl = BuildWolfController();

        // Her rolün kendi karakteri (Quaternius Ultimate Animated Character Pack)
        var uacpCtrl = BuildUacpController();
        string[] roleChars = { "Casual_Male", "Worker_Male", "Casual_Bald", "Worker_Female", "Soldier_Male", "Casual2_Male" };
        bool uacpOk = uacpCtrl != null;
        if (uacpOk)
            foreach (var n in roleChars)
                if (AssetDatabase.LoadAssetAtPath<GameObject>($"{UacpDir}/{n}.fbx") == null) uacpOk = false;

        foreach (var path in new[] { PlayerPath, BotPath })
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                SwapToTrainSync(root);
                var ca = Ensure<CharacterAnimator>(root);
                var bcSpeed = root.GetComponent<BotController>();
                if (bcSpeed != null && bcSpeed.moveSpeed > 2.7f) bcSpeed.moveSpeed = 2.6f; // sakin yürüyüş
                if (uacpOk && root.transform.Find("Models") == null)
                {
                    // eski tek tip insan modeli + kapsül gider
                    foreach (var n in new[] { "Model", "Body", "Visor" })
                    {
                        var t = root.transform.Find(n);
                        if (t != null) Object.DestroyImmediate(t.gameObject);
                    }
                    var holder = new GameObject("Models").transform;
                    holder.SetParent(root.transform, false);
                    ca.roleModels = new GameObject[roleChars.Length];
                    for (int i = 0; i < roleChars.Length; i++)
                    {
                        var m = PlaceCharacter($"{UacpDir}/{roleChars[i]}.fbx", holder, 1.8f, true, false, 0.04f, null, uacpCtrl, 0f,
                            "Model_" + ((PlayerRole)i).ToString());
                        if (m != null) m.SetActive(i == 0);
                        ca.roleModels[i] = m;
                    }
                    var rends = holder.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    var pc = root.GetComponent<PlayerController>();
                    if (pc != null) pc.bodyRenderers = System.Array.ConvertAll(rends, r => (Renderer)r);
                    var coal = root.transform.Find("CoalLoad");
                    if (coal != null) coal.localPosition = new Vector3(0f, 1.0f, 0.42f);
                }
                else if (uacpOk && ca.roleModels != null && ca.roleModels.Length < roleChars.Length)
                {
                    // yeni rol(ler) eklendi (Aşçı): eksik karakter modellerini ekle, eskilere dokunma
                    var holder = root.transform.Find("Models");
                    var arr = new GameObject[roleChars.Length];
                    for (int i = 0; i < ca.roleModels.Length; i++) arr[i] = ca.roleModels[i];
                    for (int i = ca.roleModels.Length; i < roleChars.Length; i++)
                    {
                        var m = PlaceCharacter($"{UacpDir}/{roleChars[i]}.fbx", holder, 1.8f, true, false, 0.04f, null, uacpCtrl, 0f,
                            "Model_" + ((PlayerRole)i).ToString());
                        if (m != null) m.SetActive(false);
                        arr[i] = m;
                    }
                    ca.roleModels = arr;
                    var rends = holder.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    var pc = root.GetComponent<PlayerController>();
                    if (pc != null) pc.bodyRenderers = System.Array.ConvertAll(rends, r => (Renderer)r);
                }
                if (ca.roleModels != null)
                    foreach (var rm in ca.roleModels)
                        if (rm != null && rm.transform.childCount > 0)
                        {
                            var inst = rm.transform.GetChild(0).gameObject;
                            var src = PrefabUtility.GetCorrespondingObjectFromSource(inst);
                            ApplyUacpColors(inst, src != null ? src.name : inst.name);
                            var an = inst.GetComponent<Animator>();
                            if (an != null && uacpCtrl != null) an.runtimeAnimatorController = uacpCtrl;
                        }
                if (ca.roleModels != null && ca.roleModels.Length > 0 && ca.roleModels[0] != null)
                    ca.animator = ca.roleModels[0].GetComponentInChildren<Animator>(true);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(WolfFbx) != null)
        {
            var root = PrefabUtility.LoadPrefabContents(CreaturePath);
            try
            {
                SwapToTrainSync(root);
                var cr = Ensure<CreatureAnimator>(root);
                if (root.transform.Find("Model") == null)
                {
                    var skin = CreatureSkin();
                    var model = PlaceCharacter(WolfFbx, root.transform, 1.9f, false, true, 0.12f, new[] { skin }, wolfCtrl, 0.1f);
                    if (model != null)
                    {
                        for (int i = root.transform.childCount - 1; i >= 0; i--)
                        {
                            var c = root.transform.GetChild(i);
                            if (c.name == "Body" || c.name == "Head" || c.name == "Leg" || c.name == "Eye") Object.DestroyImmediate(c.gameObject);
                        }

                        // Kırmızı gözler: başın ön-üst kısmına, kafa kemiğine bağlı
                        Bounds b = MeshWorldBounds(model);
                        Transform head = null;
                        foreach (var t in model.GetComponentsInChildren<Transform>(true))
                            if (t.name.ToLower().Contains("head")) { head = t; break; }
                        float len = b.size.z, hgt = b.size.y;
                        Vector3 eyeCenter = new Vector3(b.center.x, b.max.y - hgt * 0.22f, b.max.z - len * 0.1f);
                        foreach (float s in new[] { -1f, 1f })
                        {
                            var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                            eye.name = "Eye";
                            Object.DestroyImmediate(eye.GetComponent<Collider>());
                            eye.GetComponent<Renderer>().sharedMaterial = M["TailLight"];
                            eye.transform.SetParent(head != null ? head : model.transform, true);
                            eye.transform.position = eyeCenter + new Vector3(s * 0.07f, 0f, 0f);
                            eye.transform.localScale = Vector3.one;
                            float ls = eye.transform.lossyScale.x;
                            eye.transform.localScale = Vector3.one * (0.065f / Mathf.Max(0.0001f, ls));
                        }
                        var glow = root.transform.Find("EyeGlow");
                        if (glow != null)
                        {
                            glow.SetParent(head != null ? head : model.transform, true);
                            glow.position = eyeCenter + new Vector3(0f, 0f, 0.2f);
                        }
                        cr.model = model.transform;
                    }
                }
                cr.animator = root.GetComponentInChildren<Animator>(true);
                if (cr.model == null) { var m = root.transform.Find("Model"); if (m != null) cr.model = m; }
                var wolfT = root.transform.Find("Model");
                if (wolfT != null) cr.wolfModel = wolfT.gameObject;

                // Zombiler (UACP Zombie_Male / Zombie_Female): aynı prefabda, tür ağdan seçilir
                string[] zNames = { "Zombie_Male", "Zombie_Female" };
                if (uacpCtrl != null && root.transform.Find("ZombieModels") == null
                    && AssetDatabase.LoadAssetAtPath<GameObject>($"{UacpDir}/Zombie_Male.fbx") != null)
                {
                    var zh = new GameObject("ZombieModels").transform;
                    zh.SetParent(root.transform, false);
                    var list = new List<GameObject>();
                    foreach (var zn in zNames)
                    {
                        var zm = PlaceCharacter($"{UacpDir}/{zn}.fbx", zh, 1.85f, true, false, 0.04f, null, uacpCtrl, 0f, "Model_" + zn);
                        if (zm == null) continue;
                        zm.SetActive(false);
                        list.Add(zm);
                    }
                    cr.zombieModels = list.ToArray();
                }
                var zRoot = root.transform.Find("ZombieModels");
                if (zRoot != null)
                {
                    foreach (Transform zm in zRoot)
                        if (zm.childCount > 0)
                        {
                            var inst = zm.GetChild(0).gameObject;
                            var src = PrefabUtility.GetCorrespondingObjectFromSource(inst);
                            ApplyUacpColors(inst, src != null ? src.name : inst.name);
                            var an = inst.GetComponent<Animator>();
                            if (an != null && uacpCtrl != null) an.runtimeAnimatorController = uacpCtrl;
                        }
                    if (cr.zombieModels == null || cr.zombieModels.Length == 0)
                    {
                        var list = new List<GameObject>();
                        foreach (Transform zm in zRoot) list.Add(zm.gameObject);
                        cr.zombieModels = list.ToArray();
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, CreaturePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
    }
}
