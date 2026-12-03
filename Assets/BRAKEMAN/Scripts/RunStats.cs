// ============================================================================
// BRAKEMAN: Son Sefer · RunStats.cs
// Mekanik: Sefer istatistikleri: rol başına yaratık, kömür, sandık, yemek, servis, tamir, atış,
//          korna.
// Neden:   Sefer sonunda 'takım karnesi' ile herkesin katkısını görünür yapmak için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Sefer istatistikleri (sunucu sayar, sefer bitince RoleManager.StatsRpc ile herkese gider).
/// Rol başına: yaratık, kömür, sandık, yemek, servis, tamir, atış, korna. Takım: süre, para, toplam yaratık, taret.
/// Oyun sonu ekranında "Takım karnesi" ve "Seferin yıldızı" olarak gösterilir.
/// </summary>
public static class RunStats
{
    public enum Stat { Kill, Coal, Loot, Cook, Serve, Repair, Shot, Horn }
    public const int RoleCount = 6;                       // PlayerRole: None + 5
    public const int StatCount = 8;
    const int Extra = 4;                                  // para, toplam yaratık, taret, süre (sn)

    static readonly float[] data = new float[RoleCount * StatCount];
    static float startTime;
    static int money, kills, turretKills;

    static bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

    // ---------------- Sunucu ----------------

    public static void Reset()
    {
        System.Array.Clear(data, 0, data.Length);
        startTime = Time.time;
        money = kills = turretKills = 0;
    }

    public static void Add(PlayerRole r, Stat s, float n = 1f)
    {
        if (!IsServer || r == PlayerRole.None || !RoleManager.IsPlaying) return;
        data[(int)r * StatCount + (int)s] += n;
    }

    public static void Kill(PlayerRole by, bool turret)
    {
        if (!IsServer || !RoleManager.IsPlaying) return;
        kills++;
        if (turret) turretKills++;
        else Add(by, Stat.Kill);
    }

    public static void Earned(int amount)
    {
        if (IsServer && RoleManager.IsPlaying) money += amount;
    }

    public static PlayerRole RoleOf(ulong clientId)
    {
        var rm = RoleManager.Instance;
        return rm != null ? rm.RoleOf(clientId) : PlayerRole.None;
    }

    public static int[] Pack()
    {
        var p = new int[RoleCount * StatCount + Extra];
        for (int i = 0; i < data.Length; i++) p[i] = Mathf.RoundToInt(data[i]);
        int o = RoleCount * StatCount;
        p[o] = money; p[o + 1] = kills; p[o + 2] = turretKills; p[o + 3] = Mathf.RoundToInt(Time.time - startTime);
        return p;
    }

    // ---------------- Herkes (oyun sonu ekranı) ----------------

    static int[] received;
    static int receivedMatch = -1;

    public static void Receive(int[] packed)
    {
        received = packed;
        receivedMatch = RoleManager.MatchNumber;
    }

    public static bool Has => received != null && receivedMatch == RoleManager.MatchNumber && received.Length >= RoleCount * StatCount + Extra;

    public static int Get(PlayerRole r, Stat s) => Has ? received[(int)r * StatCount + (int)s] : 0;
    public static int Money => Has ? received[RoleCount * StatCount] : 0;
    public static int Kills => Has ? received[RoleCount * StatCount + 1] : 0;
    public static int TurretKills => Has ? received[RoleCount * StatCount + 2] : 0;
    public static int Seconds => Has ? received[RoleCount * StatCount + 3] : 0;

    public static string StatName(Stat s)
    {
        switch (s)
        {
            case Stat.Kill: return "Yaratık";
            case Stat.Coal: return "Kömür";
            case Stat.Loot: return "Sandık";
            case Stat.Cook: return "Yemek";
            case Stat.Serve: return "Servis";
            case Stat.Repair: return "Tamir";
            case Stat.Shot: return "Atış";
            default: return "Korna";
        }
    }

    /// <summary>Seferin yıldızı: en çok katkıyı yapan rol ve en parlak sayısı.</summary>
    public static PlayerRole Star(out string why)
    {
        why = "";
        if (!Has) return PlayerRole.None;
        PlayerRole best = PlayerRole.None;
        float bestScore = 0f;
        foreach (var r in RoleInfo.All)
        {
            float score = Get(r, Stat.Kill) * 4f + Get(r, Stat.Coal) * 1f + Get(r, Stat.Loot) * 3f + Get(r, Stat.Cook) * 2.5f
                        + Get(r, Stat.Serve) * 2.5f + Get(r, Stat.Repair) * 0.08f + Get(r, Stat.Horn) * 0.5f;
            if (score > bestScore) { bestScore = score; best = r; }
        }
        if (best == PlayerRole.None) return best;
        // en çok neyle öne çıktı
        Stat top = Stat.Kill;
        float topV = -1f;
        foreach (Stat s in System.Enum.GetValues(typeof(Stat)))
        {
            if (s == Stat.Shot) continue;
            float w = s == Stat.Repair ? Get(best, s) * 0.08f : Get(best, s);
            if (w > topV) { topV = w; top = s; }
        }
        int v = Get(best, top);
        switch (top)
        {
            case Stat.Kill: why = $"{v} yaratık indirdi"; break;
            case Stat.Coal: why = $"ocağa {v} kürek kömür attı"; break;
            case Stat.Loot: why = $"{v} sandık yağmaladı"; break;
            case Stat.Cook: why = $"{v} yemek pişirdi"; break;
            case Stat.Serve: why = $"{v} tabak servis etti"; break;
            case Stat.Repair: why = $"vagonlara {v} can tamir etti"; break;
            default: why = $"{v} kez korna çaldı"; break;
        }
        return best;
    }
}
