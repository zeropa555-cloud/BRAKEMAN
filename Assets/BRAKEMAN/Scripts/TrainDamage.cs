// ============================================================================
// BRAKEMAN: Son Sefer · TrainDamage.cs
// Mekanik: Vagonların canı, hurda stoğu ve kopma: yıkılan vagonun yolcuları kaybolur, en arkadaki
//          vagon kopar; hepsi yıkılırsa oyun biter.
// Neden:   Takıma kaybedilecek somut bir şey (vagonlar ve yolcular) vermek için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Vagonların canı, hurda stoğu ve kopma. Yıkılan vagonun yolcuları kaybolur;
/// en arkadaki vagon yıkılınca kopar (arkasındaki yıkıklar da onunla gider).
/// Hepsi yıkılırsa oyun biter.
/// </summary>
public class TrainDamage : NetworkBehaviour
{
    public static TrainDamage Instance { get; private set; }

    public const int WagonCount = 5;
    public const float MaxHp = 100f;
    public const int PassengersPerWagon = 6;

    public int startScrap = 8;
    public float repairPerScrap = 25f;

    public NetworkList<float> Hp = new NetworkList<float>();
    public readonly NetworkVariable<int> AttachedCount = new NetworkVariable<int>(WagonCount);
    public readonly NetworkVariable<int> Scrap = new NetworkVariable<int>(8);
    public readonly NetworkVariable<float> RepairBank = new NetworkVariable<float>(0f);

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer)
        {
            Hp.Clear();
            for (int i = 0; i < WagonCount; i++) Hp.Add(MaxHp);
            Scrap.Value = startScrap;
            AttachedCount.Value = WagonCount;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
    }

    // ---------------- Sorgular ----------------

    public float HpOf(int i) => i >= 0 && i < Hp.Count ? Hp[i] : 0f;
    public bool IsRuined(int i) => HpOf(i) <= 0f;
    public bool IsAttached(int i) => i >= 0 && i < AttachedCount.Value;
    public bool IsAlive(int i) => IsAttached(i) && !IsRuined(i);
    public bool CanRepair => Scrap.Value > 0 || RepairBank.Value > 0.01f;

    public int AliveCount()
    {
        int n = 0;
        for (int i = 0; i < Hp.Count; i++) if (IsAlive(i)) n++;
        return n;
    }

    public int SavedPassengers => AliveCount() * PassengersPerWagon;

    /// <summary>Canı eşikten düşük, en hasarlı sağlam vagon (yoksa -1).</summary>
    public int MostDamaged(float below)
    {
        int best = -1;
        float bestHp = below;
        for (int i = 0; i < Hp.Count; i++)
        {
            if (!IsAlive(i)) continue;
            if (Hp[i] < bestHp) { bestHp = Hp[i]; best = i; }
        }
        return best;
    }

    // ---------------- Sunucu işlemleri ----------------

    public void Damage(int i, float amount, bool ignoreArmor = false)
    {
        if (!IsServer || !IsAlive(i)) return;
        if (!ignoreArmor && Supplies.Has(UpgradeType.Zirh)) amount *= 0.7f;
        amount *= RoleManager.DiffMul(0.7f, 1.25f);   // zorluk
        float h = Hp[i] - amount;
        if (h <= 0f)
        {
            Hp[i] = 0f;
            OnRuined(i);
        }
        else Hp[i] = h;
    }

    /// <summary>Hurdasız onarım (Tamirci vagonu bonusu).</summary>
    public void Heal(int i, float amount)
    {
        if (!IsServer || !IsAlive(i) || Hp[i] >= MaxHp) return;
        Hp[i] = Mathf.Min(MaxHp, Hp[i] + amount);
    }

    public void DamageAll(float amount)
    {
        for (int i = 0; i < Hp.Count; i++) Damage(i, amount);
    }

    void OnRuined(int i)
    {
        string name = $"{i + 1}. vagon";
        var tb = TrainBody.Instance;
        if (tb != null && tb.wagons != null && i < tb.wagons.Length && tb.wagons[i] != null)
            name += $" ({Wagon.TypeName(tb.wagons[i].type)})";
        RoleManager.Instance?.Announce($"{name} yıkıldı! İçindeki yolcular kayıp.");

        while (AttachedCount.Value > 0 && IsRuined(AttachedCount.Value - 1))
            AttachedCount.Value--;

        if (AliveCount() == 0) RoleManager.Instance?.EndGame(false);
    }

    public bool Repair(int i, float amount)
    {
        if (!IsServer || !IsAlive(i) || Hp[i] >= MaxHp) return false;
        if (RepairBank.Value <= 0.01f)
        {
            if (Scrap.Value <= 0) return false;
            Scrap.Value--;
            RepairBank.Value += repairPerScrap;
        }
        float a = Mathf.Min(amount, RepairBank.Value, MaxHp - Hp[i]);
        Hp[i] += a;
        RunStats.Add(PlayerRole.Makasci, RunStats.Stat.Repair, a);
        RepairBank.Value -= a;
        return true;
    }

    [Rpc(SendTo.Server)]
    public void RepairRpc(int wagon, RpcParams rpcParams = default)
    {
        if (!RoleManager.CanAct(rpcParams.Receive.SenderClientId, PlayerRole.Makasci)) return;
        Repair(wagon, 2.5f);
    }
}
