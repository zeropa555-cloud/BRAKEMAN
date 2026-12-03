// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.EndStats.cs
// Mekanik: Oyun sonu 'Takım karnesi': rol başına katkılar, takım toplamları ve 'Seferin yıldızı'.
// Neden:   Herkesin katkısını görünür yapmak ve tekrar oynatmak için.
// ============================================================================

using UnityEngine;
using UnityEngine.UI;
using static UiKit;

/// <summary>
/// GameUI: oyun sonu "Takım karnesi" — rol başına yaratık / kömür / sandık / yemek / servis / tamir / atış / korna,
/// takım toplamları ve "Seferin yıldızı". Veriyi RunStats tutar (sunucu sayar, sefer bitince herkese gönderir).
/// </summary>
public partial class GameUI
{
    const float EndRoleW = 330f, EndColW = 120f;
    static readonly RunStats.Stat[] EndCols =
    {
        RunStats.Stat.Kill, RunStats.Stat.Coal, RunStats.Stat.Loot, RunStats.Stat.Cook,
        RunStats.Stat.Serve, RunStats.Stat.Repair, RunStats.Stat.Shot, RunStats.Stat.Horn
    };

    Text[,] endCells;
    Text[] endRoleNames;
    Image[] endRowBg;
    Text endTeamLine, endStarLine;
    GameObject endTable;

    void BuildEndStats(RectTransform panel)
    {
        float w = EndRoleW + EndCols.Length * EndColW;
        var box = CardPanel(panel, "StatsTable", new Color(0.04f, 0.045f, 0.05f, 0.94f), new Color(1f, 1f, 1f, 0.1f));
        box.Center(new Vector2(0f, -140f), new Vector2(w + 48f, 296f));
        endTable = box.gameObject;

        var head = Label(box, "Head", "TAKIM KARNESİ", Bold, 20, Accent);
        head.rectTransform.Place(TL, TL, new Vector2(24f, -12f), new Vector2(400f, 26f));

        float x0 = 24f, y0 = -46f;
        for (int c = 0; c < EndCols.Length; c++)
        {
            var h = Label(box, "Col" + c, Up(RunStats.StatName(EndCols[c])), Bold, 18, Muted, TextAnchor.MiddleCenter);
            h.rectTransform.Place(TL, TL, new Vector2(x0 + EndRoleW + c * EndColW, y0), new Vector2(EndColW, 26f));
        }

        int rows = RoleInfo.All.Length;
        endCells = new Text[rows, EndCols.Length];
        endRoleNames = new Text[rows];
        endRowBg = new Image[rows];
        for (int r = 0; r < rows; r++)
        {
            float y = y0 - 32f - r * 38f;
            endRowBg[r] = Img(box, "RowBg" + r, null, new Color(1f, 1f, 1f, r % 2 == 0 ? 0.035f : 0f));
            endRowBg[r].rectTransform.Place(TL, TL, new Vector2(x0 - 8f, y), new Vector2(w + 16f, 36f));
            endRoleNames[r] = Label(box, "Role" + r, "", Bold, 21, Ink);
            endRoleNames[r].rectTransform.Place(TL, TL, new Vector2(x0, y), new Vector2(EndRoleW, 36f));
            for (int c = 0; c < EndCols.Length; c++)
            {
                endCells[r, c] = Label(box, $"Cell{r}_{c}", "", Head, 30, Ink, TextAnchor.MiddleCenter);
                endCells[r, c].rectTransform.Place(TL, TL, new Vector2(x0 + EndRoleW + c * EndColW, y + 2f), new Vector2(EndColW, 36f));
            }
        }

        endTeamLine = Label(panel, "TeamLine", "", Bold, 22, Muted, TextAnchor.MiddleCenter);
        endTeamLine.rectTransform.Center(new Vector2(0f, -308f), new Vector2(1500f, 30f));
        endStarLine = Label(panel, "StarLine", "", Head, 34, Accent, TextAnchor.MiddleCenter);
        endStarLine.rectTransform.Center(new Vector2(0f, 28f), new Vector2(1500f, 40f));
    }

    void UpdateEndStats()
    {
        if (endTable == null) return;
        bool has = RunStats.Has;
        endTable.SetActive(has);
        endTeamLine.gameObject.SetActive(has);
        endStarLine.gameObject.SetActive(has);
        if (!has) return;

        var rm = RoleManager.Instance;
        var star = RunStats.Star(out string why);
        var roles = RoleInfo.All;

        // her sütunun en iyisi turuncu
        var best = new int[EndCols.Length];
        for (int c = 0; c < EndCols.Length; c++)
            foreach (var r in roles) best[c] = Mathf.Max(best[c], RunStats.Get(r, EndCols[c]));

        for (int i = 0; i < roles.Length; i++)
        {
            var r = roles[i];
            string who = rm != null ? RoleManager.OwnerLabel(rm.OwnerOf(r)) : "";
            if (who.StartsWith("Boş")) who = "BOT";
            endRoleNames[i].text = $"{RoleInfo.Name(r)}  <size=17><color={MutedHex}>{who}</color></size>";
            endRoleNames[i].color = r == star ? Accent : Ink;
            endRowBg[i].color = r == star ? new Color(1f, 0.66f, 0.24f, 0.12f) : new Color(1f, 1f, 1f, i % 2 == 0 ? 0.035f : 0f);
            for (int c = 0; c < EndCols.Length; c++)
            {
                int v = RunStats.Get(r, EndCols[c]);
                endCells[i, c].text = v == 0 ? "–" : v.ToString();
                endCells[i, c].color = v == 0 ? new Color(1f, 1f, 1f, 0.25f) : v == best[c] ? Accent : Ink;
            }
        }

        int sec = RunStats.Seconds;
        endTeamLine.text = $"Zorluk {RoleManager.DiffName(RoleManager.Diff)}   ·   Süre {sec / 60}:{sec % 60:00}   ·   Kazanılan para {RunStats.Money}   ·   Yaratık {RunStats.Kills}"
                         + (RunStats.TurretKills > 0 ? $" (taretler {RunStats.TurretKills})" : "");
        string starWho = rm != null && star != PlayerRole.None ? RoleManager.OwnerLabel(rm.OwnerOf(star)) : "";
        if (starWho.StartsWith("Boş")) starWho = "BOT";
        endStarLine.text = star == PlayerRole.None ? "" : $"SEFERİN YILDIZI: {Up(RoleInfo.Name(star))} ({starWho}) — {why}";
    }
}
