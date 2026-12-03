// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.Build.cs
// Mekanik: Arayüzün kurulumu: menü, ayarlar, lobi, role göre HUD parçaları, duraklatma ve oyun
//          sonu.
// Neden:   Kurulum kodunu güncelleme kodundan ayırmak için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

/// <summary>GameUI: ekranların kodla kurulması (UiKit ile).</summary>
public partial class GameUI
{
    // ---- Ortak ----
    GameObject dimmer;
    // Role göre gösterilen HUD parçaları
    RectTransform gaugesRoot, wagonsRoot, resRoot;
    GameObject speedChip;
    Text speedChipText, speedChipState, hudHelp;
    Image vignette, grain;

    // ---- Menü ----
    GameObject menuPanel, statusRoot;
    Text statusText;
    InputField ipField, codeField;
    UiButton[] startButtons;

    // ---- Ayarlar ----
    GameObject settingsPanel;
    Text volValue, sensValue, fovValue, musValue;
    UiButton[] qualityBtns;
    UiButton fullBtn;

    // ---- Lobi ----
    GameObject lobbyPanel;
    Text lobbyCodeKey, lobbyCodeValue, lobbyPlayers, lobbyHint, waitText;
    Text[] roleOwner;
    Image[] roleOwnerDot, roleCardOutline, roleCardGlow;
    UiButton[] roleBtn;
    UiButton startGameBtn;

    // ---- HUD ----
    GameObject hudRoot, carryPill, deathRoot, mapRoot, ammoRoot, warnRoot, promptRoot;
    Text roleName, roleHint, playersChip, deathSub;
    Image roleIcon, crosshair, fogEdge;
    Text speedText, speedState, pressureVal, fireVal, coalText;
    Image[] notchSeg;
    Text[] notchLbl;
    Bar pressureBar, fireBar;
    RectTransform routeFog, routeFogEdge, routeTrain, routeStation;
    readonly List<Image> routeMarks = new List<Image>();
    Text routeFogText, routeNextText, junctionText;
    RectTransform routeCard;
    GameObject junctionRoot, noticeRoot;
    Text stationName, stationSub, stationKicker;
    CanvasGroup stationGroup;
    Bar[] wagonBar;
    Text[] wagonHp, wagonType;
    Image[] wagonIcon;
    Text scrapText, rareText, passText, upgradesText;
    Text[] bonusText;
    Image[] bonusDot;
    Text mapText;
    Text ammoMag, ammoReserve, ammoFlares;
    Text warnText;
    Image warnBg, warnLine, warnIcon;
    Text promptText, noticeText;

    // ---- Duraklatma / son / atölye ----
    GameObject pausePanel, endPanel, upgradePanel;
    Text pauseInfo;
    Text endTitle, endKicker, endWait;
    Image endIcon;
    Text[] endStatValue;
    Text endMission;
    UiButton restartBtn;
    Text upgradeScrap, upgradeRare;
    UiButton[] upgradeBtn;
    Image[] upgradeOutline;

    static readonly Vector2 TL = new Vector2(0f, 1f), TC = new Vector2(0.5f, 1f), TR = new Vector2(1f, 1f);
    static readonly Vector2 ML = new Vector2(0f, 0.5f), MC = new Vector2(0.5f, 0.5f), MR = new Vector2(1f, 0.5f);
    static readonly Vector2 BL = new Vector2(0f, 0f), BC = new Vector2(0.5f, 0f), BR = new Vector2(1f, 0f);

    // =====================================================================
    void BuildUI()
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.layer = 5;
        canvasRoot = canvasGo;
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var root = canvasGo.transform;

        // Sinematik kenar karartması (her zaman, en altta)
        vignette = Img(root, "Vignette", Spr("vignette"), new Color(0f, 0f, 0f, 0.7f));
        vignette.rectTransform.Fill();

        BuildHud(root);
        BuildTutorial(hudRoot.transform);
        BuildRadioSub(hudRoot.transform);

        dimmer = Img(root, "Dimmer", null, new Color(0.01f, 0.012f, 0.014f, 0.72f), true).gameObject;
        dimmer.GetComponent<RectTransform>().Fill();

        BuildMenu(root);
        BuildLobby(root);
        BuildPause(root);
        BuildEnd(root);
        BuildUpgrades(root);
        BuildShop(root);
        BuildRouteMap(root);
        BuildLootMap(root, hudRoot.transform);
        BuildDev(root);
        BuildHowTo(root);
        BuildAchievements(root);
        BuildSettings(root);
        BuildLoading(root);
        BuildPhoto();
        BuildTraitor(root);
        BuildWeatherChip();

        // Film greni (en üstte, çok hafif)
        grain = Img(root, "Grain", Spr("grain"), new Color(1f, 1f, 1f, 0.2f));
        grain.type = Image.Type.Tiled;
        grain.rectTransform.Fill();
    }

    // =====================================================================
    // ANA MENÜ
    // =====================================================================
    void BuildMenu(Transform root)
    {
        var panel = Node("MainMenu", root).Fill();
        menuPanel = panel.gameObject;

        var shade = Img(panel, "LeftShade", Spr("fade_h"), new Color(0.01f, 0.012f, 0.015f, 0.92f));
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = new Vector2(0.7f, 1f);
        shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
        var bottom = Img(panel, "BottomShade", Spr("fade_v"), new Color(0.01f, 0.012f, 0.015f, 0.85f));
        bottom.rectTransform.anchorMin = Vector2.zero;
        bottom.rectTransform.anchorMax = new Vector2(1f, 0.35f);
        bottom.rectTransform.offsetMin = bottom.rectTransform.offsetMax = Vector2.zero;

        // --- Başlık bloğu ---
        var emblem = Img(panel, "Emblem", Spr("logo_emblem"), Color.white);
        emblem.preserveAspect = true;
        emblem.rectTransform.Place(ML, ML, new Vector2(128f, 428f), new Vector2(118f, 118f));
        var kicker = Label(panel, "Kicker", "KIYAMET SONRASI   ·   4 KİŞİLİK CO-OP", Bold, 24, Accent);
        kicker.rectTransform.Place(ML, ML, new Vector2(140f, 330f), new Vector2(800f, 30f));
        var stripe = Img(panel, "KickerLine", null, Accent);
        stripe.rectTransform.Place(ML, ML, new Vector2(100f, 330f), new Vector2(26f, 4f));

        var title = Label(panel, "Title", "BRAKEMAN", Head, 210, Ink);
        title.rectTransform.Place(ML, new Vector2(0f, 1f), new Vector2(132f, 318f), new Vector2(1100f, 210f));
        var sub = Label(panel, "Subtitle", "SON SEFER", Head, 64, Accent);
        sub.rectTransform.Place(ML, ML, new Vector2(140f, 92f), new Vector2(600f, 64f));
        var tag = Label(panel, "Tagline", "Sis yaklaşıyor. Tren durmamalı. Herkesin ayrı bir görevi var.", Body, 28, Muted);
        tag.rectTransform.Place(ML, ML, new Vector2(140f, 40f), new Vector2(800f, 36f));

        // --- Menü düğmeleri ---
        var list = Node("MenuList", panel).Place(ML, new Vector2(0f, 1f), new Vector2(110f, -24f), new Vector2(460f, 440f));
        var mb = new Vector2(460f, 56f);
        const float step = 62f;
        var play = Btn(list, "Oyna", "play", BtnStyle.Menu, mb, () => playOpen = !playOpen);
        playBtn = play;
        play.GetComponent<RectTransform>().Place(TL, TL, new Vector2(0f, 0f), mb);
        quickBtn = Btn(list, "Hızlı sunum", "train", BtnStyle.Menu, mb, StartQuickShow);
        quickBtn.GetComponent<RectTransform>().Place(TL, TL, new Vector2(0f, -step), mb);
        var how = Btn(list, "Nasıl oynanır", "people", BtnStyle.Menu, mb, () => howOpen = true);
        how.GetComponent<RectTransform>().Place(TL, TL, new Vector2(0f, -step * 2), mb);
        var ach = Btn(list, "Başarımlar", "gem", BtnStyle.Menu, mb, () => achOpen = true);
        ach.GetComponent<RectTransform>().Place(TL, TL, new Vector2(0f, -step * 3), mb);
        introBtn = Btn(list, "İntroyu izle", "flag", BtnStyle.Menu, mb, () => { playOpen = false; IntroDirector.Replay(); });
        introBtn.GetComponent<RectTransform>().Place(TL, TL, new Vector2(0f, -step * 4), mb);
        var sett = Btn(list, "Ayarlar", "settings", BtnStyle.Menu, mb, () => settingsOpen = true);
        sett.GetComponent<RectTransform>().Place(TL, TL, new Vector2(0f, -step * 5), mb);
        var quit = Btn(list, "Çıkış", "exit", BtnStyle.Menu, mb, Quit);
        quit.GetComponent<RectTransform>().Place(TL, TL, new Vector2(0f, -step * 6), mb);

        // --- Oyuna gir paneli ---
        var card = CardPanel(panel, "PlayCard", new Color(0.035f, 0.04f, 0.045f, 0.9f), new Color(1f, 1f, 1f, 0.1f));
        card.Place(MR, MR, new Vector2(-130f, 30f), new Vector2(620f, 740f));
        playCard = card;
        playGroup = card.gameObject.AddComponent<CanvasGroup>();
        playGroup.alpha = 0f;
        // kapat düğmesi
        var x = Btn(card, "Kapat", null, BtnStyle.Secondary, new Vector2(110f, 40f), () => playOpen = false);
        x.GetComponent<RectTransform>().Place(TR, TR, new Vector2(-28f, -34f), new Vector2(110f, 40f));
        Heading(card, "Oyuna gir", 60, TL, TL, new Vector2(34f, -28f), 500f);

        // takma ad: başkaları kafanın üstünde, duyurularda ve karnede bunu görür
        var nl = Label(card, "NameLbl", "ADIN", Bold, 24, Accent);
        nl.rectTransform.Place(TL, TL, new Vector2(34f, -112f), new Vector2(90f, 50f));
        nameField = Field(card, "Takma adın (ör. Keos)", new Vector2(462f, 50f));
        nameField.GetComponent<RectTransform>().Place(TL, TL, new Vector2(124f, -112f), new Vector2(462f, 50f));
        nameField.characterLimit = GameSettings.NameMax;
        nameField.text = GameSettings.PlayerName;
        nameField.onEndEdit.AddListener(v => { GameSettings.SetName(v); nameField.text = GameSettings.PlayerName; });

        float y = -200f;
        BuildJoinSection(card, ref y, "lan", "LAN  ·  AYNI AĞ", "Aynı Wi-Fi / ağdaki arkadaşlarınla.",
            "Sunucu kur", () => BrakemanNetwork.Instance?.HostLan(),
            "IP adresi (boş = bu bilgisayar)", out ipField, out var hostLan, out var joinLan,
            () => BrakemanNetwork.Instance?.JoinLan(ipField.text));

        var div = Img(card, "Divider", null, new Color(1f, 1f, 1f, 0.08f));
        div.rectTransform.Place(TC, TC, new Vector2(0f, y - 10f), new Vector2(552f, 2f));
        y -= 34f;

        BuildJoinSection(card, ref y, "online", "ONLINE  ·  KATILIM KODU", "İnternetten, kodla katılım (Unity Relay).",
            "Oturum kur", () => BrakemanNetwork.Instance?.HostOnline(),
            "Katılım kodu", out codeField, out var hostOnline, out var joinOnline,
            () => BrakemanNetwork.Instance?.JoinOnline(codeField.text));

        startButtons = new[] { hostLan, joinLan, hostOnline, joinOnline };

        // --- Durum satırı ---
        var st = CardPanel(panel, "Status", new Color(0.05f, 0.05f, 0.055f, 0.92f), AccentDim);
        st.Place(MR, MR, new Vector2(-130f, -390f), new Vector2(620f, 64f));
        statusRoot = st.gameObject;
        statusText = Label(st, "Text", "", Bold, 22, Ink, TextAnchor.MiddleCenter);
        statusText.rectTransform.Fill(16, 0, 16, 0);

        // --- Alt bilgi ---
        var help = Label(panel, "Help", "WASD hareket   ·   E / Q etkileşim   ·   Sol tık vur   ·   F fener   ·   M harita   ·   Esc menü", Body, 20, Faint);
        help.rectTransform.Place(BL, BL, new Vector2(140f, 16f), new Vector2(1000f, 30f));
        var ver = Label(panel, "Version", "v0.7  ·  PROTOTİP", Bold, 18, Faint, TextAnchor.LowerRight);
        ver.rectTransform.Place(BR, BR, new Vector2(-40f, 34f), new Vector2(400f, 30f));
    }

    RectTransform playCard;
    InputField nameField;
    UiButton[] diffBtns;
    Text diffDesc;
    UiButton radioBtn;
    CanvasGroup playGroup;
    UiButton playBtn;
    bool playOpen;
    float playT;

    void LateUpdate()
    {
        // "Oyna" → sağdaki "Oyuna gir" kartı kayarak açılır / kapanır
        if (playCard == null) return;
        if (!menuPanel.activeSelf) playOpen = false;
        playT = Mathf.MoveTowards(playT, playOpen ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        float e = 1f - Mathf.Pow(1f - playT, 3f);
        playGroup.alpha = e;
        playGroup.interactable = playGroup.blocksRaycasts = playT > 0.5f;
        playCard.anchoredPosition = new Vector2(-130f + (1f - e) * 80f, 30f);
        if (playBtn != null) playBtn.Selected = playOpen;
    }

    void BuildJoinSection(RectTransform card, ref float y, string icon, string title, string desc,
                          string hostLabel, UnityEngine.Events.UnityAction host,
                          string placeholder, out InputField field, out UiButton hostBtn, out UiButton joinBtn,
                          UnityEngine.Events.UnityAction join)
    {
        var ic = IconImg(card, icon, Accent, 30f);
        ic.rectTransform.Place(TL, TL, new Vector2(34f, y), new Vector2(30f, 30f));
        var t = Label(card, "SecTitle", title, Bold, 26, Accent);
        t.rectTransform.Place(TL, TL, new Vector2(76f, y + 2f), new Vector2(500f, 32f));
        var dsc = Label(card, "SecDesc", desc, Body, 21, Muted);
        dsc.rectTransform.Place(TL, TL, new Vector2(34f, y - 34f), new Vector2(552f, 28f));
        y -= 76f;

        hostBtn = Btn(card, hostLabel, null, BtnStyle.Primary, new Vector2(552f, 62f), host);
        hostBtn.GetComponent<RectTransform>().Place(TL, TL, new Vector2(34f, y), new Vector2(552f, 62f));
        y -= 76f;

        field = Field(card, placeholder, new Vector2(396f, 58f));
        field.GetComponent<RectTransform>().Place(TL, TL, new Vector2(34f, y), new Vector2(396f, 58f));
        joinBtn = Btn(card, "Katıl", null, BtnStyle.Secondary, new Vector2(144f, 58f), join);
        joinBtn.GetComponent<RectTransform>().Place(TL, TL, new Vector2(442f, y), new Vector2(144f, 58f));
        y -= 82f;
    }

    // =====================================================================
    // AYARLAR
    // =====================================================================
    void BuildSettings(Transform root)
    {
        var holder = Img(root, "SettingsDim", null, new Color(0.01f, 0.012f, 0.014f, 0.8f), true);
        holder.rectTransform.Fill();
        settingsPanel = holder.gameObject;
        var panel = CardPanel(holder.transform, "Settings", Bg, new Color(1f, 1f, 1f, 0.12f));
        panel.Center(Vector2.zero, new Vector2(760f, 870f));
        Heading(panel, "Ayarlar", 64, TL, TL, new Vector2(40f, -30f), 500f);

        float y = -150f;
        volValue = SliderRow(panel, "Ses", ref y, 0f, 1f, GameSettings.Volume, v => { GameSettings.Volume = v; GameSettings.ApplyGlobal(); });
        musValue = SliderRow(panel, "Menü müziği", ref y, 0f, 1f, GameAudio.MusicVolume, v => GameAudio.MusicVolume = v);
        sensValue = SliderRow(panel, "Fare hassasiyeti", ref y, 0.02f, 0.4f, GameSettings.Sensitivity, v => GameSettings.Sensitivity = v);
        fovValue = SliderRow(panel, "Görüş açısı", ref y, 60f, 100f, GameSettings.Fov, v => GameSettings.Fov = v);

        var ql = Label(panel, "QualityLbl", "GRAFİK", Bold, 26, Ink);
        ql.rectTransform.Place(TL, TL, new Vector2(40f, y - 10f), new Vector2(220f, 40f));
        string[] qn = { "Düşük", "Orta", "Yüksek" };
        qualityBtns = new UiButton[3];
        for (int i = 0; i < 3; i++)
        {
            int slot = i;
            qualityBtns[i] = Btn(panel, qn[i], null, BtnStyle.Secondary, new Vector2(140f, 52f), () =>
            {
                GameSettings.Quality = QualityIndex(slot, QualitySettings.names.Length);
                GameSettings.ApplyGlobal();
            });
            qualityBtns[i].GetComponent<RectTransform>().Place(TL, TL, new Vector2(270f + i * 150f, y - 4f), new Vector2(140f, 52f));
        }
        y -= 80f;
        fullBtn = Btn(panel, "Tam ekran", null, BtnStyle.Secondary, new Vector2(440f, 52f), () =>
        {
            GameSettings.Fullscreen = !GameSettings.Fullscreen;
            GameSettings.ApplyGlobal();
        });
        fullBtn.GetComponent<RectTransform>().Place(TL, TL, new Vector2(270f, y - 4f), new Vector2(440f, 52f));
        y -= 72f;
        var tutBtn = Btn(panel, "Öğreticiyi tekrar göster", null, BtnStyle.Secondary, new Vector2(440f, 52f), () =>
        {
            ResetTutorial();
            PlayerController.Local?.ShowNotice("Öğretici sıfırlandı — bir sonraki seferde baştan gösterilecek.", 3f);
        });
        tutBtn.GetComponent<RectTransform>().Place(TL, TL, new Vector2(270f, y - 4f), new Vector2(440f, 52f));
        y -= 72f;
        radioBtn = Btn(panel, "Telsiz anonsları", null, BtnStyle.Secondary, new Vector2(440f, 52f), () =>
        {
            GameSettings.RadioOn = !GameSettings.RadioOn;
            GameSettings.Save();
        });
        radioBtn.GetComponent<RectTransform>().Place(TL, TL, new Vector2(270f, y - 4f), new Vector2(440f, 52f));

        var close = Btn(panel, "Kaydet ve kapat", "check", BtnStyle.Primary, new Vector2(360f, 64f), () =>
        {
            GameSettings.Save();
            settingsOpen = false;
        });
        close.GetComponent<RectTransform>().Place(BC, BC, new Vector2(0f, 36f), new Vector2(360f, 64f));
    }

    Text SliderRow(RectTransform panel, string label, ref float y, float min, float max, float value, UnityEngine.Events.UnityAction<float> onChange)
    {
        var l = Label(panel, "Lbl_" + label, Up(label), Bold, 26, Ink);
        l.rectTransform.Place(TL, TL, new Vector2(40f, y - 10f), new Vector2(230f, 40f));
        var s = MakeSlider(panel, new Vector2(330f, 40f), min, max, value, onChange);
        s.GetComponent<RectTransform>().Place(TL, TL, new Vector2(270f, y - 10f), new Vector2(330f, 40f));
        var v = Label(panel, "Val_" + label, "", Head, 34, Accent, TextAnchor.MiddleRight);
        v.rectTransform.Place(TL, TL, new Vector2(620f, y - 8f), new Vector2(100f, 40f));
        y -= 80f;
        return v;
    }

    // =====================================================================
    // LOBİ
    // =====================================================================
    void BuildLobby(Transform root)
    {
        var panel = Node("Lobby", root).Fill();
        lobbyPanel = panel.gameObject;

        Heading(panel, "Rol seç", 120, TL, TL, new Vector2(120f, -70f), 900f);
        var sub = Label(panel, "Sub", "Herkesin ayrı bir görevi var. Boş kalan rollere bot gelir.", Body, 28, Muted);
        sub.rectTransform.Place(TL, TL, new Vector2(122f, -210f), new Vector2(1000f, 36f));

        // Katılım bilgisi kartı
        var code = CardPanel(panel, "Code", new Color(0.035f, 0.04f, 0.045f, 0.92f), AccentDim);
        code.Place(TR, TR, new Vector2(-120f, -80f), new Vector2(600f, 160f));
        lobbyCodeKey = Label(code, "Key", "", Bold, 22, Muted);
        lobbyCodeKey.rectTransform.Place(TL, TL, new Vector2(28f, -18f), new Vector2(380f, 28f));
        lobbyCodeValue = Label(code, "Value", "", Head, 56, Accent);
        // uzun IP listesi kutudan taşmasın: sığana kadar küçülsün
        lobbyCodeValue.horizontalOverflow = HorizontalWrapMode.Wrap;
        lobbyCodeValue.verticalOverflow = VerticalWrapMode.Truncate;
        lobbyCodeValue.resizeTextForBestFit = true;
        lobbyCodeValue.resizeTextMinSize = 22;
        lobbyCodeValue.resizeTextMaxSize = 56;
        lobbyCodeValue.rectTransform.Place(TL, TL, new Vector2(26f, -48f), new Vector2(548f, 64f));
        var pill = Img(code, "Players", Pill, new Color(1f, 1f, 1f, 0.08f));
        pill.rectTransform.Place(TR, TR, new Vector2(-20f, -16f), new Vector2(150f, 32f));
        var pIcon = IconImg(pill.rectTransform, "people", Ink, 20f);
        pIcon.rectTransform.Place(ML, ML, new Vector2(14f, 0f), new Vector2(20f, 20f));
        lobbyPlayers = Label(pill.rectTransform, "Txt", "", Bold, 18, Ink);
        lobbyPlayers.rectTransform.Fill(42, 0, 8, 0);
        lobbyHint = Label(code, "Hint", "", Body, 19, Faint);
        lobbyHint.rectTransform.Place(BL, BL, new Vector2(28f, 12f), new Vector2(548f, 26f));

        // Rol kartları
        int n = RoleInfo.All.Length;
        roleOwner = new Text[n];
        roleOwnerDot = new Image[n];
        roleCardOutline = new Image[n];
        roleCardGlow = new Image[n];
        roleBtn = new UiButton[n];
        float w = n >= 5 ? 330f : 370f, gap = n >= 5 ? 22f : 30f, total = n * w + (n - 1) * gap;
        for (int i = 0; i < n; i++)
        {
            var role = RoleInfo.All[i];
            float x = -total / 2f + w / 2f + i * (w + gap);

            var glow = Img(panel, "Glow_" + role, Spr("glow"), Color.clear);
            glow.rectTransform.Center(new Vector2(x, -20f), new Vector2(w + 160f, 720f));
            roleCardGlow[i] = glow;

            var card = CardPanel(panel, "Card_" + role, new Color(0.05f, 0.052f, 0.058f, 0.96f), new Color(1f, 1f, 1f, 0.1f));
            card.Center(new Vector2(x, -20f), new Vector2(w, 540f));
            roleCardOutline[i] = card.Find("Outline").GetComponent<Image>();

            var stripes = Img(card, "Stripes", Spr("stripes"), new Color(1f, 0.66f, 0.24f, 0.12f));
            stripes.type = Image.Type.Tiled;
            stripes.rectTransform.anchorMin = new Vector2(0f, 1f);
            stripes.rectTransform.anchorMax = new Vector2(1f, 1f);
            stripes.rectTransform.pivot = new Vector2(0.5f, 1f);
            stripes.rectTransform.offsetMin = new Vector2(18f, -150f);
            stripes.rectTransform.offsetMax = new Vector2(-2f, -2f);

            var iconBg = Img(card, "IconGlow", Spr("glow"), new Color(1f, 0.66f, 0.24f, 0.35f));
            iconBg.rectTransform.Place(TC, MC, new Vector2(0f, -100f), new Vector2(200f, 200f));
            var ic = IconImg(card, RoleIcon(role), Accent, 96f);
            ic.rectTransform.Place(TC, MC, new Vector2(0f, -100f), new Vector2(96f, 96f));

            var nm = Label(card, "Name", Up(RoleInfo.Name(role)), Head, 66, Ink, TextAnchor.MiddleCenter);
            nm.rectTransform.Place(TC, TC, new Vector2(0f, -170f), new Vector2(w - 40f, 70f));
            var desc = Label(card, "Desc", RoleInfo.Description(role), Body, 22, Muted, TextAnchor.UpperCenter);
            desc.rectTransform.Place(TC, TC, new Vector2(0f, -250f), new Vector2(w - 56f, 150f));

            var ownerRow = Img(card, "OwnerRow", Pill, new Color(1f, 1f, 1f, 0.05f));
            ownerRow.rectTransform.Place(BC, BC, new Vector2(0f, 104f), new Vector2(w - 56f, 40f));
            roleOwnerDot[i] = Img(ownerRow.rectTransform, "Dot", Pill, Muted);
            roleOwnerDot[i].rectTransform.Place(ML, ML, new Vector2(16f, 0f), new Vector2(14f, 14f));
            roleOwner[i] = Label(ownerRow.rectTransform, "Owner", "", Bold, 20, Ink);
            roleOwner[i].rectTransform.Fill(40, 0, 10, 0);

            int idx = i;
            roleBtn[i] = Btn(card, "Seç", null, BtnStyle.Secondary, new Vector2(w - 56f, 64f), () => OnRoleClicked(idx));
            roleBtn[i].GetComponent<RectTransform>().Place(BC, BC, new Vector2(0f, 26f), new Vector2(w - 56f, 64f));
        }

        startGameBtn = Btn(panel, "Oyunu başlat", "play", BtnStyle.Primary, new Vector2(480f, 86f), () => RoleManager.Instance?.StartGameRpc());
        startGameBtn.GetComponent<RectTransform>().Place(BC, BC, new Vector2(0f, 60f), new Vector2(480f, 86f));
        waitText = Label(panel, "Wait", "Host'un oyunu başlatması bekleniyor...", Bold, 28, Accent, TextAnchor.MiddleCenter);
        waitText.rectTransform.Place(BC, BC, new Vector2(0f, 72f), new Vector2(900f, 60f));
        var leave = Btn(panel, "Bağlantıyı kes", "exit", BtnStyle.Danger, new Vector2(280f, 58f), () => BrakemanNetwork.Instance?.Leave());
        leave.GetComponent<RectTransform>().Place(BL, BL, new Vector2(120f, 74f), new Vector2(280f, 58f));

        // zorluk (kurucu seçer, herkes görür)
        var dl = Label(panel, "DiffLbl", "ZORLUK", Bold, 22, Accent, TextAnchor.MiddleRight);
        dl.rectTransform.Place(BR, BR, new Vector2(-600f, 74f), new Vector2(140f, 58f));
        diffBtns = new UiButton[3];
        for (int i = 0; i < 3; i++)
        {
            byte d = (byte)i;
            diffBtns[i] = Btn(panel, RoleManager.DiffName(i), null, BtnStyle.Secondary, new Vector2(146f, 58f), () => RoleManager.Instance?.SetDifficultyRpc(d), 26);
            diffBtns[i].GetComponent<RectTransform>().Place(BR, BR, new Vector2(-120f - (2 - i) * 156f, 74f), new Vector2(146f, 58f));
        }
        diffDesc = Label(panel, "DiffDesc", "", Body, 19, Muted, TextAnchor.MiddleRight);
        diffDesc.rectTransform.Place(BR, BR, new Vector2(-120f, 34f), new Vector2(620f, 30f));
    }

    void OnRoleClicked(int index)
    {
        var rm = RoleManager.Instance;
        if (rm != null) rm.RequestRoleRpc(RoleInfo.All[index]);
    }

    // =====================================================================
    // HUD
    // =====================================================================
    void BuildHud(Transform root)
    {
        var hud = Node("HUD", root).Fill();
        hudRoot = hud.gameObject;

        // Sis yaklaşınca kenarlar griye boğulur
        fogEdge = Img(hud, "FogEdge", Spr("vignette"), Color.clear);
        fogEdge.rectTransform.Fill(-200, -200, -200, -200);
        // Isırıldıysan kenarlar yeşile çalar, nabız gibi atar
        infectEdge = Img(hud, "InfectEdge", Spr("vignette"), Color.clear);
        infectEdge.rectTransform.Fill(-160, -160, -160, -160);
        // Zombi ısırınca kenarlar kırmızı yanar; can azaldıkça kırmızı kalır
        hurtEdge = Img(hud, "HurtEdge", Spr("vignette"), Color.clear);
        hurtEdge.rectTransform.Fill(-140, -140, -140, -140);

        BuildRoleCard(hud);
        BuildRoute(hud);
        BuildGauges(hud);
        BuildWagons(hud);
        BuildResources(hud);
        BuildMap(hud);
        BuildAmmo(hud);
        BuildStamina(hud);
        BuildMission(hud);
        BuildKitchenHud(hud);

        // Uyarı şeridi
        var w = CardPanel(hud, "Warning", new Color(0.2f, 0.05f, 0.04f, 0.9f));
        w.Place(TC, TC, new Vector2(0f, -172f), new Vector2(820f, 56f));
        warnRoot = w.gameObject;
        warnBg = w.GetComponent<Image>();
        warnLine = Img(w, "Line", null, Danger);
        warnLine.rectTransform.anchorMin = new Vector2(0f, 0f);
        warnLine.rectTransform.anchorMax = new Vector2(1f, 0f);
        warnLine.rectTransform.pivot = new Vector2(0.5f, 0f);
        warnLine.rectTransform.offsetMin = new Vector2(16f, 0f);
        warnLine.rectTransform.offsetMax = new Vector2(-16f, 3f);
        warnIcon = IconImg(w, "warning", Danger, 32f);
        warnIcon.rectTransform.Place(ML, ML, new Vector2(20f, 0f), new Vector2(32f, 32f));
        warnText = Label(w, "Text", "", Head, 38, Ink, TextAnchor.MiddleCenter);
        warnText.rectTransform.Fill(60, 0, 20, -2);

        // Makas yaklaşıyor ipucu (Makasçı olmayanlar)
        var jc = Img(hud, "Junction", Pill, new Color(0.03f, 0.035f, 0.04f, 0.82f));
        jc.rectTransform.Place(TC, TC, new Vector2(0f, -132f), new Vector2(560f, 32f));
        junctionRoot = jc.gameObject;
        var jIcon = IconImg(jc.rectTransform, "switch", Accent, 18f);
        jIcon.rectTransform.Place(ML, ML, new Vector2(14f, 0f), new Vector2(18f, 18f));
        junctionText = Label(jc.rectTransform, "Text", "", Bold, 18, Ink, TextAnchor.MiddleCenter);
        junctionText.rectTransform.Fill(36, 0, 14, 0);

        // İstasyon afişi
        var stRoot = Node("Station", hud).Place(MC, MC, new Vector2(0f, 150f), new Vector2(1200f, 180f));
        stationGroup = stRoot.gameObject.AddComponent<CanvasGroup>();
        stationGroup.alpha = 0f;
        stationGroup.blocksRaycasts = false;
        stationKicker = Label(stRoot, "Kicker", "İSTASYON", Bold, 26, Accent, TextAnchor.MiddleCenter);
        stationKicker.rectTransform.Place(TC, TC, new Vector2(0f, 0f), new Vector2(600f, 30f));
        stationName = Label(stRoot, "Name", "", Head, 96, Ink, TextAnchor.MiddleCenter);
        stationName.rectTransform.Place(TC, TC, new Vector2(0f, -26f), new Vector2(1200f, 100f));
        stationSub = Label(stRoot, "Sub", "", Body, 26, Muted, TextAnchor.MiddleCenter);
        stationSub.rectTransform.Place(TC, TC, new Vector2(0f, -128f), new Vector2(1200f, 34f));

        // Nişangah, bildirim, etkileşim
        crosshair = Img(hud, "Crosshair", Spr("crosshair"), new Color(1f, 1f, 1f, 0.85f));
        crosshair.rectTransform.Center(Vector2.zero, new Vector2(30f, 30f));

        var nb = Img(hud, "Notice", Pill, new Color(0.03f, 0.035f, 0.04f, 0.85f));
        nb.rectTransform.Place(TC, TC, new Vector2(0f, -238f), new Vector2(900f, 40f));
        noticeRoot = nb.gameObject;
        noticeText = Label(nb.rectTransform, "Text", "", Bold, 22, Accent, TextAnchor.MiddleCenter);
        noticeText.rectTransform.Fill(20, 0, 20, 0);

        var pr = Img(hud, "Prompt", Pill, new Color(0.03f, 0.035f, 0.04f, 0.85f));
        pr.rectTransform.Center(new Vector2(0f, -90f), new Vector2(760f, 52f));
        promptRoot = pr.gameObject;
        var prO = Img(pr.rectTransform, "Outline", PillOutline, AccentDim);
        prO.rectTransform.Fill();
        promptText = Label(pr.rectTransform, "Text", "", Bold, 26, Accent, TextAnchor.MiddleCenter);
        promptText.rectTransform.Fill(20, 0, 20, 0);

        var help = Label(hud, "Help", "", Body, 16, new Color(1f, 1f, 1f, 0.32f), TextAnchor.LowerCenter);
        help.rectTransform.Place(BC, BC, new Vector2(0f, 8f), new Vector2(880f, 44f));   // köşe kartlarının arasına sığar
        help.horizontalOverflow = HorizontalWrapMode.Wrap;
        hudHelp = help;

        // Ölüm ekranı
        var dr = Node("Death", hud).Fill();
        deathRoot = dr.gameObject;
        var dv = Img(dr, "RedVignette", Spr("vignette"), new Color(0.45f, 0.02f, 0.02f, 0.95f));
        dv.rectTransform.Fill(-100, -100, -100, -100);
        var dIcon = IconImg(dr, "skull", Danger, 90f);
        dIcon.rectTransform.Center(new Vector2(0f, 120f), new Vector2(90f, 90f));
        var dt = Label(dr, "Title", "ÖLDÜN", Head, 130, Danger, TextAnchor.MiddleCenter);
        dt.rectTransform.Center(new Vector2(0f, 10f), new Vector2(900f, 130f));
        deathSub = Label(dr, "Sub", "", Bold, 30, Ink, TextAnchor.MiddleCenter);
        deathSub.rectTransform.Center(new Vector2(0f, -70f), new Vector2(900f, 40f));
        deathRoot.SetActive(false);
    }

    void BuildRoleCard(RectTransform hud)
    {
        var card = CardPanel(hud, "RoleCard", new Color(0.03f, 0.035f, 0.04f, 0.82f), new Color(1f, 1f, 1f, 0.08f));
        card.Place(TL, TL, new Vector2(28f, -24f), new Vector2(470f, 152f));
        var sq = Img(card, "IconBg", Cut, new Color(1f, 0.66f, 0.24f, 0.16f));
        sq.rectTransform.Place(TL, TL, new Vector2(16f, -16f), new Vector2(64f, 64f));
        roleIcon = IconImg(sq.rectTransform, "person", Accent, 40f);
        roleIcon.rectTransform.Center(Vector2.zero, new Vector2(40f, 40f));
        var k = Label(card, "Kicker", "ROLÜN", Bold, 18, Muted);
        k.rectTransform.Place(TL, TL, new Vector2(96f, -12f), new Vector2(200f, 22f));
        roleName = Label(card, "Name", "", Head, 46, Ink);
        roleName.rectTransform.Place(TL, TL, new Vector2(95f, -38f), new Vector2(360f, 46f));
        roleHint = Label(card, "Hint", "", Body, 19, Muted, TextAnchor.UpperLeft);
        roleHint.rectTransform.Place(TL, TL, new Vector2(18f, -92f), new Vector2(436f, 52f));
        roleHint.verticalOverflow = VerticalWrapMode.Truncate;
        roleHint.resizeTextForBestFit = true;
        roleHint.resizeTextMinSize = 15;
        roleHint.resizeTextMaxSize = 19;

        var chip = Img(hud, "Players", Pill, new Color(0.03f, 0.035f, 0.04f, 0.82f));
        chip.rectTransform.Place(TL, TL, new Vector2(28f, -186f), new Vector2(150f, 32f));
        var pI = IconImg(chip.rectTransform, "people", Muted, 18f);
        pI.rectTransform.Place(ML, ML, new Vector2(12f, 0f), new Vector2(18f, 18f));
        playersChip = Label(chip.rectTransform, "Txt", "", Bold, 18, Muted);
        playersChip.rectTransform.Fill(38, 0, 6, 0);

        var carry = Img(hud, "Carry", Pill, new Color(1f, 0.66f, 0.24f, 0.9f));
        carry.rectTransform.Place(TL, TL, new Vector2(188f, -186f), new Vector2(250f, 32f));
        carryPill = carry.gameObject;
        var cI = IconImg(carry.rectTransform, "coal", new Color(0.08f, 0.06f, 0.04f), 20f);
        cI.rectTransform.Place(ML, ML, new Vector2(12f, 0f), new Vector2(20f, 20f));
        var ct = Label(carry.rectTransform, "Txt", "ELİNDE KÖMÜR VAR", Bold, 18, new Color(0.08f, 0.06f, 0.04f), TextAnchor.MiddleLeft, false);
        ct.rectTransform.Fill(40, 0, 6, 0);
    }

    void BuildRoute(RectTransform hud)
    {
        var card = CardPanel(hud, "Route", new Color(0.03f, 0.035f, 0.04f, 0.82f), new Color(1f, 1f, 1f, 0.08f));
        card.Place(TC, TC, new Vector2(0f, -22f), new Vector2(940f, 104f));
        routeCard = card;

        var track = Node("Track", card);
        track.anchorMin = new Vector2(0f, 1f);
        track.anchorMax = new Vector2(1f, 1f);
        track.pivot = new Vector2(0.5f, 0.5f);
        track.offsetMin = new Vector2(72f, -44f);
        track.offsetMax = new Vector2(-48f, -24f);

        // Sabit sis ikonu çubuğun solunda (yazıların üstüne binmesin)
        var fogLegend = IconImg(card, "fog", new Color(0.85f, 0.87f, 0.9f), 24f);
        fogLegend.rectTransform.Place(TL, MC, new Vector2(48f, -34f), new Vector2(24f, 24f));

        var line = Img(track, "Line", Pill, new Color(1f, 1f, 1f, 0.12f));
        line.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        line.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        line.rectTransform.sizeDelta = new Vector2(0f, 6f);

        var fog = Img(track, "Fog", Pill, new Color(0.6f, 0.62f, 0.64f, 0.55f));
        routeFog = fog.rectTransform;
        routeFog.anchorMin = new Vector2(0f, 0f);
        routeFog.anchorMax = new Vector2(0.2f, 1f);
        routeFog.offsetMin = routeFog.offsetMax = Vector2.zero;
        // Sis cephesi: ince dikey çizgi
        var fogEdgeLine = Img(track, "FogFront", Pill, new Color(0.9f, 0.92f, 0.95f, 0.9f));
        routeFogEdge = fogEdgeLine.rectTransform;
        routeFogEdge.pivot = new Vector2(0.5f, 0.5f);
        routeFogEdge.sizeDelta = new Vector2(4f, 22f);

        for (int i = 0; i < 12; i++)
        {
            var m = Img(track, "Mark" + i, Pill, Color.white);
            m.gameObject.SetActive(false);
            routeMarks.Add(m);
        }

        var stIcon = IconImg(track, "flag", Good, 26f);
        routeStation = stIcon.rectTransform;
        routeStation.pivot = new Vector2(0.2f, 0.15f);

        var trGlow = Img(track, "TrainGlow", Spr("glow"), new Color(1f, 0.66f, 0.24f, 0.45f));
        var trIcon = IconImg(trGlow.rectTransform, "train", Accent, 30f);
        trIcon.rectTransform.Center(Vector2.zero, new Vector2(30f, 30f));
        routeTrain = trGlow.rectTransform;
        routeTrain.sizeDelta = new Vector2(48f, 48f);

        routeFogText = Label(card, "FogText", "", Bold, 20, Ink, TextAnchor.MiddleLeft);
        routeFogText.rectTransform.Place(BL, BL, new Vector2(36f, 12f), new Vector2(560f, 28f));
        routeNextText = Label(card, "NextText", "", Bold, 20, Ink, TextAnchor.MiddleRight);
        routeNextText.rectTransform.Place(BR, BR, new Vector2(-36f, 12f), new Vector2(320f, 28f));
    }

    void BuildGauges(RectTransform hud)
    {
        var card = CardPanel(hud, "Gauges", new Color(0.03f, 0.035f, 0.04f, 0.82f), new Color(1f, 1f, 1f, 0.08f));
        card.Place(TR, TR, new Vector2(-28f, -24f), new Vector2(410f, 286f));
        gaugesRoot = card;

        // Kazanla işi olmayanlar için sadece küçük hız göstergesi
        var chip = CardPanel(hud, "SpeedChip", new Color(0.03f, 0.035f, 0.04f, 0.82f), new Color(1f, 1f, 1f, 0.08f));
        chip.Place(TR, TR, new Vector2(-28f, -24f), new Vector2(260f, 104f));
        speedChip = chip.gameObject;
        speedChipText = Label(chip, "Speed", "0", Head, 84, Ink, TextAnchor.UpperRight);
        speedChipText.rectTransform.Place(TL, TL, new Vector2(16f, -4f), new Vector2(120f, 90f));
        var cu = Label(chip, "Unit", "KM/SA", Bold, 20, Muted);
        cu.rectTransform.Place(TL, TL, new Vector2(146f, -28f), new Vector2(110f, 24f));
        speedChipState = Label(chip, "State", "", Bold, 18, Accent);
        speedChipState.rectTransform.Place(TL, TL, new Vector2(146f, -54f), new Vector2(110f, 24f));

        speedText = Label(card, "Speed", "0", Head, 110, Ink, TextAnchor.UpperLeft);
        speedText.rectTransform.Place(TL, TL, new Vector2(24f, -6f), new Vector2(200f, 110f));
        var unit = Label(card, "Unit", "KM/SA", Bold, 22, Muted);
        unit.rectTransform.Place(TL, TL, new Vector2(176f, -40f), new Vector2(120f, 26f));
        speedState = Label(card, "State", "", Bold, 20, Accent);
        speedState.rectTransform.Place(TL, TL, new Vector2(176f, -68f), new Vector2(220f, 26f));

        // Gaz kademesi
        var gl = Label(card, "NotchLbl", "GAZ", Bold, 18, Muted);
        gl.rectTransform.Place(TL, TL, new Vector2(24f, -118f), new Vector2(80f, 22f));
        string[] names = { "FREN", "1", "2", "3" };
        notchSeg = new Image[4];
        notchLbl = new Text[4];
        for (int i = 0; i < 4; i++)
        {
            var seg = Img(card, "Notch" + i, Cut, new Color(1f, 1f, 1f, 0.08f));
            float sw = i == 0 ? 82f : 68f;
            float sx = i == 0 ? 76f : 76f + 88f + (i - 1) * 74f;
            seg.rectTransform.Place(TL, TL, new Vector2(sx, -112f), new Vector2(sw, 32f));
            notchSeg[i] = seg;
            notchLbl[i] = Label(seg.rectTransform, "L", names[i], Head, 24, Muted, TextAnchor.MiddleCenter, false);
            notchLbl[i].rectTransform.Fill(0, 0, 0, -2);
        }

        // Basınç / ateş
        GaugeRow(card, "pressure", "BASINÇ", -166f, out pressureBar, out pressureVal);
        pressureBar.Mark(100f / 120f, new Color(1f, 0.3f, 0.24f, 0.9f));
        GaugeRow(card, "flame", "ATEŞ", -206f, out fireBar, out fireVal);

        var coalIc = IconImg(card, "coal", Muted, 22f);
        coalIc.rectTransform.Place(TL, TL, new Vector2(24f, -246f), new Vector2(22f, 22f));
        var coalL = Label(card, "CoalLbl", "KÖMÜR STOĞU", Bold, 18, Muted);
        coalL.rectTransform.Place(TL, TL, new Vector2(54f, -247f), new Vector2(180f, 22f));
        coalText = Label(card, "Coal", "", Head, 30, Ink, TextAnchor.MiddleRight);
        coalText.rectTransform.Place(TR, TR, new Vector2(-24f, -240f), new Vector2(100f, 32f));
    }

    void GaugeRow(RectTransform card, string icon, string label, float y, out Bar bar, out Text val)
    {
        var ic = IconImg(card, icon, Muted, 22f);
        ic.rectTransform.Place(TL, TL, new Vector2(24f, y), new Vector2(22f, 22f));
        var l = Label(card, "Lbl" + label, label, Bold, 18, Muted);
        l.rectTransform.Place(TL, TL, new Vector2(54f, y - 1f), new Vector2(90f, 22f));
        bar = MakeBar(card, "Bar" + label, new Vector2(186f, 12f));
        bar.root.Place(TL, TL, new Vector2(140f, y - 6f), new Vector2(186f, 12f));
        val = Label(card, "Val" + label, "", Head, 30, Ink, TextAnchor.MiddleRight);
        val.rectTransform.Place(TR, TR, new Vector2(-24f, y + 6f), new Vector2(70f, 32f));
    }

    void BuildWagons(RectTransform hud)
    {
        var card = CardPanel(hud, "Wagons", new Color(0.03f, 0.035f, 0.04f, 0.82f), new Color(1f, 1f, 1f, 0.08f));
        card.Place(TR, TR, new Vector2(-28f, -322f), new Vector2(410f, 150f));
        wagonsRoot = card;
        var t = Label(card, "Title", "VAGONLAR", Bold, 18, Muted);
        t.rectTransform.Place(TL, TL, new Vector2(24f, -12f), new Vector2(200f, 22f));

        int n = TrainDamage.WagonCount;
        wagonBar = new Bar[n];
        wagonHp = new Text[n];
        wagonType = new Text[n];
        wagonIcon = new Image[n];
        float colW = 362f / n;
        for (int i = 0; i < n; i++)
        {
            float x = 24f + i * colW;
            wagonIcon[i] = IconImg(card, "wagon", Ink, 40f);
            wagonIcon[i].rectTransform.Place(TL, TL, new Vector2(x + (colW - 48f) / 2f, -36f), new Vector2(40f, 40f));
            var num = Label(card, "Num" + i, (i + 1).ToString(), Head, 20, new Color(0.05f, 0.05f, 0.05f), TextAnchor.MiddleCenter, false);
            num.rectTransform.Place(TL, TL, new Vector2(x + (colW - 48f) / 2f, -40f), new Vector2(40f, 20f));
            wagonBar[i] = MakeBar(card, "Hp" + i, new Vector2(colW - 14f, 8f));
            wagonBar[i].root.Place(TL, TL, new Vector2(x, -84f), new Vector2(colW - 14f, 8f));
            wagonHp[i] = Label(card, "HpTxt" + i, "", Head, 24, Ink, TextAnchor.MiddleCenter);
            wagonHp[i].rectTransform.Place(TL, TL, new Vector2(x, -96f), new Vector2(colW - 14f, 26f));
            wagonType[i] = Label(card, "Type" + i, "", Bold, 16, Muted, TextAnchor.MiddleCenter);
            wagonType[i].rectTransform.Place(TL, TL, new Vector2(x - 4f, -122f), new Vector2(colW - 6f, 18f));
        }
    }

    void BuildResources(RectTransform hud)
    {
        var card = CardPanel(hud, "Resources", new Color(0.03f, 0.035f, 0.04f, 0.82f), new Color(1f, 1f, 1f, 0.08f));
        card.Place(BL, BL, new Vector2(28f, 40f), new Vector2(470f, 268f));
        resRoot = card;

        // Hurda / nadir / yolcu
        string[] icons = { "scrap", "gem", "people" };
        string[] names = { "HURDA", "NADİR", "YOLCU" };
        var vals = new Text[3];
        for (int i = 0; i < 3; i++)
        {
            float x = 18f + i * 148f;
            var box = Img(card, "Res" + i, Cut, new Color(1f, 1f, 1f, 0.04f));
            box.rectTransform.Place(TL, TL, new Vector2(x, -16f), new Vector2(138f, 70f));
            var ic = IconImg(box.rectTransform, icons[i], Accent, 28f);
            ic.rectTransform.Place(ML, ML, new Vector2(12f, 0f), new Vector2(28f, 28f));
            vals[i] = Label(box.rectTransform, "Val", "0", Head, 40, Ink);
            vals[i].rectTransform.Place(TL, TL, new Vector2(50f, -6f), new Vector2(84f, 40f));
            var l = Label(box.rectTransform, "Lbl", names[i], Bold, 16, Muted);
            l.rectTransform.Place(BL, BL, new Vector2(51f, 6f), new Vector2(84f, 18f));
        }
        scrapText = vals[0];
        rareText = vals[1];
        passText = vals[2];

        var bt = Label(card, "BonusTitle", "VAGON BONUSLARI", Bold, 18, Muted);
        bt.rectTransform.Place(TL, TL, new Vector2(20f, -98f), new Vector2(300f, 22f));
        var wtypes = (WagonType[])System.Enum.GetValues(typeof(WagonType));
        bonusText = new Text[wtypes.Length];
        bonusDot = new Image[wtypes.Length];
        for (int i = 0; i < wtypes.Length; i++)
        {
            float y = -126f - i * 24f;
            bonusDot[i] = Img(card, "Dot" + i, Pill, Good);
            bonusDot[i].rectTransform.Place(TL, TL, new Vector2(22f, y - 6f), new Vector2(10f, 10f));
            bonusText[i] = Label(card, "Bonus" + i, "", Body, 19, Ink);
            bonusText[i].rectTransform.Place(TL, TL, new Vector2(42f, y + 2f), new Vector2(410f, 24f));
        }
        upgradesText = Label(hud, "Upgrades", "", Bold, 18, Ink);
        upgradesText.rectTransform.Place(BL, BL, new Vector2(30f, 314f), new Vector2(700f, 24f));
    }

    void BuildMap(RectTransform hud)
    {
        var card = CardPanel(hud, "Map", new Color(0.03f, 0.035f, 0.04f, 0.86f), AccentDim);
        card.Place(BR, BR, new Vector2(-28f, 40f), new Vector2(470f, 270f));
        mapRoot = card.gameObject;
        var ic = IconImg(card, "switch", Accent, 26f);
        ic.rectTransform.Place(TL, TL, new Vector2(20f, -16f), new Vector2(26f, 26f));
        var t = Label(card, "Title", "HARİTA  ·  SADECE SEN GÖRÜRSÜN", Bold, 18, Accent);
        t.rectTransform.Place(TL, TL, new Vector2(54f, -18f), new Vector2(400f, 24f));
        mapText = Label(card, "Text", "", Body, 20, Ink, TextAnchor.UpperLeft);
        mapText.rectTransform.Fill(22, 16, 14, 52);
        mapText.resizeTextForBestFit = true;      // uzun liste kartın dışına taşmasın
        mapText.resizeTextMinSize = 13;
        mapText.resizeTextMaxSize = 20;
        mapText.horizontalOverflow = HorizontalWrapMode.Wrap;
        mapText.verticalOverflow = VerticalWrapMode.Truncate;
    }

    Bar staminaBar;
    Text staminaWeapon, staminaLabel;
    GameObject staminaRoot;

    void BuildStamina(RectTransform hud)
    {
        var card = CardPanel(hud, "Stamina", new Color(0.03f, 0.035f, 0.04f, 0.72f), new Color(1f, 1f, 1f, 0.06f));
        card.Place(BC, BC, new Vector2(0f, 162f), new Vector2(520f, 58f));
        staminaRoot = card.gameObject;
        staminaLabel = Label(card, "Lbl", "DAYANIKLILIK", Bold, 15, Muted);
        staminaLabel.rectTransform.Place(TL, TL, new Vector2(16f, -6f), new Vector2(150f, 20f));
        staminaWeapon = Label(card, "Weapon", "", Bold, 15, Ink, TextAnchor.UpperRight);
        staminaWeapon.rectTransform.Place(TR, TR, new Vector2(-16f, -6f), new Vector2(330f, 20f));
        staminaBar = MakeBar(card, "Bar", new Vector2(488f, 12f));
        staminaBar.root.Place(BC, BC, new Vector2(0f, 12f), new Vector2(488f, 12f));
    }

    // Gizli görev kartı (sadece görev sahibi görür) — rol kartının altında
    Image infectEdge, missionIcon, hurtEdge;
    GameObject missionRoot;
    Text missionTitle, missionBody, missionStatus;
    Bar missionReveal;

    void BuildMission(RectTransform hud)
    {
        var card = CardPanel(hud, "Mission", new Color(0.03f, 0.035f, 0.04f, 0.86f), new Color(1f, 0.78f, 0.3f, 0.25f));
        card.Place(TL, TL, new Vector2(28f, -228f), new Vector2(470f, 158f));
        missionRoot = card.gameObject;
        var sq = Img(card, "IconBg", Cut, new Color(1f, 0.78f, 0.3f, 0.14f));
        sq.rectTransform.Place(TL, TL, new Vector2(16f, -16f), new Vector2(48f, 48f));
        missionIcon = IconImg(sq.rectTransform, "gem", Accent, 30f);
        missionIcon.rectTransform.Center(Vector2.zero, new Vector2(30f, 30f));
        var k = Label(card, "Kicker", "GİZLİ GÖREV  ·  SADECE SEN GÖRÜYORSUN", Bold, 15, Muted);
        k.rectTransform.Place(TL, TL, new Vector2(78f, -14f), new Vector2(380f, 20f));
        missionTitle = Label(card, "Title", "", Head, 34, Ink);
        missionTitle.rectTransform.Place(TL, TL, new Vector2(77f, -32f), new Vector2(380f, 36f));
        missionBody = Label(card, "Body", "", Body, 17, Muted, TextAnchor.UpperLeft);
        missionBody.rectTransform.Place(TL, TL, new Vector2(18f, -74f), new Vector2(436f, 50f));
        missionBody.horizontalOverflow = HorizontalWrapMode.Wrap;
        missionBody.verticalOverflow = VerticalWrapMode.Truncate;
        missionBody.resizeTextForBestFit = true;
        missionBody.resizeTextMinSize = 13;
        missionBody.resizeTextMaxSize = 17;
        missionStatus = Label(card, "Status", "", Bold, 16, Accent);
        missionStatus.rectTransform.Place(BL, BL, new Vector2(18f, 12f), new Vector2(436f, 22f));
        missionReveal = MakeBar(card, "Reveal", new Vector2(436f, 5f));
        missionReveal.root.Place(BC, BC, new Vector2(0f, 5f), new Vector2(436f, 5f));
        missionRoot.SetActive(false);
    }

    void BuildAmmo(RectTransform hud)
    {
        var card = CardPanel(hud, "Ammo", new Color(0.03f, 0.035f, 0.04f, 0.82f), new Color(1f, 1f, 1f, 0.08f));
        card.Place(BC, BC, new Vector2(0f, 46f), new Vector2(460f, 104f));
        ammoRoot = card.gameObject;

        // Sol: mermi
        var b = IconImg(card, "bullet", Accent, 44f);
        b.rectTransform.Place(ML, ML, new Vector2(22f, 0f), new Vector2(44f, 44f));
        ammoMag = Label(card, "Mag", "6", Head, 80, Ink, TextAnchor.MiddleRight);
        ammoMag.rectTransform.Place(ML, ML, new Vector2(70f, 2f), new Vector2(84f, 90f));
        var ml = Label(card, "MagLbl", "MERMİ  ·  R DOLDUR", Bold, 16, Muted);
        ml.rectTransform.Place(ML, ML, new Vector2(164f, 22f), new Vector2(160f, 20f));
        ammoReserve = Label(card, "Res", "/ 24", Head, 34, Muted);
        ammoReserve.rectTransform.Place(ML, ML, new Vector2(164f, -10f), new Vector2(150f, 38f));

        // Ayraç
        var div = Img(card, "Div", null, new Color(1f, 1f, 1f, 0.1f));
        div.rectTransform.Place(ML, ML, new Vector2(330f, 0f), new Vector2(2f, 64f));

        // Sağ: fişek
        var f = IconImg(card, "flare", Danger, 30f);
        f.rectTransform.Place(ML, ML, new Vector2(350f, 10f), new Vector2(30f, 30f));
        ammoFlares = Label(card, "Flares", "3", Head, 42, Ink, TextAnchor.MiddleLeft);
        ammoFlares.rectTransform.Place(ML, ML, new Vector2(388f, 12f), new Vector2(60f, 44f));
        var g = Label(card, "G", "FİŞEK · G (açıkta)", Bold, 14, Muted);
        g.rectTransform.Place(ML, ML, new Vector2(346f, -24f), new Vector2(112f, 20f));
    }

    // =====================================================================
    // DURAKLATMA
    // =====================================================================
    void BuildPause(Transform root)
    {
        var panel = CardPanel(root, "Pause", Bg, new Color(1f, 1f, 1f, 0.12f));
        panel.Center(Vector2.zero, new Vector2(580f, 520f));
        pausePanel = panel.gameObject;
        Heading(panel, "Duraklatıldı", 72, TC, TC, new Vector2(0f, -36f), 520f);
        pauseInfo = Label(panel, "Info", "", Bold, 22, Muted, TextAnchor.MiddleCenter);
        pauseInfo.rectTransform.Place(TC, TC, new Vector2(0f, -140f), new Vector2(520f, 30f));
        var b1 = Btn(panel, "Devam", "play", BtnStyle.Primary, new Vector2(420f, 66f), () => paused = false);
        b1.GetComponent<RectTransform>().Place(TC, TC, new Vector2(0f, -196f), new Vector2(420f, 66f));
        var b2 = Btn(panel, "Ayarlar", "settings", BtnStyle.Secondary, new Vector2(420f, 62f), () => settingsOpen = true);
        b2.GetComponent<RectTransform>().Place(TC, TC, new Vector2(0f, -280f), new Vector2(420f, 62f));
        var b3 = Btn(panel, "Bağlantıyı kes", "exit", BtnStyle.Danger, new Vector2(420f, 62f), () => BrakemanNetwork.Instance?.Leave());
        b3.GetComponent<RectTransform>().Place(TC, TC, new Vector2(0f, -360f), new Vector2(420f, 62f));
    }

    // =====================================================================
    // OYUN SONU
    // =====================================================================
    void BuildEnd(Transform root)
    {
        var panel = Node("End", root).Fill();
        endPanel = panel.gameObject;

        endIcon = IconImg(panel, "flag", Accent, 96f);
        endIcon.rectTransform.Center(new Vector2(0f, 400f), new Vector2(80f, 80f));
        endKicker = Label(panel, "Kicker", "", Bold, 28, Muted, TextAnchor.MiddleCenter);
        endKicker.rectTransform.Center(new Vector2(0f, 338f), new Vector2(900f, 34f));
        endTitle = Label(panel, "Title", "", Head, 110, Accent, TextAnchor.MiddleCenter);
        endTitle.rectTransform.Center(new Vector2(0f, 262f), new Vector2(1600f, 120f));

        string[] icons = { "people", "train", "wagon" };
        string[] labels = { "KURTARILAN YOLCU", "KAT EDİLEN YOL", "SAĞLAM VAGON" };
        endStatValue = new Text[3];
        for (int i = 0; i < 3; i++)
        {
            var c = CardPanel(panel, "Stat" + i, new Color(0.04f, 0.045f, 0.05f, 0.94f), new Color(1f, 1f, 1f, 0.1f));
            c.Center(new Vector2(-360f + i * 360f, 120f), new Vector2(330f, 140f));
            var ic = IconImg(c, icons[i], Accent, 34f);
            ic.rectTransform.Place(TL, TL, new Vector2(24f, -22f), new Vector2(34f, 34f));
            var l = Label(c, "Lbl", labels[i], Bold, 19, Muted);
            l.rectTransform.Place(TL, TL, new Vector2(70f, -26f), new Vector2(240f, 26f));
            endStatValue[i] = Label(c, "Val", "", Head, 66, Ink);
            endStatValue[i].rectTransform.Place(BL, BL, new Vector2(24f, 10f), new Vector2(290f, 76f));
        }

        BuildEndStats(panel);

        // gizli görev açıklaması
        endMission = Label(panel, "Mission", "", Bold, 26, Ink, TextAnchor.MiddleCenter);
        endMission.rectTransform.Center(new Vector2(0f, -350f), new Vector2(1500f, 40f));

        restartBtn = Btn(panel, "Yeniden başla", "play", BtnStyle.Primary, new Vector2(400f, 76f), () => RoleManager.Instance?.RestartRpc());
        restartBtn.GetComponent<RectTransform>().Center(new Vector2(-215f, -430f), new Vector2(400f, 76f));
        endWait = Label(panel, "Wait", "Host'un yeniden başlatması bekleniyor...", Bold, 26, Accent, TextAnchor.MiddleCenter);
        endWait.rectTransform.Center(new Vector2(-215f, -430f), new Vector2(520f, 60f));
        var leave = Btn(panel, "Bağlantıyı kes", "exit", BtnStyle.Danger, new Vector2(400f, 76f), () => BrakemanNetwork.Instance?.Leave());
        leave.GetComponent<RectTransform>().Center(new Vector2(215f, -430f), new Vector2(400f, 76f));
    }

    // =====================================================================
    // ATÖLYE
    // =====================================================================
    void BuildUpgrades(Transform root)
    {
        var panel = CardPanel(root, "Upgrades", Bg, new Color(1f, 1f, 1f, 0.12f));
        panel.Center(Vector2.zero, new Vector2(1500f, 900f));
        upgradePanel = panel.gameObject;
        Heading(panel, "Atölye", 76, TL, TL, new Vector2(44f, -34f), 600f);
        var sub = Label(panel, "Sub", "Yağmada bulduğun hurda ve nadir parçalarla treni ve Nişancı'nın tüfeğini güçlendir.", Body, 24, Muted);
        sub.rectTransform.Place(TL, TL, new Vector2(46f, -128f), new Vector2(800f, 30f));

        // Kaynaklar
        upgradeScrap = ResChip(panel, "scrap", "HURDA", new Vector2(-220f, -44f));
        upgradeRare = ResChip(panel, "gem", "NADİR PARÇA", new Vector2(-40f, -44f));

        var types = (UpgradeType[])System.Enum.GetValues(typeof(UpgradeType));
        upgradeBtn = new UiButton[types.Length];
        upgradeOutline = new Image[types.Length];
        for (int i = 0; i < types.Length; i++)
        {
            var u = types[i];
            int col = i % 3, row = i / 3;
            const float cw = 456f, ch = 188f;
            bool weapon = Supplies.IsWeapon(u);
            var c = CardPanel(panel, "Up" + i, weapon ? new Color(0.075f, 0.065f, 0.05f, 0.96f) : new Color(0.06f, 0.062f, 0.068f, 0.96f), new Color(1f, 1f, 1f, 0.1f));
            c.Place(TL, TL, new Vector2(44f + col * (cw + 18f), -184f - row * (ch + 16f)), new Vector2(cw, ch));
            upgradeOutline[i] = c.Find("Outline").GetComponent<Image>();

            var sq = Img(c, "IconBg", Cut, new Color(1f, 0.66f, 0.24f, 0.14f));
            sq.rectTransform.Place(TL, TL, new Vector2(22f, -22f), new Vector2(78f, 78f));
            var ic = IconImg(sq.rectTransform, UpgradeIcon(u), Accent, 46f);
            ic.rectTransform.Center(Vector2.zero, new Vector2(46f, 46f));

            var nm = Label(c, "Name", Up(Supplies.UpgradeName(u)), Head, 42, Ink);
            nm.rectTransform.Place(TL, TL, new Vector2(118f, -16f), new Vector2(cw - 140f, 46f));
            if (weapon)
            {
                var tag = Label(c, "Tag", "TÜFEK", Bold, 15, Accent, TextAnchor.MiddleCenter);
                tag.rectTransform.Place(TL, TL, new Vector2(22f, -104f), new Vector2(78f, 20f));
            }
            var ds = Label(c, "Desc", Supplies.UpgradeDescription(u), Body, 20, Muted, TextAnchor.UpperLeft);
            ds.rectTransform.Place(TL, TL, new Vector2(120f, -64f), new Vector2(cw - 140f, 48f));

            Supplies.Cost(u, out int scrap, out int rare);
            CostChip(c, "scrap", scrap, new Vector2(22f, 22f));
            if (rare > 0) CostChip(c, "gem", rare, new Vector2(120f, 22f));

            upgradeBtn[i] = Btn(c, "Satın al", null, BtnStyle.Primary, new Vector2(170f, 50f), () => Supplies.Instance?.BuyRpc(u));
            upgradeBtn[i].GetComponent<RectTransform>().Place(BR, BR, new Vector2(-18f, 16f), new Vector2(170f, 50f));
        }

        var close = Btn(panel, "Kapat  (Esc)", null, BtnStyle.Secondary, new Vector2(300f, 60f), () => upgradesOpen = false);
        close.GetComponent<RectTransform>().Place(BC, BC, new Vector2(0f, 34f), new Vector2(300f, 60f));
    }

    Text ResChip(RectTransform parent, string icon, string label, Vector2 pos)
    {
        var box = Img(parent, "Res_" + label, Cut, new Color(1f, 1f, 1f, 0.05f));
        box.rectTransform.Place(TR, TR, pos, new Vector2(170f, 72f));
        var ic = IconImg(box.rectTransform, icon, Accent, 28f);
        ic.rectTransform.Place(ML, ML, new Vector2(14f, 0f), new Vector2(28f, 28f));
        var v = Label(box.rectTransform, "Val", "0", Head, 42, Ink);
        v.rectTransform.Place(TL, TL, new Vector2(54f, -4f), new Vector2(110f, 44f));
        var l = Label(box.rectTransform, "Lbl", label, Bold, 16, Muted);
        l.rectTransform.Place(BL, BL, new Vector2(55f, 6f), new Vector2(110f, 18f));
        return v;
    }

    void CostChip(RectTransform card, string icon, int amount, Vector2 pos)
    {
        var chip = Img(card, "Cost_" + icon, Pill, new Color(1f, 1f, 1f, 0.07f));
        chip.rectTransform.Place(BL, BL, pos, new Vector2(88f, 40f));
        var ic = IconImg(chip.rectTransform, icon, Accent, 22f);
        ic.rectTransform.Place(ML, ML, new Vector2(12f, 0f), new Vector2(22f, 22f));
        var t = Label(chip.rectTransform, "N", amount.ToString(), Head, 30, Ink);
        t.rectTransform.Fill(42, 0, 6, -2);
    }

    static string UpgradeIcon(UpgradeType u)
    {
        switch (u)
        {
            case UpgradeType.Zirh: return "wagon";
            case UpgradeType.VerimliKazan: return "flame";
            case UpgradeType.GucluFren: return "lever";
            case UpgradeType.Durbun: return "crosshair";
            case UpgradeType.UzunSarjor: return "bullet";
            case UpgradeType.NamluFreni: return "bolt";
            default: return "flare";
        }
    }
}
