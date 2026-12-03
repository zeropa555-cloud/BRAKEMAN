// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.Loading.cs
// Mekanik: Yükleme ekranı: başlık, dönen tren ikonu, rastgele ipucu.
// Neden:   Bağlanma süresini bilgilendirici yapmak için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

/// <summary>
/// GameUI: YÜKLEME EKRANI — bağlanırken / sunucu kurulurken ve sefer başlarken kısa bir süre görünür:
/// büyük başlık, dönen tren ikonu, rastgele ipucu. Bağlanırken Esc iptal eder (menü hâlâ dinler).
/// </summary>
public partial class GameUI
{
    static readonly string[] Tips =
    {
        "Tren durursa sis yetişir. Yağmada bile biri treni korusun.",
        "Ateşçi: basıncı 60-100 arasında tut. Fazla kömür kazanı kilitler.",
        "Makasçı, sıradaki makasın sağlam kolunu haritada tek başına görür — ona kulak verin.",
        "Güvenli bölgelerde sis durur: atölyeden geliştirme, tüccardan erzak alın.",
        "Yağma noktasında haritadan [M] bölge seçin. Binalarda pusuda zombi olabilir.",
        "Nişancı: işaret fişeği [G] sisi geri iter, yaratıkları bir süre uzak tutar.",
        "Aşçının yemekleri para kazandırır. Para = kömür, mermi ve taret kiti.",
        "Dev yaratık arka vagona gider — herkes oraya, içeriden vurun!",
        "Doktor vagonu sağlamsa ölen oyuncu hemen trende geri döner.",
        "Gözcü vagonu yaratıkları ve raydaki enkazı önceden haber verir.",
        "Rayda enkaz varsa tren durmalı; herkes inip [E] basılı tutarak temizlesin.",
        "Yangında kumla söndür: ne kadar beklersen o kadar büyür.",
        "Tünelde ışıklar söner, yaratıklar tavandan iner. Fenerleri açın [F].",
        "Gizli görevin varsa sol üstteki altın kart sadece sana görünür.",
        "Makinist kalkmadan önce korna çalar — duyunca herkes trene koşsun.",
        "Yangın baltası alınırsa herkes kullanabilir [X].",
        "Telsizi dinleyin: Son Durak tehlikeyi sizden önce görür.",
        "Taret kitiyle Makasçı vagon çatısına otomatik taret kurar.",
        "[P] fotoğraf modu: filtre seç, sol tıkla çek. Fotoğraflar Resimler/BRAKEMAN klasörüne kaydedilir.",
        "Gece uzun sürmez: Son Durak'a yaklaştıkça şafak söker.",
        "Hain modunda sabotaj duyurularını dinleyin: kim kazanın, kim vagonun yanındaydı? Güvenli bölgede [K] ile oylayın.",
        "Yağmurda raylar kaygan: makinist frene erken bassın. Karda ateşçi daha çok kömür atmalı.",
        "Yağma noktaları her seferde değişir: yanan köy, askerî tren enkazı ya da sahra hastanesi çıkabilir.",
    };

    GameObject loadPanel;
    CanvasGroup loadGroup;
    Text loadTip, loadStatus;
    RectTransform loadSpin;
    float loadA, loadUntil = -1f;
    int loadMatchSeen = -1;
    bool wasConnecting;

    void BuildLoading(Transform root)
    {
        var bg = Img(root, "Loading", null, new Color(0.012f, 0.014f, 0.016f, 1f), true);
        bg.rectTransform.Fill();
        loadPanel = bg.gameObject;
        loadGroup = loadPanel.AddComponent<CanvasGroup>();
        var vig = Img(bg.rectTransform, "Vig", Spr("vignette"), new Color(0f, 0f, 0f, 0.8f));
        vig.rectTransform.Fill();

        var emblem = Img(bg.rectTransform, "Emblem", Spr("logo_emblem"), Color.white);
        emblem.preserveAspect = true;
        emblem.rectTransform.Center(new Vector2(0f, 318f), new Vector2(170f, 170f));
        var title = Label(bg.rectTransform, "Title", "BRAKEMAN", Head, 150, Ink, TextAnchor.MiddleCenter);
        title.rectTransform.Center(new Vector2(0f, 150f), new Vector2(1200f, 160f));
        var sub = Label(bg.rectTransform, "Sub", "SON SEFER", Head, 48, Accent, TextAnchor.MiddleCenter);
        sub.rectTransform.Center(new Vector2(0f, 56f), new Vector2(800f, 56f));

        var ring = Img(bg.rectTransform, "Ring", Spr("outline", 14), new Color(1f, 0.66f, 0.24f, 0.5f));
        ring.rectTransform.Center(new Vector2(0f, -40f), new Vector2(64f, 64f));
        loadSpin = ring.rectTransform;
        var ic = IconImg(bg.rectTransform, "train", Accent, 34f);
        ic.rectTransform.Center(new Vector2(0f, -40f), new Vector2(34f, 34f));

        loadStatus = Label(bg.rectTransform, "Status", "", Bold, 24, Muted, TextAnchor.MiddleCenter);
        loadStatus.rectTransform.Center(new Vector2(0f, -110f), new Vector2(1200f, 34f));

        var tipCard = CardPanel(bg.rectTransform, "Tip", new Color(0.05f, 0.055f, 0.06f, 0.95f), new Color(1f, 0.66f, 0.24f, 0.3f));
        tipCard.Place(BC, BC, new Vector2(0f, 90f), new Vector2(1100f, 110f));
        var k = Label(tipCard, "K", "İPUCU", Bold, 18, Accent);
        k.rectTransform.Place(TL, TL, new Vector2(28f, -12f), new Vector2(200f, 22f));
        loadTip = Label(tipCard, "Text", "", Body, 26, Ink, TextAnchor.MiddleLeft);
        loadTip.rectTransform.Fill(28f, 12f, 28f, 34f);

        loadPanel.SetActive(false);
    }

    void NewTip() => loadTip.text = Tips[Random.Range(0, Tips.Length)];

    /// <summary>listening: ağ açık · inGame: yerel oyuncu doğdu · playing: sefer sürüyor.</summary>
    void UpdateLoading(bool listening, bool inGame, bool playing)
    {
        if (loadPanel == null) return;
        bool connecting = listening && !inGame;
        if (connecting && !wasConnecting) NewTip();
        wasConnecting = connecting;

        // sefer başlarken 2.5 sn
        if (playing && loadMatchSeen != RoleManager.MatchNumber)
        {
            loadMatchSeen = RoleManager.MatchNumber;
            loadUntil = Time.unscaledTime + 2.5f;
            NewTip();
        }

        bool show = connecting || Time.unscaledTime < loadUntil;
        loadA = Mathf.MoveTowards(loadA, show ? 1f : 0f, Time.unscaledDeltaTime * (show ? 6f : 1.6f));
        if (loadPanel.activeSelf != loadA > 0.001f) loadPanel.SetActive(loadA > 0.001f);
        if (!loadPanel.activeSelf) return;
        loadGroup.alpha = loadA;
        loadGroup.blocksRaycasts = show;
        loadSpin.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 180f);

        var net = BrakemanNetwork.Instance;
        int dots = 1 + (int)(Time.unscaledTime * 2.5f) % 3;
        if (connecting)
        {
            string st = net != null && !string.IsNullOrEmpty(net.Status) ? net.Status : "Bağlanılıyor";
            loadStatus.text = st.TrimEnd('.') + new string('.', dots) + "   <color=#A8A194>(iptal: Esc)</color>";
        }
        else loadStatus.text = "Sefer başlıyor" + new string('.', dots) + $"   <color=#A8A194>Zorluk: {RoleManager.DiffName(RoleManager.Diff)}</color>";
    }
}
