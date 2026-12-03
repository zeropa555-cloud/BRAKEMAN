// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.Achievements.cs
// Mekanik: Başarım bildirimi ve başarımlar sayfası.
// Neden:   Başarımları oyun sonu ekranında da görünür yapmak için.
// ============================================================================

using UnityEngine;
using UnityEngine.UI;
using static UiKit;

/// <summary>GameUI: başarım bildirimi (köşede kayarak gelir) ve menüdeki "Başarımlar" sayfası. Bkz. Achievements.</summary>
public partial class GameUI
{
    // ---- bildirim
    RectTransform achToast;
    CanvasGroup achGroup;
    Text achName, achDesc;
    Image achIcon;
    float achShowUntil = -1f, achA;

    // ---- sayfa
    GameObject achPanel;
    bool achOpen;
    Text achCount;
    Image[] achRowIcon;
    Text[] achRowName, achRowDesc;
    Image[] achRowOutline;

    void BuildAchievements(Transform root)
    {
        // bildirim (kök tuvalde: oyun sonu ekranında da görünür)
        achToast = CardPanel(root, "AchToast", new Color(0.05f, 0.045f, 0.03f, 0.95f), new Color(1f, 0.66f, 0.24f, 0.7f));
        achToast.Place(BR, BR, new Vector2(-28f, 320f), new Vector2(470f, 92f));
        achGroup = achToast.gameObject.AddComponent<CanvasGroup>();
        achGroup.alpha = 0f;
        achGroup.blocksRaycasts = false;
        var sq = Img(achToast, "Sq", Cut, new Color(1f, 0.66f, 0.24f, 0.2f));
        sq.rectTransform.Place(ML, ML, new Vector2(14f, 0f), new Vector2(64f, 64f));
        achIcon = IconImg(sq.rectTransform, "flag", Accent, 38f);
        achIcon.rectTransform.Center(Vector2.zero, new Vector2(38f, 38f));
        var k = Label(achToast, "Kicker", "BAŞARIM AÇILDI", Bold, 16, Accent);
        k.rectTransform.Place(TL, TL, new Vector2(92f, -10f), new Vector2(360f, 20f));
        achName = Label(achToast, "Name", "", Head, 36, Ink);
        achName.rectTransform.Place(TL, TL, new Vector2(92f, -28f), new Vector2(360f, 38f));
        achDesc = Label(achToast, "Desc", "", Body, 18, Muted);
        achDesc.rectTransform.Place(TL, TL, new Vector2(93f, -64f), new Vector2(360f, 22f));

        // sayfa
        var holder = Img(root, "AchDim", null, new Color(0.01f, 0.012f, 0.014f, 0.85f), true);
        holder.rectTransform.Fill();
        achPanel = holder.gameObject;
        var panel = CardPanel(holder.transform, "Achievements", Bg, new Color(1f, 1f, 1f, 0.12f));
        panel.Center(Vector2.zero, new Vector2(1560f, 900f));
        Heading(panel, "Başarımlar", 64, TL, TL, new Vector2(40f, -26f), 600f);
        achCount = Label(panel, "Count", "", Head, 44, Accent, TextAnchor.MiddleRight);
        achCount.rectTransform.Place(TR, TR, new Vector2(-40f, -36f), new Vector2(400f, 56f));

        int n = Achievements.All.Length;
        achRowIcon = new Image[n]; achRowName = new Text[n]; achRowDesc = new Text[n]; achRowOutline = new Image[n];
        for (int i = 0; i < n; i++)
        {
            var d = Achievements.All[i];
            var row = CardPanel(panel, "Ach" + i, new Color(0.06f, 0.065f, 0.07f, 0.95f), null);
            row.Place(TL, TL, new Vector2(40f + (i % 2) * 750f, -116f - (i / 2) * 86f), new Vector2(730f, 76f));
            achRowOutline[i] = Img(row, "Outline", CutOutline, new Color(1f, 1f, 1f, 0.08f));
            achRowOutline[i].rectTransform.Fill();
            achRowIcon[i] = IconImg(row, d.icon, Accent, 40f);
            achRowIcon[i].rectTransform.Place(ML, ML, new Vector2(24f, 0f), new Vector2(40f, 40f));
            achRowName[i] = Label(row, "Name", Up(d.name), Head, 34, Ink);
            achRowName[i].rectTransform.Place(TL, TL, new Vector2(86f, -6f), new Vector2(620f, 36f));
            achRowDesc[i] = Label(row, "Desc", d.desc, Body, 19, Muted);
            achRowDesc[i].rectTransform.Place(TL, TL, new Vector2(87f, -44f), new Vector2(620f, 26f));
        }

        var close = Btn(panel, "Kapat  (Esc)", null, BtnStyle.Primary, new Vector2(260f, 60f), () => achOpen = false);
        close.GetComponent<RectTransform>().Place(BR, BR, new Vector2(-40f, 28f), new Vector2(260f, 60f));
        var hint = Label(panel, "Hint", "Başarımlar bu bilgisayarda saklanır. Sefer sonunda takım karnesindeki kendi rolüne göre açılır.", Body, 20, Muted);
        hint.rectTransform.Place(BL, BL, new Vector2(42f, 44f), new Vector2(1100f, 28f));
        achPanel.SetActive(false);
    }

    void UpdateAchievements(bool inGame, bool playing, bool ended)
    {
        if (playing) Achievements.OnPlaying();
        if (ended) Achievements.OnEnd();

        // bildirim sırası
        if (Time.unscaledTime > achShowUntil && Achievements.Pending.Count > 0)
        {
            var d = Achievements.Pending.Dequeue();
            achName.text = Up(d.name);
            achDesc.text = d.desc;
            achIcon.sprite = Icon(d.icon);
            achShowUntil = Time.unscaledTime + 4.5f;
            GameAudio.Play2D("ui_confirm", 0.55f);
        }
        bool show = Time.unscaledTime < achShowUntil;
        achA = Mathf.MoveTowards(achA, show ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        achGroup.alpha = achA;
        float slide = (1f - achA) * 60f;
        if (ended) achToast.Place(TR, TR, new Vector2(-40f + slide, -40f), new Vector2(470f, 92f));
        else achToast.Place(BR, BR, new Vector2(-28f + slide, 320f), new Vector2(470f, 92f));

        // sayfa
        achPanel.SetActive(achOpen && !inGame);
        if (!achPanel.activeSelf) return;
        achCount.text = $"{Achievements.Count} / {Achievements.All.Length}";
        for (int i = 0; i < Achievements.All.Length; i++)
        {
            bool has = Achievements.Has(Achievements.All[i].id);
            achRowIcon[i].color = has ? Accent : new Color(1f, 1f, 1f, 0.2f);
            achRowName[i].color = has ? Ink : new Color(1f, 1f, 1f, 0.35f);
            achRowOutline[i].color = has ? new Color(1f, 0.66f, 0.24f, 0.55f) : new Color(1f, 1f, 1f, 0.08f);
        }
    }
}
