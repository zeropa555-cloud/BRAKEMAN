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
    UiButton devUnlimited, devGod, devFog, devNoCreatures, devAxe;
    readonly UiButton[] devMissionBtns = new UiButton[3];
    Transform devPanelT;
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
        devPanelT = panel;

        Heading(panel, "Sunum Modu", 64, TL, TL, new Vector2(40f, -24f), 600f);
        var sub = Label(panel, "Sub", "Sadece kurucu · [F9] aç / kapa · Yaptığın her şey herkese duyurulur.", Body, 21, Muted);
        sub.rectTransform.Place(TL, TL, new Vector2(42f, -100f), new Vector2(1200f, 28f));

        float L = 40f, R = 840f, colW = 760f;
        Vector2 half = new Vector2(372f, 54f), third = new Vector2(244f, 54f), quarter = new Vector2(181f, 54f);

        // ---------------- SOL: tren ----------------
        float y = -146f;
        DevSection(panel, "Treni ışınla", new Vector2(L, y));
        y -= 46f;
        devStationsAt = new Vector2(L, y);   // durak düğmeleri sahne hazır olunca kurulur (BuildDevStations)
        y -= DevStationRows * 76f + 6f;
        DevBtn(panel, "250 m ileri", new Vector2(L, y), quarter, () => Dev(DevCmd.Forward, 250), BtnStyle.Secondary, 24);
        DevBtn(panel, "Durdur", new Vector2(L + 193f, y), quarter, () => Dev(DevCmd.Stop), BtnStyle.Secondary, 24);
        DevBtn(panel, "Tam yol", new Vector2(L + 386f, y), quarter, () => Dev(DevCmd.FullSpeed), BtnStyle.Secondary, 24);
        DevBtn(panel, "Herkes trene", new Vector2(L + 579f, y), quarter, () => Dev(DevCmd.Board), BtnStyle.Secondary, 24);

        y -= 86f;
        DevSection(panel, "Kaynaklar", new Vector2(L, y));
        y -= 46f;
        devUnlimited = DevBtn(panel, "Sınırsız kaynak", new Vector2(L, y), half, () => Dev(DevCmd.Unlimited), BtnStyle.Secondary, 26);
        DevBtn(panel, "Bir kere doldur", new Vector2(L + half.x + 16f, y), half, () => Dev(DevCmd.Fill), BtnStyle.Secondary, 26);
        var resInfo = Label(panel, "ResInfo", "Para 9999 · kömür 99 · hurda 99 · nadir 20 · mermi / fişek / erzak / taret kiti dolu", Body, 18, Muted);
        resInfo.rectTransform.Place(TL, TL, new Vector2(L + 2f, y - 58f), new Vector2(colW, 24f));

        y -= 104f;
        DevSection(panel, "Kolaylık", new Vector2(L, y));
        y -= 46f;
        devGod = DevBtn(panel, "Ölümsüzlük", new Vector2(L, y), third, () => Dev(DevCmd.God), BtnStyle.Secondary, 24);
        devFog = DevBtn(panel, "Sis dursun", new Vector2(L + 258f, y), third, () => Dev(DevCmd.FogFreeze), BtnStyle.Secondary, 24);
        devNoCreatures = DevBtn(panel, "Yaratık yok", new Vector2(L + 516f, y), third, () => Dev(DevCmd.NoCreatures), BtnStyle.Secondary, 24);
        var godInfo = Label(panel, "GodInfo", "Ölümsüzlük: oyuncular hasar almaz, vagonlar ve taretler hep sağlam kalır.", Body, 18, Muted);
        godInfo.rectTransform.Place(TL, TL, new Vector2(L + 2f, y - 58f), new Vector2(colW, 24f));

        // ---------------- SAĞ: geliştirmeler, görevler, olaylar ----------------
        y = -146f;
        DevSection(panel, "Geliştirmeler (aç / kapa)", new Vector2(R, y));
        y -= 46f;
        int k = 0;
        foreach (UpgradeType u in System.Enum.GetValues(typeof(UpgradeType)))
        {
            int ui = (int)u;
            var pos = new Vector2(R + (k % 2) * (half.x + 16f), y - (k / 2) * 62f);
            devUpgradeBtns.Add(DevBtn(panel, Supplies.UpgradeName(u), pos, half, () => Dev(DevCmd.Upgrade, ui), BtnStyle.Secondary, 24));
            k++;
        }
        {
            var pos = new Vector2(R + (k % 2) * (half.x + 16f), y - (k / 2) * 62f);
            devAxe = DevBtn(panel, "Yangın Baltası", pos, half, () => Dev(DevCmd.Axe), BtnStyle.Secondary, 24);
            k++;
        }
        y -= Mathf.CeilToInt(k / 2f) * 62f;
        DevBtn(panel, "Taretler (Sv 3)", new Vector2(R, y), half, () => Dev(DevCmd.Turrets), BtnStyle.Secondary, 24);
        DevBtn(panel, "Hepsini aç", new Vector2(R + half.x + 16f, y), half, () => Dev(DevCmd.AllUpgrades), BtnStyle.Primary, 26);

        y -= 80f;
        DevSection(panel, "Gizli görevler", new Vector2(R, y));
        devMissionText = Label(panel, "MissionInfo", "", Bold, 20, Ink, TextAnchor.MiddleRight);
        devMissionText.rectTransform.Place(TL, TL, new Vector2(R + 250f, y - 2f), new Vector2(510f, 36f));
        y -= 46f;
        var kinds = new[] { MissionKind.Isirilmis, MissionKind.Koruyucu, MissionKind.Kacakci };
        var kindNames = new[] { "Isırılmış", "VIP Koruyucu", "Kaçakçı" };
        for (int i = 0; i < 3; i++)
        {
            int kk = (int)kinds[i];
            devMissionBtns[i] = DevBtn(panel, kindNames[i], new Vector2(R + i * 258f, y), third, () => Dev(DevCmd.MissionAssign, kk), BtnStyle.Secondary, 24);
        }
        y -= 62f;
        DevBtn(panel, "Bir adım ilerlet", new Vector2(R, y), half, () => Dev(DevCmd.MissionStep), BtnStyle.Secondary, 24);
        DevBtn(panel, "Görevi tamamla", new Vector2(R + half.x + 16f, y), half, () => Dev(DevCmd.MissionDone), BtnStyle.Primary, 24);

        y -= 80f;
        DevSection(panel, "Olay başlat", new Vector2(R, y));
        y -= 46f;
        DevBtn(panel, "Fırtına", new Vector2(R, y), third, () => Dev(DevCmd.Event, (int)RandomEventType.Firtina), BtnStyle.Secondary, 24);
        DevBtn(panel, "Buhar kaçağı", new Vector2(R + 258f, y), third, () => Dev(DevCmd.Event, (int)RandomEventType.BuharKacagi), BtnStyle.Secondary, 24);
        DevBtn(panel, "Yangın", new Vector2(R + 516f, y), third, () => Dev(DevCmd.Event, (int)RandomEventType.Yangin), BtnStyle.Secondary, 24);
        y -= 62f;
        DevBtn(panel, "Sis kabarması", new Vector2(R, y), third, () => Dev(DevCmd.Event, (int)RandomEventType.SisKabarmasi), BtnStyle.Secondary, 24);
        DevBtn(panel, "Zombi saldırısı", new Vector2(R + 258f, y), third, () => Dev(DevCmd.Zombies), BtnStyle.Danger, 24);
        DevBtn(panel, "Dev yaratık", new Vector2(R + 516f, y), third, () => Dev(DevCmd.Giant), BtnStyle.Danger, 24);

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
    void HandleDevInput(bool playing, Keyboard kb)
    {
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

        bool tag = playing && !devOpen && DevMode.Flags != 0;
        if (devTag.gameObject.activeSelf != tag) devTag.gameObject.SetActive(tag);
        if (tag)
        {
            var parts = new List<string>();
            if (DevMode.Has(DevMode.Unlimited)) parts.Add("sınırsız kaynak");
            if (DevMode.Has(DevMode.God)) parts.Add("ölümsüz");
            if (DevMode.Has(DevMode.FogFreeze)) parts.Add("sis durdu");
            if (DevMode.Has(DevMode.NoCreatures)) parts.Add("yaratık yok");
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

    static void SetToggle(UiButton b, string name, bool on)
    {
        if (b == null) return;
        b.Selected = on;
        b.Text = on ? name + "  ·  AÇIK" : name;
    }
}
