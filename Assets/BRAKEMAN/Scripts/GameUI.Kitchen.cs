// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.Kitchen.cs
// Mekanik: Yemekli vagon arayüzü: para, sipariş kartı, pişirme mini oyunları (çay, sandviç...) ve
//          tüccar.
// Neden:   Aşçı rolünü cafe oyunları gibi eğlenceli mini oyunlarla oynatmak için.
// ============================================================================

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UiKit;

/// <summary>
/// GameUI: yemekli vagon arayüzü — para göstergesi, sipariş kartı, pişirme mini oyunları ve tüccar dükkanı.
/// Mini oyunlar (cafe oyunları gibi, SPACE ya da E):
///  Çay: basılı tut, bardak dolsun, yeşilde bırak (taşırma) · Sandviç: kayan çizgi yeşildeyken bas (3 kesim)
///  Menemen: basılı tut = ateş artar, bırak = azalır; ateşi yeşilde tut · Köfte: pişiyor, yeşilde bas → çevir (2 yüz)
/// </summary>
public partial class GameUI
{
    // ================= dışarıdan =================
    public static void StartCooking(Dish d)
    {
        if (instance != null && instance.cookDish == Dish.Yok) instance.BeginCook(d);
    }

    public static void OpenShop(bool arms = false)
    {
        if (instance == null) return;
        if (!instance.shopOpen) GameAudio.Play2D("ui_open", 0.5f);
        instance.shopOpen = true;
        if (instance.shopArms != arms || !instance.shopLaidOut) { instance.shopArms = arms; instance.LayoutShop(); }
    }

    bool shopArms, shopLaidOut;

    /// <summary>Pişirme mini oyunu açık (oyuncu yerinde durur).</summary>
    public static bool Cooking => instance != null && instance.cookDish != Dish.Yok;

    bool shopOpen;

    // ================= HUD: para + siparişler =================
    Text moneyText;
    Image moneyBg;
    GameObject ordersRoot;
    Text ordersTitle, ordersPantry;
    Text[] orderLines;

    void BuildKitchenHud(RectTransform hud)
    {
        var chip = Img(hud, "Money", Pill, new Color(0.03f, 0.035f, 0.04f, 0.82f));
        chip.rectTransform.Place(TL, TL, new Vector2(188f, -186f), new Vector2(130f, 32f));
        moneyBg = chip;
        var ci = IconImg(chip.rectTransform, "coin", Accent, 20f);
        ci.rectTransform.Place(ML, ML, new Vector2(12f, 0f), new Vector2(20f, 20f));
        moneyText = Label(chip.rectTransform, "Txt", "0", Bold, 20, Ink);
        moneyText.rectTransform.Fill(38, 0, 6, 0);
        if (carryPill != null) carryPill.GetComponent<RectTransform>().anchoredPosition = new Vector2(328f, -186f);

        var card = CardPanel(hud, "Orders", new Color(0.03f, 0.035f, 0.04f, 0.8f), new Color(1f, 1f, 1f, 0.06f));
        card.Place(MR, MR, new Vector2(-28f, 60f), new Vector2(390f, 236f));
        ordersRoot = card.gameObject;
        var ic = IconImg(card, "dish", Accent, 22f);
        ic.rectTransform.Place(TL, TL, new Vector2(16f, -12f), new Vector2(22f, 22f));
        ordersTitle = Label(card, "Title", "SİPARİŞLER", Bold, 17, Muted);
        ordersTitle.rectTransform.Place(TL, TL, new Vector2(46f, -12f), new Vector2(330f, 22f));
        orderLines = new Text[5];
        for (int i = 0; i < orderLines.Length; i++)
        {
            orderLines[i] = Label(card, "L" + i, "", Bold, 18, Ink);
            orderLines[i].rectTransform.Place(TL, TL, new Vector2(18f, -42f - i * 28f), new Vector2(360f, 26f));
            orderLines[i].supportRichText = true;
        }
        ordersPantry = Label(card, "Pantry", "", Body, 15, Muted, TextAnchor.LowerLeft);
        ordersPantry.rectTransform.Place(BL, BL, new Vector2(18f, 10f), new Vector2(360f, 40f));
        ordersPantry.horizontalOverflow = HorizontalWrapMode.Wrap;
        ordersPantry.supportRichText = true;
        ordersRoot.SetActive(false);

        BuildCookPanel(hud);
    }

    void UpdateKitchenHud(PlayerRole role)
    {
        var eco = Economy.Instance;
        moneyText.text = eco != null ? eco.Money.Value.ToString() : "0";
        float flash = Mathf.Clamp01(1f - (Time.time - Economy.lastEarnTime) / 1.2f);
        moneyBg.color = Color.Lerp(new Color(0.03f, 0.035f, 0.04f, 0.82f), new Color(1f, 0.66f, 0.24f, 0.9f), flash);
        moneyText.color = Color.Lerp(Ink, new Color(0.08f, 0.06f, 0.04f), flash);

        var k = Kitchen.Instance;
        var lp = PlayerController.Local;
        bool cook = role == PlayerRole.Asci;
        bool show = k != null && DiningCar.Instance != null && (cook || k.Orders.Count > 0 || (lp != null && lp.CarryDish.Value != 0));
        if (ordersRoot.activeSelf != show) ordersRoot.SetActive(show);
        if (!show) return;

        int ready = k.ReadyCount();
        ordersTitle.text = $"SİPARİŞLER  ·  TEZGAHTA {ready}";
        var list = k.SortedOrders();
        for (int i = 0; i < orderLines.Length; i++)
        {
            if (i >= list.Count) { orderLines[i].text = ""; continue; }
            var (o, left) = list[i];
            float f = left / Mathf.Max(1f, o.total);
            string c = f < 0.25f ? DangerHex : f < 0.5f ? AccentHex : "#E9E4DA";
            orderLines[i].text = $"{o.passenger / 100 + 1}. VAGON  ·  {Up(Kitchen.DishName((Dish)o.dish))}  <color={c}>{Mathf.Max(0f, left):0} sn</color>";
        }
        if (list.Count > orderLines.Length) orderLines[orderLines.Length - 1].text += $"  (+{list.Count - orderLines.Length})";
        ordersPantry.text = cook ? "Erzak: " + k.PantryLine()
                          : lp != null && lp.CarryDish.Value != 0 ? $"Elinde: {Kitchen.DishName(Kitchen.DishOf(lp.CarryDish.Value))} — isteyen yolcuya götür"
                          : "Aşçı pişirir, tezgahtan al, yolcuya götür";
    }

    // ================= Pişirme mini oyunu =================
    GameObject cookRoot;
    Text cookTitle, cookHint, cookSteps;
    Image cookZone, cookFill, cookMarker, cookTrack;
    const float TrackW = 640f;

    Dish cookDish = Dish.Yok;
    float cookT, cookVal, cookGood, cookBurn, zoneA, zoneB, resultUntil;
    int cookHits, cookMiss, cookStep;
    bool cookPressed, cookDone;

    void BuildCookPanel(RectTransform hud)
    {
        var p = CardPanel(hud, "Cook", new Color(0.03f, 0.035f, 0.04f, 0.92f), AccentDim);
        p.Center(new Vector2(0f, -250f), new Vector2(720f, 210f));
        cookRoot = p.gameObject;
        cookTitle = Label(p, "Title", "", Head, 46, Accent, TextAnchor.MiddleCenter);
        cookTitle.rectTransform.Place(TC, TC, new Vector2(0f, -10f), new Vector2(680f, 50f));
        cookTrack = Img(p, "Track", Pill, new Color(1f, 1f, 1f, 0.08f));
        cookTrack.rectTransform.Place(TC, TC, new Vector2(0f, -76f), new Vector2(TrackW, 40f));
        cookZone = Img(cookTrack.rectTransform, "Zone", null, new Color(0.58f, 0.86f, 0.42f, 0.55f));
        cookFill = Img(cookTrack.rectTransform, "Fill", null, new Color(1f, 0.66f, 0.24f, 0.75f));
        cookMarker = Img(cookTrack.rectTransform, "Marker", null, Ink);
        foreach (var im in new[] { cookZone, cookFill, cookMarker })
        {
            var r = im.rectTransform;
            r.anchorMin = new Vector2(0f, 0f); r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 0.5f);
            r.offsetMin = new Vector2(0f, 2f); r.offsetMax = new Vector2(10f, -2f);
        }
        cookSteps = Label(p, "Steps", "", Bold, 24, Ink, TextAnchor.MiddleCenter);
        cookSteps.rectTransform.Place(TC, TC, new Vector2(0f, -122f), new Vector2(680f, 30f));
        cookHint = Label(p, "Hint", "", Body, 21, Muted, TextAnchor.MiddleCenter);
        cookHint.rectTransform.Place(BC, BC, new Vector2(0f, 12f), new Vector2(680f, 30f));
        cookRoot.SetActive(false);
    }

    void SetBar(Image im, float a, float b)
    {
        a = Mathf.Clamp01(a); b = Mathf.Clamp01(b);
        im.rectTransform.anchoredPosition = new Vector2(a * TrackW, 0f);
        im.rectTransform.sizeDelta = new Vector2(Mathf.Max(4f, (b - a) * TrackW), im.rectTransform.sizeDelta.y);
    }

    void BeginCook(Dish d)
    {
        cookDish = d;
        cookT = cookVal = cookGood = cookBurn = 0f;
        cookHits = cookMiss = cookStep = 0;
        cookPressed = cookDone = false;
        switch (d)
        {
            case Dish.Cay: zoneA = 0.78f; zoneB = 0.9f; break;
            case Dish.Sandvic: NewChopZone(); break;
            case Dish.Menemen: zoneA = 0.45f; zoneB = 0.7f; cookVal = 0.2f; break;
            case Dish.Kofte: zoneA = 0.7f; zoneB = 0.88f; break;
        }
        GameAudio.Play2D("reload", 0.4f);
    }

    void NewChopZone()
    {
        float w = Mathf.Lerp(0.2f, 0.13f, cookHits / 3f);
        zoneA = Random.Range(0.08f, 0.92f - w);
        zoneB = zoneA + w;
    }

    void EndCook(DishQuality q, string msg)
    {
        cookDone = true;
        resultUntil = Time.time + 1.3f;
        cookTitle.text = Up(msg);
        cookTitle.color = q == DishQuality.Mukemmel ? Good : q == DishQuality.Iyi ? Accent : Danger;
        cookHint.text = q == DishQuality.Yanik ? "Yine de servis edilebilir ama yarı fiyat" : "Tabak servis tezgahına çıktı";
        Kitchen.Instance?.CookRpc(cookDish, q);
    }

    void CancelCook()
    {
        cookDish = Dish.Yok;
        cookDone = false;
        if (cookRoot != null) cookRoot.SetActive(false);
    }

    void UpdateCook(bool esc)
    {
        if (cookDish == Dish.Yok) { if (cookRoot.activeSelf) cookRoot.SetActive(false); return; }
        var lp = PlayerController.Local;
        if (lp == null || lp.IsDead.Value || RoleManager.LocalRole != PlayerRole.Asci) { CancelCook(); return; }
        if (!cookRoot.activeSelf) cookRoot.SetActive(true);

        if (cookDone)
        {
            if (Time.time >= resultUntil) CancelCook();
            return;
        }

        var kb = Keyboard.current;
        bool held = kb != null && (kb.spaceKey.isPressed || kb.eKey.isPressed);
        bool tap = kb != null && (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame);
        bool release = kb != null && (kb.spaceKey.wasReleasedThisFrame || kb.eKey.wasReleasedThisFrame);
        if (esc || (kb != null && kb.xKey.wasPressedThisFrame))
        {
            CancelCook();
            lp.ShowNotice("Pişirme bırakıldı", 1.5f);
            return;
        }
        // ilk karede E (istasyonu açan tuş) sayılmasın
        float dt = Time.deltaTime;
        cookT += dt;
        if (cookT < 0.15f) { tap = false; held = false; release = false; }

        cookTitle.color = Accent;
        cookFill.enabled = true;
        cookMarker.enabled = true;
        SetBar(cookZone, zoneA, zoneB);

        switch (cookDish)
        {
            case Dish.Cay:
            {
                cookTitle.text = "ÇAY DEMLE";
                cookHint.text = "SPACE / E basılı tut — bardak dolsun, yeşilde bırak. Taşırma!";
                if (held) { cookPressed = true; cookVal += dt * Mathf.Lerp(0.3f, 0.6f, cookVal); }
                SetBar(cookFill, 0f, cookVal);
                SetBar(cookMarker, cookVal - 0.004f, cookVal + 0.004f);
                cookSteps.text = $"%{Mathf.Min(cookVal, 1.05f) * 100f:0}";
                if (cookVal >= 1f) { EndCook(DishQuality.Yanik, "Taştı! (Yanık)"); break; }
                if (cookPressed && release)
                {
                    if (cookVal >= zoneA && cookVal <= zoneB) EndCook(DishQuality.Mukemmel, "Tam kıvamında!");
                    else if (cookVal >= 0.62f) EndCook(DishQuality.Iyi, "Olur, idare eder");
                    else EndCook(DishQuality.Yanik, "Yarım bardak... (Kötü)");
                }
                break;
            }
            case Dish.Sandvic:
            {
                cookTitle.text = "SANDVİÇ HAZIRLA";
                cookHint.text = "Çizgi yeşildeyken SPACE / E — 3 kesim. X iptal";
                cookFill.enabled = false;
                float speed = 0.9f + cookHits * 0.3f;
                cookVal = Mathf.PingPong(cookT * speed, 1f);
                SetBar(cookMarker, cookVal - 0.006f, cookVal + 0.006f);
                cookSteps.text = $"KESİM {cookHits}/3   ·   KAÇAN {cookMiss}";
                if (tap)
                {
                    if (cookVal >= zoneA && cookVal <= zoneB) { cookHits++; NewChopZone(); GameAudio.Play2D("reload", 0.25f); }
                    else cookMiss++;
                }
                if (cookHits >= 3) EndCook(cookMiss == 0 ? DishQuality.Mukemmel : cookMiss <= 2 ? DishQuality.Iyi : DishQuality.Yanik,
                                          cookMiss == 0 ? "Jilet gibi kesim!" : cookMiss <= 2 ? "Fena değil" : "Darmadağın oldu");
                else if (cookMiss >= 4) EndCook(DishQuality.Yanik, "Ekmek parçalandı (Kötü)");
                break;
            }
            case Dish.Menemen:
            {
                cookTitle.text = "MENEMEN PİŞİR";
                cookHint.text = "SPACE / E basılı tut = ateş artar, bırak = azalır. Ateşi yeşilde tut!";
                cookVal = Mathf.Clamp01(cookVal + (held ? 0.55f : -0.38f) * dt);
                if (cookVal >= zoneA && cookVal <= zoneB) cookGood += dt;
                if (cookVal > 0.88f) cookBurn += dt;
                SetBar(cookFill, 0f, cookVal);
                SetBar(cookMarker, cookVal - 0.004f, cookVal + 0.004f);
                cookFill.color = cookVal > 0.88f ? new Color(1f, 0.3f, 0.2f, 0.85f) : new Color(1f, 0.66f, 0.24f, 0.75f);
                cookSteps.text = $"PİŞME %{Mathf.Min(1f, cookGood / 4f) * 100f:0}" + (cookBurn > 0.1f ? $"   ·   <color={DangerHex}>YANIYOR</color>" : "");
                cookSteps.supportRichText = true;
                if (cookGood >= 4f)
                    EndCook(cookBurn < 0.6f ? DishQuality.Mukemmel : cookBurn < 1.6f ? DishQuality.Iyi : DishQuality.Yanik,
                            cookBurn < 0.6f ? "Mis gibi menemen!" : cookBurn < 1.6f ? "Biraz dibi tuttu" : "Yandı!");
                else if (cookT > 12f) EndCook(cookGood > 2.5f ? DishQuality.Iyi : DishQuality.Yanik, cookGood > 2.5f ? "Az pişmiş ama olur" : "Çiğ kaldı (Kötü)");
                break;
            }
            case Dish.Kofte:
            {
                cookTitle.text = cookStep == 0 ? "KÖFTE PİŞİR — 1. YÜZ" : "KÖFTE PİŞİR — 2. YÜZ";
                cookHint.text = "Pişiyor... yeşile gelince SPACE / E ile çevir";
                cookVal += dt * 0.33f;
                SetBar(cookFill, 0f, Mathf.Min(1f, cookVal));
                SetBar(cookMarker, cookVal - 0.004f, cookVal + 0.004f);
                cookFill.color = cookVal > zoneB ? new Color(0.45f, 0.2f, 0.1f, 0.9f) : new Color(1f, 0.66f, 0.24f, 0.75f);
                cookSteps.text = $"TAM {cookHits}   ·   YANIK {(int)cookBurn}   ·   ÇİĞ {cookMiss}";
                bool flipped = false;
                if (tap)
                {
                    if (cookVal >= zoneA && cookVal <= zoneB) cookHits++;
                    else if (cookVal > zoneB) cookBurn += 1f;
                    else cookMiss++;
                    flipped = true;
                }
                else if (cookVal >= 1.12f) { cookBurn += 1f; flipped = true; }
                if (flipped)
                {
                    cookStep++;
                    cookVal = 0f;
                    GameAudio.Play2D("reload", 0.25f);
                    if (cookStep >= 2)
                        EndCook(cookHits == 2 ? DishQuality.Mukemmel : cookHits == 1 ? DishQuality.Iyi : DishQuality.Yanik,
                                cookHits == 2 ? "Kıtır kıtır köfte!" : cookHits == 1 ? "Bir yüzü kaçtı" : (cookBurn > 0f ? "Kömür oldu!" : "Çiğ kaldı (Kötü)"));
                }
                break;
            }
        }
    }

    // ================= Tüccar dükkanı =================
    GameObject shopPanel;
    Text shopMoney, shopTitle, shopSub;
    RectTransform[] shopCards;
    UiButton[] shopBtn;
    Image[] shopOutline;

    void BuildShop(Transform root)
    {
        var panel = CardPanel(root, "Shop", Bg, new Color(1f, 1f, 1f, 0.12f));
        panel.Center(Vector2.zero, new Vector2(1500f, 920f));
        shopPanel = panel.gameObject;
        shopTitle = Heading(panel, "Tüccar", 76, TL, TL, new Vector2(44f, -34f), 600f);
        shopSub = Label(panel, "Sub", "", Body, 24, Muted);
        shopSub.rectTransform.Place(TL, TL, new Vector2(46f, -128f), new Vector2(1000f, 30f));
        shopMoney = ResChip(panel, "coin", "PARA", new Vector2(-40f, -44f));

        var items = Economy.All;
        shopBtn = new UiButton[items.Length];
        shopOutline = new Image[items.Length];
        shopCards = new RectTransform[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            var it = items[i];
            int col = i % 4, row = i / 4;
            const float cw = 340f, ch = 150f;
            var c = CardPanel(panel, "Item" + i, new Color(0.06f, 0.062f, 0.068f, 0.96f), new Color(1f, 1f, 1f, 0.1f));
            c.Place(TL, TL, new Vector2(44f + col * (cw + 16f), -176f - row * (ch + 12f)), new Vector2(cw, ch));
            shopOutline[i] = c.Find("Outline").GetComponent<Image>();
            shopCards[i] = c;
            var sq = Img(c, "IconBg", Cut, new Color(1f, 0.66f, 0.24f, 0.14f));
            sq.rectTransform.Place(TL, TL, new Vector2(16f, -16f), new Vector2(58f, 58f));
            var ic = IconImg(sq.rectTransform, Economy.Icon(it), Accent, 34f);
            ic.rectTransform.Center(Vector2.zero, new Vector2(34f, 34f));
            var nm = Label(c, "Name", Up(Economy.Name(it)), Head, 32, Ink);
            nm.rectTransform.Place(TL, TL, new Vector2(86f, -12f), new Vector2(cw - 100f, 36f));
            var ds = Label(c, "Desc", Economy.Desc(it), Body, 17, Muted, TextAnchor.UpperLeft);
            ds.rectTransform.Place(TL, TL, new Vector2(88f, -50f), new Vector2(cw - 104f, 44f));
            ds.horizontalOverflow = HorizontalWrapMode.Wrap;
            ds.verticalOverflow = VerticalWrapMode.Truncate;
            CostChip(c, "coin", Economy.Price(it), new Vector2(16f, 14f));
            var item = it;
            shopBtn[i] = Btn(c, "Al", null, BtnStyle.Primary, new Vector2(130f, 44f), () => Economy.Instance?.BuyRpc(item));
            shopBtn[i].GetComponent<RectTransform>().Place(BR, BR, new Vector2(-14f, 12f), new Vector2(130f, 44f));
        }

        var close = Btn(panel, "Kapat  (Esc)", null, BtnStyle.Secondary, new Vector2(300f, 56f), () => shopOpen = false);
        close.GetComponent<RectTransform>().Place(BC, BC, new Vector2(0f, 24f), new Vector2(300f, 56f));
        shopPanel.SetActive(false);
    }

    /// <summary>Açılan dükkana (tüccar / silahçı) göre kartları diz.</summary>
    void LayoutShop()
    {
        shopLaidOut = true;
        shopTitle.text = shopArms ? "SİLAHÇI" : "TÜCCAR";
        shopSub.text = shopArms ? "Cephane, tüfek parçaları, yangın baltası ve çatı taretleri. Taret kitini Makasçı kurar."
                                : "Kömür, hurda, nadir parça ve mutfak erzakı. Para yolculara servisten gelir; kasa ortak.";
        var items = Economy.All;
        int k = 0;
        for (int i = 0; i < items.Length; i++)
        {
            bool on = Economy.IsArms(items[i]) == shopArms;
            shopCards[i].gameObject.SetActive(on);
            if (!on) continue;
            int col = k % 4, row = k / 4;
            shopCards[i].anchoredPosition = new Vector2(44f + col * (340f + 16f), -176f - row * (150f + 12f));
            k++;
        }
    }

    void UpdateShop()
    {
        int money = Economy.Cash;
        shopMoney.text = money.ToString();
        var items = Economy.All;
        for (int i = 0; i < items.Length; i++)
        {
            bool avail = Economy.Available(items[i]);
            bool afford = money >= Economy.Price(items[i]);
            shopBtn[i].Text = !avail ? (items[i] == ShopItem.Fisek ? "Dolu" : "Var") : afford ? "Al" : "Yetersiz";
            shopBtn[i].Interactable = avail && afford;
            shopOutline[i].color = !avail ? Good : afford ? new Color(1f, 0.66f, 0.24f, 0.5f) : new Color(1f, 1f, 1f, 0.08f);
        }
    }
}
