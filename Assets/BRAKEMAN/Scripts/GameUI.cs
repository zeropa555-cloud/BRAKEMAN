// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.cs
// Mekanik: Bütün arayüz kodla kurulur: ana menü, ayarlar, rol seçme lobisi, HUD, duraklatma,
//          atölye, oyun sonu.
// Neden:   Takımda sahne çakışması olmadan arayüzü kodda tutmak için; bu dosya her karede ekranları
//          günceller.
// ============================================================================

using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Bütün arayüz kodla kurulur (UiKit ile): ana menü, ayarlar, rol seçme lobisi,
/// oyun içi HUD, duraklatma, atölye ve oyun sonu ekranları.
/// Kurulum GameUI.Build.cs'te; bu dosya her karede ekranları günceller.
/// </summary>
public partial class GameUI : MonoBehaviour
{
    public static bool InputBlocked { get; private set; } = true;
    static GameUI instance;

    /// <summary>Atölye tezgahından çağrılır.</summary>
    public static void OpenUpgrades()
    {
        if (instance != null) instance.upgradesOpen = true;
    }

    bool upgradesOpen, paused, settingsOpen;
    float hudSince = -1f;
    float stationTime;
    Transform menuCam;
    float menuAngle;
    string lastStatus;
    float statusSince;

    GameObject canvasRoot;

    /// <summary>Intro oynarken bütün arayüz gizlenir.</summary>
    public static void SetHidden(bool hidden)
    {
        if (instance != null && instance.canvasRoot != null) instance.canvasRoot.SetActive(!hidden);
    }

    void Awake()
    {
        instance = this;
        GameSettings.Load();
        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        BuildUI();
    }

    void Start()
    {
        var mc = GameObject.Find("MenuCamera");
        if (mc != null) menuCam = mc.transform;
    }

    // ======================= Döngü =======================

    void Update()
    {
        if (IntroDirector.Playing) return;   // açılış sahnesi sürerken menü tuşları çalışmasın
        var nm = NetworkManager.Singleton;
        var net = BrakemanNetwork.Instance;
        var rm = RoleManager.Instance;
        bool listening = nm != null && nm.IsListening;
        bool inGame = listening && PlayerController.Local != null;
        bool inLobby = inGame && (rm == null || rm.Phase.Value == GamePhase.Lobby);
        bool ended = inGame && rm != null && rm.Phase.Value == GamePhase.Bitti;
        bool playing = inGame && !inLobby && !ended;
        var kb = Keyboard.current;
        bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;

        var tcNow = TrainController.Instance;
        if (!playing || tcNow == null || !tcNow.IsAtStation(out _)) { upgradesOpen = false; shopOpen = false; }
        if (!playing && cookDish != Dish.Yok) CancelCook();

        if (esc && settingsOpen) { settingsOpen = false; esc = false; }
        if (esc && howOpen) { howOpen = false; esc = false; }
        if (esc && achOpen) { achOpen = false; esc = false; }
        UpdateMenuExtras(inGame, inLobby, nm, rm);
        UpdateAchievements(inGame, inGame && !inLobby && !ended, ended);
        HandleMapInput(playing, kb != null && kb.mKey.wasPressedThisFrame && !devOpen);
        HandleDevInput(playing, kb, esc);
        if (HandlePhoto(playing, kb, esc)) esc = false;
        UpdateTraitor(inLobby, playing, kb, ref esc);
        UpdateTutorial(playing);
        if (!playing) paused = false;
        else if (esc)
        {
            if (cookDish != Dish.Yok) { CancelCook(); PlayerController.Local?.ShowNotice("Pişirme bırakıldı", 1.5f); }
            else if (devOpen) devOpen = false;
            else if (lootBigOpen) lootBigOpen = false;
            else if (mapOpen) mapOpen = false;
            else if (upgradesOpen) upgradesOpen = false;
            else if (shopOpen) shopOpen = false;
            else paused = !paused;
            esc = false;
        }

        menuPanel.SetActive(!inGame);
        howPanel.SetActive(howOpen && !inGame);
        lobbyPanel.SetActive(inLobby);
        hudRoot.SetActive(playing);
        if (!playing) hudSince = -1f;
        pausePanel.SetActive(playing && paused && !settingsOpen);
        endPanel.SetActive(ended);
        upgradePanel.SetActive(playing && upgradesOpen && !paused && !devOpen);
        shopPanel.SetActive(playing && shopOpen && !paused && !upgradesOpen && !devOpen);
        mapPanel.SetActive(playing && mapOpen && !paused && !upgradesOpen && !devOpen);
        devPanel.SetActive(playing && devOpen && !paused);
        settingsPanel.SetActive(settingsOpen && (!inGame || (playing && paused)));
        if (!settingsPanel.activeSelf) settingsOpen = false;
        dimmer.SetActive(inLobby || ended || (playing && (paused || upgradesOpen || shopOpen || mapOpen || devOpen || lootBigOpen)) || settingsOpen);

        bool cooking = cookDish != Dish.Yok;
        InputBlocked = !playing || paused || upgradesOpen || shopOpen || settingsOpen || mapPanel.activeSelf || devPanel.activeSelf || cooking || lootBig.activeSelf || VoteUiBlocking;
        bool cursorFree = InputBlocked && !(cooking && !paused && !upgradesOpen && !shopOpen && !settingsOpen && !mapPanel.activeSelf && !devPanel.activeSelf && playing);
        // serbest kamera: oyuncu durur, fare kamerayı çevirir (menü açık değilse)
        bool menusOpen = paused || upgradesOpen || shopOpen || settingsOpen || mapPanel.activeSelf || devPanel.activeSelf || VoteUiBlocking;
        if (lootBig.activeSelf && !(paused || upgradesOpen || shopOpen || settingsOpen || devPanel.activeSelf)) cursorFree = false;   // büyük harita: fare kilitli kalsın
        if (DevFreeCam.Active && playing)
        {
            InputBlocked = true;
            if (!menusOpen) cursorFree = false;
        }
        Cursor.lockState = cursorFree ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = cursorFree;

        GameSettings.ApplyToPlayer();

        // Oyun içinde temiz görüntü: gren yok, kenar karartması çok hafif
        grain.enabled = !playing;
        vignette.color = new Color(0f, 0f, 0f, playing ? 0.28f : 0.7f);

        if (!inGame)
        {
            UpdateMenu(net, listening, esc);
            DriftMenuCamera();
        }
        else if (inLobby) UpdateLobby(nm, net, rm);
        else if (ended) UpdateEnd(nm, rm);
        else
        {
            UpdateHud(net);
            UpdateLootMap(true);
            UpdateWeatherChip();
            if (upgradesOpen) UpdateUpgrades();
            if (shopOpen) UpdateShop();
            if (!paused) UpdateCook(false);
            if (mapPanel.activeSelf) UpdateBigMap();
            if (devPanel.activeSelf) UpdateDev();
            UpdateRadioSub();
            pauseInfo.text = net != null ? net.JoinInfo : "";
        }
        if (settingsOpen) UpdateSettings();
        if (!playing) UpdateLootMap(false);
        UpdateLoading(listening, inGame, playing);
    }

    // ---------------- Menü ----------------
    void UpdateMenu(BrakemanNetwork net, bool listening, bool esc)
    {
        bool canStart = net != null && !net.Busy && !listening;
        foreach (var b in startButtons) b.Interactable = canStart;

        string s = net != null ? net.Status : "";
        if (listening) s = (string.IsNullOrEmpty(s) ? "Bağlanılıyor..." : s) + "   <color=#A8A194>(iptal: Esc)</color>";
        // Bağlantı yokken gelen mesaj ("Bağlantı kesildi." vb.) 4 sn sonra kaybolur
        if (s != lastStatus) { lastStatus = s; statusSince = Time.unscaledTime; }
        if (!listening && Time.unscaledTime - statusSince > 4f) s = "";
        statusText.text = s;
        statusRoot.SetActive(!string.IsNullOrEmpty(s));

        if (listening && esc && net != null) net.Leave();
    }

    /// <summary>Menüde arka plandaki kamera trenin etrafında ağır ağır döner.</summary>
    // Canlı menü: tren yol alırken 3 sinematik çekim arasında kesmeyle geçilir (yandan dönen, raydan gelen tren, yüksek takip)
    float menuShotT = -1f;
    int menuShot = -1, menuLoopSeen = -1;
    Vector3 menuFixedPos;

    void DriftMenuCamera()
    {
        if (menuCam == null || !menuCam.gameObject.activeInHierarchy) return;
        float dt = Time.unscaledDeltaTime;
        menuAngle += dt * 2.2f;
        var tb = TrainBody.Instance;
        float front = tb != null ? tb.frontZ : 40f, rear = tb != null ? tb.rearZ : -43f;

        bool cut = false;
        menuShotT += dt;
        if (menuShot < 0 || menuShotT > (menuShot == 1 ? 16f : 13f) || MenuDrive.LoopFrame != menuLoopSeen)
        {
            menuLoopSeen = MenuDrive.LoopFrame;
            menuShot = (menuShot + 1) % 3;
            menuShotT = 0f;
            cut = true;
            // raydan gelen tren: kamera trenin 70 m önünde, rayın yanında sabit durur
            menuFixedPos = TrainBody.ToWorld(new Vector3(3.6f, 1.25f, front + 70f));
        }

        Vector3 pos, focus;
        switch (MenuDrive.Running ? menuShot : 0)
        {
            case 1:   // tren üstüne doğru gelir ve yanından geçer
                pos = menuFixedPos;
                focus = TrainBody.ToWorld(new Vector3(0f, 2.4f, front - 6f));
                if (focus.z < pos.z + 4f) focus = new Vector3(0f, 2.2f, pos.z - 25f);   // geçerken vagonlara bak
                break;
            case 2:   // yüksekten, arkadan takip: bütün tren ve önündeki yol
                focus = TrainBody.ToWorld(new Vector3(0f, 1.5f, front + 25f));
                pos = TrainBody.ToWorld(new Vector3(-24f + Mathf.Sin(menuAngle * 0.07f) * 4f, 17f, rear - 30f));
                break;
            default:  // yandan, yavaşça dönen
            {
                float a = (menuAngle + 35f) * Mathf.Deg2Rad;
                focus = TrainBody.ToWorld(new Vector3(0f, 2.2f, 6f));
                pos = focus + new Vector3(Mathf.Sin(a) * 17f, 3.2f + Mathf.Sin(menuAngle * 0.05f) * 0.6f, Mathf.Cos(a) * 24f);
                break;
            }
        }

        if (cut)
        {
            menuCam.position = pos;
            menuCam.rotation = Quaternion.LookRotation(focus - pos);
            return;
        }
        float follow = menuShot == 1 ? 1f : 1f - Mathf.Exp(-2.5f * dt);
        // tren ilerliyor: kamera da aynı hızla gelsin (geride kalmasın), sonra yumuşakça hedefe
        if (menuShot != 1) menuCam.position += new Vector3(0f, 0f, TrainBody.DeltaZ);
        menuCam.position = Vector3.Lerp(menuCam.position, pos, follow);
        menuCam.rotation = Quaternion.Slerp(menuCam.rotation, Quaternion.LookRotation(focus - menuCam.position), 1f - Mathf.Exp(-3f * dt));
    }

    // ---------------- Lobi ----------------
    void UpdateLobby(NetworkManager nm, BrakemanNetwork net, RoleManager rm)
    {
        SplitJoinInfo(net != null ? net.JoinInfo : "", out string key, out string value, out string hint);
        lobbyCodeKey.text = key;
        lobbyCodeValue.text = value;
        lobbyHint.text = hint;
        lobbyPlayers.text = UiKit.Up($"{PlayerController.All.Count}/{BrakemanNetwork.MaxPlayers} oyuncu");

        for (int i = 0; i < RoleInfo.All.Length; i++)
        {
            if (rm == null)
            {
                roleOwner[i].text = "...";
                roleBtn[i].Interactable = false;
                continue;
            }
            ulong owner = rm.OwnerOf(RoleInfo.All[i]);
            bool mine = owner == nm.LocalClientId;
            bool empty = owner == RoleManager.Empty;
            roleOwner[i].text = UiKit.Up(RoleManager.OwnerLabel(owner));
            roleOwner[i].color = mine ? UiKit.Accent : empty ? UiKit.Muted : UiKit.Ink;
            roleOwnerDot[i].color = mine ? UiKit.Accent : empty ? new Color(1f, 1f, 1f, 0.25f) : UiKit.Good;
            roleBtn[i].Text = mine ? "Bırak" : empty ? "Seç" : "Dolu";
            roleBtn[i].Interactable = mine || empty;
            roleBtn[i].Selected = mine;
            roleCardOutline[i].color = mine ? UiKit.Accent : new Color(1f, 1f, 1f, 0.1f);
            roleCardGlow[i].color = mine ? new Color(1f, 0.66f, 0.24f, 0.22f) : Color.clear;
        }

        bool host = nm.IsServer;
        startGameBtn.gameObject.SetActive(host);
        if (diffBtns != null)
        {
            int diff = rm != null && rm.IsSpawned ? rm.Difficulty.Value : 1;
            for (int i = 0; i < diffBtns.Length; i++)
            {
                diffBtns[i].Selected = i == diff;
                diffBtns[i].Interactable = host || i == diff;
            }
            diffDesc.text = RoleManager.DiffDesc(diff) + (host ? "" : "  (kurucu seçer)");
        }
        startGameBtn.Interactable = rm != null;
        waitText.gameObject.SetActive(!host);
    }

    static void SplitJoinInfo(string info, out string key, out string value, out string hint)
    {
        key = ""; value = info; hint = "Arkadaşların bu bilgiyle katılır";
        if (string.IsNullOrEmpty(info)) { hint = ""; return; }
        if (info.StartsWith("Katılım kodu:"))
        {
            key = "KATILIM KODU";
            value = info.Substring("Katılım kodu:".Length).Trim();
            hint = "Arkadaşların Online → Katıl kısmına bu kodu yazar";
        }
        else if (info.StartsWith("LAN IP:"))
        {
            key = "LAN  ·  SUNUCU IP";
            string rest = info.Substring("LAN IP:".Length).Trim();
            int p = rest.IndexOf("(port", System.StringComparison.OrdinalIgnoreCase);
            string port = "";
            if (p >= 0) { port = rest.Substring(p).Trim('(', ')', ' '); rest = rest.Substring(0, p).Trim(); }
            value = rest.Replace(" / ", "   ·   ");
            hint = (port != "" ? UiKit.Up(port) + "   ·   " : "") + "Aynı ağdaki arkadaşların LAN → Katıl'a bu IP'yi yazar";
        }
        else if (info.StartsWith("LAN:"))
        {
            key = "LAN  ·  BAĞLANDIN";
            value = info.Substring("LAN:".Length).Trim();
            hint = "";
        }
    }

    // ---------------- Oyun sonu ----------------
    void UpdateEnd(NetworkManager nm, RoleManager rm)
    {
        bool won = rm.Won.Value;
        endTitle.text = won ? "SON DURAĞA ULAŞTINIZ" : "TREN KAYBEDİLDİ";
        endTitle.color = won ? UiKit.Accent : UiKit.Danger;
        endKicker.text = won ? "SEFER TAMAMLANDI" : "SİS HEPSİNİ YUTTU";
        endIcon.sprite = UiKit.Icon(won ? "flag" : "skull");
        endIcon.color = won ? UiKit.Accent : UiKit.Danger;
        int total = TrainDamage.WagonCount * TrainDamage.PassengersPerWagon;
        endStatValue[0].text = $"{rm.FinalSaved.Value}<size=30><color={UiKit.MutedHex}> / {total}</color></size>";
        endStatValue[1].text = $"{TrainController.CurrentDistance:0}<size=30><color={UiKit.MutedHex}> M</color></size>";
        var td = TrainDamage.Instance;
        endStatValue[2].text = td != null ? $"{td.AliveCount()}<size=30><color={UiKit.MutedHex}> / {TrainDamage.WagonCount}</color></size>" : "-";
        UpdateEndStats();
        string ms = SecretMission.EndSummary(out bool mgood);
        string ts = RoleManager.TraitorSummary(out bool tgood);
        if (ts != "") { ms = string.IsNullOrEmpty(ms) ? ts : ms + "\n" + ts; mgood = mgood && tgood; }
        endMission.text = ms;
        endMission.color = mgood ? UiKit.Good : UiKit.Accent;
        restartBtn.gameObject.SetActive(nm.IsServer);
        endWait.gameObject.SetActive(!nm.IsServer);
    }

    // ---------------- Atölye ----------------
    void UpdateUpgrades()
    {
        var sup = Supplies.Instance;
        var td = TrainDamage.Instance;
        upgradeScrap.text = (td != null ? td.Scrap.Value : 0).ToString();
        upgradeRare.text = (sup != null ? sup.RareParts.Value : 0).ToString();
        var types = (UpgradeType[])System.Enum.GetValues(typeof(UpgradeType));
        for (int i = 0; i < types.Length; i++)
        {
            bool owned = Supplies.Has(types[i]);
            bool afford = sup != null && sup.CanAfford(types[i]);
            upgradeBtn[i].Text = owned ? "Takılı" : afford ? "Satın al" : "Yetersiz";
            upgradeBtn[i].Interactable = !owned && afford;
            upgradeOutline[i].color = owned ? UiKit.Good : afford ? new Color(1f, 0.66f, 0.24f, 0.5f) : new Color(1f, 1f, 1f, 0.08f);
        }
    }

    // ---------------- Ayarlar ----------------
    void UpdateSettings()
    {
        volValue.text = $"%{GameSettings.Volume * 100f:0}";
        if (musValue != null) musValue.text = $"%{GameAudio.MusicVolume * 100f:0}";
        sensValue.text = $"{GameSettings.Sensitivity * 10f:0.0}";
        fovValue.text = $"{GameSettings.Fov:0}°";
        if (radioBtn != null) { radioBtn.Text = GameSettings.RadioOn ? "Telsiz anonsları: AÇIK" : "Telsiz anonsları: KAPALI"; radioBtn.Selected = GameSettings.RadioOn; }
        int q = QualitySettings.GetQualityLevel();
        int n = QualitySettings.names.Length;
        for (int i = 0; i < qualityBtns.Length; i++)
        {
            int level = QualityIndex(i, n);
            qualityBtns[i].Selected = level == q;
        }
        fullBtn.Text = GameSettings.Fullscreen ? "Tam ekran: açık" : "Tam ekran: kapalı";
        fullBtn.Selected = GameSettings.Fullscreen;
    }

    static int QualityIndex(int slot, int count) => slot == 0 ? 0 : slot == 1 ? Mathf.Max(0, count / 2) : Mathf.Max(0, count - 1);

    /// <summary>Alt ortadaki kısa tuş ipucu: herkes için ortak + rolüne özel satır.</summary>
    static string HelpLine(PlayerRole role)
    {
        string common = "WASD yürü  ·  Shift koş  ·  C / Ctrl eğil  ·  Space zıpla  ·  E / Q etkileşim  ·  F fener  ·  M harita  ·  Esc menü";
        string mine;
        switch (role)
        {
            case PlayerRole.Nisanci: mine = "Sol tık ateş  ·  R doldur  ·  G fişek  ·  1 tüfek / 2 bıçak  ·  B süngü tak  ·  V süngü/dipçik"; break;
            case PlayerRole.Atesci: mine = "Sol tık kürekle vur  ·  X kılıfa koy (yumruk)  ·  kömürü kutudan al, ocağa at"; break;
            case PlayerRole.Makinist: mine = "Sol tık anahtarla vur  ·  X kılıfa koy (yumruk)  ·  gaz kolu, fren, korna"; break;
            case PlayerRole.Makasci: mine = "Sol tık levyeyle vur  ·  X kılıfa koy (yumruk)  ·  makas kolu, tamir paneli"; break;
            case PlayerRole.Asci: mine = "Semaver / tahta / ocak: E (ocakta Q köfte)  ·  mini oyun: SPACE / E  ·  tabağı tezgahtan al, yolcuya E  ·  sol tık tavayla vur"; break;
            default: mine = "Sol tık vur"; break;
        }
        return mine + "\n" + common;
    }

    // ======================= HUD =======================
    void UpdateHud(BrakemanNetwork net)
    {
        var tc = TrainController.Instance;
        var boiler = Boiler.Instance;
        var pc = PlayerController.Local;
        var role = RoleManager.LocalRole;

        // --- Rol kartı ---
        roleName.text = UiKit.Up(RoleInfo.Name(role));
        roleHint.text = RoleInfo.Hint(role);
        roleIcon.sprite = UiKit.Icon(RoleIcon(role));
        carryPill.SetActive(pc != null && pc.CarryingCoal.Value);
        playersChip.text = UiKit.Up($"{PlayerController.All.Count}/{BrakemanNetwork.MaxPlayers} oyuncu");

        // --- Ölüm ---
        bool dead = pc != null && pc.IsDead.Value;
        deathRoot.SetActive(dead);
        if (dead) deathSub.text = $"{pc.DeadSecondsLeft:0} saniye sonra trende doğacaksın";
        crosshair.enabled = !dead;

        string warn = "";
        bool warnRed = true;
        var fog = FogSystem.Instance;
        float d = TrainController.CurrentDistance;

        // --- Herkes sadece kendi işine yarayanı görür ---
        bool engineer = role == PlayerRole.Makinist, stoker = role == PlayerRole.Atesci;
        bool switcher = role == PlayerRole.Makasci, shooter = role == PlayerRole.Nisanci;
        bool showBoiler = engineer || stoker;                       // kazan: Makinist + Ateşçi
        bool atStationNow = tc != null && tc.IsAtStation(out _);
        gaugesRoot.gameObject.SetActive(showBoiler);
        speedChip.SetActive(!showBoiler);                           // diğerleri sadece hızı görür
        wagonsRoot.gameObject.SetActive(switcher || shooter);       // vagon canı: tamir eden + savunan
        wagonsRoot.anchoredPosition = new Vector2(-28f, showBoiler ? -322f : -140f);
        bool showRes = switcher || atStationNow;                    // kaynaklar: Makasçı hep, diğerleri istasyonda
        resRoot.gameObject.SetActive(showRes);
        upgradesText.gameObject.SetActive(showRes);
        if (hudSince < 0f) hudSince = Time.time;
        hudHelp.enabled = Time.time - hudSince < 45f;               // tuş ipuçları başta bir süre
        if (hudHelp.enabled) hudHelp.text = HelpLine(role);

        if (tc != null)
        {
            // --- Hız / gaz ---
            float kmh = TrainController.CurrentSpeed * 3.6f;
            speedText.text = kmh.ToString("0");
            speedState.text = UiKit.Up(StateName(tc.State.Value));
            speedChipText.text = speedText.text;
            speedChipState.text = speedState.text;
            int notch = tc.Notch.Value;
            for (int i = 0; i < notchSeg.Length; i++)
            {
                bool lit = i == notch;
                notchSeg[i].color = lit ? (i == 0 ? UiKit.Danger : UiKit.Accent) : new Color(1f, 1f, 1f, 0.08f);
                notchLbl[i].color = lit ? new Color(0.08f, 0.06f, 0.04f) : UiKit.Muted;
            }

            // --- Kazan ---
            if (boiler != null)
            {
                float p = boiler.Pressure.Value;
                Color pc2 = p > 100f ? UiKit.Danger : p < 35f ? UiKit.Cold : p >= 60f ? UiKit.Good : UiKit.Accent;
                pressureBar.Set(p / 120f, pc2);
                pressureVal.text = p.ToString("0");
                pressureVal.color = pc2;
                float f = boiler.Fuel.Value / Boiler.MaxFuel;
                fireBar.Set(f, Color.Lerp(new Color(0.9f, 0.35f, 0.12f), new Color(1f, 0.8f, 0.3f), f));
                fireVal.text = $"%{boiler.Fuel.Value:0}";
                coalText.text = boiler.CoalStock.Value.ToString();
                coalText.color = boiler.CoalStock.Value <= 5 ? UiKit.Danger : UiKit.Ink;

                if (!showBoiler) { }
                else if (!boiler.CanShovel) warn = $"Kazan soğuyor... {boiler.Lockout.Value:0} sn";
                else if (p > 100f) warn = engineer ? "Basınç çok yüksek! Buhar tahliye et" : "Basınç çok yüksek! Kömür atma";
                else if (p < 30f && tc.Notch.Value > 0) { warn = "Basınç düşük — tren güç kaybediyor"; warnRed = false; }
                else if (stoker && boiler.CoalStock.Value <= 5) { warn = "Kömür azalıyor!"; warnRed = false; }
            }

            // --- Yol çubuğu ---
            var ws = WorldScroller.Instance;
            var next = ws != null ? ws.NextStation(d, tc.stationTolerance) : null;
            UpdateRoute(fog, d, next);

            if (fog != null)
            {
                float gap = fog.Gap;
                if (TrainController.AtSafeZone) { } // güvenli bölgede sis bekler
                else if (gap < 0f) warn = "Sis treni yutuyor! Hızlanın!";
                else if (gap < 60f && warn == "") warn = "Sis çok yakın!";
            }

            // --- İstasyon afişi ---
            bool atStation = tc.IsAtStation(out var st);
            if (atStation)
            {
                stationName.text = UiKit.Up(st.stationName);
                if (st.safeZone)
                {
                    stationKicker.text = "GÜVENLİ BÖLGE";
                    stationKicker.color = UiKit.Good;
                    stationSub.text = "Sis ve yaratıklar buraya gelemez  ·  tezgahta geliştirme al  ·  hazır olunca [H]";
                }
                else
                {
                    stationKicker.text = "YAĞMA NOKTASI";
                    stationKicker.color = UiKit.Accent;
                    stationSub.text = fog != null
                        ? $"Sis gelmesine ~{fog.SecondsIfStopped:0} sn  ·  sandıkları aç, tezgahta geliştirme al"
                        : "sandıkları aç, tezgahta geliştirme al";
                }
            }
            // afiş varışta büyük görünür, 5 sn sonra soluklaşır (görüşü kapatmasın)
            if (atStation) stationTime += Time.deltaTime; else stationTime = 0f;
            float stTarget = !atStation ? 0f : stationTime < 5f ? 1f : 0.3f;
            stationGroup.alpha = Mathf.MoveTowards(stationGroup.alpha, stTarget, Time.deltaTime * 2.5f);
        }
        else
        {
            speedText.text = "-";
            stationGroup.alpha = 0f;
        }

        // --- Vagonlar ---
        var td = TrainDamage.Instance;
        var tb = TrainBody.Instance;
        for (int i = 0; i < wagonBar.Length; i++)
        {
            string tname = tb != null && tb.wagons != null && i < tb.wagons.Length && tb.wagons[i] != null ? Wagon.TypeName(tb.wagons[i].type) : "";
            wagonType[i].text = UiKit.Up(tname);
            if (td == null || i >= td.Hp.Count) { wagonBar[i].Set(0f, UiKit.Muted); wagonHp[i].text = ""; continue; }
            if (!td.IsAttached(i))
            {
                wagonBar[i].Set(0f, UiKit.Muted);
                wagonHp[i].text = "KOPTU";
                wagonHp[i].color = UiKit.Muted;
                wagonIcon[i].color = new Color(1f, 1f, 1f, 0.15f);
            }
            else if (td.IsRuined(i))
            {
                wagonBar[i].Set(0f, UiKit.Danger);
                wagonHp[i].text = "YIKIK";
                wagonHp[i].color = UiKit.Danger;
                wagonIcon[i].color = UiKit.Danger;
            }
            else
            {
                float h = td.HpOf(i);
                Color c = h < 35f ? UiKit.Danger : h < 70f ? UiKit.Accent : UiKit.Good;
                wagonBar[i].Set(h / TrainDamage.MaxHp, c);
                wagonHp[i].text = h.ToString("0");
                wagonHp[i].color = c;
                wagonIcon[i].color = Color.Lerp(UiKit.Ink, c, 0.5f);
            }
        }

        // --- Kaynaklar / bonuslar ---
        var sup = Supplies.Instance;
        scrapText.text = td != null ? td.Scrap.Value.ToString() : "0";
        rareText.text = sup != null ? sup.RareParts.Value.ToString() : "0";
        passText.text = td != null ? td.SavedPassengers.ToString() : "0";
        var wtypes = (WagonType[])System.Enum.GetValues(typeof(WagonType));
        for (int i = 0; i < bonusText.Length && i < wtypes.Length; i++)
        {
            bool on = Supplies.BonusActive(wtypes[i]);
            bonusText[i].text = $"<b>{Wagon.TypeName(wtypes[i])}</b>  <color={(on ? UiKit.MutedHex : "#5A5650")}>{Supplies.BonusName(wtypes[i])}</color>";
            bonusText[i].color = on ? UiKit.Ink : new Color(1f, 1f, 1f, 0.3f);
            bonusDot[i].color = on ? UiKit.Good : new Color(1f, 1f, 1f, 0.15f);
        }
        string ups = "";
        foreach (UpgradeType u in System.Enum.GetValues(typeof(UpgradeType)))
            if (Supplies.Has(u)) ups += (ups == "" ? "" : "  ·  ") + Supplies.UpgradeName(u);
        upgradesText.text = ups == "" ? "" : "<color=" + UiKit.AccentHex + ">GELİŞTİRMELER</color>  " + ups;

        // --- Yaratıklar ---
        int onTrain = 0, inside = 0;
        foreach (var c in CreatureController.All)
        {
            if (c == null || !c.IsAlive) continue;
            if (c.IsInside.Value) inside++;
            else if (c.IsAttached.Value) onTrain++;
        }
        if (inside > 0) { warn = $"Yaratık içeride! ({inside})" + (warn != "" ? "  ·  " + warn : ""); warnRed = true; }
        else if (onTrain > 0 && warn == "" && (shooter || switcher)) warn = $"Yaratık vagonda! ({onTrain})";

        // --- Makas / harita ---
        UpdateMap(role, d);

        // --- Dayanıklılık + elindeki alet ---
        var lp = PlayerController.Local;
        bool showSt = lp != null && !lp.IsDead.Value;
        if (staminaRoot.activeSelf != showSt) staminaRoot.SetActive(showSt);
        if (showSt)
        {
            float st01 = lp.Stamina01;
            staminaBar.Set(st01, lp.Exhausted ? UiKit.Danger : st01 < 0.3f ? new Color(0.95f, 0.65f, 0.2f) : UiKit.Accent);
            staminaLabel.text = lp.Exhausted ? "YORGUN — NEFESLEN" : "DAYANIKLILIK";
            staminaWeapon.text = lp.MeleeLabel.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
        }

        // --- Nişancı ---
        var armory = Armory.Instance;
        bool gunner = role == PlayerRole.Nisanci && armory != null;
        ammoRoot.SetActive(gunner);
        if (gunner)
        {
            ammoMag.text = armory.Reloading ? "..." : armory.Mag.Value.ToString();
            ammoMag.color = armory.Mag.Value == 0 ? UiKit.Danger : UiKit.Ink;
            ammoReserve.text = armory.Reloading ? "DOLUYOR..." : $"/ {armory.Reserve.Value}";
            ammoFlares.text = $"{armory.Flares.Value}";
        }

        // --- Olaylar ---
        var ev = EventDirector.Instance;
        if (ev != null)
        {
            if (ev.IsBlocked) { warn = $"Rayda enkaz! İnip temizleyin — %{ev.ClearProgress.Value * 100f:0}"; warnRed = true; }
            else if (ev.InTunnel(d) && warn == "") { warn = "Karanlık tünel — feneri aç (F)"; warnRed = false; }
        }
        foreach (var c in CreatureController.All)
            if (c != null && c.IsAlive && c.IsGiant.Value && c.IsAttached.Value)
            {
                warn = $"Dev yaratık {c.TargetWagon + 1}. vagonda! Herkes vursun!" + (warn != "" ? "  ·  " + warn : "");
                warnRed = true;
                break;
            }

        // --- Rastgele olaylar ---
        string evw = RandomEvents.WarnText(out bool evRed);
        if (evw != "") { warnRed = evRed || (warn != "" && warnRed); warn = evw + (warn != "" ? "  ·  " + warn : ""); }

        bool hasWarn = warn != "";
        warnRoot.SetActive(hasWarn);
        if (hasWarn)
        {
            warnText.text = UiKit.Up(warn);
            Color wc = warnRed ? UiKit.Danger : UiKit.Accent;
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 7f);
            warnBg.color = new Color(wc.r * 0.25f, wc.g * 0.25f, wc.b * 0.25f, 0.9f);
            warnLine.color = new Color(wc.r, wc.g, wc.b, pulse);
            warnIcon.color = wc;
            warnText.color = Color.Lerp(UiKit.Ink, wc, 0.35f);
        }

        // --- Sis kenar efekti ---
        float close = fog != null ? 1f - Mathf.Clamp01(fog.Gap / 160f) : 0f;
        fogEdge.color = new Color(0.62f, 0.65f, 0.66f, 0.55f * close * close);

        // --- Yemekli vagon: para + siparişler ---
        UpdateKitchenHud(role);

        // --- Gizli görev ---
        bool hasMission = SecretMission.LocalCard(out var mTitle, out var mBody, out var mStatus, out var mTint) && !dead;
        if (missionRoot.activeSelf != hasMission) missionRoot.SetActive(hasMission);
        if (hasMission)
        {
            missionTitle.text = mTitle;
            missionBody.text = mBody;
            missionStatus.text = mStatus;
            missionStatus.color = mTint;
            missionIcon.color = mTint;
            float rh = SecretMission.RevealHold01;
            missionReveal.root.gameObject.SetActive(rh > 0.01f);
            if (rh > 0.01f) missionReveal.Set(rh, mTint);
        }
        float inf = SecretMission.LocalKind == MissionKind.Isirilmis && SecretMission.Instance != null ? SecretMission.Instance.Infection.Value : 0f;
        float beat = 0.7f + 0.3f * Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.time * (1.6f + inf * 1.6f))), 6f);
        infectEdge.color = new Color(0.22f, 0.42f, 0.1f, Mathf.Clamp01(inf * 0.75f) * beat);
        if (hurtEdge != null)
        {
            float hpk = pc != null ? 1f - pc.Hp / PlayerController.MaxHp : 0f;
            float flash = pc != null ? Mathf.Clamp01(1f - (Time.time - pc.LastHurt) / 0.6f) : 0f;
            hurtEdge.color = new Color(0.65f, 0.04f, 0.03f, dead ? 0f : Mathf.Clamp01(hpk * 0.55f + flash * 0.6f));
        }

        // --- Etkileşim / bildirim ---
        string prompt = pc != null && pc.InteractPrompt != null ? pc.InteractPrompt : "";
        promptRoot.SetActive(prompt != "" && !dead);
        crosshair.color = prompt != "" ? UiKit.Accent : new Color(1f, 1f, 1f, 0.85f);
        crosshair.rectTransform.localScale = Vector3.one * (prompt != "" ? 1.25f : 1f);
        promptText.text = prompt;
        noticeText.text = pc != null ? pc.CurrentNotice : "";
        noticeRoot.SetActive(noticeText.text != "");
    }

    void UpdateRoute(FogSystem fog, float d, Station next)
    {
        float fogD = fog != null ? fog.FogDistance.Value : d - 300f;
        float endD = next != null ? next.distance : d + 600f;
        float startD = Mathf.Min(fogD, d - 50f) - 20f;
        endD = Mathf.Max(endD, d + 50f) + 20f;
        float span = Mathf.Max(1f, endD - startD);
        float T(float x) => Mathf.Clamp01((x - startD) / span);

        float ft = T(fogD);
        routeFog.anchorMax = new Vector2(ft, 1f);
        routeFogEdge.anchorMin = routeFogEdge.anchorMax = new Vector2(ft, 0.5f);
        SetMarker(routeTrain, T(d));
        routeStation.gameObject.SetActive(next != null);
        if (next != null) SetMarker(routeStation, T(next.distance));

        // Olay işaretleri (enkaz kırmızı, tünel koyu şerit)
        int used = 0;
        var ev = EventDirector.Instance;
        if (ev != null)
        {
            int cleared = ev.DebrisCleared.Value, dn = 0;
            foreach (var e in ev.Events)
            {
                bool debris = e.type == TrackEventType.Enkaz;
                if (debris && dn++ < cleared) continue;
                float a = e.distance, b = debris ? e.distance : e.distance + e.length;
                if (b < startD || a > endD || used >= routeMarks.Count) continue;
                var m = routeMarks[used++];
                m.gameObject.SetActive(true);
                var rt = m.rectTransform;
                if (debris)
                {
                    m.sprite = UiKit.Icon("warning");
                    m.color = UiKit.Danger;
                    rt.anchorMin = rt.anchorMax = new Vector2(T(a), 0.5f);
                    rt.sizeDelta = new Vector2(20f, 20f);
                }
                else
                {
                    m.sprite = UiKit.Pill;
                    m.color = new Color(0f, 0f, 0f, 0.65f);
                    rt.anchorMin = new Vector2(T(a), 0.5f);
                    rt.anchorMax = new Vector2(T(b), 0.5f);
                    rt.sizeDelta = new Vector2(0f, 14f);
                }
            }
        }
        for (int i = used; i < routeMarks.Count; i++) routeMarks[i].gameObject.SetActive(false);

        // Yazılar
        if (fog != null)
        {
            float gap = fog.Gap;
            float closing = fog.Speed - TrainController.CurrentSpeed;
            string col = gap < 60f ? UiKit.DangerHex : gap < 150f ? UiKit.AccentHex : UiKit.GoodHex;
            string trend = closing > 0.3f ? $"<color={UiKit.DangerHex}>YAKLAŞIYOR</color>" : closing < -0.3f ? $"<color={UiKit.GoodHex}>UZAKLAŞIYOR</color>" : "SABİT";
            string eta = closing > 0.3f && gap > 0f ? $"  ·  ~{gap / closing:0} SN" : "";
            string scout = Supplies.BonusActive(WagonType.Gozcu) ? $"  <color={UiKit.MutedHex}>· GÖZCÜ: {fog.Speed * 3.6f:0} KM/SA</color>" : "";
            if (TrainController.AtSafeZone) trend = $"<color={UiKit.GoodHex}>DURDU (GÜVENLİ BÖLGE)</color>";
            if (TrainController.AtSafeZone) eta = "";
            routeFogText.text = gap < 0f ? $"<color={UiKit.DangerHex}>SİS TRENİN ÜSTÜNDE</color>"
                : $"SİS <color={col}>{gap:0} M</color>  ·  {trend}{eta}{scout}";
        }
        else routeFogText.text = "";
        routeNextText.text = next != null
            ? $"{UiKit.Up(next.stationName)}  <color={UiKit.AccentHex}>{Mathf.Max(0f, next.distance - d):0} M</color>"
            : $"<color={UiKit.GoodHex}>SON İSTASYON GEÇİLDİ</color>";
    }

    static void SetMarker(RectTransform m, float t)
    {
        m.anchorMin = m.anchorMax = new Vector2(t, 0.5f);
    }

    void UpdateMap(PlayerRole role, float dist)
    {
        var ss = SwitchSystem.Instance;
        string map = "";
        string hint = "";
        if (ss != null)
        {
            if (role == PlayerRole.Makasci)
            {
                int shown = 0;
                for (int i = ss.NextIndex.Value; i < ss.Distances.Count && shown < 2; i++, shown++)
                {
                    if (ss.IsChoice(i))
                    {
                        var tgt = ss.ChoiceTarget(i);
                        map += $"<b>KAVŞAK</b>  <color={UiKit.AccentHex}>{Mathf.Max(0f, ss.Distances[i] - dist):0} m</color>";
                        if (i == ss.NextIndex.Value)
                            map += $"   <color={UiKit.AccentHex}>şu an: {(ss.Setting.Value == Branch.Sol ? "YAĞMAYA" : "DÜZ")}</color>";
                        map += $"\n   SOL → {(tgt != null ? tgt.stationName : "yerleşim")}  ·  SAĞ → ana hat";
                        map += "\n";
                        continue;
                    }
                    var good = ss.Correct[i];
                    var bad = good == Branch.Sol ? Branch.Sag : Branch.Sol;
                    map += $"<b>MAKAS {i + 1}</b>  <color={UiKit.AccentHex}>{Mathf.Max(0f, ss.Distances[i] - dist):0} m</color>\n" +
                           $"   <color={UiKit.GoodHex}>{SwitchSystem.BranchName(good)} sağlam</color>  ·  <color={UiKit.DangerHex}>{SwitchSystem.BranchName(bad)} kırık</color>";
                    if (i == ss.NextIndex.Value)
                        map += ss.Setting.Value == good ? $"  <color={UiKit.GoodHex}>(doğru)</color>" : $"  <color={UiKit.DangerHex}><b>YANLIŞ!</b></color>";
                    map += "\n";
                }
                if (shown == 0) map += $"<color={UiKit.MutedHex}>Önünde makas yok.</color>\n";

                var evm = EventDirector.Instance;
                if (evm != null)
                {
                    int cleared = evm.DebrisCleared.Value, dn = 0, listed = 0;
                    foreach (var e in evm.Events)
                    {
                        bool isDebris = e.type == TrackEventType.Enkaz;
                        if (isDebris && dn++ < cleared) continue;
                        float ahead = e.distance - dist;
                        if (ahead + e.length < 0f || listed >= 1) continue;
                        listed++;
                        map += isDebris
                            ? $"\n<color={UiKit.DangerHex}>Rayda enkaz — {Mathf.Max(0f, ahead):0} m</color>"
                            : $"\n<color={UiKit.MutedHex}>Tünel — {Mathf.Max(0f, ahead):0} m ({e.length:0} m)</color>";
                    }
                }
            }
            else if (role == PlayerRole.Makinist && ss.HasNext(out float jd, out _, out int ji) && jd - dist < 400f)
                hint = ss.IsChoice(ji)
                    ? $"Kavşak: {Mathf.Max(0f, jd - dist):0} m  ·  SOL yağmaya, SAĞ düz  ·  şu an {(ss.Setting.Value == Branch.Sol ? "YAĞMAYA" : "DÜZ")}"
                    : $"Makas yaklaşıyor: {Mathf.Max(0f, jd - dist):0} m  ·  kolu Makasçı çevirir";
        }
        mapRoot.SetActive(map != "");
        mapText.text = map.TrimEnd('\n');
        // Güvenli bölge: hazır sayacı herkese
        if (TrainController.AtSafeZone)
        {
            int ready = RoleManager.ReadyCount(out int humans);
            var me = PlayerController.Local;
            bool mine = me != null && me.IsReady.Value;
            hint = $"GÜVENLİ BÖLGE  ·  Hazır {ready}/{humans}  ·  [H] {(mine ? "hazırsın (geri al)" : "hazırım")}";
            if (role == PlayerRole.Makinist) hint += "  ·  herkes hazır olunca korna çal ve kalk";
        }
        // Yağma noktası: görev + koruma durumu herkese
        var lootSt = LootAssign.CurrentLootStation;
        if (lootSt != null)
        {
            var me = PlayerController.Local;
            string mine = "görev seçmedin";
            if (me != null && me.Assign.Value == LootAssign.Guard) mine = "treni koruyorsun";
            else if (me != null && me.Assign.Value >= 0)
                foreach (var z in LootZone.Of(lootSt))
                    if (z.index == me.Assign.Value) mine = $"gidiyorsun: {z.zoneName}";
            string guard = LootAssign.GuardCount > 0 ? "" : $"  ·  <color={UiKit.DangerHex}>TRENİ KORUYAN YOK!</color>";
            hint = $"YAĞMA  ·  {mine}  ·  [M] harita{guard}";
        }
        junctionText.text = hint;
        junctionRoot.SetActive(hint != "");
    }

    static string RoleIcon(PlayerRole r)
    {
        switch (r)
        {
            case PlayerRole.Makinist: return "lever";
            case PlayerRole.Atesci: return "flame";
            case PlayerRole.Makasci: return "wrench";
            case PlayerRole.Nisanci: return "crosshair";
            case PlayerRole.Asci: return "chef";
            default: return "person";
        }
    }

    static string StateName(TrainState s)
    {
        switch (s)
        {
            case TrainState.Durdu: return "duruyor";
            case TrainState.Hizlaniyor: return "hızlanıyor";
            case TrainState.Seyir: return "seyirde";
            case TrainState.Yavasliyor: return "yavaşlıyor";
            case TrainState.Frenliyor: return "frenliyor";
            default: return s.ToString();
        }
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
