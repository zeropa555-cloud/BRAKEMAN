// ============================================================================
// BRAKEMAN: Son Sefer · Achievements.cs
// Mekanik: Başarımlar: sefer sonunda kendi rolüne göre değerlendirilir, bildirim olarak çıkar.
// Neden:   Her rolü iyi oynamayı ödüllendirmek için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// BAŞARIMLAR (her bilgisayarda yerel, PlayerPrefs). Sefer sonunda takım karnesinden (RunStats) kendi rolüne
/// bakılarak değerlendirilir; açılan başarım ekranın köşesinde bildirim olarak çıkar, menüde listelenir.
/// </summary>
public static class Achievements
{
    public struct Def
    {
        public string id, name, desc, icon;
        public Def(string id, string name, string desc, string icon) { this.id = id; this.name = name; this.desc = desc; this.icon = icon; }
    }

    public static readonly Def[] All =
    {
        new Def("ilk_sefer", "İlk Sefer", "Bir sefere çık.", "train"),
        new Def("son_durak", "Son Durak", "Son Durak'a ulaş.", "flag"),
        new Def("tam_kadro", "Tam Kadro", "Hiç vagon kaybetmeden Son Durak'a ulaş.", "wagon"),
        new Def("demir_yurek", "Demir Yürek", "Zor zorlukta Son Durak'a ulaş.", "skull"),
        new Def("kurtarici", "Kurtarıcı", "Yolcuların en az %80'ini kurtar.", "people"),
        new Def("avci", "Avcı", "Bir seferde 10 yaratık indir.", "crosshair"),
        new Def("kazan_ustasi", "Kazan Ustası", "Bir seferde ocağa 40 kürek kömür at.", "flame"),
        new Def("usta_asci", "Usta Aşçı", "Bir seferde 10 yemek pişir.", "chef"),
        new Def("yagmaci", "Yağmacı", "Bir seferde 8 sandık aç.", "scrap"),
        new Def("kaynakci", "Kaynakçı", "Bir seferde vagonlara 300 can tamir et.", "wrench"),
        new Def("kornaci", "Kornacı", "Bir seferde 15 kez korna çal.", "lever"),
        new Def("kasa_dolu", "Kasa Dolu", "Bir seferde takım 500 para kazansın.", "coin"),
        new Def("yildiz", "Seferin Yıldızı", "Sefer sonunda yıldız sen ol.", "gem"),
        new Def("sessiz_kahraman", "Sessiz Kahraman", "Gizli görevini başarıyla bitir.", "check"),
        new Def("hain_avcisi", "Hain Avcısı", "Hain oylamasında doğru kişiye oy ver.", "people"),
        new Def("gizli_el", "Gizli El", "Hain olarak yakalanmadan seferi batır.", "skull"),
    };

    const string Key = "brk_ach_";
    public static bool Has(string id) => PlayerPrefs.GetInt(Key + id, 0) == 1;

    public static int Count
    {
        get { int n = 0; foreach (var d in All) if (Has(d.id)) n++; return n; }
    }

    /// <summary>Yeni açılanlar (arayüz sırayla bildirim olarak gösterir).</summary>
    public static readonly Queue<Def> Pending = new Queue<Def>();

    public static void Unlock(string id)
    {
        if (Has(id)) return;
        foreach (var d in All)
        {
            if (d.id != id) continue;
            PlayerPrefs.SetInt(Key + id, 1);
            PlayerPrefs.Save();
            Pending.Enqueue(d);
            return;
        }
    }

    public static void ResetAll()
    {
        foreach (var d in All) PlayerPrefs.DeleteKey(Key + d.id);
        PlayerPrefs.Save();
    }

    static int startedMatch = -1, judgedMatch = -1;

    /// <summary>Sefer başladı (GameUI her karede çağırır, maç başına bir kez işler).</summary>
    public static void OnPlaying()
    {
        if (startedMatch == RoleManager.MatchNumber) return;
        startedMatch = RoleManager.MatchNumber;
        Unlock("ilk_sefer");
    }

    /// <summary>Sefer bitti ve karne geldi: kendi rolüne göre değerlendir (maç başına bir kez).</summary>
    public static void OnEnd()
    {
        var rm = RoleManager.Instance;
        if (rm == null || !RunStats.Has || judgedMatch == RoleManager.MatchNumber) return;
        judgedMatch = RoleManager.MatchNumber;

        bool won = rm.Won.Value;
        var td = TrainDamage.Instance;
        int total = TrainDamage.WagonCount * TrainDamage.PassengersPerWagon;
        if (won)
        {
            Unlock("son_durak");
            if (td != null && td.AliveCount() >= TrainDamage.WagonCount) Unlock("tam_kadro");
            if (RoleManager.Diff == 2) Unlock("demir_yurek");
        }
        if (rm.FinalSaved.Value >= total * 0.8f) Unlock("kurtarici");

        var me = RoleManager.LocalRole;
        if (me != PlayerRole.None)
        {
            if (RunStats.Get(me, RunStats.Stat.Kill) >= 10) Unlock("avci");
            if (RunStats.Get(me, RunStats.Stat.Coal) >= 40) Unlock("kazan_ustasi");
            if (RunStats.Get(me, RunStats.Stat.Cook) >= 10) Unlock("usta_asci");
            if (RunStats.Get(me, RunStats.Stat.Loot) >= 8) Unlock("yagmaci");
            if (RunStats.Get(me, RunStats.Stat.Repair) >= 300) Unlock("kaynakci");
            if (RunStats.Get(me, RunStats.Stat.Horn) >= 15) Unlock("kornaci");
            if (RunStats.Star(out _) == me) Unlock("yildiz");
        }
        if (RunStats.Money >= 500) Unlock("kasa_dolu");

        if (rm.TraitorActive.Value)
        {
            if (rm.TraitorCaught.Value && !RoleManager.LocalTraitor && RoleManager.LocalVote == rm.TraitorReveal.Value) Unlock("hain_avcisi");
            if (RoleManager.LocalTraitor && !rm.TraitorCaught.Value && !won) Unlock("gizli_el");
        }

        var sm = SecretMission.Instance;
        var nm = Unity.Netcode.NetworkManager.Singleton;
        if (sm != null && sm.IsSpawned && nm != null && sm.Holder.Value == nm.LocalClientId && sm.Result.Value == MissionResult.Basarili)
            Unlock("sessiz_kahraman");
    }
}
