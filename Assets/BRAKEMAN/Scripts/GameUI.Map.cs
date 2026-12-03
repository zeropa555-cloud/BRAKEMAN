// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.Map.cs
// Mekanik: Büyük harita [M]: rota, duraklar, yağma yerleşimleri, makaslar, tren ve sis; kırık makas
//          kolunu sadece Makasçı görür.
// Neden:   Rollere farklı bilgi vererek iletişimi zorunlu kılmak için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

/// <summary>
/// GameUI: büyük harita [M]. Herkes açabilir.
///  - Üstte rota: duraklar, yan koldaki yağma yerleşimleri, kavşaklar, makaslar, tren ve sis.
///    Tehlikeli makasın hangi kolunun sağlam olduğunu sadece Makasçı görür.
///  - Altta yağma noktasındayken yerleşim planı: bölgeler (kalan sandık, kim gidiyor), tren ve herkesin yeri.
///    Bölgeye tıklayınca kendini oraya atarsın; trene tıklayınca "treni koruyorum".
/// Yağma noktasına varınca kendiliğinden açılır.
/// </summary>
public partial class GameUI
{
    bool mapOpen;
    Station mapAutoOpened;

    GameObject mapPanel;
    RectTransform mapRouteArea, mapRouteFog, mapRouteTrain, mapPlanArea;
    Text mapPlanTitle, mapPlanEmpty, mapGuardText;
    Image mapTrainRect;
    readonly List<Image> mapNodeIcons = new List<Image>();
    readonly List<Text> mapNodeLabels = new List<Text>();
    readonly List<Image> mapJIcons = new List<Image>();
    readonly List<Text> mapJLabels = new List<Text>();
    readonly List<Image> mapZoneRects = new List<Image>();
    readonly List<Text> mapZoneTexts = new List<Text>();
    readonly List<Image> mapDots = new List<Image>();
    Image mapTrackStrip, mapPlatformStrip;
    Station mapPlanStation;
    List<LootZone> mapZones = new List<LootZone>();

    const float PlanXMin = -5f, PlanXMax = 22f;   // raydan uzaklık (dikey)
    const float PlanZMin = -55f, PlanZMax = 55f;  // ray boyunca (yatay)

    // =====================================================================
    void BuildRouteMap(Transform root)
    {
        var panel = CardPanel(root, "BigMap", Bg, new Color(1f, 1f, 1f, 0.12f));
        panel.Center(Vector2.zero, new Vector2(1640f, 940f));
        mapPanel = panel.gameObject;

        Heading(panel, "Harita", 64, TL, TL, new Vector2(40f, -26f), 400f);
        var sub = Label(panel, "Sub", "Rota, yan koldaki yağma yerleşimleri ve kavşaklar. Yağma noktasında bölgeye tıkla: oraya gidiyorsun. Trene tıkla: treni koruyorsun.", Body, 21, Muted);
        sub.rectTransform.Place(TL, TL, new Vector2(42f, -104f), new Vector2(1400f, 28f));

        // ---- Rota ----
        var routeBox = Img(panel, "RouteBox", Cut, new Color(1f, 1f, 1f, 0.035f));
        routeBox.rectTransform.Place(TL, TL, new Vector2(40f, -146f), new Vector2(1560f, 280f));
        mapRouteArea = Node("RouteArea", routeBox.rectTransform);
        mapRouteArea.Fill(70f, 52f, 70f, 34f);

        var line = Img(mapRouteArea, "Line", Pill, new Color(1f, 1f, 1f, 0.18f));
        line.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        line.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        line.rectTransform.sizeDelta = new Vector2(0f, 8f);

        var fogImg = Img(mapRouteArea, "Fog", Pill, new Color(0.62f, 0.65f, 0.66f, 0.35f));
        mapRouteFog = fogImg.rectTransform;
        mapRouteFog.anchorMin = new Vector2(0f, 0.5f);
        mapRouteFog.anchorMax = new Vector2(0f, 0.5f);
        mapRouteFog.pivot = new Vector2(0f, 0.5f);
        mapRouteFog.sizeDelta = new Vector2(0f, 26f);

        var trainIc = IconImg(mapRouteArea, "train", Accent, 40f);
        mapRouteTrain = trainIc.rectTransform;

        // ---- Yerleşim planı ----
        var planBox = Img(panel, "PlanBox", Cut, new Color(1f, 1f, 1f, 0.035f));
        planBox.rectTransform.Place(TL, TL, new Vector2(40f, -446f), new Vector2(1560f, 396f));
        mapPlanTitle = Label(planBox.rectTransform, "PlanTitle", "", Head, 34, Ink);
        mapPlanTitle.rectTransform.Place(TL, TL, new Vector2(24f, -10f), new Vector2(900f, 40f));
        mapGuardText = Label(planBox.rectTransform, "Guard", "", Bold, 22, Ink, TextAnchor.MiddleRight);
        mapGuardText.rectTransform.Place(TR, TR, new Vector2(-24f, -12f), new Vector2(640f, 36f));
        mapPlanEmpty = Label(planBox.rectTransform, "Empty", "", Body, 26, Muted, TextAnchor.MiddleCenter);
        mapPlanEmpty.rectTransform.Fill(60f, 40f, 60f, 60f);

        mapPlanArea = Node("PlanArea", planBox.rectTransform);
        mapPlanArea.Fill(24f, 18f, 24f, 58f);
        mapTrackStrip = Img(mapPlanArea, "Track", null, new Color(0.35f, 0.33f, 0.3f, 0.9f));
        mapPlatformStrip = Img(mapPlanArea, "Platform", null, new Color(1f, 1f, 1f, 0.08f));
        mapTrainRect = Img(mapPlanArea, "Train", Cut, new Color(1f, 0.66f, 0.24f, 0.35f), true);
        var tb = mapTrainRect.gameObject.AddComponent<Button>();
        tb.onClick.AddListener(() => PlayerController.Local?.SetAssign(LootAssign.Guard));
        var tl = Label(mapTrainRect.rectTransform, "Lbl", "TREN  ·  tıkla: treni koru", Bold, 20, Ink, TextAnchor.MiddleCenter);
        tl.rectTransform.Fill();

        var close = Btn(panel, "Kapat  (M)", null, BtnStyle.Secondary, new Vector2(260f, 56f), () => mapOpen = false);
        close.GetComponent<RectTransform>().Place(BR, BR, new Vector2(-40f, 26f), new Vector2(260f, 56f));
        var hint = Label(panel, "Hint", "Harita açıkken yürüyemezsin. Tren beklemez — sis gelmeye devam eder!", Body, 21, Muted);
        hint.rectTransform.Place(BL, BL, new Vector2(44f, 36f), new Vector2(1100f, 32f));

        mapPanel.SetActive(false);
    }

    static void PinAt(RectTransform rt, float tx, float ty, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(tx, ty);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;
    }

    T Pooled<T>(List<T> pool, int i, System.Func<T> make) where T : Component
    {
        while (pool.Count <= i) pool.Add(make());
        pool[i].gameObject.SetActive(true);
        return pool[i];
    }

    static void HideFrom<T>(List<T> pool, int used) where T : Component
    {
        for (int i = used; i < pool.Count; i++) if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
    }

    /// <summary>M ile aç/kapa; yağma noktasına varınca kendiliğinden açılır.</summary>
    void HandleMapInput(bool playing, bool mPressed)
    {
        if (!playing) { mapOpen = false; mapAutoOpened = null; return; }
        // yağma noktasında [M] yerleşim haritasını açar (rota haritası açılmaz, kendiliğinden de açılmaz)
        if (HandleLootMapKey(mPressed)) { mapOpen = false; return; }
        if (mPressed && !paused && !upgradesOpen) { mapOpen = !mapOpen; GameAudio.Play2D(mapOpen ? "ui_open" : "ui_back", 0.45f); }
    }

    // =====================================================================
    void UpdateBigMap()
    {
        var ws = WorldScroller.Instance;
        var ss = SwitchSystem.Instance;
        var fog = FogSystem.Instance;
        float d = TrainController.CurrentDistance;
        bool switcher = RoleManager.LocalRole == PlayerRole.Makasci;

        // ---------------- Rota ----------------
        float end = 1000f;
        if (ws != null && ws.stations != null)
            foreach (var s in ws.stations) if (s != null) end = Mathf.Max(end, s.distance);
        end += 60f;
        float T(float x) => Mathf.Clamp01(x / end);

        float fogD = fog != null ? Mathf.Max(0f, fog.FogDistance.Value) : 0f;
        float areaW = mapRouteArea.rect.width;
        mapRouteFog.sizeDelta = new Vector2(areaW * T(fogD), 26f);
        PinAt(mapRouteTrain, T(d), 0.5f, new Vector2(40f, 40f));
        mapRouteTrain.SetAsLastSibling();

        int n = 0;
        if (ws != null && ws.stations != null)
            foreach (var s in ws.stations)
            {
                if (s == null) continue;
                bool passed = s.distance + 30f < d;
                bool chosen = s.Active;
                float ty = s.optional ? 0.88f : 0.5f;
                var ic = Pooled(mapNodeIcons, n, () => Img(mapRouteArea, "Node", null, Color.white));
                ic.sprite = Icon(s.safeZone ? "flag" : LootZone.KindIcon(LootKind.Hurda));
                ic.preserveAspect = true;
                Color c = s.safeZone ? Good : Accent;
                if (s.optional && !chosen && (passed || (ss != null && ChoiceDecided(ss, s)))) c = new Color(1f, 1f, 1f, 0.2f);
                else if (passed) c = Color.Lerp(c, new Color(1f, 1f, 1f, 0.3f), 0.6f);
                ic.color = c;
                PinAt(ic.rectTransform, T(s.distance), ty, new Vector2(36f, 36f));

                var lb = Pooled(mapNodeLabels, n, () => Label(mapRouteArea, "NodeLbl", "", Bold, 19, Ink, TextAnchor.MiddleCenter));
                string kind = s.safeZone ? "güvenli bölge" : "yağma yerleşimi";
                string state = s.optional ? (chosen ? $"<color={GoodHex}>SAPILDI</color>" : passed || (ss != null && ChoiceDecided(ss, s)) ? "atlandı" : "yan kol") : "";
                lb.text = $"{Up(s.stationName)}\n<color={MutedHex}>{kind} · {s.distance:0} m</color>{(state != "" ? "  " + state : "")}";
                lb.color = passed ? new Color(1f, 1f, 1f, 0.45f) : Ink;
                PinAt(lb.rectTransform, T(s.distance), s.optional ? 1.06f : 0.22f, new Vector2(230f, 46f));
                n++;
            }
        HideFrom(mapNodeIcons, n);
        HideFrom(mapNodeLabels, n);

        int j = 0;
        if (ss != null)
            for (int i = 0; i < ss.Distances.Count; i++)
            {
                float jd = ss.Distances[i];
                bool passed = i < ss.NextIndex.Value;
                bool isNext = i == ss.NextIndex.Value;
                var ic = Pooled(mapJIcons, j, () => Img(mapRouteArea, "J", null, Color.white));
                ic.sprite = Icon("switch");
                ic.preserveAspect = true;
                bool choice = ss.IsChoice(i);
                ic.color = passed ? new Color(1f, 1f, 1f, 0.25f) : choice ? Accent : isNext ? Ink : Muted;
                PinAt(ic.rectTransform, T(jd), 0.5f, new Vector2(isNext ? 30f : 22f, isNext ? 30f : 22f));

                var lb = Pooled(mapJLabels, j, () => Label(mapRouteArea, "JLbl", "", Body, 17, Muted, TextAnchor.MiddleCenter));
                string txt;
                if (choice)
                {
                    txt = "KAVŞAK\nSOL yağma · SAĞ düz";
                    if (isNext) txt += $"\n<color={AccentHex}>şu an: {(ss.Setting.Value == Branch.Sol ? "YAĞMAYA SAP" : "DÜZ DEVAM")}</color>";
                }
                else if (switcher || passed)
                {
                    txt = $"makas\n<color={GoodHex}>{SwitchSystem.BranchName(ss.Correct[i])} sağlam</color>";
                    if (isNext && switcher) txt += ss.Setting.Value == ss.Correct[i] ? $"\n<color={GoodHex}>doğru</color>" : $"\n<color={DangerHex}>YANLIŞ!</color>";
                }
                else txt = "makas\n<color=#5A5650>? (Makasçı bilir)</color>";
                lb.text = txt;
                lb.color = passed ? new Color(1f, 1f, 1f, 0.35f) : Ink;
                PinAt(lb.rectTransform, T(jd), choice ? 0.7f : -0.1f, new Vector2(170f, 60f));
                j++;
            }
        HideFrom(mapJIcons, j);
        HideFrom(mapJLabels, j);

        // ---------------- Yerleşim planı ----------------
        var st = LootAssign.CurrentLootStation;
        mapPlanArea.gameObject.SetActive(st != null);
        mapPlanEmpty.gameObject.SetActive(st == null);
        mapGuardText.gameObject.SetActive(st != null);
        if (st == null)
        {
            mapPlanStation = null;
            mapPlanTitle.text = "YERLEŞİM PLANI";
            string next = "";
            if (ss != null && ss.HasNext(out float jd2, out _, out int ji) && ss.IsChoice(ji))
            {
                var tgt = ss.ChoiceTarget(ji);
                next = $"\n\nSıradaki kavşak <color={AccentHex}>{Mathf.Max(0f, jd2 - d):0} m</color> ilerde: SOL kol → <b>{(tgt != null ? tgt.stationName : "yerleşim")}</b> (yağma), SAĞ kol → ana hat." +
                       "\nKolu Makasçı çevirir.";
            }
            mapPlanEmpty.text = "Yağma noktasına varınca burada yerleşimin planı açılır:\nhangi bölgede ne var, kim nereye gidiyor, treni kim koruyor." + next;
            return;
        }

        if (mapPlanStation != st)
        {
            mapPlanStation = st;
            mapZones = LootZone.Of(st);
        }
        mapPlanTitle.text = $"{Up(st.stationName)}  <color={MutedHex}>·  YERLEŞİM PLANI</color>";
        int guards = LootAssign.GuardCount;
        string gnames = LootAssign.NamesFor(st, LootAssign.Guard);
        mapGuardText.text = guards > 0
            ? $"TRENİ KORUYAN: <color={GoodHex}>{gnames}</color>"
            : $"<color={DangerHex}>TRENİ KORUYAN YOK!</color>";

        PlanRect(mapTrackStrip.rectTransform, -1.2f, 1.2f, PlanZMin, PlanZMax);
        PlanRect(mapPlatformStrip.rectTransform, 1.8f, 7.8f, -st.platformLength * 0.5f, st.platformLength * 0.5f);

        var body = TrainBody.Instance;
        if (body != null)
        {
            float rear = body.RearWorldZ - st.transform.position.z, front = body.FrontWorldZ - st.transform.position.z;
            PlanRect(mapTrainRect.rectTransform, -1.6f, 1.6f, rear, front);
            var me = PlayerController.Local;
            bool mine = me != null && me.Assign.Value == LootAssign.Guard;
            mapTrainRect.color = mine ? new Color(0.58f, 0.86f, 0.42f, 0.55f) : new Color(1f, 0.66f, 0.24f, 0.35f);
        }

        int zi = 0;
        foreach (var z in mapZones)
        {
            if (z == null) continue;
            var lp = st.transform.InverseTransformPoint(z.transform.position);
            var r = Pooled(mapZoneRects, zi, () => MakeZoneRect());
            int slot = z.index;
            r.GetComponent<Button>().onClick.RemoveAllListeners();
            r.GetComponent<Button>().onClick.AddListener(() => PlayerController.Local?.SetAssign(slot));
            PlanRect(r.rectTransform, lp.x - z.size.x * 0.5f, lp.x + z.size.x * 0.5f, lp.z - z.size.y * 0.5f, lp.z + z.size.y * 0.5f);
            var meP = PlayerController.Local;
            bool mineZ = meP != null && meP.Assign.Value == slot;
            int rem = z.Remaining;
            Color kc = LootZone.KindColor(z.kind);
            r.color = rem == 0 ? new Color(1f, 1f, 1f, 0.05f) : new Color(kc.r, kc.g, kc.b, mineZ ? 0.45f : 0.18f);
            var outline = r.transform.Find("Outline").GetComponent<Image>();
            outline.color = mineZ ? Good : new Color(kc.r, kc.g, kc.b, rem == 0 ? 0.15f : 0.6f);

            var t = mapZoneTexts[zi];
            string who = LootAssign.NamesFor(st, slot);
            t.text = $"<b>{Up(z.zoneName)}</b>\n{LootZone.KindName(z.kind)}  ·  {(rem == 0 ? "boşaltıldı" : $"{rem}/{z.Total} sandık")}" +
                     (who != "" ? $"\n<color={GoodHex}>{who}</color>" : $"\n<color={MutedHex}>tıkla: ben giderim</color>");
            t.color = rem == 0 ? new Color(1f, 1f, 1f, 0.4f) : Ink;
            zi++;
        }
        HideFrom(mapZoneRects, zi);

        // İnsanlar (oyuncular + botlar)
        int di = 0;
        foreach (var p in PlayerController.All)
        {
            if (p == null) continue;
            var dot = Pooled(mapDots, di++, () => Img(mapPlanArea, "Dot", Pill, Color.white));
            var lp = st.transform.InverseTransformPoint(p.transform.position);
            bool me = p == PlayerController.Local;
            dot.color = me ? Accent : Ink;
            PinAt(dot.rectTransform, PlanT(lp.z, PlanZMin, PlanZMax), PlanT(lp.x, PlanXMin, PlanXMax), me ? new Vector2(20f, 20f) : new Vector2(14f, 14f));
            dot.transform.SetAsLastSibling();
        }
        foreach (var b in BotController.All)
        {
            if (b == null) continue;
            var dot = Pooled(mapDots, di++, () => Img(mapPlanArea, "Dot", Pill, Color.white));
            var lp = st.transform.InverseTransformPoint(b.transform.position);
            dot.color = Muted;
            PinAt(dot.rectTransform, PlanT(lp.z, PlanZMin, PlanZMax), PlanT(lp.x, PlanXMin, PlanXMax), new Vector2(12f, 12f));
            dot.transform.SetAsLastSibling();
        }
        HideFrom(mapDots, di);
    }

    /// <summary>Yan koldaki yerleşimin kavşağı geçildi mi (seçim yapıldı mı).</summary>
    static bool ChoiceDecided(SwitchSystem ss, Station s)
    {
        for (int i = 0; i < ss.Distances.Count; i++)
            if (ss.IsChoice(i) && ss.ChoiceTarget(i) == s) return i < ss.NextIndex.Value;
        return false;
    }

    Image MakeZoneRect()
    {
        var r = Img(mapPlanArea, "Zone", Cut, Color.white, true);
        var o = Img(r.transform, "Outline", CutOutline, Color.white);
        o.rectTransform.Fill();
        r.gameObject.AddComponent<Button>();
        var t = Label(r.transform, "Txt", "", Bold, 19, Ink, TextAnchor.MiddleCenter);
        t.rectTransform.Fill(6f, 4f, 6f, 4f);
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 12;
        t.resizeTextMaxSize = 20;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        mapZoneTexts.Add(t);
        return r;
    }

    static float PlanT(float v, float min, float max) => Mathf.Clamp01((v - min) / (max - min));

    /// <summary>İstasyon yerel koordinatlarındaki dikdörtgen (x: raydan uzaklık, z: ray boyunca) → plan.</summary>
    static void PlanRect(RectTransform rt, float x0, float x1, float z0, float z1)
    {
        rt.anchorMin = new Vector2(PlanT(Mathf.Min(z0, z1), PlanZMin, PlanZMax), PlanT(Mathf.Min(x0, x1), PlanXMin, PlanXMax));
        rt.anchorMax = new Vector2(PlanT(Mathf.Max(z0, z1), PlanZMin, PlanZMax), PlanT(Mathf.Max(x0, x1), PlanXMin, PlanXMax));
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
