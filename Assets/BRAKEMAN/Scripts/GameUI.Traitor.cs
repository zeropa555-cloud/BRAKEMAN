// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.Traitor.cs
// Mekanik: Hain modu arayüzü: lobide aç/kapa, hainin gizli sabotaj kartı [J], oylama paneli [K].
// Neden:   Hain modunu oyuncuya anlaşılır göstermek için.
// ============================================================================

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UiKit;

/// <summary>
/// GameUI: HAİN MODU — lobide kurucunun aç/kapa düğmesi, hainin gizli sabotaj kartı [J],
/// oylama şeridi ve [K] oy paneli (bkz. RoleManager.Traitor).
/// </summary>
public partial class GameUI
{
    UiButton traitorToggle;
    Text traitorToggleDesc;
    RectTransform traitorCard;
    Text traitorCardState;
    Image traitorCardBar;
    RectTransform voteBanner;
    Text voteBannerText;
    GameObject votePanel;
    RectTransform voteList;
    Text voteTitle;
    readonly System.Collections.Generic.List<UiButton> voteBtns = new System.Collections.Generic.List<UiButton>();
    readonly System.Collections.Generic.List<ulong> voteIds = new System.Collections.Generic.List<ulong>();
    bool voteUiOpen;
    float voteListAt;

    void BuildTraitor(Transform root)
    {
        // ---- lobi: aç / kapa
        var lp = lobbyPanel.transform;
        traitorToggle = Btn(lp, "Hain modu: KAPALI", "skull", BtnStyle.Secondary, new Vector2(468f, 52f),
            () => { var rm = RoleManager.Instance; if (rm != null && rm.IsSpawned) rm.SetTraitorModeRpc(!rm.TraitorMode.Value); }, 24);
        traitorToggle.GetComponent<RectTransform>().Place(BR, BR, new Vector2(-120f, 150f), new Vector2(468f, 52f));
        traitorToggleDesc = Label(lp, "TraitorDesc", "", Body, 18, Muted, TextAnchor.MiddleRight);
        traitorToggleDesc.rectTransform.Place(BR, BR, new Vector2(-600f, 150f), new Vector2(560f, 52f));

        // ---- HUD: hainin gizli kartı (sadece hain görür)
        var hud = hudRoot.transform;
        traitorCard = CardPanel(hud, "TraitorCard", new Color(0.09f, 0.02f, 0.02f, 0.92f), new Color(1f, 0.3f, 0.24f, 0.7f));
        traitorCard.Place(TR, TR, new Vector2(-28f, -490f), new Vector2(410f, 104f));
        var ic = IconImg(traitorCard, "skull", Danger, 36f);
        ic.rectTransform.Place(ML, ML, new Vector2(18f, 6f), new Vector2(36f, 36f));
        var k = Label(traitorCard, "K", "SEN HAİNSİN — KİMSE BİLMESİN", Bold, 18, Danger);
        k.rectTransform.Place(TL, TL, new Vector2(70f, -12f), new Vector2(330f, 22f));
        traitorCardState = Label(traitorCard, "State", "", Body, 21, Ink);
        traitorCardState.rectTransform.Place(TL, TL, new Vector2(70f, -38f), new Vector2(330f, 50f));
        var barBg = Img(traitorCard, "BarBg", null, new Color(1f, 1f, 1f, 0.08f));
        barBg.rectTransform.Place(BL, BL, new Vector2(18f, 10f), new Vector2(374f, 5f));
        traitorCardBar = Img(barBg.rectTransform, "Bar", null, Danger);
        traitorCardBar.rectTransform.anchorMin = Vector2.zero; traitorCardBar.rectTransform.anchorMax = new Vector2(0f, 1f);
        traitorCardBar.rectTransform.offsetMin = traitorCardBar.rectTransform.offsetMax = Vector2.zero;
        traitorCard.gameObject.SetActive(false);

        // ---- HUD: oylama şeridi
        voteBanner = CardPanel(hud, "VoteBanner", new Color(0.08f, 0.03f, 0.03f, 0.92f), new Color(1f, 0.3f, 0.24f, 0.6f));
        voteBanner.Place(TC, TC, new Vector2(0f, -290f), new Vector2(860f, 60f));
        voteBannerText = Label(voteBanner, "T", "", Bold, 24, Ink, TextAnchor.MiddleCenter);
        voteBannerText.rectTransform.Fill(16f, 0f, 16f, 0f);
        voteBanner.gameObject.SetActive(false);

        // ---- oy paneli [K]
        var holder = Img(root, "VoteDim", null, new Color(0.01f, 0.012f, 0.014f, 0.6f), true);
        holder.rectTransform.Fill();
        votePanel = holder.gameObject;
        var panel = CardPanel(holder.transform, "Vote", Bg, new Color(1f, 0.3f, 0.24f, 0.5f));
        panel.Center(Vector2.zero, new Vector2(760f, 640f));
        voteTitle = Label(panel, "Title", "HAİN KİM?", Head, 60, Ink);
        voteTitle.rectTransform.Place(TL, TL, new Vector2(36f, -22f), new Vector2(680f, 64f));
        var sub = Label(panel, "Sub", "Şüphelendiğin oyuncuya oy ver. En çok oyu alan (en az 2 oy) suçlanır.", Body, 20, Muted);
        sub.rectTransform.Place(TL, TL, new Vector2(38f, -88f), new Vector2(690f, 28f));
        voteList = Node("List", panel).Place(TL, TL, new Vector2(36f, -132f), new Vector2(688f, 420f));
        var close = Btn(panel, "Kapat  (Esc / K)", null, BtnStyle.Secondary, new Vector2(260f, 54f), () => voteUiOpen = false, 22);
        close.GetComponent<RectTransform>().Place(BR, BR, new Vector2(-36f, 24f), new Vector2(260f, 54f));
        votePanel.SetActive(false);
    }

    void RebuildVoteList()
    {
        foreach (var b in voteBtns) if (b != null) Destroy(b.gameObject);
        voteBtns.Clear(); voteIds.Clear();
        var nm = Unity.Netcode.NetworkManager.Singleton;
        int i = 0;
        foreach (var id in RoleManager.Humans())
        {
            if (nm != null && id == nm.LocalClientId) continue;
            ulong target = id;
            var b = Btn(voteList, RoleManager.Who(id), "person", BtnStyle.Secondary, new Vector2(688f, 58f), () =>
            {
                var rm = RoleManager.Instance;
                if (rm != null && rm.VoteOpen.Value) { rm.Vote(target); GameAudio.Play2D("ui_confirm", 0.5f); }
            }, 26);
            b.GetComponent<RectTransform>().Place(TL, TL, new Vector2(0f, -i * 66f), new Vector2(688f, 58f));
            voteBtns.Add(b); voteIds.Add(id);
            if (++i >= 6) break;
        }
        voteListAt = Time.unscaledTime;
    }

    /// <summary>Her kare: lobi düğmesi, J (sabotaj), K (oylama), kart / şerit / panel.</summary>
    void UpdateTraitor(bool inLobby, bool playing, Keyboard kb, ref bool esc)
    {
        RoleManager.LocalTraitorTick();
        var rm = RoleManager.Instance;
        bool ok = rm != null && rm.IsSpawned;
        var nm = Unity.Netcode.NetworkManager.Singleton;

        if (inLobby && ok && traitorToggle != null)
        {
            bool host = nm != null && nm.IsServer;
            bool on = rm.TraitorMode.Value;
            traitorToggle.Text = on ? "Hain modu: AÇIK" : "Hain modu: KAPALI";
            traitorToggle.Selected = on;
            traitorToggle.Interactable = host;
            int n = nm != null ? (host ? nm.ConnectedClientsIds.Count : PlayerController.All.Count) : 1;
            traitorToggleDesc.text = on
                ? (n >= RoleManager.TraitorMinPlayers ? "Biri gizlice hain olacak: sabotaj yapar, siz güvenli bölgede oylarsınız."
                                                      : $"En az {RoleManager.TraitorMinPlayers} oyuncu gerekir (şu an {n}).")
                : (host ? "Aranıza gizli bir sabotajcı katın." : "Kurucu seçer.");
        }

        bool traitorLive = playing && ok && rm.TraitorActive.Value;
        // ---- hain kartı + J
        bool showCard = traitorLive && RoleManager.LocalTraitor && !rm.TraitorCaught.Value;
        if (traitorCard.gameObject.activeSelf != showCard) traitorCard.gameObject.SetActive(showCard);
        if (showCard)
        {
            float left = RoleManager.LocalSabotageReadyAt - Time.time;
            traitorCardState.text = left > 0f
                ? $"Sabotaj {left:0} sn sonra hazır.\n<color={MutedHex}>Kazan · vagon · cephane / kasa</color>"
                : $"<color={DangerHex}>[J]</color> SABOTAJ HAZIR\n<color={MutedHex}>Kazanın ya da bir vagonun yanında bas</color>";
            traitorCardBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(1f - left / RoleManager.SabotageCooldown), 1f);
            if (kb != null && kb.jKey.wasPressedThisFrame && !InputBlocked) rm.SabotageRpc();
        }

        // ---- oylama
        bool voting = traitorLive && rm.VoteOpen.Value;
        if (!voting) voteUiOpen = false;
        if (traitorLive && kb != null && kb.kKey.wasPressedThisFrame && !paused && !devOpen)
        {
            if (voting) { voteUiOpen = !voteUiOpen; if (voteUiOpen) RebuildVoteList(); }
            else
            {
                string why = rm.VoteBlockReason();
                if (why != null) PlayerController.Local?.ShowNotice(why, 2.4f);
                else rm.StartVoteRpc();
            }
        }
        if (voting && esc && voteUiOpen) { voteUiOpen = false; esc = false; }

        bool banner = voting;
        if (voteBanner.gameObject.activeSelf != banner) voteBanner.gameObject.SetActive(banner);
        if (voting)
        {
            double now = nm != null ? nm.ServerTime.Time : 0;
            int total = RoleManager.Humans().Count;
            string mine = RoleManager.LocalVote != RoleManager.Empty ? "  ·  oyun verildi" : "";
            voteBannerText.text = $"HAİN OYLAMASI  ·  {System.Math.Max(0, rm.VoteEnd.Value - now):0} sn  ·  {rm.VotesCast.Value}/{total} oy  ·  <color={AccentHex}>[K]</color> oy ver{mine}";
        }

        votePanel.SetActive(voting && voteUiOpen);
        if (votePanel.activeSelf)
        {
            if (Time.unscaledTime - voteListAt > 2f) RebuildVoteList();
            for (int i = 0; i < voteBtns.Count; i++) voteBtns[i].Selected = voteIds[i] == RoleManager.LocalVote;
            voteTitle.text = $"HAİN KİM?  <size=34><color={MutedHex}>{System.Math.Max(0, rm.VoteEnd.Value - (nm != null ? nm.ServerTime.Time : 0)):0} sn</color></size>";
        }
    }

    bool VoteUiBlocking => votePanel != null && votePanel.activeSelf;
}
