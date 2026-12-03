// ============================================================================
// BRAKEMAN: Son Sefer · DevMode.cs
// Mekanik: Sunum modu (F9, sadece kurucu): treni durağa ışınla, kaynaklar, ölümsüzlük, gizli
//          görevleri adım adım göster.
// Neden:   Hocaya ve jüriye tüm içeriği kısa sürede gösterebilmek için.
// ============================================================================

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
    Zombies, Giant, Repair,
    Preset,          // arg = 0 yağma, 1 savaş, 2 güvenli bölge, 3 sıfırla
    Look,            // arg = 0 gece, 1 şafak, 2 gündüz, 3 kızıl sis
    LootHold,        // arg = 0 kapa, 1 aç, 2 değiştir — yağma süresi akmasın
    Weather          // arg = -1 kendiliğinden, 0 açık, 1 yağmur, 2 kar, 3 pus
}

/// <summary>
/// SUNUM MODU (F9, sadece kurucu): treni istediğin durağa ışınla, geliştirmeleri aç/kapa,
/// sınırsız kaynak, ölümsüzlük, sis / yaratık durdurma, gizli görevleri seç ve adım adım göster,
/// rastgele olayları istediğin an başlat. Bütün işler sunucuda yapılır; ağ üzerinden
/// PlayerController.DevRpc ile gelir (ayrı bir ağ objesi / prefab gerekmez).
/// </summary>
public static class DevMode
{
    public const int Unlimited = 1, God = 2, FogFreeze = 4, NoCreatures = 8, LootHold = 16;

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
            case DevCmd.LootHold:
                if (arg == 2) Toggle(LootHold, "Yağmada zaman dursun");
                else { SetFlag(LootHold, arg == 1); SyncFlags(); }
                break;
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

            case DevCmd.Weather:
                RoleManager.Instance?.DevSetWeather(arg);
                break;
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
            case DevCmd.Preset:
                Preset(arg);
                break;
            case DevCmd.Look:
            {
                var local = PlayerController.Local;
                if (local != null && local.IsSpawned) local.DevLookRpc(Mathf.Clamp(arg, 0, 3));
                break;
            }
        }
    }

    // ---------------- Hazır demolar ----------------

    static void Preset(int i)
    {
        var ws = WorldScroller.Instance;
        switch (i)
        {
            case 0:   // yağma
            {
                int st = FindStation(ws, x => x.BaseName.Contains("Maden"), x => !x.safeZone);
                if (st >= 0) { var s = ws.stations[st]; JumpTo(s.distance, s.optional ? s.index : -1); }
                SetFlag(Unlimited, true); SetFlag(FogFreeze, true); SetFlag(God, true); SetFlag(LootHold, true);
                SyncFlags();
                FillAll(true);
                Say("SUNUM — YAĞMA DEMOSU: yerleşimdeyiz. Haritadan [M] bölge seçin; binalarda pusudaki zombilere dikkat!");
                break;
            }
            case 1:   // savaş
            {
                var s = Supplies.Instance;
                if (s != null) foreach (UpgradeType u in System.Enum.GetValues(typeof(UpgradeType))) s.DevSet(u, true);
                var e = Economy.Instance;
                if (e != null) e.Axe.Value = true;
                MaxTurrets();
                SetFlag(God, true); SetFlag(FogFreeze, true); SetFlag(NoCreatures, false); SetFlag(Unlimited, true);
                SyncFlags();
                FillAll(true);
                RepairAll();
                TrainController.Instance?.SetNotch(2);
                CreatureDirector.Instance?.SpawnFromAbove(3);
                CreatureDirector.Instance?.DevGiant();
                Say("SUNUM — SAVAŞ DEMOSU: bütün geliştirmeler ve taretler açık. Yaratıklar geliyor!");
                break;
            }
            case 2:   // güvenli bölge
            {
                int last = ws != null && ws.stations != null ? ws.stations.Length - 1 : -1;
                int st = FindStation(ws, x => x.safeZone && x.index != last, x => x.safeZone && x.index != last);
                if (st >= 0) { JumpTo(ws.stations[st].distance, -1); Say($"SUNUM — GÜVENLİ BÖLGE: {ws.stations[st].stationName}. Sis durur; atölye ve tüccar burada."); }
                break;
            }
            case 3:   // sıfırla
            {
                Flags = 0;
                SyncFlags();
                var local = PlayerController.Local;
                if (local != null && local.IsSpawned) local.DevLookRpc(0);
                Say("Sunum: her şey normale döndü.");
                break;
            }
        }
    }

    static int FindStation(WorldScroller ws, System.Predicate<Station> best, System.Predicate<Station> fallback)
    {
        if (ws == null || ws.stations == null) return -1;
        for (int i = 0; i < ws.stations.Length; i++) if (ws.stations[i] != null && best(ws.stations[i])) return i;
        for (int i = 0; i < ws.stations.Length; i++) if (ws.stations[i] != null && fallback(ws.stations[i])) return i;
        return -1;
    }

    static void SetFlag(int f, bool on) => Flags = on ? Flags | f : Flags & ~f;

    // ---------------- Zaman (sadece bu bilgisayar) ----------------

    public static float TimeScale { get; private set; } = 1f;
    static float baseFixed = -1f;

    public static void SetTimeScale(float s)
    {
        if (baseFixed < 0f) baseFixed = Time.fixedDeltaTime;
        TimeScale = Mathf.Clamp(s, 0.05f, 4f);
        Time.timeScale = TimeScale;
        Time.fixedDeltaTime = baseFixed * Mathf.Min(1f, TimeScale);
    }

    // ---------------- Işık (herkeste, DevLookRpc ile) ----------------

    public static int Look { get; private set; }
    static bool lookSaved;
    static Color nightAmb, nightFog, nightSunCol;
    static float nightSun;
    static Quaternion nightSunRot;

    public static void ApplyLook(int look)
    {
        SaveNight();
        Color amb = nightAmb, fog = nightFog, sunCol = nightSunCol;
        float sunI = nightSun;
        Quaternion rot = nightSunRot;
        switch (look)
        {
            case 1:   // şafak: alçak turuncu güneş
                amb = new Color(0.2f, 0.16f, 0.15f); fog = new Color(0.4f, 0.31f, 0.27f);
                sunCol = new Color(1f, 0.62f, 0.4f); sunI = 0.95f; rot = Quaternion.Euler(12f, -65f, 0f);
                break;
            case 2:   // gündüz: bulutlu, gri-mavi
                amb = new Color(0.4f, 0.42f, 0.45f); fog = new Color(0.55f, 0.58f, 0.6f);
                sunCol = new Color(1f, 0.96f, 0.9f); sunI = 1.2f; rot = Quaternion.Euler(52f, -30f, 0f);
                break;
            case 3:   // kızıl sis: tekinsiz
                amb = new Color(0.12f, 0.05f, 0.05f); fog = new Color(0.26f, 0.08f, 0.07f);
                sunCol = new Color(0.95f, 0.32f, 0.25f); sunI = 0.5f; rot = Quaternion.Euler(20f, -120f, 0f);
                break;
            default: look = 0; break;
        }
        Look = look;
        ApplyLight(amb, fog, sunCol, sunI, rot);
    }

    /// <summary>İlk ışığı (gece) bir kez sakla — gün döngüsü ve ışık seçimi buna göre çalışır.</summary>
    public static void SaveNight()
    {
        if (lookSaved) return;
        var sun = RenderSettings.sun;
        var ed = EventDirector.Instance;
        lookSaved = true;
        nightAmb = ed != null && ed.BaseAmbient.HasValue ? ed.BaseAmbient.Value : RenderSettings.ambientLight;
        nightFog = RenderSettings.fogColor;
        nightSun = ed != null && ed.BaseSun >= 0f ? ed.BaseSun : sun != null ? sun.intensity : 0.35f;
        nightSunCol = sun != null ? sun.color : Color.white;
        nightSunRot = sun != null ? sun.transform.rotation : Quaternion.identity;
    }

    public static void Night(out Color amb, out Color fog, out Color sunCol, out float sunI, out Quaternion rot)
    {
        SaveNight();
        amb = nightAmb; fog = nightFog; sunCol = nightSunCol; sunI = nightSun; rot = nightSunRot;
    }

    /// <summary>Ortam ışığı, sis rengi, ay/güneş — tünel kararması, sis duvarı ve kamera arka planları da uyar.</summary>
    public static void ApplyLight(Color amb, Color fog, Color sunCol, float sunI, Quaternion rot)
    {
        var sun = RenderSettings.sun;
        var ed = EventDirector.Instance;
        float dark = ed != null ? ed.Darkness : 0f;   // tüneldeyken kararmayı koru
        RenderSettings.ambientLight = Color.Lerp(amb, amb * 0.15f, dark);
        RenderSettings.fogColor = fog;
        if (sun != null) { sun.color = sunCol; sun.intensity = Mathf.Lerp(sunI, 0.01f, dark); sun.transform.rotation = rot; }
        ed?.DevSetBaseLight(amb, sunI);
        FogSystem.Instance?.DevRecolor();
        // düz renk arka planlı kameralar sis rengini alsın (oyuncu, serbest kamera, menü)
        foreach (var cam in Camera.allCameras)
            if (cam.clearFlags == CameraClearFlags.SolidColor) cam.backgroundColor = fog;
        var pc = PlayerController.Local;
        var own = pc != null ? pc.GetComponentInChildren<Camera>(true) : null;
        if (own != null && own.clearFlags == CameraClearFlags.SolidColor) own.backgroundColor = fog;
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
