// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.LootMap.cs
// Mekanik: Yağma haritası: varınca canlı mini harita, [M] ile büyük harita.
// Neden:   Yağmada takımın dağılıp koordine olabilmesi için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

/// <summary>
/// GameUI: YAĞMA HARİTASI. Yağma noktasına varınca sağ altta herkese canlı mini harita (GTA gibi, oyuncu ortada),
/// [M] ile büyük harita. Tepeden pikselli görüntü (LootMapCamera) + üstünde canlı oklar (oyuncular renkli,
/// botlar gri), isimler, bina tabelaları (kalan sandık sayısı), tren.
/// </summary>
public partial class GameUI
{
    GameObject lootMini, lootBig;
    RawImage lootMiniImg, lootBigImg;
    RectTransform lootMiniMarks, lootBigMarks;
    Text lootMiniTitle, lootBigTitle;
    bool lootBigOpen;
    readonly List<RectTransform> miniPool = new List<RectTransform>(), bigPool = new List<RectTransform>();
    readonly List<RectTransform> miniZonePool = new List<RectTransform>(), bigZonePool = new List<RectTransform>();
    const float MiniWindow = 80f;   // mini haritanın gösterdiği genişlik (m, ray boyunca)

    public static bool LootMapActive => instance != null && LootMapCamera.Ready;

    void BuildLootMap(Transform root, Transform hud)
    {
        // ---- mini (sağ alt)
        var card = CardPanel(hud, "LootMini", new Color(0.03f, 0.035f, 0.04f, 0.92f), new Color(1f, 0.66f, 0.24f, 0.5f));
        card.Place(BR, BR, new Vector2(-28f, 40f), new Vector2(470f, 330f));
        lootMini = card.gameObject;
        lootMiniTitle = Label(card, "Title", "", Bold, 18, Accent);
        lootMiniTitle.rectTransform.Place(TL, TL, new Vector2(18f, -10f), new Vector2(440f, 24f));
        var view = Img(card, "View", Cut, Color.white, false);
        view.rectTransform.Fill(10f, 10f, 10f, 40f);
        view.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        lootMiniImg = new GameObject("Map", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        lootMiniImg.transform.SetParent(view.transform, false);
        lootMiniImg.rectTransform.Fill();
        lootMiniImg.color = new Color(1f, 0.96f, 0.88f);
        lootMiniImg.raycastTarget = false;
        lootMiniMarks = Node("Marks", view.transform); lootMiniMarks.Fill();
        lootMini.SetActive(false);

        // ---- büyük ([M])
        var big = CardPanel(root, "LootBig", Bg, new Color(1f, 0.66f, 0.24f, 0.35f));
        big.Center(Vector2.zero, new Vector2(1400f, 980f));
        lootBig = big.gameObject;
        lootBigTitle = Heading(big, "", 56, TL, TL, new Vector2(36f, -18f), 1000f);
        var hint = Label(big, "Hint", "Renkli oklar oyuncular, gri oklar botlar. Tabelada kalan sandık sayısı yazar. Tren beklemez — sis gelmeye devam eder!", Body, 20, Muted);
        hint.rectTransform.Place(TL, TL, new Vector2(38f, -86f), new Vector2(1300f, 26f));
        var bview = Img(big, "View", Cut, Color.white, false);
        bview.rectTransform.Place(TL, TL, new Vector2(36f, -124f), new Vector2(1328f, 790f));
        bview.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var holder = Node("Holder", bview.transform); holder.Fill();
        lootBigImg = new GameObject("Map", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter)).GetComponent<RawImage>();
        lootBigImg.transform.SetParent(holder, false);
        lootBigImg.color = new Color(1f, 0.96f, 0.88f);
        lootBigImg.raycastTarget = false;
        var fit = lootBigImg.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        lootBigMarks = Node("Marks", lootBigImg.transform); lootBigMarks.Fill();
        var close = Btn(big, "Kapat  (M)", null, BtnStyle.Secondary, new Vector2(240f, 50f), () => lootBigOpen = false);
        close.GetComponent<RectTransform>().Place(BR, BR, new Vector2(-36f, 14f), new Vector2(240f, 50f));
        lootBig.SetActive(false);
    }

    /// <summary>[M]: yağma noktasında büyük yerleşim haritası, değilse rota haritası.</summary>
    bool HandleLootMapKey(bool mPressed)
    {
        if (!LootMapActive) { lootBigOpen = false; return false; }
        if (mPressed && !paused && !upgradesOpen) { lootBigOpen = !lootBigOpen; GameAudio.Play2D(lootBigOpen ? "ui_open" : "ui_back", 0.45f); }
        return true;
    }

    void UpdateLootMap(bool playing)
    {
        bool on = playing && LootMapActive;
        if (!on) lootBigOpen = false;
        bool bigShow = on && lootBigOpen && !paused && !devOpen;
        if (lootBig.activeSelf != bigShow) lootBig.SetActive(bigShow);
        bool miniShow = on && !bigShow;
        if (lootMini.activeSelf != miniShow) lootMini.SetActive(miniShow);
        if (mapRoot != null && on && mapRoot.activeSelf) mapRoot.SetActive(false);   // makas haritasının yerini alır
        if (!on) return;

        var tex = LootMapCamera.Texture;
        var st = LootMapCamera.Current;
        var me = PlayerController.Local;

        if (miniShow)
        {
            lootMiniTitle.text = $"YAĞMA  ·  {Up(st.stationName)}  ·  {LootTimeText()}  ·  [M]";
            lootMiniImg.texture = tex;
            // oyuncu ortada, pencere MiniWindow m
            var rt = lootMiniImg.rectTransform.rect;
            Vector2 c = me != null ? LootMapCamera.ToUV(me.transform.position) : new Vector2(0.5f, 0.3f);
            Vector2 m = LootMapCamera.MetersToUV(MiniWindow);
            float aspect = rt.height / Mathf.Max(1f, rt.width);
            Vector2 size = new Vector2(m.x, m.x * aspect * (LootMapCamera.ZMax - LootMapCamera.ZMin) / Mathf.Max(1f, LootMapCamera.XMax - LootMapCamera.XMin));
            var uv = new Rect(c - size * 0.5f, size);
            lootMiniImg.uvRect = uv;
            DrawMarks(lootMiniMarks, uv, miniPool, miniZonePool, false);
        }
        if (bigShow)
        {
            lootBigTitle.text = Up(st.stationName) + "  ·  YAĞMA HARİTASI  ·  " + LootTimeText();
            lootBigImg.texture = tex;
            lootBigImg.uvRect = new Rect(0f, 0f, 1f, 1f);
            lootBigImg.GetComponent<AspectRatioFitter>().aspectRatio = tex.width / (float)Mathf.Max(1, tex.height);
            DrawMarks(lootBigMarks, new Rect(0f, 0f, 1f, 1f), bigPool, bigZonePool, true);
        }
    }

    // ---------------- işaretler ----------------
    RectTransform Marker(List<RectTransform> pool, int i, Transform parent)
    {
        while (pool.Count <= i)
        {
            var r = Node("Mk" + pool.Count, parent);
            r.sizeDelta = new Vector2(30f, 30f);
            var arrow = IconImg(r, "play", Color.white, 24f);
            arrow.rectTransform.Center(Vector2.zero, new Vector2(24f, 24f));
            arrow.name = "Arrow";
            var lbl = Label(r, "Name", "", Bold, 15, Ink, TextAnchor.UpperCenter);
            lbl.rectTransform.Center(new Vector2(0f, -24f), new Vector2(200f, 20f));
            pool.Add(r);
        }
        pool[i].gameObject.SetActive(true);
        return pool[i];
    }

    RectTransform ZoneMarker(List<RectTransform> pool, int i, Transform parent)
    {
        while (pool.Count <= i)
        {
            var r = Node("Zone" + pool.Count, parent);
            r.sizeDelta = new Vector2(30f, 30f);
            var bg = Img(r, "Bg", Pill, new Color(0.03f, 0.03f, 0.04f, 0.82f));
            bg.rectTransform.Center(Vector2.zero, new Vector2(64f, 26f));
            var ic = IconImg(r, "scrap", Accent, 18f);
            ic.rectTransform.Center(new Vector2(-16f, 0f), new Vector2(18f, 18f)); ic.name = "Icon";
            var cnt = Label(r, "Count", "", Bold, 16, Ink, TextAnchor.MiddleLeft);
            cnt.rectTransform.Center(new Vector2(12f, 0f), new Vector2(40f, 22f));
            var nm = Label(r, "Name", "", Bold, 14, Muted, TextAnchor.UpperCenter);
            nm.rectTransform.Center(new Vector2(0f, -22f), new Vector2(180f, 18f));
            pool.Add(r);
        }
        pool[i].gameObject.SetActive(true);
        return pool[i];
    }

    static bool ToLocal(RectTransform area, Rect uv, Vector3 world, out Vector2 pos)
    {
        Vector2 u = LootMapCamera.ToUV(world);
        Vector2 n = new Vector2((u.x - uv.x) / uv.width, (u.y - uv.y) / uv.height);
        var r = area.rect;
        pos = new Vector2((n.x - 0.5f) * r.width, (n.y - 0.5f) * r.height);
        return n.x >= -0.02f && n.x <= 1.02f && n.y >= -0.02f && n.y <= 1.02f;
    }

    void DrawMarks(RectTransform area, Rect uv, List<RectTransform> pool, List<RectTransform> zpool, bool big)
    {
        var st = LootMapCamera.Current;
        // bina tabelaları
        int zi = 0;
        foreach (var z in LootZone.Of(st))
        {
            if (!ToLocal(area, uv, z.transform.position, out var p)) continue;
            var m = ZoneMarker(zpool, zi++, area);
            m.anchoredPosition = p;
            int rem = z.Remaining;
            var ic = m.Find("Icon").GetComponent<Image>();
            ic.sprite = Icon(LootZone.KindIcon(z.kind));
            ic.color = rem > 0 ? LootZone.KindColor(z.kind) : new Color(1f, 1f, 1f, 0.3f);
            var cnt = m.Find("Count").GetComponent<Text>();
            cnt.text = $"{rem}/{z.Total}";
            cnt.color = rem > 0 ? Ink : new Color(1f, 1f, 1f, 0.35f);
            var nm = m.Find("Name").GetComponent<Text>();
            nm.text = big ? Up(z.zoneName) : "";
        }
        HideFrom(zpool, zi);

        // tren + oyuncular + botlar
        int i = 0;
        var me = PlayerController.Local;
        var tb = TrainBody.Instance;
        if (tb != null && ToLocal(area, uv, tb.transform.position + new Vector3(0f, 0f, (tb.frontZ + tb.rearZ) * 0.5f), out var tp))
            SetMark(Marker(pool, i++, area), tp, 0f, "TREN", UiKit.Accent, big ? 1.4f : 1.1f, "train", true);
        foreach (var b in BotController.All)
        {
            if (b == null || !b.IsSpawned) continue;
            if (!ToLocal(area, uv, b.transform.position, out var p)) continue;
            SetMark(Marker(pool, i++, area), p, LootMapCamera.ToMapAngle(b.transform.forward),
                big ? RoleInfo.Name(b.Role.Value) + " bot" : "", new Color(0.75f, 0.73f, 0.68f), 0.85f, "play", false);
        }
        foreach (var pc in PlayerController.All)
        {
            if (pc == null || !pc.IsSpawned || pc == me || pc.IsDead.Value) continue;
            if (!ToLocal(area, uv, pc.transform.position, out var p)) continue;
            SetMark(Marker(pool, i++, area), p, LootMapCamera.ToMapAngle(pc.transform.forward),
                LootAssign.PlayerName(pc), PlayerController.ColorOf(pc.OwnerClientId), 1.1f, "play", false);
        }
        if (me != null && !me.IsDead.Value && ToLocal(area, uv, me.transform.position, out var mp))
            SetMark(Marker(pool, i++, area), mp, LootMapCamera.ToMapAngle(me.transform.forward), big ? "SEN" : "", Color.white, 1.35f, "play", false);
        HideFrom(pool, i);
    }

    static void SetMark(RectTransform m, Vector2 pos, float angle, string name, Color c, float scale, string icon, bool upright)
    {
        m.anchoredPosition = pos;
        m.SetAsLastSibling();
        var a = m.Find("Arrow").GetComponent<Image>();
        a.sprite = Icon(icon);
        a.color = c;
        a.rectTransform.localRotation = Quaternion.Euler(0f, 0f, upright ? 0f : angle);
        a.rectTransform.localScale = Vector3.one * scale;
        var t = m.Find("Name").GetComponent<Text>();
        t.text = name;
        t.color = c;
    }

    /// <summary>Yağma süresi: "4:32", son dakikada kırmızı; sunumda durdurulmuşsa "SÜRE DURDU".</summary>
    static string LootTimeText()
    {
        var fog = FogSystem.Instance;
        if (fog == null || !fog.IsSpawned) return "";
        float l = fog.LootLeft.Value;
        if (l <= 0f) return $"<color={DangerHex}>SİS GELİYOR</color>";
        if (FogSystem.LootTimeFrozen) return $"<color={GoodHex}>SÜRE DURDU</color>";
        string t = $"{(int)l / 60}:{(int)l % 60:00}";
        return l <= 60f ? $"<color={DangerHex}>{t}</color>" : $"<color={AccentHex}>{t}</color>";
    }
}
