// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.Dev.cs
// Mekanik: Sunum modu paneli [F9]: treni ışınla, kaynaklar, geliştirmeler, gizli görevler, olaylar.
// Neden:   Sunumda içeriği hızlıca göstermek için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UiKit;

/// <summary>
/// GameUI: SUNUM MODU paneli [F9] — sadece kurucu (host) açabilir. Bkz. DevMode.
///  Treni durağa ışınla · kaynaklar · geliştirmeler · gizli görevler · olaylar.
/// </summary>
public partial class GameUI
{
    bool devOpen;
    GameObject devPanel;
    Text devTag, devMissionText, devInfoText;
    readonly List<UiButton> devStationBtns = new List<UiButton>();
    readonly List<Text> devStationSubs = new List<Text>();
    readonly List<UiButton> devUpgradeBtns = new List<UiButton>();
    UiButton devUnlimited, devGod, devFog, devNoCreatures, devAxe, devLootHold;
    readonly UiButton[] devMissionBtns = new UiButton[3];
    Transform devPanelT;
    GameObject devPage1, devPage2;
    UiButton devTab1, devTab2;
    int devTab;
    Vector2 devStationsAt;
    const int DevStationRows = 3;   // en fazla 6 durak

    static void Dev(DevCmd c, int arg = 0) => PlayerController.Local?.DevRpc(c, arg);

    static UiButton DevBtn(Transform p, string label, Vector2 pos, Vector2 size, UnityAction a, BtnStyle st = BtnStyle.Secondary, int fs = 0)
    {
        var b = Btn(p, label, null, st, size, a, fs);
        b.GetComponent<RectTransform>().Place(TL, TL, pos, size);
        return b;
    }

    static void DevSection(Transform p, string title, Vector2 pos)
    {
        var t = Label(p, "Sec_" + title, Up(title), Head, 34, Accent);
        t.rectTransform.Place(TL, TL, pos, new Vector2(700f, 40f));
    }

    // =====================================================================
    void BuildDev(Transform root)
    {
        // HUD köşesinde küçük etiket (panel kapalıyken, bir anahtar açıksa)
        devTag = Label(root, "DevTag", "", Bold, 20, Accent, TextAnchor.UpperCenter);
        devTag.rectTransform.Place(TC, TC, new Vector2(0f, -8f), new Vector2(900f, 30f));
        devTag.gameObject.SetActive(false);

        var panel = CardPanel(root, "DevPanel", Bg, new Color(1f, 0.66f, 0.24f, 0.35f));
        panel.Center(Vector2.zero, new Vector2(1640f, 980f));
        devPanel = panel.gameObject;

        Heading(panel, "Sunum Modu", 64, TL, TL, new Vector2(40f, -24f), 600f);
        var sub = Label(panel, "Sub", "Sadece kurucu · [F9] aç / kapa · Yaptığın her şey herkese duyurulur.", Body, 21, Muted);
        sub.rectTransform.Place(TL, TL, new Vector2(42f, -100f), new Vector2(1200f, 28f));

        float L = 40f, R = 840f, colW = 760f;
        Vector2 half = new Vector2(372f, 54f), third = new Vector2(244f, 54f), quarter = new Vector2(181f, 54f);

        // ---------------- sekmeler: OYUN / SUNUM ----------------
        var page1 = Node("PageGame", panel); page1.Fill();
        var page2 = Node("PageShow", panel); page2.Fill();
        devPage1 = page1.gameObject; devPage2 = page2.gameObject;
        devPanelT = page1;
        devTab1 = DevBtn(panel, "Oyun", new Vector2(1640f - 40f - 2 * 210f - 12f, -36f), new Vector2(210f, 54f), () => devTab = 0, BtnStyle.Secondary, 26);
        devTab2 = DevBtn(panel, "Sunum araçları", new Vector2(1640f - 40f - 210f, -36f), new Vector2(210f, 54f), () => devTab = 1, BtnStyle.Secondary, 24);
        BuildDevShow(page2);

        // ---------------- SOL: tren ----------------
        float y = -146f;
        DevSection(page1, "Treni ışınla", new Vector2(L, y));
        y -= 46f;
        devStationsAt = new Vector2(L, y);   // durak düğmeleri sahne hazır olunca kurulur (BuildDevStations)
        y -= DevStationRows * 76f + 6f;
        DevBtn(page1, "250 m ileri", new Vector2(L, y), quarter, () => Dev(DevCmd.Forward, 250), BtnStyle.Secondary, 24);
        DevBtn(page1, "Durdur", new Vector2(L + 193f, y), quarter, () => Dev(DevCmd.Stop), BtnStyle.Secondary, 24);
        DevBtn(page1, "Tam yol", new Vector2(L + 386f, y), quarter, () => Dev(DevCmd.FullSpeed), BtnStyle.Secondary, 24);
        DevBtn(page1, "Herkes trene", new Vector2(L + 579f, y), quarter, () => Dev(DevCmd.Board), BtnStyle.Secondary, 24);

        y -= 86f;
        DevSection(page1, "Kaynaklar", new Vector2(L, y));
        y -= 46f;
        devUnlimited = DevBtn(page1, "Sınırsız kaynak", new Vector2(L, y), half, () => Dev(DevCmd.Unlimited), BtnStyle.Secondary, 26);
        DevBtn(page1, "Bir kere doldur", new Vector2(L + half.x + 16f, y), half, () => Dev(DevCmd.Fill), BtnStyle.Secondary, 26);
        var resInfo = Label(page1, "ResInfo", "Para 9999 · kömür 99 · hurda 99 · nadir 20 · mermi / fişek / erzak / taret kiti dolu", Body, 18, Muted);
        resInfo.rectTransform.Place(TL, TL, new Vector2(L + 2f, y - 58f), new Vector2(colW, 24f));

        y -= 104f;
        DevSection(page1, "Kolaylık", new Vector2(L, y));
        y -= 46f;
        devGod = DevBtn(page1, "Ölümsüzlük", new Vector2(L, y), quarter, () => Dev(DevCmd.God), BtnStyle.Secondary, 21);
        devFog = DevBtn(page1, "Sis dursun", new Vector2(L + 193f, y), quarter, () => Dev(DevCmd.FogFreeze), BtnStyle.Secondary, 21);
        devNoCreatures = DevBtn(page1, "Yaratık yok", new Vector2(L + 386f, y), quarter, () => Dev(DevCmd.NoCreatures), BtnStyle.Secondary, 21);
        devLootHold = DevBtn(page1, "Yağmada bekle", new Vector2(L + 579f, y), quarter, () => Dev(DevCmd.LootHold, 2), BtnStyle.Secondary, 21);
        var godInfo = Label(page1, "GodInfo", "Ölümsüzlük: hasar yok · Yağmada bekle: yağma süresi (5 dk) akmaz, tren istediğin kadar kalır.", Body, 18, Muted);
        godInfo.rectTransform.Place(TL, TL, new Vector2(L + 2f, y - 58f), new Vector2(colW, 24f));

        // ---------------- SAĞ: geliştirmeler, görevler, olaylar ----------------
        y = -146f;
        DevSection(page1, "Geliştirmeler (aç / kapa)", new Vector2(R, y));
        y -= 46f;
        int k = 0;
        foreach (UpgradeType u in System.Enum.GetValues(typeof(UpgradeType)))
        {
            int ui = (int)u;
            var pos = new Vector2(R + (k % 2) * (half.x + 16f), y - (k / 2) * 62f);
            devUpgradeBtns.Add(DevBtn(page1, Supplies.UpgradeName(u), pos, half, () => Dev(DevCmd.Upgrade, ui), BtnStyle.Secondary, 24));
            k++;
        }
        {
            var pos = new Vector2(R + (k % 2) * (half.x + 16f), y - (k / 2) * 62f);
            devAxe = DevBtn(page1, "Yangın Baltası", pos, half, () => Dev(DevCmd.Axe), BtnStyle.Secondary, 24);
            k++;
        }
        y -= Mathf.CeilToInt(k / 2f) * 62f;
        DevBtn(page1, "Taretler (Sv 3)", new Vector2(R, y), half, () => Dev(DevCmd.Turrets), BtnStyle.Secondary, 24);
        DevBtn(page1, "Hepsini aç", new Vector2(R + half.x + 16f, y), half, () => Dev(DevCmd.AllUpgrades), BtnStyle.Primary, 26);

        y -= 80f;
        DevSection(page1, "Gizli görevler", new Vector2(R, y));
        devMissionText = Label(page1, "MissionInfo", "", Bold, 20, Ink, TextAnchor.MiddleRight);
        devMissionText.rectTransform.Place(TL, TL, new Vector2(R + 250f, y - 2f), new Vector2(510f, 36f));
        y -= 46f;
        var kinds = new[] { MissionKind.Isirilmis, MissionKind.Koruyucu, MissionKind.Kacakci };
        var kindNames = new[] { "Isırılmış", "VIP Koruyucu", "Kaçakçı" };
        for (int i = 0; i < 3; i++)
        {
            int kk = (int)kinds[i];
            devMissionBtns[i] = DevBtn(page1, kindNames[i], new Vector2(R + i * 258f, y), third, () => Dev(DevCmd.MissionAssign, kk), BtnStyle.Secondary, 24);
        }
        y -= 62f;
        DevBtn(page1, "Bir adım ilerlet", new Vector2(R, y), half, () => Dev(DevCmd.MissionStep), BtnStyle.Secondary, 24);
        DevBtn(page1, "Görevi tamamla", new Vector2(R + half.x + 16f, y), half, () => Dev(DevCmd.MissionDone), BtnStyle.Primary, 24);

        y -= 80f;
        DevSection(page1, "Olay başlat", new Vector2(R, y));
        y -= 46f;
        DevBtn(page1, "Fırtına", new Vector2(R, y), third, () => Dev(DevCmd.Event, (int)RandomEventType.Firtina), BtnStyle.Secondary, 24);
        DevBtn(page1, "Buhar kaçağı", new Vector2(R + 258f, y), third, () => Dev(DevCmd.Event, (int)RandomEventType.BuharKacagi), BtnStyle.Secondary, 24);
        DevBtn(page1, "Yangın", new Vector2(R + 516f, y), third, () => Dev(DevCmd.Event, (int)RandomEventType.Yangin), BtnStyle.Secondary, 24);
        y -= 62f;
        DevBtn(page1, "Sis kabarması", new Vector2(R, y), third, () => Dev(DevCmd.Event, (int)RandomEventType.SisKabarmasi), BtnStyle.Secondary, 24);
        DevBtn(page1, "Zombi saldırısı", new Vector2(R + 258f, y), third, () => Dev(DevCmd.Zombies), BtnStyle.Danger, 24);
        DevBtn(page1, "Dev yaratık", new Vector2(R + 516f, y), third, () => Dev(DevCmd.Giant), BtnStyle.Danger, 24);

        // ---------------- alt ----------------
        devInfoText = Label(panel, "Info", "", Body, 21, Muted);
        devInfoText.rectTransform.Place(BL, BL, new Vector2(44f, 36f), new Vector2(1100f, 32f));
        var repair = Btn(panel, "Treni onar", null, BtnStyle.Secondary, new Vector2(240f, 56f), () => Dev(DevCmd.Repair));
        repair.GetComponent<RectTransform>().Place(BR, BR, new Vector2(-316f, 26f), new Vector2(240f, 56f));
        var close = Btn(panel, "Kapat  (F9)", null, BtnStyle.Secondary, new Vector2(260f, 56f), () => devOpen = false);
        close.GetComponent<RectTransform>().Place(BR, BR, new Vector2(-40f, 26f), new Vector2(260f, 56f));

        devPanel.SetActive(false);
    }

    /// <summary>F9 ile aç / kapa (sadece kurucu).</summary>
    void HandleDevInput(bool playing, Keyboard kb, bool esc)
    {
        HandleShowKeys(playing, kb, esc);
        if (!playing) devOpen = false;
        else if (kb != null && kb.f9Key.wasPressedThisFrame && !paused)
        {
            if (!DevMode.Allowed) PlayerController.Local?.ShowNotice("Sunum modu sadece kurucuda (host) açılır.", 2.5f);
            else
            {
                devOpen = !devOpen;
                if (devOpen) { mapOpen = false; upgradesOpen = false; shopOpen = false; }
                GameAudio.Play2D(devOpen ? "ui_open" : "ui_back", 0.45f);
            }
        }

        bool tag = playing && !devOpen && !DevFreeCam.Active && (DevMode.Flags != 0 || DevMode.TimeScale != 1f);
        if (devTag.gameObject.activeSelf != tag) devTag.gameObject.SetActive(tag);
        if (tag)
        {
            var parts = new List<string>();
            if (DevMode.Has(DevMode.Unlimited)) parts.Add("sınırsız kaynak");
            if (DevMode.Has(DevMode.God)) parts.Add("ölümsüz");
            if (DevMode.Has(DevMode.FogFreeze)) parts.Add("sis durdu");
            if (DevMode.Has(DevMode.NoCreatures)) parts.Add("yaratık yok");
            if (DevMode.TimeScale != 1f) parts.Add($"zaman {DevMode.TimeScale:0.##}x");
            devTag.text = "SUNUM MODU  ·  " + string.Join("  ·  ", parts);
        }
    }

    void BuildDevStations(WorldScroller ws)
    {
        if (devStationBtns.Count > 0 || ws == null || ws.stations == null) return;
        Vector2 half = new Vector2(372f, 54f);
        int n = Mathf.Min(ws.stations.Length, DevStationRows * 2);
        for (int i = 0; i < n; i++)
        {
            int idx = i;
            var pos = devStationsAt + new Vector2((i % 2) * (half.x + 16f), -(i / 2) * 76f);
            var b = DevBtn(devPanelT, ws.stations[i] != null ? ws.stations[i].stationName : "Durak", pos, half, () => Dev(DevCmd.Teleport, idx), BtnStyle.Secondary, 26);
            devStationBtns.Add(b);
            var s = Label(devPanelT, "StSub" + i, "", Body, 17, Muted, TextAnchor.UpperCenter);
            s.rectTransform.Place(TL, TL, pos + new Vector2(0f, -55f), new Vector2(half.x, 20f));
            devStationSubs.Add(s);
        }
    }

    void UpdateDev()
    {
        if (devPage1.activeSelf != (devTab == 0)) devPage1.SetActive(devTab == 0);
        if (devPage2.activeSelf != (devTab == 1)) devPage2.SetActive(devTab == 1);
        devTab1.Selected = devTab == 0;
        devTab2.Selected = devTab == 1;
        if (devTab == 1) UpdateDevShow();

        // Duraklar: tür ve uzaklık
        var ws = WorldScroller.Instance;
        BuildDevStations(ws);
        float d = TrainController.CurrentDistance;
        var tc = TrainController.Instance;
        Station here = null;
        if (tc != null) tc.IsAtStation(out here);
        for (int i = 0; i < devStationBtns.Count; i++)
        {
            var st = ws != null && ws.stations != null && i < ws.stations.Length ? ws.stations[i] : null;
            if (st == null) { devStationSubs[i].text = ""; continue; }
            bool last = i == ws.stations.Length - 1;
            string kind = last ? "SON DURAK — oyunu bitirir" : st.safeZone ? "Güvenli bölge" : st.optional ? "Yağma noktası (yan kol)" : "Yağma noktası";
            float diff = st.distance - d;
            string where = here == st ? "BURADASIN" : diff >= 0f ? $"{diff:0} m ileride" : $"{-diff:0} m geride";
            devStationSubs[i].text = $"{kind} · {where}";
            devStationSubs[i].color = here == st ? Good : last ? Danger : st.safeZone ? Cold : Muted;
            devStationBtns[i].Selected = here == st;
        }

        // Anahtarlar
        SetToggle(devUnlimited, "Sınırsız kaynak", DevMode.Has(DevMode.Unlimited));
        SetToggle(devGod, "Ölümsüzlük", DevMode.Has(DevMode.God));
        SetToggle(devFog, "Sis dursun", DevMode.Has(DevMode.FogFreeze));
        SetToggle(devNoCreatures, "Yaratık yok", DevMode.Has(DevMode.NoCreatures));
        SetToggle(devLootHold, "Yağmada bekle", DevMode.Has(DevMode.LootHold));

        int k = 0;
        foreach (UpgradeType u in System.Enum.GetValues(typeof(UpgradeType)))
        {
            if (k < devUpgradeBtns.Count) SetToggle(devUpgradeBtns[k], Supplies.UpgradeName(u), Supplies.Has(u));
            k++;
        }
        SetToggle(devAxe, "Yangın Baltası", Economy.HasAxe);

        // Gizli görev durumu
        var sm = SecretMission.Instance;
        string ms = "Görev yok";
        var kindNow = MissionKind.Yok;
        if (sm != null && sm.IsSpawned && sm.Kind.Value != MissionKind.Yok)
        {
            kindNow = sm.Kind.Value;
            var holder = PlayerController.FindByClient(sm.Holder.Value);
            string who = holder != null ? LootAssign.PlayerName(holder) : "?";
            string res = sm.Result.Value == MissionResult.Basarili ? "<color=#94DB6B>BAŞARILI</color>"
                       : sm.Result.Value == MissionResult.Basarisiz ? "<color=#FF4D3D>BAŞARISIZ</color>" : "sürüyor";
            string prog = kindNow == MissionKind.Koruyucu
                ? $"memnuniyet %{sm.Satisfaction.Value:0} · servis {sm.Served.Value}"
                : $"{sm.Progress.Value}/{SecretMission.Pieces}";
            ms = $"{SecretMission.Title(kindNow)} → {who} · {prog} · {res}";
        }
        devMissionText.text = ms;
        devMissionBtns[0].Selected = kindNow == MissionKind.Isirilmis;
        devMissionBtns[1].Selected = kindNow == MissionKind.Koruyucu;
        devMissionBtns[2].Selected = kindNow == MissionKind.Kacakci;

        // Alt bilgi
        var fog = FogSystem.Instance;
        string fogTxt = fog != null && fog.IsSpawned ? $"sis {fog.Gap:0} m geride" : "";
        devInfoText.text = $"Tren: {d:0} m · {TrainController.CurrentSpeed * 3.6f:0} km/sa · {fogTxt} · kasa {Economy.Cash} para";
    }

    // =====================================================================
    // SUNUM ARAÇLARI sekmesi: hazır demolar, kamera, zaman, ışık
    // =====================================================================
    UiButton devFreeCamBtn, devHideBtn;
    readonly List<UiButton> devTimeBtns = new List<UiButton>();
    readonly List<UiButton> devLookBtns = new List<UiButton>();
    readonly List<UiButton> devWeatherBtns = new List<UiButton>();
    static readonly float[] DevTimes = { 0.25f, 0.5f, 1f, 2f };
    bool uiHidden;

    void BuildDevShow(Transform page)
    {
        float L = 40f, R = 840f;
        Vector2 big = new Vector2(372f, 64f), half = new Vector2(372f, 54f), quarter = new Vector2(181f, 54f);

        // ---- SOL: hazır demolar
        float y = -146f;
        DevSection(page, "Hazır demolar (tek tık)", new Vector2(L, y));
        y -= 46f;
        var presets = new[]
        {
            ("Yağma demosu", "Maden Kasabası · kaynaklar dolu · sis durur · ölümsüz"),
            ("Savaş demosu", "Bütün geliştirmeler + taretler · zombiler ve dev yaratık"),
            ("Güvenli bölge", "Kül Kavşağı · sis durur · tüccar ve atölye"),
            ("Her şeyi sıfırla", "Anahtarlar kapanır · ışık ve zaman normale döner"),
        };
        for (int i = 0; i < presets.Length; i++)
        {
            int idx = i;
            var pos = new Vector2(L + (i % 2) * (big.x + 16f), y - (i / 2) * 98f);
            DevBtn(page, presets[i].Item1, pos, big, () => DevPreset(idx), i == 3 ? BtnStyle.Danger : BtnStyle.Primary, 30);
            var d = Label(page, "PresetSub" + i, presets[i].Item2, Body, 17, Muted, TextAnchor.UpperCenter);
            d.rectTransform.Place(TL, TL, pos + new Vector2(0f, -66f), new Vector2(big.x, 22f));
        }
        y -= 2 * 98f + 30f;

        DevSection(page, "Kamera ve ekran", new Vector2(L, y));
        y -= 46f;
        devFreeCamBtn = DevBtn(page, "Serbest kamera  [F10]", new Vector2(L, y), half, () => { devOpen = false; DevFreeCam.Toggle(); }, BtnStyle.Secondary, 24);
        devHideBtn = DevBtn(page, "Arayüzü gizle  [F11]", new Vector2(L + half.x + 16f, y), half, () => { devOpen = false; SetUiHidden(true); }, BtnStyle.Secondary, 24);
        var camInfo = Label(page, "CamInfo",
            "Serbest kamera: <b>WASD</b> uç · <b>E / Q</b> yukarı / aşağı · <b>Shift</b> hızlı · <b>Ctrl</b> yavaş · <b>fare tekeri</b> hız · " +
            "<b>T</b> treni takip et / bırak · <b>O</b> otomatik tur (trenin etrafında döner) · <b>F10</b> çık. " +
            "Arayüz gizliyken <b>F11</b> ya da <b>Esc</b> geri getirir. <b>F12</b> ekran görüntüsü (Resimler/BRAKEMAN).",
            Body, 19, Muted, TextAnchor.UpperLeft);
        camInfo.rectTransform.Place(TL, TL, new Vector2(L + 2f, y - 64f), new Vector2(760f, 80f));

        // ---- SAĞ: zaman ve ışık
        y = -146f;
        DevSection(page, "Zaman", new Vector2(R, y));
        y -= 46f;
        string[] tn = { "0.25x", "0.5x", "Normal", "2x" };
        for (int i = 0; i < DevTimes.Length; i++)
        {
            float t = DevTimes[i];
            devTimeBtns.Add(DevBtn(page, tn[i], new Vector2(R + i * 193f, y), quarter, () => DevMode.SetTimeScale(t), BtnStyle.Secondary, 26));
        }
        var tInfo = Label(page, "TimeInfo", "<b>[F8]</b> ağır çekim aç / kapa. Zaman sadece senin bilgisayarında değişir — tek kişilik sunumda kullan.", Body, 18, Muted, TextAnchor.UpperLeft);
        tInfo.rectTransform.Place(TL, TL, new Vector2(R + 2f, y - 62f), new Vector2(760f, 50f));

        y -= 132f;
        DevSection(page, "Işık ve hava", new Vector2(R, y));
        y -= 46f;
        string[] ln = { "Gece", "Şafak", "Gündüz", "Kızıl sis" };
        for (int i = 0; i < ln.Length; i++)
        {
            int look = i;
            devLookBtns.Add(DevBtn(page, ln[i], new Vector2(R + i * 193f, y), quarter, () => Dev(DevCmd.Look, look), BtnStyle.Secondary, 26));
        }
        y -= 62f;
        DevBtn(page, "Fırtına başlat", new Vector2(R, y), half, () => Dev(DevCmd.Event, (int)RandomEventType.Firtina), BtnStyle.Secondary, 24);
        DevBtn(page, "Sis kabarması", new Vector2(R + half.x + 16f, y), half, () => Dev(DevCmd.Event, (int)RandomEventType.SisKabarmasi), BtnStyle.Secondary, 24);
        y -= 62f;
        string[] wn = { "Oto hava", "Açık", "Yağmur", "Kar", "Pus" };
        for (int i = 0; i < wn.Length; i++)
        {
            int w = i - 1;
            devWeatherBtns.Add(DevBtn(page, wn[i], new Vector2(R + i * 152f, y), new Vector2(142f, 54f), () => Dev(DevCmd.Weather, w), BtnStyle.Secondary, 23));
        }
        var lInfo = Label(page, "LookInfo", "Işık ve hava herkese uygulanır. \"Oto hava\": yol boyunca kendiliğinden değişir. Tünelde yine kararır.", Body, 18, Muted, TextAnchor.UpperLeft);
        lInfo.rectTransform.Place(TL, TL, new Vector2(R + 2f, y - 62f), new Vector2(760f, 50f));
    }

    void DevPreset(int i)
    {
        Dev(DevCmd.Preset, i);
        if (i == 3)
        {
            DevMode.SetTimeScale(1f);
            if (DevFreeCam.Active) DevFreeCam.Toggle();
            SetUiHidden(false);
        }
        else devOpen = false;   // demo başlasın, panel kapansın
    }

    void SetUiHidden(bool hidden)
    {
        uiHidden = hidden;
        SetHidden(hidden);
    }

    /// <summary>F8 ağır çekim, F10 serbest kamera, F11 arayüzü gizle. Oyundan çıkınca hepsi normale döner.</summary>
    void HandleShowKeys(bool playing, Keyboard kb, bool esc)
    {
        if (kb != null && kb.f12Key.wasPressedThisFrame) TakeScreenshot();
        if (!playing)
        {
            if (uiHidden) SetUiHidden(false);
            if (DevFreeCam.Active) DevFreeCam.Toggle();
            if (!Mathf.Approximately(DevMode.TimeScale, 1f)) DevMode.SetTimeScale(1f);
            if (DevMode.Look != 0) DevMode.ApplyLook(0);
            return;
        }
        if (kb == null) return;
        if (kb.f11Key.wasPressedThisFrame || (esc && uiHidden)) SetUiHidden(!uiHidden);
        if (!DevMode.Allowed) return;
        if (kb.f10Key.wasPressedThisFrame && !paused) { devOpen = false; DevFreeCam.Toggle(); }
        if (kb.f8Key.wasPressedThisFrame)
        {
            float t = DevMode.TimeScale < 0.99f ? 1f : 0.3f;
            DevMode.SetTimeScale(t);
            PlayerController.Local?.ShowNotice(t < 1f ? "Ağır çekim (F8)" : "Normal zaman", 1.5f);
        }
    }

    /// <summary>F12: ekran görüntüsü → Resimler/BRAKEMAN klasörü (herkes kullanabilir).</summary>
    static void TakeScreenshot()
    {
        try
        {
            string dir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures), "BRAKEMAN");
            System.IO.Directory.CreateDirectory(dir);
            string path = System.IO.Path.Combine(dir, $"BRAKEMAN_{System.DateTime.Now:yyyyMMdd_HHmmss}.png");
            ScreenCapture.CaptureScreenshot(path);
            GameAudio.Play2D("ui_click", 0.4f);
            PlayerController.Local?.ShowNotice("Ekran görüntüsü kaydedildi: Resimler/BRAKEMAN", 2.2f);
            Debug.Log("[BRAKEMAN] Ekran görüntüsü: " + path);
        }
        catch (System.Exception e) { Debug.LogWarning("[BRAKEMAN] Ekran görüntüsü alınamadı: " + e.Message); }
    }

    void UpdateDevShow()
    {
        SetToggle(devFreeCamBtn, "Serbest kamera  [F10]", DevFreeCam.Active);
        for (int i = 0; i < devTimeBtns.Count; i++) devTimeBtns[i].Selected = Mathf.Approximately(DevMode.TimeScale, DevTimes[i]);
        for (int i = 0; i < devLookBtns.Count; i++) devLookBtns[i].Selected = DevMode.Look == i;
        var rmW = RoleManager.Instance;
        int wf = rmW != null && rmW.IsSpawned ? rmW.WeatherForce.Value : -1;
        for (int i = 0; i < devWeatherBtns.Count; i++) devWeatherBtns[i].Selected = wf == i - 1;
    }

    static void SetToggle(UiButton b, string name, bool on)
    {
        if (b == null) return;
        b.Selected = on;
        b.Text = on && name.Length <= 11 ? name + "  ·  AÇIK" : name;   // dar düğmede sadece vurgu
    }
}
