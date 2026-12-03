// ============================================================================
// BRAKEMAN: Son Sefer · SecretMission.cs
// Mekanik: Gizli görev: sefer başında rastgele bir oyuncuya (ör. Kaçakçı, VIP) gizli bir iş düşer;
//          sefer sonunda açıklanır. Sabotaj yok.
// Neden:   Takım içinde küçük gizli hedeflerle konuşma ve şüphe yaratmak için.
// ============================================================================

using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public enum MissionKind : byte { Yok, Isirilmis, Koruyucu, Kacakci }
public enum MissionResult : byte { Suruyor, Basarili, Basarisiz }
public enum MissionItem : byte { Yok, Yemek, Cay, Battaniye, Paket }

/// <summary>
/// Gizli görev: sefer başında rastgele bir oyuncuya (bot değil) gizli bir iş düşer. Sabotaj YOK —
/// görev sahibi takımla aynı tarafta, sadece aklı biraz başka yerde. Sefer sonunda herkese açıklanır.
///
///  - Isırılmış: yavaş yavaş dönüşür (dayanıklılık/hız düşer, nişan kayar, ekran yeşile çalar).
///    Panzehirin 3 parçası vagonlarda saklı. Tek başına bulursa: kendisine "Bağışıklık" + takıma ödül.
///    [T] ile takıma söylerse parçalar herkese görünür, herkes toplayabilir — iyileşir ama ödül yok.
///  - Koruyucu (VIP): bir yolcu önemli biri. İsteklerini (yemek / çay / battaniye) sadece görev
///    sahibinden alır; büfe 1. vagonda. Memnun kaldıkça bahşiş (hurda / nadir parça) verir; sağ salim
///    varırsa kurtarılan yolcuya eklenir. Görev başındayken işini başkası tutsun diye [T] ile söylemeli.
///  - Kaçakçı: 3 paket vagonlarda saklı. Paketi taşırken silah kullanamaz, koşamaz. Kimse görmeden
///    3. vagondaki gizli bölmeye saklamalı. Hepsi saklanırsa: kendisine "Hafif Adım" + karaborsadan
///    takıma bedava bir geliştirme. Kaçakçı kimseye söyleyemez.
///
/// TrainNet prefabında durur (sunucu yönetir). Görünüm ve tuşlar her bilgisayarda yerelde işlenir.
/// </summary>
public class SecretMission : NetworkBehaviour
{
    public static SecretMission Instance { get; private set; }

    [Header("Modeller (Blender: mission.py)")]
    public GameObject vialModel;
    public GameObject packageModel;
    public GameObject foodModel, teaModel, blanketModel;
    public GameObject vipMarkModel;

    public const int Pieces = 3;
    [Header("Ayarlar")]
    [Tooltip("Isırılan bu kadar metre içinde panzehiri bulamazsa dönüşür (görev başarısız).")]
    public float infectionDistance = 1900f;
    [Tooltip("VIP isteği bu kadar saniye beklerse memnuniyet düşmeye başlar.")]
    public float vipPatience = 45f;
    [Tooltip("Gizli bölmeye saklarken bu mesafedeki (ve sana bakan) oyuncu seni görür.")]
    public float witnessRange = 9f;
    [Tooltip("VIP büfe ve gizli bölmenin vagonları (0 = lokomotifin arkasındaki ilk vagon).")]
    public int vipMinWagon = 1, vipMaxWagon = 3;

    public readonly NetworkVariable<MissionKind> Kind = new NetworkVariable<MissionKind>(MissionKind.Yok);
    public readonly NetworkVariable<ulong> Holder = new NetworkVariable<ulong>(RoleManager.Empty);
    public readonly NetworkVariable<bool> Revealed = new NetworkVariable<bool>();
    public readonly NetworkVariable<MissionResult> Result = new NetworkVariable<MissionResult>();
    public readonly NetworkVariable<bool> Rewarded = new NetworkVariable<bool>();
    public readonly NetworkVariable<bool> Perk = new NetworkVariable<bool>();
    public readonly NetworkVariable<float> Infection = new NetworkVariable<float>();
    public readonly NetworkVariable<int> SpotMask = new NetworkVariable<int>();
    public readonly NetworkVariable<int> Progress = new NetworkVariable<int>();
    public readonly NetworkVariable<MissionItem> Carry = new NetworkVariable<MissionItem>();
    // VIP
    public readonly NetworkVariable<int> VipId = new NetworkVariable<int>(-1);
    public readonly NetworkVariable<MissionItem> VipNeed = new NetworkVariable<MissionItem>();
    public readonly NetworkVariable<float> VipWait = new NetworkVariable<float>();
    public readonly NetworkVariable<float> Satisfaction = new NetworkVariable<float>(70f);
    public readonly NetworkVariable<int> Served = new NetworkVariable<int>();
    public readonly NetworkVariable<int> BonusSaved = new NetworkVariable<int>();

    // sunucu
    float startDistance, nextNeedAt, vipLostCheck;

    public override void OnNetworkSpawn() => Instance = this;

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
        ClearLocalVisuals();
    }

    // =====================================================================
    // Yerel oyuncu sorguları (PlayerController / GameUI kullanır)
    // =====================================================================

    static ulong LocalId => NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue;
    static bool Ready => Instance != null && Instance.IsSpawned && RoleManager.IsPlaying;

    /// <summary>Yerel oyuncunun gizli görevi (yoksa Yok).</summary>
    public static MissionKind LocalKind => Ready && Instance.Holder.Value == LocalId ? Instance.Kind.Value : MissionKind.Yok;
    public static bool IsMine => LocalKind != MissionKind.Yok;
    static float LocalInfection => LocalKind == MissionKind.Isirilmis ? Instance.Infection.Value : 0f;
    static bool LocalPerk => IsMine && Instance.Perk.Value;
    public static MissionItem LocalCarry => IsMine ? Instance.Carry.Value : MissionItem.Yok;

    /// <summary>Elinde paket / yemek / çay / battaniye var: silah ve alet kullanılamaz.</summary>
    public static bool LocalHandsBusy => LocalCarry != MissionItem.Yok;
    /// <summary>Paket ağır: koşamazsın.</summary>
    public static bool LocalNoSprint => LocalCarry == MissionItem.Paket;

    public static float LocalStaminaMul
    {
        get
        {
            var k = LocalKind;
            if (k == MissionKind.Isirilmis) return LocalPerk ? 1.25f : 1f - 0.35f * LocalInfection;
            return 1f;
        }
    }

    public static float LocalRegenMul => LocalKind == MissionKind.Isirilmis && LocalPerk ? 1.3f : 1f - 0.4f * LocalInfection;
    public static float LocalSprintCostMul => LocalKind == MissionKind.Kacakci && LocalPerk ? 0.7f : 1f;

    public static float LocalSpeedMul
    {
        get
        {
            float m = 1f - 0.2f * LocalInfection;
            if (LocalKind == MissionKind.Kacakci && LocalPerk) m *= 1.12f;
            if (LocalCarry == MissionItem.Paket) m *= 0.8f;
            return m;
        }
    }

    /// <summary>Nişan kayması (0..1): enfeksiyon arttıkça el titrer.</summary>
    public static float LocalSway => LocalInfection;

    // =====================================================================
    // Sunucu: görev dağıtma
    // =====================================================================

    /// <summary>Sunucu: yolculuk başlarken bir insan oyuncuya rastgele görev ver.</summary>
    public void Assign()
    {
        if (!IsServer) return;
        var rm = RoleManager.Instance;
        var humans = new List<PlayerController>();
        foreach (var p in PlayerController.All)
            if (p != null && p.IsSpawned && rm != null && rm.RoleOf(p.OwnerClientId) != PlayerRole.None) humans.Add(p);

        ResetState();
        if (humans.Count == 0) return;

        var holder = humans[Random.Range(0, humans.Count)];
        var kind = (MissionKind)Random.Range(1, 4);
        // VIP için uygun yolcu yoksa başka görev
        if (kind == MissionKind.Koruyucu && !PickVip(out _)) kind = Random.value < 0.5f ? MissionKind.Isirilmis : MissionKind.Kacakci;
        if (kind != MissionKind.Koruyucu && Spots().Count < Pieces) kind = MissionKind.Koruyucu;
        if (kind == MissionKind.Koruyucu && !PickVip(out _)) return;

        Begin(holder, kind);
    }

    void Begin(PlayerController holder, MissionKind kind)
    {
        Holder.Value = holder.OwnerClientId;
        Kind.Value = kind;
        startDistance = TrainController.CurrentDistance;

        switch (kind)
        {
            case MissionKind.Isirilmis:
            case MissionKind.Kacakci:
            {
                int mask = 0;
                for (int i = 0; i < Pieces; i++)
                {
                    int id = RandomFreeSpot(mask);
                    if (id >= 0) mask |= 1 << id;
                }
                SpotMask.Value = mask;
                break;
            }
            case MissionKind.Koruyucu:
            {
                PickVip(out int vip);
                VipId.Value = vip;
                Satisfaction.Value = 70f;
                nextNeedAt = Time.time + 25f;
                break;
            }
        }
        Debug.Log($"[BRAKEMAN] Gizli görev: {kind} → istemci {holder.OwnerClientId}");
    }

    void ResetState()
    {
        Kind.Value = MissionKind.Yok;
        Holder.Value = RoleManager.Empty;
        Revealed.Value = false;
        Result.Value = MissionResult.Suruyor;
        Rewarded.Value = false;
        Perk.Value = false;
        Infection.Value = 0f;
        SpotMask.Value = 0;
        Progress.Value = 0;
        Carry.Value = MissionItem.Yok;
        VipId.Value = -1;
        VipNeed.Value = MissionItem.Yok;
        VipWait.Value = 0f;
        Satisfaction.Value = 70f;
        Served.Value = 0;
        BonusSaved.Value = 0;
    }

    bool PickVip(out int id)
    {
        id = -1;
        var tb = TrainBody.Instance;
        if (tb == null || tb.wagons == null) return false;
        var options = new List<int>();
        foreach (var w in tb.wagons)
        {
            if (w == null || w.index < vipMinWagon || w.index > vipMaxWagon) continue;
            var ps = w.Passengers;
            for (int i = 0; i < ps.Count; i++) if (ps[i] != null) options.Add(w.index * 100 + i);
        }
        if (options.Count == 0) return false;
        id = options[Random.Range(0, options.Count)];
        return true;
    }

    // ---------------- Saklanma yerleri ----------------

    static readonly List<MissionSpot> spotBuf = new List<MissionSpot>();

    static List<MissionSpot> Spots()
    {
        spotBuf.Clear();
        foreach (var s in MissionSpot.All) if (s != null && s.id >= 0 && s.id < 31) spotBuf.Add(s);
        return spotBuf;
    }

    static MissionSpot SpotById(int id)
    {
        foreach (var s in MissionSpot.All) if (s != null && s.id == id) return s;
        return null;
    }

    static bool SpotUsable(MissionSpot s)
    {
        var td = TrainDamage.Instance;
        return s != null && (td == null || td.IsAlive(s.WagonIndex));
    }

    /// <summary>Sağlam bir vagonda, maskede olmayan rastgele saklanma yeri (mümkünse farklı vagon).</summary>
    int RandomFreeSpot(int mask)
    {
        var all = new List<MissionSpot>(Spots());
        var used = new HashSet<int>();
        foreach (var s in all) if ((mask & (1 << s.id)) != 0) used.Add(s.WagonIndex);
        var fresh = new List<int>();
        var any = new List<int>();
        foreach (var s in all)
        {
            if ((mask & (1 << s.id)) != 0 || !SpotUsable(s)) continue;
            any.Add(s.id);
            if (!used.Contains(s.WagonIndex)) fresh.Add(s.id);
        }
        var pool = fresh.Count > 0 ? fresh : any;
        return pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : -1;
    }

    // =====================================================================
    // Sunucu: her kare
    // =====================================================================

    void Update()
    {
        if (IsSpawned) UpdateLocal();
        if (!IsServer || !IsSpawned || !RoleManager.IsPlaying) return;
        var kind = Kind.Value;
        if (kind == MissionKind.Yok) return;

        var holder = PlayerController.FindByClient(Holder.Value);
        if (holder == null)
        {
            // görev sahibi oyundan çıktı: görev iptal
            Kind.Value = MissionKind.Yok;
            SpotMask.Value = 0;
            Carry.Value = MissionItem.Yok;
            return;
        }

        // öldüyse elindekini düşürür: paket başka bir yere saklanır
        if (holder.IsDead.Value && Carry.Value != MissionItem.Yok)
        {
            if (Carry.Value == MissionItem.Paket)
            {
                int id = RandomFreeSpot(SpotMask.Value);
                if (id >= 0) SpotMask.Value |= 1 << id;
                HolderNotice("Öldün, paket düştü — başka bir yere saklandı.");
            }
            Carry.Value = MissionItem.Yok;
        }

        // yıkılan / kopan vagondaki parçalar başka vagona taşınır (görev imkânsız kalmasın)
        if (SpotMask.Value != 0)
        {
            int mask = SpotMask.Value;
            foreach (var s in MissionSpot.All)
            {
                if (s == null || s.id < 0 || s.id >= 31) continue;
                if ((mask & (1 << s.id)) == 0 || SpotUsable(s)) continue;
                mask &= ~(1 << s.id);
                int id = RandomFreeSpot(mask);
                if (id >= 0) mask |= 1 << id;
            }
            if (mask != SpotMask.Value) SpotMask.Value = mask;
        }

        float dt = Time.deltaTime;
        switch (kind)
        {
            case MissionKind.Isirilmis:
                if (Progress.Value < Pieces && Result.Value == MissionResult.Suruyor)
                {
                    float inf = Mathf.Clamp01((TrainController.CurrentDistance - startDistance) / Mathf.Max(100f, infectionDistance));
                    Infection.Value = Mathf.Max(Infection.Value, inf);
                    if (inf >= 1f)
                    {
                        Result.Value = MissionResult.Basarisiz;
                        HolderNotice("Geç kaldın — dönüşüm tamamlandı. Panzehir artık sadece belirtileri giderir.");
                    }
                }
                break;

            case MissionKind.Koruyucu:
                UpdateVip(dt);
                break;
        }
    }

    void UpdateVip(float dt)
    {
        if (Result.Value != MissionResult.Suruyor) return;
        int w = VipId.Value / 100;
        var td = TrainDamage.Instance;
        if (td != null && !td.IsAlive(w))
        {
            Fail("VIP yolcu vagonuyla birlikte kayboldu.");
            return;
        }

        if (VipNeed.Value == MissionItem.Yok)
        {
            if (Time.time >= nextNeedAt)
            {
                VipNeed.Value = (MissionItem)Random.Range(1, 4);
                VipWait.Value = vipPatience;
                HolderNotice($"VIP bir şey istiyor: {ItemName(VipNeed.Value)}! Büfe {BuffetWagonText()}.");
            }
        }
        else VipWait.Value -= dt;

        float s = Satisfaction.Value;
        if (VipNeed.Value != MissionItem.Yok && VipWait.Value < 0f) s -= 1.2f * dt;   // bekletildi
        if (td != null && td.HpOf(w) < 40f) s -= 0.5f * dt;                          // vagonu dağılıyor
        foreach (var c in CreatureController.All)
            if (c != null && c.IsAlive && c.IsInside.Value && c.TargetWagon == w) { s -= 3f * dt; break; }   // yaratık yanında
        Satisfaction.Value = Mathf.Clamp(s, 0f, 100f);
        if (Satisfaction.Value <= 0f) Fail("VIP küstü: \"Bu trende bir dakika daha durmam!\"");
    }

    void Fail(string why)
    {
        if (Result.Value != MissionResult.Suruyor) return;
        Result.Value = MissionResult.Basarisiz;
        VipNeed.Value = MissionItem.Yok;
        Carry.Value = MissionItem.Yok;
        if (Revealed.Value) RoleManager.Instance?.Announce(why);
        else HolderNotice(why);
    }

    /// <summary>Sunucu: oyun biterken (kurtarılan yolcu hesaplanmadan önce).</summary>
    public void OnGameEnd()
    {
        if (!IsServer) return;
        if (Kind.Value == MissionKind.Koruyucu && Result.Value == MissionResult.Suruyor)
        {
            var td = TrainDamage.Instance;
            int w = VipId.Value / 100;
            if (td == null || td.IsAlive(w))
            {
                Result.Value = MissionResult.Basarili;
                Rewarded.Value = true;
                BonusSaved.Value = 5;   // VIP ve maiyeti
            }
            else Result.Value = MissionResult.Basarisiz;
        }
        else if (Kind.Value != MissionKind.Yok && Result.Value == MissionResult.Suruyor)
            Result.Value = MissionResult.Basarisiz;
    }

    // =====================================================================
    // Sunucu: istekler
    // =====================================================================

    bool CheckSender(RpcParams p, out PlayerController pc, bool allowTeam = false)
    {
        pc = null;
        if (!RoleManager.IsPlaying || Kind.Value == MissionKind.Yok) return false;
        ulong id = p.Receive.SenderClientId;
        if (id != Holder.Value && !allowTeam) return false;
        pc = PlayerController.FindByClient(id);
        return pc != null && !pc.IsDead.Value;
    }

    [Rpc(SendTo.Server)]
    public void PickupRpc(int spotId, RpcParams p = default)
    {
        bool team = Kind.Value == MissionKind.Isirilmis && Revealed.Value;
        if (!CheckSender(p, out var pc, team)) return;
        if ((SpotMask.Value & (1 << spotId)) == 0) return;
        var spot = SpotById(spotId);
        if (spot == null || (pc.transform.position - spot.transform.position).sqrMagnitude > 4f * 4f) return;

        if (Kind.Value == MissionKind.Isirilmis)
        {
            SpotMask.Value &= ~(1 << spotId);
            Progress.Value++;
            if (Revealed.Value)
                RoleManager.Instance?.Announce($"Panzehir parçası bulundu ({Progress.Value}/{Pieces})");
            else HolderNotice($"Panzehir parçası ({Progress.Value}/{Pieces})");
            if (Progress.Value >= Pieces) Cure();
        }
        else if (Kind.Value == MissionKind.Kacakci)
        {
            if (Carry.Value != MissionItem.Yok || Result.Value != MissionResult.Suruyor) return;
            SpotMask.Value &= ~(1 << spotId);
            Carry.Value = MissionItem.Paket;
            HolderNotice("Paketi aldın — kimse görmeden gizli bölmeye sakla.");
        }
    }

    void Cure()
    {
        Infection.Value = 0f;
        if (Result.Value != MissionResult.Suruyor)
        {
            HolderNotice("Panzehiri içtin — belirtiler geçti.");
            return;
        }
        Result.Value = MissionResult.Basarili;
        if (Revealed.Value)
        {
            RoleManager.Instance?.Announce("Panzehir tamamlandı! Isırılan iyileşti.");
            return;
        }
        // tek başına başardı: kendine bağışıklık, takıma ödül
        Rewarded.Value = true;
        Perk.Value = true;
        var sup = Supplies.Instance;
        if (sup != null) sup.RareParts.Value++;
        var td = TrainDamage.Instance;
        if (td != null) td.Scrap.Value += 4;
        HolderNotice("Panzehiri tek başına buldun! Bağışıklık: dayanıklılığın kalıcı olarak arttı.");
        RoleManager.Instance?.Announce("Biri gizli bir işi başardı! Takıma +1 nadir parça, +4 hurda.");
    }

    [Rpc(SendTo.Server)]
    public void StashRpc(RpcParams p = default)
    {
        if (!CheckSender(p, out var pc) || Kind.Value != MissionKind.Kacakci) return;
        if (Carry.Value != MissionItem.Paket) return;
        var st = MissionStash.Instance;
        if (st == null || (pc.transform.position - st.transform.position).sqrMagnitude > 4f * 4f) return;
        if (Witnessed(st.transform.position, Holder.Value, out string who))
        {
            HolderNotice($"{who} seni görüyor! Kimse bakmazken sakla.");
            return;
        }
        Carry.Value = MissionItem.Yok;
        Progress.Value++;
        if (Progress.Value < Pieces)
        {
            HolderNotice($"Paket saklandı ({Progress.Value}/{Pieces}).");
            return;
        }
        SmuggleDone();
    }

    void SmuggleDone()
    {
        // hepsi saklandı: kendine hafif adım, takıma karaborsadan bedava geliştirme
        Result.Value = MissionResult.Basarili;
        Rewarded.Value = true;
        Perk.Value = true;
        HolderNotice("Bütün paketler saklandı! Hafif Adım: daha hızlı yürür, koşarken az yorulursun.");
        var sup = Supplies.Instance;
        var options = new List<UpgradeType>();
        foreach (UpgradeType u in System.Enum.GetValues(typeof(UpgradeType)))
            if (!Supplies.Has(u)) options.Add(u);
        if (sup != null && options.Count > 0)
        {
            var u = options[Random.Range(0, options.Count)];
            sup.GrantFree(u);
            RoleManager.Instance?.Announce($"Karaborsadan bir şey geldi: {Supplies.UpgradeName(u)} takıldı! (birinin gizli işi)");
        }
        else if (sup != null)
        {
            sup.RareParts.Value += 2;
            RoleManager.Instance?.Announce("Karaborsadan bir şey geldi: +2 nadir parça! (birinin gizli işi)");
        }
    }

    [Rpc(SendTo.Server)]
    public void PrepareRpc(RpcParams p = default)
    {
        if (!CheckSender(p, out var pc) || Kind.Value != MissionKind.Koruyucu || Result.Value != MissionResult.Suruyor) return;
        var b = VipBuffet.Instance;
        if (b == null || (pc.transform.position - b.transform.position).sqrMagnitude > 4f * 4f) return;
        if (Carry.Value != MissionItem.Yok || VipNeed.Value == MissionItem.Yok) return;
        Carry.Value = VipNeed.Value;
    }

    [Rpc(SendTo.Server)]
    public void ServeRpc(RpcParams p = default)
    {
        if (!CheckSender(p, out var pc) || Kind.Value != MissionKind.Koruyucu || Result.Value != MissionResult.Suruyor) return;
        var vip = VipObject(VipId.Value);
        if (vip == null || (pc.transform.position - vip.transform.position).sqrMagnitude > 4f * 4f) return;
        if (Carry.Value == MissionItem.Yok) return;
        if (Carry.Value != VipNeed.Value)
        {
            HolderNotice($"VIP bunu istemiyor — {ItemName(VipNeed.Value)} istiyor.");
            return;
        }
        DoServe();
    }

    void DoServe()
    {
        bool late = VipWait.Value < 0f;
        Carry.Value = MissionItem.Yok;
        VipNeed.Value = MissionItem.Yok;
        Served.Value++;
        Satisfaction.Value = Mathf.Min(100f, Satisfaction.Value + (late ? 18f : 30f));
        nextNeedAt = Time.time + Random.Range(50f, 80f);

        // memnunsa bahşiş: her serviste hurda, her 3. serviste nadir parça
        string tip = "";
        if (Satisfaction.Value >= 60f)
        {
            var td = TrainDamage.Instance;
            if (td != null) td.Scrap.Value += 1;
            tip = "+1 hurda";
            if (Served.Value % 3 == 0 && Supplies.Instance != null)
            {
                Supplies.Instance.RareParts.Value++;
                tip += ", +1 nadir parça";
            }
        }
        if (tip == "") HolderNotice("VIP: \"Hmm. Geç kaldın ama... teşekkürler.\"");
        else if (Revealed.Value) RoleManager.Instance?.Announce($"VIP memnun, bahşiş verdi: {tip}");
        else RoleManager.Instance?.Announce($"Bir yolcu bahşiş bıraktı: {tip}");
    }

    [Rpc(SendTo.Server)]
    public void RevealRpc(RpcParams p = default)
    {
        if (!CheckSender(p, out var pc) || Revealed.Value) return;
        var k = Kind.Value;
        if (k == MissionKind.Kacakci) return;
        Revealed.Value = true;
        string who = LootAssign.PlayerName(pc).Replace(" (sen)", "");
        if (k == MissionKind.Isirilmis)
            RoleManager.Instance?.Announce(Result.Value == MissionResult.Suruyor
                ? $"{who}: \"Beni ısırdılar!\" Panzehir parçaları işaretlendi — bulun!"
                : $"{who}: \"Beni ısırmışlardı...\" Panzehir parçaları işaretlendi.");
        else if (k == MissionKind.Koruyucu)
            RoleManager.Instance?.Announce($"{who}: \"{VipId.Value / 100 + 1}. vagonda bir VIP var, ona ben bakıyorum — ben giderken işime bakın!\"");
    }

    // =====================================================================
    // Sunum modu (sadece kurucu): görevi seç, adım adım ilerlet, bitir
    // =====================================================================

    /// <summary>Sunucu: bu oyuncuya bu görevi ver (öncekini siler).</summary>
    public bool DevAssign(MissionKind kind, ulong holderId)
    {
        if (!IsServer || kind == MissionKind.Yok) return false;
        var holder = PlayerController.FindByClient(holderId);
        if (holder == null) return false;
        if (kind == MissionKind.Koruyucu && !PickVip(out _)) return false;
        if (kind != MissionKind.Koruyucu && Spots().Count < Pieces) return false;
        ResetState();
        Begin(holder, kind);
        if (kind == MissionKind.Koruyucu) nextNeedAt = Time.time + 3f;   // ilk istek hemen gelsin
        return true;
    }

    /// <summary>Sunucu: görevin bir sonraki adımını kendiliğinden yap.</summary>
    public void DevStep()
    {
        if (!IsServer || Kind.Value == MissionKind.Yok) return;
        switch (Kind.Value)
        {
            case MissionKind.Isirilmis:
            {
                if (Progress.Value >= Pieces) return;
                int id = FirstSpot();
                if (id >= 0) SpotMask.Value &= ~(1 << id);
                Progress.Value++;
                HolderNotice($"Panzehir parçası ({Progress.Value}/{Pieces})");
                if (Progress.Value >= Pieces) Cure();
                break;
            }
            case MissionKind.Kacakci:
            {
                if (Result.Value != MissionResult.Suruyor) return;
                if (Carry.Value == MissionItem.Paket)
                {
                    Carry.Value = MissionItem.Yok;
                    Progress.Value++;
                    if (Progress.Value < Pieces) HolderNotice($"Paket saklandı ({Progress.Value}/{Pieces}).");
                    else SmuggleDone();
                }
                else
                {
                    int id = FirstSpot();
                    if (id >= 0) SpotMask.Value &= ~(1 << id);
                    Carry.Value = MissionItem.Paket;
                    HolderNotice("Paketi aldın — kimse görmeden gizli bölmeye sakla.");
                }
                break;
            }
            case MissionKind.Koruyucu:
            {
                if (Result.Value != MissionResult.Suruyor) return;
                if (VipNeed.Value == MissionItem.Yok)
                {
                    VipNeed.Value = (MissionItem)Random.Range(1, 4);
                    VipWait.Value = vipPatience;
                    HolderNotice($"VIP bir şey istiyor: {ItemName(VipNeed.Value)}! Büfe {BuffetWagonText()}.");
                }
                else
                {
                    Carry.Value = MissionItem.Yok;
                    DoServe();
                }
                break;
            }
        }
    }

    /// <summary>Sunucu: görevi baştan sona başarıyla bitir (ödüller dahil).</summary>
    public void DevComplete()
    {
        if (!IsServer || Kind.Value == MissionKind.Yok) return;
        if (Kind.Value == MissionKind.Koruyucu)
        {
            if (Result.Value != MissionResult.Suruyor) return;
            for (int i = 0; i < 3; i++) { if (VipNeed.Value == MissionItem.Yok) DevStep(); DevStep(); }
            Satisfaction.Value = 100f;
            Result.Value = MissionResult.Basarili;
            Rewarded.Value = true;
            BonusSaved.Value = 5;
            VipNeed.Value = MissionItem.Yok;
            Carry.Value = MissionItem.Yok;
            RoleManager.Instance?.Announce("VIP yolcu çok memnun: maiyetiyle birlikte kurtarılacaklar listesine eklendi (+5)!");
            return;
        }
        for (int i = 0; i < 8 && Result.Value == MissionResult.Suruyor; i++) DevStep();
    }

    /// <summary>Sunucu: tren ışınlanınca enfeksiyon mesafesi zıplamasın.</summary>
    public void DevShift(float delta) => startDistance += delta;

    int FirstSpot()
    {
        int mask = SpotMask.Value;
        for (int i = 0; i < 31; i++) if ((mask & (1 << i)) != 0) return i;
        return -1;
    }

    void HolderNotice(string msg)
    {
        if (Holder.Value == RoleManager.Empty) return;
        HolderNoticeRpc(msg, RpcTarget.Single(Holder.Value, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams)]
    void HolderNoticeRpc(string msg, RpcParams p)
    {
        PlayerController.Local?.ShowNotice(msg, 5f);
    }

    // =====================================================================
    // Ortak yardımcılar
    // =====================================================================

    public static string ItemName(MissionItem i)
    {
        switch (i)
        {
            case MissionItem.Yemek: return "yemek";
            case MissionItem.Cay: return "çay";
            case MissionItem.Battaniye: return "battaniye";
            case MissionItem.Paket: return "paket";
            default: return "-";
        }
    }

    static string BuffetWagonText()
    {
        var b = VipBuffet.Instance;
        var w = b != null ? b.GetComponentInParent<Wagon>() : null;
        return w != null ? $"{w.index + 1}. vagonda" : "vagonda";
    }

    /// <summary>VIP yolcunun sahnedeki nesnesi (vagon*100 + yolcu sırası).</summary>
    public static GameObject VipObject(int id)
    {
        if (id < 0) return null;
        var tb = TrainBody.Instance;
        if (tb == null || tb.wagons == null) return null;
        int wi = id / 100, pi = id % 100;
        foreach (var w in tb.wagons)
        {
            if (w == null || w.index != wi) continue;
            var ps = w.Passengers;
            return pi < ps.Count ? ps[pi] : null;
        }
        return null;
    }

    static readonly RaycastHit[] losBuf = new RaycastHit[16];

    /// <summary>Başka bir insan oyuncu bu noktayı görüyor mu (yakın, o tarafa bakıyor, arada duvar yok)?</summary>
    public static bool Witnessed(Vector3 pos, ulong holder, out string who)
    {
        who = null;
        Vector3 target = pos + Vector3.up * 0.6f;
        foreach (var pc in PlayerController.All)
        {
            if (pc == null || !pc.IsSpawned || pc.OwnerClientId == holder || pc.IsDead.Value) continue;
            Vector3 eye = pc.transform.position + Vector3.up * 1.6f;
            Vector3 to = target - eye;
            float dist = to.magnitude;
            var inst = Instance;
            if (dist > (inst != null ? inst.witnessRange : 9f) || dist < 0.01f) continue;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            Vector3 fwd = pc.transform.forward; fwd.y = 0f;
            if (flat.sqrMagnitude > 0.04f && Vector3.Angle(fwd, flat) > 70f) continue;
            // arada duvar var mı (karakterler sayılmaz)
            bool blocked = false;
            int n = Physics.RaycastNonAlloc(eye, to / dist, losBuf, dist - 0.3f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = losBuf[i].collider;
                if (c is CharacterController || c.GetComponentInParent<CreatureController>() != null) continue;
                blocked = true;
                break;
            }
            if (blocked) continue;
            who = LootAssign.PlayerName(pc).Replace(" (sen)", "");
            return true;
        }
        return false;
    }

    // =====================================================================
    // Yerel: görünüm, tuşlar, bildirimler
    // =====================================================================

    float revealHold;
    public static float RevealHold01 => Instance != null ? Mathf.Clamp01(Instance.revealHold / 1.2f) : 0f;

    MissionKind lastKind;
    MissionResult lastResult;
    MissionItem lastCarry;
    GameObject carryView;
    GameObject vipMark;
    GameObject vipObj;
    VipTarget vipTarget;

    void UpdateLocal()
    {
        bool playing = RoleManager.IsPlaying;
        var kind = playing ? Kind.Value : MissionKind.Yok;
        bool mine = playing && Holder.Value == LocalId && kind != MissionKind.Yok;
        bool revealed = Revealed.Value;
        var lp = PlayerController.Local;

        // --- görev geldi / bitti bildirimleri (sadece sahibine) ---
        var myKind = mine ? kind : MissionKind.Yok;
        if (myKind != lastKind)
        {
            lastKind = myKind;
            lastResult = MissionResult.Suruyor;
            if (myKind != MissionKind.Yok && lp != null)
                lp.ShowNotice("GİZLİ GÖREVİN VAR: " + Title(myKind) + " — sol üstteki karta bak", 7f);
        }
        if (mine && Result.Value != lastResult)
        {
            lastResult = Result.Value;
            if (lastResult != MissionResult.Suruyor) GameAudio.Play(lastResult == MissionResult.Basarili ? "announce" : "creature_growl", lp != null ? lp.transform.position : Vector3.zero, 0.5f);
        }

        // --- saklanma yerleri ---
        bool teamSees = kind == MissionKind.Isirilmis && revealed;
        int mask = SpotMask.Value;
        foreach (var s in MissionSpot.All)
        {
            if (s == null) continue;
            bool show = (mine || teamSees) && s.id >= 0 && s.id < 31 && (mask & (1 << s.id)) != 0
                        && (kind == MissionKind.Isirilmis || kind == MissionKind.Kacakci);
            s.SetShown(show, kind, kind == MissionKind.Isirilmis ? vialModel : packageModel);
        }
        if (MissionStash.Instance != null) MissionStash.Instance.SetUsable(mine && kind == MissionKind.Kacakci && Result.Value == MissionResult.Suruyor);

        // --- VIP ---
        bool vipOn = kind == MissionKind.Koruyucu && (mine || revealed) && Result.Value != MissionResult.Basarisiz;
        var vo = kind == MissionKind.Koruyucu ? VipObject(VipId.Value) : null;
        if (vo != vipObj)
        {
            if (vipTarget != null) vipTarget.SetUsable(false);
            if (vipMark != null) Destroy(vipMark);
            vipObj = vo;
            vipTarget = null;
            if (vo != null)
            {
                vipTarget = vo.GetComponent<VipTarget>();
                if (vipTarget == null) vipTarget = vo.AddComponent<VipTarget>();
            }
        }
        if (vipTarget != null) vipTarget.SetUsable(vipOn && vo.activeInHierarchy);
        UpdateVipMark(vipOn && vo != null && vo.activeInHierarchy);

        // --- elde taşınan (birinci şahıs) ---
        var carry = mine ? Carry.Value : MissionItem.Yok;
        if (carry != lastCarry || (carry != MissionItem.Yok && carryView == null))
        {
            lastCarry = carry;
            if (carryView != null) Destroy(carryView);
            carryView = null;
            var model = ItemModel(carry);
            if (carry != MissionItem.Yok && lp != null && lp.playerCamera != null)
            {
                carryView = model != null ? Instantiate(model, lp.playerCamera.transform, false) : GameObject.CreatePrimitive(PrimitiveType.Cube);
                carryView.name = "MissionCarry";
                if (model == null)
                {
                    carryView.transform.SetParent(lp.playerCamera.transform, false);
                    carryView.transform.localScale = new Vector3(0.22f, 0.14f, 0.18f);
                }
                foreach (var c in carryView.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var r in carryView.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                carryView.transform.localPosition = new Vector3(0.05f, -0.3f, 0.5f);
                carryView.transform.localRotation = Quaternion.Euler(10f, -15f, 0f);
                if (lp.playerCamera.nearClipPlane > 0.03f) lp.playerCamera.nearClipPlane = 0.03f;
            }
        }
        if (carryView != null)
        {
            float bob = Mathf.Sin(Time.time * 6f) * 0.004f;
            carryView.transform.localPosition = new Vector3(0.05f, -0.3f + bob, 0.5f);
        }

        // --- [T] basılı tut: takıma söyle ---
        var kb = Keyboard.current;
        bool canReveal = mine && !revealed && kind != MissionKind.Kacakci && !GameUI.InputBlocked && lp != null && !lp.IsDead.Value;
        if (canReveal && kb != null && kb.tKey.isPressed)
        {
            revealHold += Time.deltaTime;
            if (revealHold >= 1.2f)
            {
                revealHold = -999f;   // tek sefer
                RevealRpc();
            }
        }
        else if (revealHold > 0f || !mine) revealHold = 0f;
        if (mine && kind == MissionKind.Kacakci && kb != null && kb.tKey.wasPressedThisFrame && lp != null)
            lp.ShowNotice("Kaçakçı kimseye söyleyemez — bu iş aramızda.", 2.5f);
    }

    GameObject ItemModel(MissionItem i)
    {
        switch (i)
        {
            case MissionItem.Yemek: return foodModel;
            case MissionItem.Cay: return teaModel;
            case MissionItem.Battaniye: return blanketModel;
            case MissionItem.Paket: return packageModel;
            default: return null;
        }
    }

    void UpdateVipMark(bool on)
    {
        if (!on)
        {
            if (vipMark != null) vipMark.SetActive(false);
            return;
        }
        if (vipMark == null)
        {
            if (vipMarkModel != null) vipMark = Instantiate(vipMarkModel);
            else
            {
                vipMark = GameObject.CreatePrimitive(PrimitiveType.Cube);
                vipMark.transform.localScale = Vector3.one * 0.12f;
                vipMark.GetComponent<Renderer>().material.SetColor("_BaseColor", new Color(1f, 0.78f, 0.25f));
            }
            vipMark.name = "VipMark";
            foreach (var c in vipMark.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in vipMark.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(vipMark.transform, false);
            l.type = LightType.Point;
            l.range = 1.6f;
            l.intensity = 0.8f;
            l.color = new Color(1f, 0.8f, 0.35f);
            l.shadows = LightShadows.None;
        }
        if (!vipMark.activeSelf) vipMark.SetActive(true);
        if (vipObj == null) return;
        var head = vipTarget != null ? vipTarget.Head : null;
        Vector3 basePos = head != null ? head.position : vipObj.transform.position + Vector3.up * 0.9f;
        bool wants = VipNeed.Value != MissionItem.Yok;
        float t = Time.time;
        vipMark.transform.position = basePos + Vector3.up * (0.42f + Mathf.Sin(t * 2.2f) * 0.03f);
        vipMark.transform.rotation = Quaternion.Euler(0f, t * 90f, 0f);
        float pulse = wants ? 1f + Mathf.Abs(Mathf.Sin(t * 5f)) * 0.35f : 1f;
        vipMark.transform.localScale = Vector3.one * pulse;
    }

    void ClearLocalVisuals()
    {
        if (carryView != null) Destroy(carryView);
        if (vipMark != null) Destroy(vipMark);
        foreach (var s in MissionSpot.All) if (s != null) s.SetShown(false, MissionKind.Yok, null);
        if (MissionStash.Instance != null) MissionStash.Instance.SetUsable(false);
        if (vipTarget != null) vipTarget.SetUsable(false);
    }

    public override void OnDestroy()
    {
        ClearLocalVisuals();
        base.OnDestroy();
    }

    // =====================================================================
    // Arayüz metinleri
    // =====================================================================

    public static string Title(MissionKind k)
    {
        switch (k)
        {
            case MissionKind.Isirilmis: return "ISIRILDIN";
            case MissionKind.Koruyucu: return "VIP YOLCU";
            case MissionKind.Kacakci: return "KAÇAK PAKET";
            default: return "";
        }
    }

    /// <summary>Yerel görev kartı (görev yoksa false).</summary>
    public static bool LocalCard(out string title, out string body, out string status, out Color tint)
    {
        title = body = status = "";
        tint = new Color(1f, 0.66f, 0.24f);
        var k = LocalKind;
        if (k == MissionKind.Yok) return false;
        var m = Instance;
        title = Title(k);
        bool rev = m.Revealed.Value;
        var res = m.Result.Value;
        switch (k)
        {
            case MissionKind.Isirilmis:
                tint = new Color(0.55f, 0.85f, 0.3f);
                body = res == MissionResult.Basarili
                    ? (m.Rewarded.Value ? "İyileştin. Bağışıklık kazandın: dayanıklılığın kalıcı olarak arttı." : "İyileştin. Takım yardım etti — ödül yok.")
                    : rev ? "Takım biliyor: parçalar herkese işaretli, herkes toplayabilir. Ödül yok."
                          : "Panzehirin 3 parçası vagonlarda saklı. Tek başına bulursan sana ve takıma ödül.  [T] basılı tut: takıma söyle (ödül gider)";
                status = res == MissionResult.Basarili ? "PANZEHİR TAMAM"
                       : $"PANZEHİR {m.Progress.Value}/{Pieces}  ·  " + (res == MissionResult.Basarisiz ? "DÖNÜŞTÜN" : $"ENFEKSİYON %{m.Infection.Value * 100f:0}");
                break;
            case MissionKind.Koruyucu:
                tint = new Color(1f, 0.78f, 0.3f);
                int wagon = m.VipId.Value / 100 + 1;
                body = res == MissionResult.Basarisiz ? "VIP'yi kaybettin."
                     : $"{wagon}. vagondaki işaretli yolcu önemli biri. İsteklerini sadece senden alır — büfe {BuffetWagonText()}."
                       + (rev ? "" : "  [T] basılı tut: takıma söyle (sen giderken işini tutsunlar)");
                if (res == MissionResult.Basarisiz) status = "GÖREV BAŞARISIZ";
                else
                {
                    var need = m.VipNeed.Value;
                    string ns = need == MissionItem.Yok ? "İSTEK YOK"
                              : m.VipWait.Value >= 0f ? $"İSTEK: {UiUp(ItemName(need))} ({m.VipWait.Value:0} sn)"
                              : $"İSTEK: {UiUp(ItemName(need))} — BEKLİYOR!";
                    string c = m.Carry.Value != MissionItem.Yok ? $"  ·  ELİNDE {UiUp(ItemName(m.Carry.Value))}" : "";
                    status = $"{ns}  ·  MEMNUNİYET %{m.Satisfaction.Value:0}{c}";
                }
                break;
            case MissionKind.Kacakci:
                tint = new Color(0.85f, 0.6f, 0.4f);
                body = res == MissionResult.Basarili
                    ? "Bütün paketler zulada. Hafif Adım kazandın; takıma karaborsadan geliştirme geldi."
                    : "3 paket vagonlarda saklı. Kimse görmeden 3. vagondaki gizli bölmeye sakla. Paket elindeyken silah kullanamaz, koşamazsın.";
                status = res == MissionResult.Basarili ? "PAKETLER ZULADA"
                       : $"ZULADA {m.Progress.Value}/{Pieces}" + (m.Carry.Value == MissionItem.Paket ? "  ·  ELİNDE PAKET" : "");
                break;
        }
        return true;
    }

    static string UiUp(string s) => s.ToUpper(new System.Globalization.CultureInfo("tr-TR"));

    /// <summary>Oyun sonu ekranında herkese açıklanan satır.</summary>
    public static string EndSummary(out bool good)
    {
        good = false;
        var m = Instance;
        if (m == null || !m.IsSpawned || m.Kind.Value == MissionKind.Yok) return "";
        string who = "Bir oyuncu";
        var rm = RoleManager.Instance;
        if (rm != null)
        {
            var r = rm.RoleOf(m.Holder.Value);
            if (r != PlayerRole.None) who = RoleInfo.Name(r);
            if (m.Holder.Value == LocalId) who += " (sen)";
        }
        var res = m.Result.Value;
        good = res == MissionResult.Basarili;
        switch (m.Kind.Value)
        {
            case MissionKind.Isirilmis:
                return $"GİZLİ GÖREV  ·  {who} ısırılmıştı — " +
                       (res == MissionResult.Basarili ? (m.Rewarded.Value ? "panzehiri tek başına buldu" : "takımın yardımıyla iyileşti")
                        : m.Progress.Value >= Pieces ? "geç de olsa iyileşti" : "panzehiri bulamadı");
            case MissionKind.Koruyucu:
                return $"GİZLİ GÖREV  ·  {who} bir VIP'ye bakıyordu — " +
                       (res == MissionResult.Basarili ? $"VIP sağ salim vardı (+{m.BonusSaved.Value} yolcu), {m.Served.Value} kez servis" : "VIP'yi kaybetti");
            case MissionKind.Kacakci:
                return $"GİZLİ GÖREV  ·  {who} kaçakçıydı — " +
                       (res == MissionResult.Basarili ? "bütün paketleri kimseye göstermeden sakladı" : $"{m.Progress.Value}/{Pieces} paketi saklayabildi");
        }
        return "";
    }
}
