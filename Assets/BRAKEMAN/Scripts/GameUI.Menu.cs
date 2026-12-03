// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.Menu.cs
// Mekanik: Ana menü ekleri: Hızlı sunum, Nasıl oynanır (amaç + 5 rol), İntroyu izle.
// Neden:   Yeni oyuncuya ve sunuma hızlı giriş için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

/// <summary>
/// GameUI: ana menü ekleri —
///  · "Hızlı sunum": tek tıkla sunucu kur, Makinist ol, seferi başlat (sunum paneli F9)
///  · "Nasıl oynanır": amaç + 5 rolün görevi ve tuşları
///  · "İntroyu izle": açılış sahnesini yeniden oynat
/// </summary>
public partial class GameUI
{
    UiButton quickBtn, introBtn;
    GameObject howPanel;
    bool howOpen;
    bool quickShow, quickNotice;
    float quickAt, quickNextReq;

    // =====================================================================
    void BuildHowTo(Transform root)
    {
        var holder = Img(root, "HowDim", null, new Color(0.01f, 0.012f, 0.014f, 0.85f), true);
        holder.rectTransform.Fill();
        howPanel = holder.gameObject;
        var panel = CardPanel(holder.transform, "HowTo", Bg, new Color(1f, 1f, 1f, 0.12f));
        panel.Center(Vector2.zero, new Vector2(1640f, 1000f));

        Heading(panel, "Nasıl oynanır", 64, TL, TL, new Vector2(40f, -26f), 700f);
        var goal = Label(panel, "Goal",
            "<color=#FFA83D>AMAÇ:</color> Zehirli sis treni kovalıyor — <b>Son Durak</b>'a ulaşın. Herkesin ayrı bir rolü var, boş rollere bot geçer. " +
            "Yağma noktalarında sandık toplayın, güvenli bölgelerde atölyeden geliştirme alın, yolcuları doyurup para kazanın, treni ayakta tutun. " +
            "Tren durursa sis yetişir ve son vagonu yutar!",
            Body, 23, Ink, TextAnchor.UpperLeft);
        goal.rectTransform.Place(TL, TL, new Vector2(42f, -100f), new Vector2(1550f, 90f));

        var roles = RoleInfo.All;
        float w = 296f, gap = 13f, x0 = 40f, y0 = -200f, h = 404f;
        for (int i = 0; i < roles.Length; i++)
        {
            var r = roles[i];
            var card = CardPanel(panel, "Role" + i, new Color(0.06f, 0.065f, 0.07f, 0.95f), new Color(1f, 1f, 1f, 0.08f));
            card.Place(TL, TL, new Vector2(x0 + i * (w + gap), y0), new Vector2(w, h));
            var sq = Img(card, "Sq", Cut, new Color(1f, 0.66f, 0.24f, 0.14f));
            sq.rectTransform.Place(TL, TL, new Vector2(18f, -16f), new Vector2(60f, 60f));
            var ic = IconImg(sq.rectTransform, RoleIcon(r), Accent, 38f);
            ic.rectTransform.Center(Vector2.zero, new Vector2(38f, 38f));
            var nm = Label(card, "Name", Up(RoleInfo.Name(r)), Head, 42, Ink);
            nm.rectTransform.Place(TL, TL, new Vector2(92f, -22f), new Vector2(190f, 46f));

            var k1 = Label(card, "K1", "GÖREVİ", Bold, 17, Accent);
            k1.rectTransform.Place(TL, TL, new Vector2(18f, -90f), new Vector2(260f, 22f));
            var d = Label(card, "Desc", RoleInfo.Description(r), Body, 19, Ink, TextAnchor.UpperLeft);
            d.rectTransform.Place(TL, TL, new Vector2(18f, -114f), new Vector2(262f, 134f));

            var k2 = Label(card, "K2", "NASIL", Bold, 17, Accent);
            k2.rectTransform.Place(TL, TL, new Vector2(18f, -252f), new Vector2(260f, 22f));
            var hint = Label(card, "Hint", RoleInfo.Hint(r), Body, 18, Muted, TextAnchor.UpperLeft);
            hint.rectTransform.Place(TL, TL, new Vector2(18f, -276f), new Vector2(262f, 120f));
        }

        // ---- klavye tuşları (tuş kapakları)
        float ky = -626f;
        KeyHeader(panel, "TUŞLAR — HERKES", new Vector2(40f, ky));
        KeyHeader(panel, "NİŞANCI", new Vector2(940f, ky));
        KeyHeader(panel, "KURUCU (SUNUM)", new Vector2(1240f, ky));
        var everyone = new (string[] keys, string what)[]
        {
            (new[] { "W", "A", "S", "D" }, "Yürü"), (new[] { "Shift" }, "Koş"), (new[] { "Boşluk" }, "Zıpla"),
            (new[] { "Ctrl" }, "Eğil"), (new[] { "E" }, "Etkileşim"),
            (new[] { "Q" }, "İkinci etkileşim"), (new[] { "Sol tık" }, "Vur / ateş et"), (new[] { "X" }, "Alet / balta / yumruk"),
            (new[] { "F" }, "Fener"), (new[] { "M" }, "Harita"),
            (new[] { "H" }, "Hazırım (güvenli bölge)"), (new[] { "T" }, "Gizli görevi söyle"), (new[] { "Esc" }, "Menü"),
            (new[] { "Enter" }, "Öğretici: sonraki"), (new[] { "F1" }, "Öğreticiyi kapat"),
            (new[] { "P" }, "Fotoğraf modu"), (new[] { "K" }, "Hain oylaması"),
        };
        for (int i = 0; i < everyone.Length; i++)
            KeyRow(panel, everyone[i].keys, everyone[i].what, new Vector2(40f + (i / 6) * 300f, ky - 34f - (i % 6) * 44f));
        var gunner = new (string[] keys, string what)[]
        {
            (new[] { "R" }, "Doldur"), (new[] { "G" }, "İşaret fişeği"), (new[] { "Sağ tık" }, "Dürbün (varsa)"),
            (new[] { "2" }, "Bıçak"), (new[] { "B" }, "Süngü tak  ·  V dürt"),
        };
        for (int i = 0; i < gunner.Length; i++)
            KeyRow(panel, gunner[i].keys, gunner[i].what, new Vector2(940f, ky - 34f - i * 46f));
        var host = new (string[] keys, string what)[]
        {
            (new[] { "F9" }, "Sunum paneli"), (new[] { "F10" }, "Serbest kamera  ·  O tur"), (new[] { "F8" }, "Ağır çekim"),
            (new[] { "F11" }, "Arayüzü gizle"), (new[] { "F12" }, "Ekran görüntüsü"),
        };
        for (int i = 0; i < host.Length; i++)
            KeyRow(panel, host[i].keys, host[i].what, new Vector2(1240f, ky - 34f - i * 46f));

        var close = Btn(panel, "Kapat  (Esc)", null, BtnStyle.Primary, new Vector2(260f, 56f), () => howOpen = false);
        close.GetComponent<RectTransform>().Place(BR, BR, new Vector2(-40f, 22f), new Vector2(260f, 56f));

        howPanel.SetActive(false);
    }

    static void KeyHeader(Transform p, string text, Vector2 pos)
    {
        var t = Label(p, "KH_" + text, text, Bold, 18, Accent);
        t.rectTransform.Place(TL, TL, pos, new Vector2(600f, 24f));
    }

    /// <summary>Tuş kapakları ([W][A][S][D]) + ne işe yaradığı.</summary>
    static void KeyRow(Transform p, string[] keys, string what, Vector2 pos)
    {
        float x = pos.x;
        foreach (var k in keys)
        {
            float kw = Mathf.Max(38f, 18f + k.Length * 12f);
            var cap = Img(p, "Key_" + k, Cut, new Color(0.13f, 0.135f, 0.14f, 1f));
            cap.type = Image.Type.Sliced;
            cap.rectTransform.Place(TL, TL, new Vector2(x, pos.y), new Vector2(kw, 36f));
            var edge = Img(cap.rectTransform, "Edge", CutOutline, new Color(1f, 1f, 1f, 0.28f));
            edge.rectTransform.Fill();
            var under = Img(cap.rectTransform, "Under", null, new Color(0f, 0f, 0f, 0.45f));   // tuşun alt kenarı (basılabilir his)
            under.rectTransform.Place(BL, BL, new Vector2(3f, 0f), new Vector2(kw - 6f, 4f));
            var lt = Label(cap.rectTransform, "L", k.ToUpper(new System.Globalization.CultureInfo("tr-TR")), Bold, 17, Ink, TextAnchor.MiddleCenter, false);
            lt.rectTransform.Fill(0f, 3f, 0f, 0f);
            x += kw + 5f;
        }
        var d = Label(p, "KeyWhat_" + what, what, Body, 19, Ink);
        d.rectTransform.Place(TL, TL, new Vector2(x + 8f, pos.y), new Vector2(Mathf.Max(80f, pos.x + 296f - x - 8f), 36f));
    }

    // =====================================================================
    void StartQuickShow()
    {
        var net = BrakemanNetwork.Instance;
        if (net == null || net.Busy) return;
        playOpen = false;
        quickShow = true;
        quickNotice = true;
        quickAt = Time.time;
        net.HostLan();
    }

    void UpdateMenuExtras(bool inGame, bool inLobby, NetworkManager nm, RoleManager rm)
    {
        var net = BrakemanNetwork.Instance;
        bool listening = nm != null && nm.IsListening;
        if (introBtn != null) introBtn.Interactable = !inGame && IntroDirector.CanReplay;
        if (quickBtn != null) quickBtn.Interactable = net != null && !net.Busy && !listening;

        // Hızlı sunum: lobiye girince Makinist ol ve seferi başlat
        if (quickShow)
        {
            if (!inGame)
            {
                if (Time.time - quickAt > 15f) quickShow = false;   // sunucu kurulamadı
            }
            else if (inLobby && rm != null && rm.IsSpawned && nm.IsServer)
            {
                ulong me = nm.LocalClientId;
                var mine = rm.RoleOf(me);
                if (mine == PlayerRole.None)
                {
                    if (Time.time >= quickNextReq && rm.OwnerOf(PlayerRole.Makinist) == RoleManager.Empty)
                    {
                        rm.RequestRoleRpc(PlayerRole.Makinist);
                        quickNextReq = Time.time + 0.5f;
                    }
                }
                else
                {
                    rm.SetDifficultyRpc(0);   // sunumda rahat göstermek için Kolay
                    rm.StartGameRpc();
                    quickShow = false;
                }
            }
            else if (!inLobby) quickShow = false;
        }

        // ilk kez oyuna girince sunum tuşlarını hatırlat
        if (quickNotice && inGame && RoleManager.IsPlaying && PlayerController.Local != null)
        {
            quickNotice = false;
            Dev(DevCmd.LootHold, 1);   // sunumda yağmada zaman akmasın (F9 → Yağmada bekle ile açılır)
            PlayerController.Local.ShowNotice("HIZLI SUNUM — F9 sunum paneli · F10 serbest kamera · F8 ağır çekim · F11 arayüzü gizle · F12 ekran görüntüsü", 7f);
        }
    }
}
