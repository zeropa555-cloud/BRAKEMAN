using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>Sunum modu komutları (kurucu → sunucu).</summary>
public enum DevCmd : byte
{
    Teleport,        // arg = istasyon sırası
    Forward,         // arg = metre
    Stop, FullSpeed, Board,
    Fill, Unlimited, God, FogFreeze, NoCreatures,
    Upgrade,         // arg = UpgradeType (aç/kapa)
    AllUpgrades, Axe, Turrets,
    MissionAssign,   // arg = MissionKind
    MissionStep, MissionDone,
    Event,           // arg = RandomEventType
    Zombies, Giant, Repair
}

/// <summary>
/// SUNUM MODU (F9, sadece kurucu): treni istediğin durağa ışınla, geliştirmeleri aç/kapa,
/// sınırsız kaynak, ölümsüzlük, sis / yaratık durdurma, gizli görevleri seç ve adım adım göster,
/// rastgele olayları istediğin an başlat. Bütün işler sunucuda yapılır; ağ üzerinden
/// PlayerController.DevRpc ile gelir (ayrı bir ağ objesi / prefab gerekmez).
/// </summary>
public static class DevMode
{
    public const int Unlimited = 1, God = 2, FogFreeze = 4, NoCreatures = 8;

    /// <summary>Açık anahtarlar (herkese DevFlagsRpc ile gider).</summary>
    public static int Flags;
    public static bool Has(int f) => (Flags & f) != 0;

    /// <summary>Bu bilgisayar sunum modunu kullanabilir mi (sadece kurucu).</summary>
    public static bool Allowed
    {
        get
        {
            var nm = NetworkManager.Singleton;
            return nm != null && nm.IsListening && nm.IsServer;
        }
    }

    static float nextTick;

    // =====================================================================
    // Sunucu: her kare (Supplies.Update çağırır)
    // =====================================================================
    public static void ServerTick()
    {
        if (Flags == 0 || Time.time < nextTick) return;
        nextTick = Time.time + 0.5f;
        if (Has(Unlimited)) FillAll(false);
        if (Has(God)) RepairAll();
    }

    // =====================================================================
    // Sunucu: komutlar
    // =====================================================================
    public static void Run(DevCmd cmd, int arg)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer || !RoleManager.IsPlaying) return;
        var tc = TrainController.Instance;

        switch (cmd)
        {
            case DevCmd.Teleport:
            {
                var ws = WorldScroller.Instance;
                if (ws == null || ws.stations == null || arg < 0 || arg >= ws.stations.Length || ws.stations[arg] == null) return;
                var st = ws.stations[arg];
                JumpTo(st.distance, st.optional ? st.index : -1);
                Say($"Sunum: tren ışınlandı → {st.stationName}");
                break;
            }
            case DevCmd.Forward:
                if (tc == null) return;
                JumpTo(TrainController.CurrentDistance + Mathf.Clamp(arg, 10, 2000), -1);
                Say($"Sunum: tren {arg} m ileri ışınlandı.");
                break;
            case DevCmd.Stop:
                tc?.SetNotch(0);
                break;
            case DevCmd.FullSpeed:
                tc?.SetNotch(TrainController.MaxNotch);
                { var b = Boiler.Instance; if (b != null) { b.Pressure.Value = Mathf.Max(b.Pressure.Value, 85f); b.Fuel.Value = Mathf.Max(b.Fuel.Value, 74f); } }
                break;
            case DevCmd.Board:
                BoardEveryone(false);
                Say("Sunum: herkes trene alındı.");
                break;

            case DevCmd.Fill:
                FillAll(true);
                Say("Sunum: bütün kaynaklar dolduruldu.");
                break;
            case DevCmd.Unlimited: Toggle(Unlimited, "Sınırsız kaynak"); if (Has(Unlimited)) FillAll(true); break;
            case DevCmd.God: Toggle(God, "Ölümsüzlük (oyuncular + tren)"); if (Has(God)) RepairAll(); break;
            case DevCmd.FogFreeze: Toggle(FogFreeze, "Sis durdu"); break;
            case DevCmd.NoCreatures:
                Toggle(NoCreatures, "Yaratık gelmesin");
                if (Has(NoCreatures)) ClearCreatures();
                break;

            case DevCmd.Upgrade:
            {
                var s = Supplies.Instance;
                if (s == null || arg < 0 || arg > (int)UpgradeType.NamluFreni) return;
                var u = (UpgradeType)arg;
                bool on = !Supplies.Has(u);
                s.DevSet(u, on);
                Say($"Sunum: {Supplies.UpgradeName(u)} {(on ? "takıldı" : "söküldü")}.");
                break;
            }
            case DevCmd.AllUpgrades:
            {
                var s = Supplies.Instance;
                if (s != null) foreach (UpgradeType u in System.Enum.GetValues(typeof(UpgradeType))) s.DevSet(u, true);
                var e = Economy.Instance;
                if (e != null) e.Axe.Value = true;
                MaxTurrets();
                Say("Sunum: bütün geliştirmeler açıldı (tren + tüfek + balta + taretler).");
                break;
            }
            case DevCmd.Axe:
            {
                var e = Economy.Instance;
                if (e == null) return;
                e.Axe.Value = !e.Axe.Value;
                Say($"Sunum: yangın baltası {(e.Axe.Value ? "verildi" : "alındı")}.");
                break;
            }
            case DevCmd.Turrets:
                MaxTurrets();
                Say("Sunum: bütün vagonlara 3. seviye taret kuruldu.");
                break;

            case DevCmd.MissionAssign:
            {
                var sm = SecretMission.Instance;
                if (sm == null) return;
                var kind = (MissionKind)Mathf.Clamp(arg, 1, 3);
                if (sm.DevAssign(kind, nm.LocalClientId))
                    Say($"Sunum: gizli görev verildi → {SecretMission.Title(kind)}");
                else Say("Sunum: bu görev şu an verilemedi (uygun yolcu / saklanma yeri yok).");
                break;
            }
            case DevCmd.MissionStep: SecretMission.Instance?.DevStep(); break;
            case DevCmd.MissionDone: SecretMission.Instance?.DevComplete(); break;

            case DevCmd.Event:
                RandomEvents.Instance?.DevBegin((RandomEventType)arg);
                break;
            case DevCmd.Zombies:
                CreatureDirector.Instance?.SpawnFromAbove(3);
                Say("Sunum: tavandan 3 yaratık indi!");
                break;
            case DevCmd.Giant:
                CreatureDirector.Instance?.DevGiant();
                break;
            case DevCmd.Repair:
                RepairAll();
                Say("Sunum: bütün vagonlar ve taretler onarıldı.");
                break;
        }
    }

    // ---------------- Işınlanma ----------------

    /// <summary>Treni bu mesafeye koy: aradaki makas / enkaz / tünel / dev yaratık geçilmiş sayılır,
    /// sis geri çekilir, yolda kalan yaratıklar silinir, trende olmayan oyuncular trene alınır.</summary>
    static void JumpTo(float d, int lootStation)
    {
        var tc = TrainController.Instance;
        if (tc == null) return;
        d = Mathf.Max(0f, d);
        float from = TrainController.CurrentDistance;

        // trende olmayanları ışınlanmadan ÖNCE belirle (trendekiler trenle birlikte taşınır)
        BoardEveryone(true);

        SwitchSystem.Instance?.DevSkipTo(d, lootStation);
        EventDirector.Instance?.DevSkipTo(d);
        CreatureDirector.Instance?.DevSkipTo(d);
        SecretMission.Instance?.DevShift(d - from);
        ClearCreatures();
        tc.ForceStopAt(d);
        FogSystem.Instance?.DevReset();
    }

    /// <summary>Trende olmayan (ya da hepsi) insan oyuncuları trene al. Botlar kendiliğinden döner.</summary>
    static void BoardEveryone(bool onlyOffTrain)
    {
        foreach (var p in PlayerController.All)
        {
            if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
            if (onlyOffTrain && RoleManager.IsAboard(p.transform.position)) continue;
            p.DevBoardRpc();
        }
    }

    static void ClearCreatures()
    {
        var list = new List<CreatureController>(CreatureController.All);
        foreach (var c in list)
            if (c != null && c.IsSpawned) c.NetworkObject.Despawn(true);
    }

    // ---------------- Kaynaklar ----------------

    static void FillAll(bool full)
    {
        var e = Economy.Instance;
        if (e != null && e.Money.Value < 5000) e.Money.Value = 9999;
        var b = Boiler.Instance;
        if (b != null && b.CoalStock.Value < 99) b.CoalStock.Value = 99;
        var td = TrainDamage.Instance;
        if (td != null && td.Scrap.Value < 99) td.Scrap.Value = 99;
        var s = Supplies.Instance;
        if (s != null && s.RareParts.Value < 20) s.RareParts.Value = 20;
        var a = Armory.Instance;
        if (a != null)
        {
            if (a.Reserve.Value < a.maxReserve) a.Reserve.Value = a.maxReserve;
            if (a.Flares.Value < a.maxFlares) a.Flares.Value = a.maxFlares;
        }
        var k = Kitchen.Instance;
        if (k != null)
            for (int i = 0; i < k.Pantry.Count; i++)
                if (k.Pantry[i] < 20) k.Pantry[i] = 20;
        var t = TurretSystem.Instance;
        if (t != null)
        {
            if (t.Kits.Value < 5) t.Kits.Value = 5;
            if (t.UpgradeKits.Value < 5) t.UpgradeKits.Value = 5;
        }
        if (full && b != null && b.Fuel.Value < 60f) b.Fuel.Value = 60f;
    }

    static void RepairAll()
    {
        var td = TrainDamage.Instance;
        if (td != null)
            for (int i = 0; i < td.Hp.Count; i++) td.Heal(i, TrainDamage.MaxHp);
        var t = TurretSystem.Instance;
        if (t != null)
            for (int i = 0; i < t.Turrets.Count; i++)
            {
                var st = t.Turrets[i];
                if (st.level > 0 && st.hp < TurretSystem.MaxHp) { st.hp = TurretSystem.MaxHp; t.Turrets[i] = st; }
            }
    }

    static void MaxTurrets()
    {
        var t = TurretSystem.Instance;
        if (t == null) return;
        var td = TrainDamage.Instance;
        for (int i = 0; i < t.Turrets.Count; i++)
        {
            if (td != null && !td.IsAlive(i)) continue;
            var st = t.Turrets[i];
            t.Turrets[i] = new TurretState { level = TurretSystem.MaxLevel, hp = TurretSystem.MaxHp, target = st.target };
        }
    }

    // ---------------- Yardımcılar ----------------

    static void Toggle(int flag, string name)
    {
        Flags ^= flag;
        SyncFlags();
        Say($"Sunum: {name} — {(Has(flag) ? "AÇIK" : "KAPALI")}");
    }

    static void SyncFlags()
    {
        var local = PlayerController.Local;
        if (local != null && local.IsSpawned) local.DevFlagsRpc(Flags);
    }

    static void Say(string msg) => RoleManager.Instance?.Announce(msg);
}
