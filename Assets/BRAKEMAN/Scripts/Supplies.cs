// ============================================================================
// BRAKEMAN: Son Sefer · Supplies.cs
// Mekanik: İstasyon ganimeti, nadir parçalar, tren geliştirmeleri ve vagon bonusları (ör. Doktor
//          vagonu).
// Neden:   Uzun vadede takımın güçlenmesi ve her seferde farklı kararlar için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

public enum UpgradeType : byte
{
    Zirh,          // vagonlar %30 az hasar alır
    VerimliKazan,  // kömür %25 yavaş yanar
    GucluFren,     // fren %50 güçlü
    Projektor,     // yaratıklar daha seyrek ve yavaş
    // Nişancı tüfeği (tüfek boş başlar, parçalar atölyede takılır)
    Durbun,        // sağ tık yakınlaştırma + menzil
    UzunSarjor,    // şarjör +4, hızlı doldurma
    NamluFreni     // daha çok hasar, daha hızlı atış, az tepme
}

/// <summary>
/// İstasyon ganimeti, nadir parçalar, tren geliştirmeleri ve vagon bonusları.
///  - Doktor: geride kalan / ölen oyuncu hemen geri gelir
///  - Tamirci: sağlam vagonlar yavaşça kendini onarır
///  - Gözcü: sis mesafesi görünür, yaratık gelince uyarır
///  - Silahçı: yedek mermi yavaşça yenilenir
///  - Madenci: kömür daha yavaş yanar
/// </summary>
public class Supplies : NetworkBehaviour
{
    public static Supplies Instance { get; private set; }

    [Header("Bonuslar")]
    public float mechanicRegenPerSecond = 0.4f;
    public float gunsmithAmmoInterval = 8f;

    public readonly NetworkVariable<int> RareParts = new NetworkVariable<int>(0);
    public NetworkList<int> Looted = new NetworkList<int>();

    public readonly NetworkVariable<bool> Zirh = new NetworkVariable<bool>();
    public readonly NetworkVariable<bool> VerimliKazan = new NetworkVariable<bool>();
    public readonly NetworkVariable<bool> GucluFren = new NetworkVariable<bool>();
    public readonly NetworkVariable<bool> Projektor = new NetworkVariable<bool>();
    public readonly NetworkVariable<bool> Durbun = new NetworkVariable<bool>();
    public readonly NetworkVariable<bool> UzunSarjor = new NetworkVariable<bool>();
    public readonly NetworkVariable<bool> NamluFreni = new NetworkVariable<bool>();

    public static bool IsWeapon(UpgradeType u) => u == UpgradeType.Durbun || u == UpgradeType.UzunSarjor || u == UpgradeType.NamluFreni;

    float ammoTimer;
    Station announcedStation;

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer)
        {
            Looted.Clear();
            RareParts.Value = 0;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
    }

    // ================= Vagon bonusları =================

    /// <summary>Bu tip vagon trende sağlam mı?</summary>
    public static bool BonusActive(WagonType type)
    {
        var tb = TrainBody.Instance;
        var td = TrainDamage.Instance;
        if (tb == null || tb.wagons == null) return false;
        foreach (var w in tb.wagons)
        {
            if (w == null || w.type != type) continue;
            return td == null || td.IsAlive(w.index);
        }
        return false;
    }

    public static string BonusName(WagonType t)
    {
        switch (t)
        {
            case WagonType.Doktor: return "geri dönüş";
            case WagonType.Tamirci: return "kendini onarma";
            case WagonType.Gozcu: return "erken uyarı";
            case WagonType.Silahci: return "mermi yenileme";
            case WagonType.Madenci: return "kömür tasarrufu";
            default: return "";
        }
    }

    public static float CoalBurnMultiplier
    {
        get
        {
            float m = 1f;
            if (BonusActive(WagonType.Madenci)) m *= 0.75f;
            if (Instance != null && Instance.VerimliKazan.Value) m *= 0.75f;
            return m;
        }
    }

    public static bool Has(UpgradeType u)
    {
        var s = Instance;
        if (s == null) return false;
        switch (u)
        {
            case UpgradeType.Zirh: return s.Zirh.Value;
            case UpgradeType.VerimliKazan: return s.VerimliKazan.Value;
            case UpgradeType.GucluFren: return s.GucluFren.Value;
            case UpgradeType.Projektor: return s.Projektor.Value;
            case UpgradeType.Durbun: return s.Durbun.Value;
            case UpgradeType.UzunSarjor: return s.UzunSarjor.Value;
            case UpgradeType.NamluFreni: return s.NamluFreni.Value;
        }
        return false;
    }

    void Update()
    {
        if (!IsServer || !IsSpawned || !RoleManager.IsPlaying) return;
        DevMode.ServerTick();   // sunum modu: sınırsız kaynak / ölümsüzlük
        float dt = Time.deltaTime;
        var td = TrainDamage.Instance;

        // Yağma noktasına varış duyurusu (bir kere)
        var lootSt = LootAssign.CurrentLootStation;
        if (lootSt != null && lootSt != announcedStation)
        {
            announcedStation = lootSt;
            var fog = FogSystem.Instance;
            string t = FogSystem.LootTimeFrozen ? " Yağma süresi durduruldu (sunum)." : $" {FogSystem.LootSeconds / 60f:0} dakikanız var, bu sürede sis durur.";
            RoleManager.Instance?.Announce($"YAĞMA NOKTASI: {lootSt.stationName}!{LootSites.Note(lootSt)} Sağ altta harita, [M] büyüt — evler içeride, dağılın; biri treni korusun!{t}");
        }

        if (td != null && BonusActive(WagonType.Tamirci))
            for (int i = 0; i < td.Hp.Count; i++) td.Heal(i, mechanicRegenPerSecond * dt);

        var a = Armory.Instance;
        if (a != null && BonusActive(WagonType.Silahci))
        {
            ammoTimer += dt;
            if (ammoTimer >= gunsmithAmmoInterval)
            {
                ammoTimer = 0f;
                if (a.Reserve.Value < a.maxReserve) a.Reserve.Value++;
            }
        }
    }

    // ================= Ganimet =================

    public bool IsLooted(int crateId) => Looted.Contains(crateId);

    /// <summary>Sunucu: sandığı aç, içeriğini stoklara ekle.</summary>
    public void Loot(int crateId, LootKind kind, string who)
    {
        if (!IsServer || IsLooted(crateId)) return;
        Looted.Add(crateId);

        string found;
        switch (kind)
        {
            case LootKind.Komur:
            {
                var b = Boiler.Instance;
                if (b != null) b.CoalStock.Value += 8;
                found = "8 kürek kömür";
                break;
            }
            case LootKind.Hurda:
            {
                var td = TrainDamage.Instance;
                if (td != null) td.Scrap.Value += 3;
                found = "3 hurda";
                break;
            }
            case LootKind.Mermi:
            {
                var a = Armory.Instance;
                if (a != null) a.Reserve.Value = Mathf.Min(a.maxReserve + 24, a.Reserve.Value + 14);
                found = "14 mermi";
                break;
            }
            case LootKind.Nadir:
            {
                RareParts.Value++;
                var td = TrainDamage.Instance;
                if (td != null) td.Scrap.Value += 1;
                found = "1 nadir parça + 1 hurda";
                break;
            }
            default:
                found = LootRandom();
                break;
        }
        RoleManager.Instance?.Announce($"{who} buldu: {found}");
    }

    string LootRandom()
    {
        float r = Random.value;
        string found;
        if (r < 0.1f)
        {
            RareParts.Value++;
            found = "1 nadir parça";
        }
        else if (r < 0.45f)
        {
            var b = Boiler.Instance;
            if (b != null) b.CoalStock.Value += 6;
            found = "6 kürek kömür";
        }
        else if (r < 0.75f)
        {
            var td = TrainDamage.Instance;
            if (td != null) td.Scrap.Value += 2;
            found = "2 hurda";
        }
        else
        {
            var a = Armory.Instance;
            if (a != null) a.Reserve.Value = Mathf.Min(a.maxReserve + 24, a.Reserve.Value + 12);
            found = "12 mermi";
        }
        return found;
    }

    [Rpc(SendTo.Server)]
    public void LootRpc(int crateId, byte kind, Vector3 cratePos, RpcParams rpcParams = default)
    {
        if (!RoleManager.IsPlaying) return;
        ulong id = rpcParams.Receive.SenderClientId;
        var pc = PlayerController.FindByClient(id);
        if (pc == null || (pc.transform.position - cratePos).sqrMagnitude > 16f) return;
        if (!IsLooted(crateId)) RunStats.Add(RunStats.RoleOf(id), RunStats.Stat.Loot);
        Loot(crateId, (LootKind)kind, LootAssign.PlayerName(pc).Replace(" (sen)", ""));
    }

    // ================= Geliştirmeler =================

    public static void Cost(UpgradeType u, out int scrap, out int rare)
    {
        switch (u)
        {
            case UpgradeType.Zirh: scrap = 4; rare = 1; break;
            case UpgradeType.VerimliKazan: scrap = 3; rare = 1; break;
            case UpgradeType.GucluFren: scrap = 3; rare = 0; break;
            case UpgradeType.Durbun: scrap = 2; rare = 1; break;
            case UpgradeType.UzunSarjor: scrap = 3; rare = 0; break;
            case UpgradeType.NamluFreni: scrap = 4; rare = 1; break;
            default: scrap = 2; rare = 2; break;
        }
    }

    public static string UpgradeName(UpgradeType u)
    {
        switch (u)
        {
            case UpgradeType.Zirh: return "Vagon Zırhı";
            case UpgradeType.VerimliKazan: return "Verimli Kazan";
            case UpgradeType.GucluFren: return "Güçlü Fren";
            case UpgradeType.Durbun: return "Dürbün";
            case UpgradeType.UzunSarjor: return "Uzun Şarjör";
            case UpgradeType.NamluFreni: return "Namlu Freni";
            default: return "Projektör";
        }
    }

    public static string UpgradeDescription(UpgradeType u)
    {
        switch (u)
        {
            case UpgradeType.Zirh: return "Vagonlar %30 daha az hasar alır.";
            case UpgradeType.VerimliKazan: return "Kömür %25 daha yavaş yanar.";
            case UpgradeType.GucluFren: return "Tren %50 daha kısa mesafede durur.";
            case UpgradeType.Durbun: return "Tüfeğe dürbün: sağ tıkla yakınlaş, menzil uzar.";
            case UpgradeType.UzunSarjor: return "Şarjör 6 → 10 mermi, doldurma daha hızlı.";
            case UpgradeType.NamluFreni: return "Mermi %45 daha çok vurur, daha seri ateş, az teper.";
            default: return "Yaratıklar daha seyrek gelir ve daha yavaş koşar.";
        }
    }

    public bool CanAfford(UpgradeType u)
    {
        Cost(u, out int scrap, out int rare);
        var td = TrainDamage.Instance;
        return td != null && td.Scrap.Value >= scrap && RareParts.Value >= rare;
    }

    [Rpc(SendTo.Server)]
    public void BuyRpc(UpgradeType u, RpcParams rpcParams = default)
    {
        if (!RoleManager.IsPlaying || Has(u) || !CanAfford(u)) return;
        var tc = TrainController.Instance;
        if (tc == null || !tc.IsAtStation(out _)) return;

        Cost(u, out int scrap, out int rare);
        TrainDamage.Instance.Scrap.Value -= scrap;
        RareParts.Value -= rare;
        SetOwned(u);
        RoleManager.Instance?.Announce($"Geliştirme takıldı: {UpgradeName(u)}!");
    }

    /// <summary>Sunucu: bedava geliştirme (gizli görev ödülü — karaborsa).</summary>
    public void GrantFree(UpgradeType u)
    {
        if (IsServer) SetOwned(u);
    }

    /// <summary>Sunucu: sunum modu — geliştirmeyi aç / kapat.</summary>
    public void DevSet(UpgradeType u, bool on)
    {
        if (!IsServer) return;
        switch (u)
        {
            case UpgradeType.Zirh: Zirh.Value = on; break;
            case UpgradeType.VerimliKazan: VerimliKazan.Value = on; break;
            case UpgradeType.GucluFren: GucluFren.Value = on; break;
            case UpgradeType.Projektor: Projektor.Value = on; break;
            case UpgradeType.Durbun: Durbun.Value = on; break;
            case UpgradeType.UzunSarjor: UzunSarjor.Value = on; break;
            case UpgradeType.NamluFreni: NamluFreni.Value = on; break;
        }
    }

    void SetOwned(UpgradeType u)
    {
        switch (u)
        {
            case UpgradeType.Zirh: Zirh.Value = true; break;
            case UpgradeType.VerimliKazan: VerimliKazan.Value = true; break;
            case UpgradeType.GucluFren: GucluFren.Value = true; break;
            case UpgradeType.Projektor: Projektor.Value = true; break;
            case UpgradeType.Durbun: Durbun.Value = true; break;
            case UpgradeType.UzunSarjor: UzunSarjor.Value = true; break;
            case UpgradeType.NamluFreni: NamluFreni.Value = true; break;
        }
    }
}
