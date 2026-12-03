// ============================================================================
// BRAKEMAN: Son Sefer · Boiler.cs
// Mekanik: Kazan: ocaktaki ateş basınç üretir, gaz basıncı harcar; düşükse tren güç kaybeder, çok
//          yüksekse aşırı ısınır.
// Neden:   Ateşçi ile Makinist arasında sürekli bir denge ve iletişim ihtiyacı yaratmak için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Kazan: ocaktaki ateş (yakıt) basıncı üretir, gaz kademesi basıncı harcar.
/// Basınç düşükse tren güç kaybeder; çok yükselirse kazan aşırı ısınır.
/// </summary>
public class Boiler : NetworkBehaviour
{
    public static Boiler Instance { get; private set; }

    public const float ShovelAmount = 20f;
    public const float MaxFuel = 100f;

    [Header("Ayarlar")]
    public int startCoal = 60;
    public float overheatPressure = 115f;
    public float overheatSeconds = 2f;
    public float overheatLockout = 8f;
    public float ventAmount = 25f;

    public readonly NetworkVariable<float> Pressure = new NetworkVariable<float>(60f);
    public readonly NetworkVariable<float> Fuel = new NetworkVariable<float>(40f);
    public readonly NetworkVariable<int> CoalStock = new NetworkVariable<int>(60);
    public readonly NetworkVariable<float> Lockout = new NetworkVariable<float>(0f);

    // Basıncı ~80'de tutan ateş seviyeleri (kademe 0..3)
    static readonly float[] fuelForNotch = { 24f, 41f, 58f, 74f };

    float overTimer;
    float nextVent;
    bool warnedHigh;

    public static float FuelForNotch(int notch) => fuelForNotch[Mathf.Clamp(notch, 0, 3)];

    /// <summary>0..1 — tren ne kadar güç alabiliyor (basınç 70+ = tam güç).</summary>
    public float PowerFactor => Mathf.Clamp01((Pressure.Value - 20f) / 50f);
    public bool CanShovel => Lockout.Value <= 0f;

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer) CoalStock.Value = startCoal;
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (!IsServer || !IsSpawned || !RoleManager.IsPlaying) return;
        float dt = Time.deltaTime;
        var tc = TrainController.Instance;
        int notch = tc != null ? tc.Notch.Value : 0;

        float fuel = Fuel.Value;
        fuel = Mathf.Max(0f, fuel - (0.4f + 0.9f * notch) * Supplies.CoalBurnMultiplier * WeatherSystem.CoalMul * dt);   // karda çok yakar
        Fuel.Value = fuel;

        float p = Pressure.Value;
        float heat = 0.12f * fuel;
        float usage = 2f * notch;
        float leak = 0.5f + 0.03f * p;
        p = Mathf.Clamp(p + (heat - usage - leak - RandomEvents.PressureDrain) * dt, 0f, 130f);   // patlak boru basıncı kaçırır
        Pressure.Value = p;

        if (Lockout.Value > 0f) Lockout.Value = Mathf.Max(0f, Lockout.Value - dt);

        if (p >= overheatPressure)
        {
            overTimer += dt;
            if (overTimer >= overheatSeconds) Overheat();
        }
        else overTimer = 0f;

        if (p > 100f && !warnedHigh)
        {
            warnedHigh = true;
            RoleManager.Instance?.Announce("Basınç tehlikeli! Makinist buhar tahliye etsin, Ateşçi kömürü kessin.");
        }
        else if (p < 90f) warnedHigh = false;
    }

    void Overheat()
    {
        overTimer = 0f;
        Pressure.Value = 45f;
        Fuel.Value = 0f;
        Lockout.Value = overheatLockout;
        RoleManager.Instance?.Announce($"KAZAN AŞIRI ISINDI! Ateş söndü, {overheatLockout:0} sn kömür atılamaz.");
    }

    // ---------------- Sunucu işlemleri (oyuncu + bot) ----------------

    public bool TakeCoal()
    {
        if (!IsServer || CoalStock.Value <= 0) return false;
        CoalStock.Value--;
        return true;
    }

    public bool Shovel()
    {
        if (!IsServer || !CanShovel) return false;
        Fuel.Value = Mathf.Min(MaxFuel, Fuel.Value + ShovelAmount);
        RunStats.Add(PlayerRole.Atesci, RunStats.Stat.Coal);
        return true;
    }

    public void Vent()
    {
        if (!IsServer || Time.time < nextVent) return;
        nextVent = Time.time + 1f;
        Pressure.Value = Mathf.Max(0f, Pressure.Value - ventAmount);
    }

    // ---------------- Oyuncu RPC'leri ----------------

    [Rpc(SendTo.Server)]
    public void TakeCoalRpc(RpcParams rpcParams = default)
    {
        ulong id = rpcParams.Receive.SenderClientId;
        if (!RoleManager.CanAct(id, PlayerRole.Atesci)) return;
        var pc = PlayerController.FindByClient(id);
        if (pc == null || pc.CarryingCoal.Value) return;
        if (TakeCoal()) pc.CarryingCoal.Value = true;
    }

    [Rpc(SendTo.Server)]
    public void ShovelRpc(RpcParams rpcParams = default)
    {
        ulong id = rpcParams.Receive.SenderClientId;
        if (!RoleManager.CanAct(id, PlayerRole.Atesci)) return;
        var pc = PlayerController.FindByClient(id);
        if (pc == null || !pc.CarryingCoal.Value) return;
        if (Shovel()) pc.CarryingCoal.Value = false;
    }

    [Rpc(SendTo.Server)]
    public void VentRpc(RpcParams rpcParams = default)
    {
        if (RoleManager.CanAct(rpcParams.Receive.SenderClientId, PlayerRole.Makinist)) Vent();
    }
}
