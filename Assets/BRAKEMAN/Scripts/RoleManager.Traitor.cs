// ============================================================================
// BRAKEMAN: Son Sefer · RoleManager.Traitor.cs
// Mekanik: Hain modu: sefer başında bir oyuncu gizlice hain olur, [J] ile sabotaj yapar; takım
//          oylamayla bulur.
// Neden:   Co-op oyuna sosyal çıkarım katmanı eklemek için (lobide açılır, en az 3 oyuncu).
// ============================================================================

using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// HAİN MODU (lobide kurucu açar, en az 3 oyuncu): sefer başında bir oyuncu gizlice hain olur.
///  · Hain [J] ile sabotaj yapar (70 sn'de bir): kazanın yanındaysa basınç/kömür, vagondaysa o vagona hasar,
///    başka yerde cephane / para çalar. Herkese "sabotaj!" duyurusu gider (yeri söylenir, kim olduğu değil).
///  · Güvenli bölgede herkes [K] ile oylama başlatabilir; 30 sn içinde [K] ile oy verilir.
///    Doğru kişi seçilirse hain yakalanır (sabotaj biter, ekibe para); yanlışsa masum çıkar, 2 dk oylama yok.
///  · Sefer sonunda hain herkese açıklanır.
/// </summary>
public partial class RoleManager
{
    public readonly NetworkVariable<bool> TraitorMode = new NetworkVariable<bool>(false);
    /// <summary>Bu seferde bir hain var (herkes bilir, kim olduğunu bilmez).</summary>
    public readonly NetworkVariable<bool> TraitorActive = new NetworkVariable<bool>(false);
    public readonly NetworkVariable<bool> TraitorCaught = new NetworkVariable<bool>(false);
    /// <summary>Açıklanan hain (yakalanınca ya da sefer bitince), yoksa Empty.</summary>
    public readonly NetworkVariable<ulong> TraitorReveal = new NetworkVariable<ulong>(Empty);
    public readonly NetworkVariable<int> Sabotages = new NetworkVariable<int>(0);
    public readonly NetworkVariable<bool> VoteOpen = new NetworkVariable<bool>(false);
    public readonly NetworkVariable<double> VoteEnd = new NetworkVariable<double>(0);
    public readonly NetworkVariable<double> VoteCooldown = new NetworkVariable<double>(0);
    public readonly NetworkVariable<int> VotesCast = new NetworkVariable<int>(0);

    public const float SabotageCooldown = 70f;
    public const float VoteSeconds = 30f;
    public const int TraitorMinPlayers = 3;

    // ---- sunucu
    ulong traitorId = Empty;
    double nextSabotage;
    readonly Dictionary<ulong, ulong> votes = new Dictionary<ulong, ulong>();

    // ---- yerel (her bilgisayar)
    public static bool LocalTraitor { get; private set; }
    public static float LocalSabotageReadyAt { get; private set; }
    public static ulong LocalVote { get; private set; } = Empty;
    static int traitorMatch = -1;

    public static bool TraitorOn => Instance != null && Instance.IsSpawned && Instance.TraitorActive.Value;
    double Now => NetworkManager != null ? NetworkManager.ServerTime.Time : Time.timeAsDouble;

    public static string Who(ulong id)
    {
        var pc = PlayerController.FindByClient(id);
        if (pc != null && pc.NickName != "") return pc.NickName;
        var r = Instance != null ? Instance.RoleOf(id) : PlayerRole.None;
        return r != PlayerRole.None ? RoleInfo.Name(r) : $"Oyuncu {id + 1}";
    }

    /// <summary>Oy verebilecek / aday olabilecek oyuncular (botlar hariç).</summary>
    public static List<ulong> Humans()
    {
        var list = new List<ulong>();
        foreach (var p in PlayerController.All) if (p != null && p.IsSpawned) list.Add(p.OwnerClientId);
        list.Sort();
        return list;
    }

    [Rpc(SendTo.Server)]
    public void SetTraitorModeRpc(bool on, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId || Phase.Value != GamePhase.Lobby) return;
        TraitorMode.Value = on;
    }

    /// <summary>Sunucu: sefer başlarken (StartGameRpc) haini seç.</summary>
    void AssignTraitor()
    {
        traitorId = Empty;
        votes.Clear();
        TraitorActive.Value = false; TraitorCaught.Value = false; TraitorReveal.Value = Empty;
        Sabotages.Value = 0; VoteOpen.Value = false; VotesCast.Value = 0; VoteCooldown.Value = 0;
        if (!TraitorMode.Value) return;
        var humans = new List<ulong>(NetworkManager.ConnectedClientsIds);
        if (humans.Count < TraitorMinPlayers)
        {
            Announce($"Hain modu en az {TraitorMinPlayers} oyuncuyla oynanır — bu sefer hain yok.");
            return;
        }
        // gizli görevi olan hain olmasın (mümkünse)
        var sm = SecretMission.Instance;
        var pool = new List<ulong>(humans);
        if (sm != null && sm.IsSpawned && pool.Count > 1) pool.Remove(sm.Holder.Value);
        traitorId = pool[Random.Range(0, pool.Count)];
        TraitorActive.Value = true;
        nextSabotage = Now + 45f;   // ilk sabotaj için biraz bekle
        YouAreTraitorRpc(RoleManager.MatchNumber, RpcTarget.Single(traitorId, RpcTargetUse.Temp));
        Announce("HAİN MODU: aranızda bir hain var! Sabotajları izleyin, güvenli bölgede [K] ile oylayın.");
    }

    [Rpc(SendTo.SpecifiedInParams)]
    void YouAreTraitorRpc(int match, RpcParams rpcParams)
    {
        LocalTraitor = true;
        traitorMatch = MatchNumber;
        LocalSabotageReadyAt = Time.time + 45f;
        PlayerController.Local?.ShowNotice("SEN HAİNSİN! Kimse bilmesin. [J] ile sabotaj yap — Son Durak'a varmalarını engelle, yakalanma.", 8f);
        GameAudio.Play2D("creature_growl", 0.4f);
    }

    /// <summary>Yerel: yeni maçta (lobi) hain bilgisini temizle.</summary>
    public static void LocalTraitorTick()
    {
        var rm = Instance;
        bool lobby = rm == null || !rm.IsSpawned || rm.Phase.Value == GamePhase.Lobby;
        if (lobby || traitorMatch != MatchNumber) LocalTraitor = false;
        if (lobby) LocalVote = Empty;
    }

    // ================= SABOTAJ =================
    [Rpc(SendTo.Server)]
    public void SabotageRpc(RpcParams rpcParams = default)
    {
        ulong id = rpcParams.Receive.SenderClientId;
        if (Phase.Value != GamePhase.Playing || id != traitorId || TraitorCaught.Value) return;
        if (Now < nextSabotage)
        {
            SabotageAckRpc("", (float)(nextSabotage - Now), RpcTarget.Single(id, RpcTargetUse.Temp));
            return;
        }
        var pc = PlayerController.FindByClient(id);
        if (pc == null || pc.IsDead.Value) return;
        Vector3 p = pc.transform.position;
        string alarm = null, done = null;

        var boiler = Boiler.Instance;
        var td = TrainDamage.Instance;
        var tb = TrainBody.Instance;
        if (boiler != null && (boiler.transform.position - p).sqrMagnitude < 6f * 6f)
        {
            boiler.Pressure.Value = Mathf.Max(0f, boiler.Pressure.Value - 30f);
            boiler.CoalStock.Value = Mathf.Max(0, boiler.CoalStock.Value - 8);
            alarm = "SABOTAJ — KAZAN DAİRESİ: biri buhar vanasını açmış, basınç düştü ve kömür eksik!";
            done = "Vanayı açtın: basınç düştü, 8 kürek kömür gitti.";
        }
        else if (td != null && tb != null && tb.wagons != null && TrainBody.IsInTrainVolume(p))
        {
            int best = -1; float bd = 9f;
            for (int i = 0; i < tb.wagons.Length; i++)
            {
                if (tb.wagons[i] == null || !td.IsAlive(i)) continue;
                float d = Mathf.Abs(tb.wagons[i].transform.position.z - p.z);
                if (d < bd) { bd = d; best = i; }
            }
            if (best >= 0 && td.Hp[best] > TrainDamage.MaxHp * 0.3f)
            {
                td.Damage(best, 16f, true);
                alarm = $"SABOTAJ — {best + 1}. VAGON: bağlantı cıvataları sökülmüş, vagon hasar aldı!";
                done = $"{best + 1}. vagonun cıvatalarını söktün.";
            }
        }
        if (alarm == null)
        {
            var a = Armory.Instance;
            var e = Economy.Instance;
            if (a != null && a.Reserve.Value >= 8)
            {
                a.Reserve.Value -= 10;
                alarm = "SABOTAJ: cephane sandığından mermi eksildi! Biri aşırıyor.";
                done = "Cephaneden 10 mermi aşırdın.";
            }
            else if (e != null && e.Money.Value >= 15)
            {
                e.Money.Value -= Mathf.Min(30, e.Money.Value);
                alarm = "SABOTAJ: kasadan para eksildi! Biri aşırıyor.";
                done = "Kasadan para aşırdın.";
            }
        }
        if (alarm == null)
        {
            SabotageAckRpc("Burada bozacak bir şey yok — kazana ya da bir vagona git.", 0f, RpcTarget.Single(id, RpcTargetUse.Temp));
            return;
        }
        nextSabotage = Now + SabotageCooldown * DiffMul(1.2f, 0.85f);
        Sabotages.Value++;
        Announce(alarm);
        SabotageAckRpc(done, (float)(nextSabotage - Now), RpcTarget.Single(id, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams)]
    void SabotageAckRpc(string msg, float cooldown, RpcParams rpcParams)
    {
        LocalSabotageReadyAt = Time.time + cooldown;
        if (!string.IsNullOrEmpty(msg)) PlayerController.Local?.ShowNotice(msg, 3f);
        else if (cooldown > 0f) PlayerController.Local?.ShowNotice($"Sabotaj hazır değil — {cooldown:0} sn", 1.8f);
    }

    // ================= OYLAMA =================
    /// <summary>Oylama başlatılabilir mi (herkes görür; neden olmadığını da söyler).</summary>
    public string VoteBlockReason()
    {
        if (!TraitorActive.Value) return "Bu seferde hain yok.";
        if (TraitorCaught.Value) return "Hain zaten yakalandı.";
        if (Phase.Value != GamePhase.Playing) return "Sefer sürmüyor.";
        var tc = TrainController.Instance;
        if (tc == null || !tc.IsAtStation(out var st) || !st.safeZone) return "Oylama sadece güvenli bölgede yapılır.";
        if (Now < VoteCooldown.Value) return $"Yeni oylama için {VoteCooldown.Value - Now:0} sn bekleyin.";
        return null;
    }

    [Rpc(SendTo.Server)]
    public void StartVoteRpc(RpcParams rpcParams = default)
    {
        ulong id = rpcParams.Receive.SenderClientId;
        if (VoteOpen.Value || VoteBlockReason() != null) return;
        votes.Clear();
        VotesCast.Value = 0;
        VoteEnd.Value = Now + VoteSeconds;
        VoteOpen.Value = true;
        Announce($"HAİN OYLAMASI: {Who(id)} oylama başlattı! [K] ile şüphelendiğine oy ver ({VoteSeconds:0} sn).");
    }

    [Rpc(SendTo.Server)]
    public void CastVoteRpc(ulong target, RpcParams rpcParams = default)
    {
        ulong id = rpcParams.Receive.SenderClientId;
        if (!VoteOpen.Value || PlayerController.FindByClient(target) == null) return;
        votes[id] = target;
        VotesCast.Value = votes.Count;
        if (votes.Count >= NetworkManager.ConnectedClientsIds.Count) ResolveVote();
    }

    /// <summary>Sunucu: oylama süresi doldu mu (Update'ten).</summary>
    void TraitorServerTick()
    {
        if (VoteOpen.Value && Now >= VoteEnd.Value) ResolveVote();
    }

    void ResolveVote()
    {
        if (!VoteOpen.Value) return;
        VoteOpen.Value = false;
        var tally = new Dictionary<ulong, int>();
        foreach (var v in votes.Values) tally[v] = tally.TryGetValue(v, out var n) ? n + 1 : 1;
        ulong top = Empty; int best = 0; bool tie = false;
        foreach (var kv in tally)
        {
            if (kv.Value > best) { best = kv.Value; top = kv.Key; tie = false; }
            else if (kv.Value == best) tie = true;
        }
        VoteCooldown.Value = Now + 60f;
        if (top == Empty || tie || best < 2)
        {
            Announce("Oylama sonuçsuz kaldı — kimse yeterli oy almadı.");
            return;
        }
        if (top == traitorId)
        {
            TraitorCaught.Value = true;
            TraitorReveal.Value = traitorId;
            Economy.Instance?.Earn(60, "Hain yakalandı");
            Announce($"HAİN YAKALANDI: {Who(top)}! Sabotajlar bitti — ekip +60 para.");
        }
        else
        {
            VoteCooldown.Value = Now + 120f;
            Announce($"{Who(top)} MASUM çıktı! Hain hâlâ aranızda... 2 dakika yeni oylama yok.");
        }
    }

    /// <summary>Sunucu: sefer bitti, haini herkese aç.</summary>
    void RevealTraitorAtEnd()
    {
        if (TraitorActive.Value && traitorId != Empty) TraitorReveal.Value = traitorId;
        VoteOpen.Value = false;
    }

    /// <summary>Oyun sonu ekranı için tek satır (hain yoksa boş).</summary>
    public static string TraitorSummary(out bool good)
    {
        good = true;
        var rm = Instance;
        if (rm == null || !rm.IsSpawned || !rm.TraitorActive.Value || rm.TraitorReveal.Value == Empty) return "";
        string who = Who(rm.TraitorReveal.Value);
        if (rm.TraitorCaught.Value) return $"HAİN: {who} — yakalandı ({rm.Sabotages.Value} sabotaj)";
        good = false;
        return $"HAİN: {who} — yakalanmadı! {rm.Sabotages.Value} sabotaj yaptı" + (rm.Won.Value ? "" : " ve kazandı.");
    }

    /// <summary>Yerel oy (başarım için hatırlanır).</summary>
    public void Vote(ulong target)
    {
        LocalVote = target;
        CastVoteRpc(target);
    }
}
