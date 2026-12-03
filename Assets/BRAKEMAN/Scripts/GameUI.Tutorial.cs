// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.Tutorial.cs
// Mekanik: İlk giriş öğreticisi: bir rolü ilk kez oynayan oyuncuya adım adım ipucu kartı; yapınca
//          geçer.
// Neden:   Her rolün farklı kontrollerini oyun içinde öğretmek için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UiKit;

/// <summary>
/// GameUI: İLK GİRİŞ ÖĞRETİCİSİ. Bir rolü ilk kez oynayan oyuncuya sol tarafta adım adım ipucu kartı çıkar.
/// Adımların çoğu yapınca kendiliğinden geçer (yürü, gazı aç, kömür at, ateş et...), bilgi adımları [Enter] ile.
/// [Enter] adımı geçer, [F1] öğreticiyi tamamen kapatır. Her rol bir kere gösterilir (PlayerPrefs);
/// Ayarlar → "Öğreticiyi tekrar göster" ile sıfırlanır.
/// </summary>
public partial class GameUI
{
    class TutStep
    {
        public string title, body;
        public System.Action enter;          // adım başlarken (taban değerleri al)
        public System.Func<bool> done;       // null = bilgi adımı ([Enter] ile geçer)
    }

    const string TutKey = "brk_tut_";

    GameObject tutCard;
    Text tutKicker, tutTitle, tutBody, tutFooter;
    RectTransform tutBarFill;
    readonly List<TutStep> tutSteps = new List<TutStep>();
    int tutIndex = -1;
    float tutWait, tutDoneAt = -1f, tutShownAt;
    bool tutActive;
    int tutMatch = -1;
    PlayerRole tutRole;

    // taban değerler (adım başında alınır)
    Vector3 tutStartPos;
    int tutBaseShots, tutBaseNotch;
    Branch tutBaseBranch;
    bool tutSawCoal;

    public static void ResetTutorial()
    {
        foreach (var r in RoleInfo.All) PlayerPrefs.DeleteKey(TutKey + (int)r);
        PlayerPrefs.Save();
        if (instance != null) { instance.tutMatch = -1; instance.tutWait = 0f; }
    }

    // =====================================================================
    void BuildTutorial(Transform hud)
    {
        var card = CardPanel(hud, "Tutorial", new Color(0.03f, 0.035f, 0.04f, 0.9f), new Color(1f, 0.66f, 0.24f, 0.45f));
        card.Place(TL, TL, new Vector2(28f, -404f), new Vector2(470f, 246f));
        tutCard = card.gameObject;

        var bar = Img(card, "Bar", null, Accent);
        bar.rectTransform.Place(TL, TL, new Vector2(0f, 0f), new Vector2(6f, 246f));

        tutKicker = Label(card, "Kicker", "", Bold, 18, Accent);
        tutKicker.rectTransform.Place(TL, TL, new Vector2(24f, -12f), new Vector2(420f, 22f));
        tutTitle = Label(card, "Title", "", Head, 40, Ink);
        tutTitle.rectTransform.Place(TL, TL, new Vector2(23f, -36f), new Vector2(430f, 44f));
        tutBody = Label(card, "Body", "", Body, 21, Ink, TextAnchor.UpperLeft);
        tutBody.rectTransform.Place(TL, TL, new Vector2(24f, -86f), new Vector2(428f, 110f));
        tutFooter = Label(card, "Footer", "", Bold, 17, Muted);
        tutFooter.rectTransform.Place(BL, BL, new Vector2(24f, 14f), new Vector2(428f, 22f));

        var track = Img(card, "Track", null, new Color(1f, 1f, 1f, 0.08f));
        track.rectTransform.Place(BL, BL, new Vector2(24f, 8f), new Vector2(422f, 3f));
        var fill = Img(track.rectTransform, "Fill", null, Accent);
        tutBarFill = fill.rectTransform;
        tutBarFill.anchorMin = new Vector2(0f, 0f);
        tutBarFill.anchorMax = new Vector2(0f, 1f);
        tutBarFill.pivot = new Vector2(0f, 0.5f);
        tutBarFill.anchoredPosition = Vector2.zero;
        tutBarFill.sizeDelta = new Vector2(0f, 0f);

        tutCard.SetActive(false);
    }

    // =====================================================================
    void UpdateTutorial(bool playing)
    {
        if (tutCard == null) return;
        var me = PlayerController.Local;
        var role = RoleManager.LocalRole;
        if (!playing || me == null)
        {
            tutWait = 0f;
            if (tutCard.activeSelf) tutCard.SetActive(false);
            return;
        }

        // Yeni maç: bu rol daha önce bitmediyse öğreticiyi başlat
        if (tutMatch != RoleManager.MatchNumber || tutRole != role)
        {
            tutWait += Time.deltaTime;
            if (tutWait < 2.5f) { tutCard.SetActive(false); return; }
            tutMatch = RoleManager.MatchNumber;
            tutRole = role;
            tutActive = role != PlayerRole.None && PlayerPrefs.GetInt(TutKey + (int)role, 0) == 0;
            if (tutActive) BuildSteps(role);
            tutIndex = -1;
            if (tutActive) NextStep();
        }

        bool show = tutActive && tutIndex >= 0 && tutIndex < tutSteps.Count && !me.IsDead.Value && !devOpen;
        if (tutCard.activeSelf != show) tutCard.SetActive(show);
        if (!tutActive || tutIndex < 0 || tutIndex >= tutSteps.Count) return;

        var kb = Keyboard.current;
        if (kb != null && !paused)
        {
            if (kb.f1Key.wasPressedThisFrame) { FinishTutorial(true); return; }
            if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && Time.time - tutShownAt > 0.4f)
            {
                GameAudio.Play2D("ui_click", 0.35f);
                NextStep();
                return;
            }
        }

        var st = tutSteps[tutIndex];
        if (tutDoneAt < 0f && st.done != null && st.done())
        {
            tutDoneAt = Time.time;
            GameAudio.Play2D("ui_confirm", 0.4f);
        }
        if (tutDoneAt >= 0f)
        {
            tutKicker.text = "TAMAM!";
            tutKicker.color = Good;
            tutTitle.color = Good;
            if (Time.time - tutDoneAt > 1.3f) NextStep();
        }
    }

    void NextStep()
    {
        tutIndex++;
        tutDoneAt = -1f;
        if (tutIndex >= tutSteps.Count) { FinishTutorial(false); return; }
        var st = tutSteps[tutIndex];
        st.enter?.Invoke();
        tutShownAt = Time.time;
        tutKicker.text = $"ÖĞRETİCİ  ·  {Up(RoleInfo.Name(tutRole))}  ·  {tutIndex + 1}/{tutSteps.Count}";
        tutKicker.color = Accent;
        tutTitle.text = Up(st.title);
        tutTitle.color = Ink;
        tutBody.text = st.body;
        tutFooter.text = st.done == null
            ? "<color=#FFA83D>[Enter] devam</color>   ·   [F1] öğreticiyi kapat"
            : "Yapınca kendiliğinden geçer   ·   [Enter] atla   ·   [F1] kapat";
        tutBarFill.sizeDelta = new Vector2(422f * (tutIndex + 1) / tutSteps.Count, 0f);
    }

    void FinishTutorial(bool skipped)
    {
        tutActive = false;
        tutCard.SetActive(false);
        PlayerPrefs.SetInt(TutKey + (int)tutRole, 1);
        PlayerPrefs.Save();
        PlayerController.Local?.ShowNotice(skipped
            ? "Öğretici kapatıldı — Ayarlar'dan tekrar açabilirsin."
            : "Öğretici bitti — iyi seferler! Ayarlar'dan tekrar izleyebilirsin.", 3.5f);
    }

    // =====================================================================
    // Adımlar
    // =====================================================================
    void Step(string title, string body, System.Func<bool> done = null, System.Action enter = null)
        => tutSteps.Add(new TutStep { title = title, body = body, done = done, enter = enter });

    static Vector3 LocalPos => PlayerController.Local != null ? TrainBody.ToLocal(PlayerController.Local.transform.position) : Vector3.zero;

    void BuildSteps(PlayerRole role)
    {
        tutSteps.Clear();

        // ---- herkes: hareket
        Step("Hareket",
            "<b>WASD</b> yürü, <b>Shift</b> koş, <b>Boşluk</b> zıpla, <b>Ctrl</b> eğil. Biraz yürü — tren hareket ederken içinde rahatça gezebilirsin.",
            () => { var d = LocalPos - tutStartPos; d.y = 0f; return d.magnitude > 4f; },
            () => tutStartPos = LocalPos);

        // ---- rol adımları
        switch (role)
        {
            case PlayerRole.Makinist:
                Step("Treni kaldır",
                    "Lokomotif kabinine git. Sarı gaz koluna bakıp <b>[E]</b> ile gazı aç. Kademe arttıkça tren hızlanır — ama gücü kazan basıncı belirler.",
                    () => { var tc = TrainController.Instance; return tc != null && tc.IsSpawned && tc.Notch.Value > 0; });
                Step("Yavaşla ve dur",
                    "<b>[Q]</b> gazı kısar, en altta fren yapar. İstasyonda peronun ortasında durmalısın — haritada mesafeyi gör.",
                    () => { var tc = TrainController.Instance; return tc != null && tc.IsSpawned && tc.Notch.Value < tutBaseNotch; },
                    () => { var tc = TrainController.Instance; tutBaseNotch = tc != null && tc.IsSpawned ? Mathf.Max(1, tc.Notch.Value) : 1; });
                Step("Basınç ve korna",
                    "Sağ üstte basınç: <b>60-100</b> arası ideal, Ateşçi'yle konuş. Çok yükselirse kırmızı valften buhar tahliye et. Kalkarken asılı ipten <b>korna</b> çal — herkes trene koşsun.");
                break;

            case PlayerRole.Atesci:
                Step("Kömür al",
                    "Kabindeki kömür kutusuna git, <b>[E]</b> ile küreğe kömür al.",
                    () => { var me = PlayerController.Local; if (me != null && me.CarryingCoal.Value) tutSawCoal = true; return tutSawCoal; },
                    () => tutSawCoal = false);
                Step("Ocağa at",
                    "Ocağın kapağına dön ve <b>[E]</b> ile kömürü at. Ateş büyür, basınç yükselir.",
                    () => { var me = PlayerController.Local; return me != null && !me.CarryingCoal.Value; });
                Step("Dengeyi tut",
                    "Basıncı <b>60-100</b> arasında tut. Fazla atarsan kazan aşırı ısınır ve bir süre kilitlenir. Kömür azalırsa yağma noktasından ya da tüccardan al.");
                break;

            case PlayerRole.Makasci:
                Step("Haritayı aç",
                    "<b>[M]</b> ile büyük haritayı aç. Sıradaki makasın hangi kolu sağlam — bunu <b>sadece sen</b> görürsün.",
                    () => mapOpen);
                Step("Makası çevir",
                    "Haritayı kapat (<b>M</b>). Lokomotif ile 1. vagon arasındaki makas koluna <b>[E]</b> bas. Yanlış kola girersek bütün vagonlar hasar alır!",
                    () => { var ss = SwitchSystem.Instance; return ss != null && ss.IsSpawned && ss.Setting.Value != tutBaseBranch; },
                    () => { var ss = SwitchSystem.Instance; tutBaseBranch = ss != null && ss.IsSpawned ? ss.Setting.Value : Branch.Sol; });
                Step("Tamir ve taret",
                    "Hasarlı vagonda tamir paneline <b>[E] basılı tut</b> — hurda harcar. Silahçıdan taret kiti alınırsa çatıya sen kurarsın, <b>[Q]</b> ile geliştirirsin.");
                break;

            case PlayerRole.Nisanci:
                Step("Ateş et",
                    "<b>Sol tık</b> ateş, <b>[R]</b> doldur. Bir el ateş et.",
                    () => { var me = PlayerController.Local; return me != null && me.ShootCount.Value > tutBaseShots; },
                    () => { var me = PlayerController.Local; tutBaseShots = me != null ? me.ShootCount.Value : 0; });
                Step("Çatıya çık",
                    "Vagon arasındaki merdivenden çatıya tırman. Yukarıdan her iki yanı görürsün. Mermi sandığı 4. vagonun çatısında.",
                    () => LocalPos.y > 3.6f && RoleManager.IsAboard(PlayerController.Local.transform.position));
                Step("Fişek ve yakın dövüş",
                    "<b>[G]</b> işaret fişeği (sadece açıkta): sisi geri iter, yaratıkları kaçırır. <b>2</b> bıçak, <b>B</b> süngü tak, <b>V</b> dürt.");
                break;

            case PlayerRole.Asci:
                Step("Yemekli vagona git",
                    "Mutfak yemekli vagonda. Oraya yürü — sol altta yolcuların siparişleri görünür.",
                    () =>
                    {
                        var dc = DiningCar.Instance;
                        var me = PlayerController.Local;
                        if (dc == null || me == null) return true;
                        var target = dc.stove != null ? dc.stove : dc.transform;
                        return (me.transform.position - target.position).sqrMagnitude < 7f * 7f;
                    });
                Step("Pişir",
                    "Semavere (çay), tahtaya (sandviç) ya da ocağa (<b>E</b> menemen / <b>Q</b> köfte) git ve pişirmeye başla. Tam zamanında bitirirsen yemek daha iyi olur.",
                    () => cookDish != Dish.Yok);
                Step("Servis",
                    "Hazır tabak tezgaha konur. Takımdan biri (ya da sen) tabağı alıp yolcuya götürür — yolcular para öder. Erzak biterse istasyondaki tüccardan al.");
                break;
        }

        // ---- gizli görev varsa
        if (SecretMission.IsMine)
            Step("Gizli görevin var!",
                "Sol üstteki altın kart sadece sana görünür. Takımla aynı taraftasın — sadece aklın biraz başka yerde. <b>[T]</b> ile takıma söyleyebilirsin (Kaçakçı hariç).");

        // ---- herkes: harita, yağma, sis
        Step("Harita ve yağma",
            "<b>[M]</b> harita. Yağma noktasında bir bölgeye tıkla — oraya gidiyorsun; biri <b>treni korusun</b>. <b>X</b> alet / yumruk, <b>sol tık</b> vur, <b>F</b> fener.");
        Step("Sis asla durmaz",
            "Sis arkadan gelir; tren durursa yetişir ve son vagonu yutar. <b>Güvenli bölgede</b> sis durur — herkes <b>[H]</b> ile hazır deyince yola devam. İyi seferler!");
    }
}
