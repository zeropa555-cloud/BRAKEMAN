// ============================================================================
// BRAKEMAN: Son Sefer · TrainController.cs
// Mekanik: Trenin ağdaki beyni: hız ve kat edilen mesafe; gaz kademesi (0 = fren, 1-3) Makinist'te,
//          gücü kazan basıncından gelir.
// Neden:   Oyunun temeli 'tren durmamalı': tüm roller bu tek değeri (hız) ayakta tutmak için
//          çalışıyor.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

public enum TrainState : byte
{
    Durdu,
    Hizlaniyor,
    Seyir,
    Yavasliyor,
    Frenliyor
}

/// <summary>
/// Trenin ağ üzerindeki "beyni". Hız ve kat edilen mesafe tutulur; tren gövdesi
/// (TrainBody) dünyada bu mesafeye kadar GERÇEKTEN ilerler, dünya sabittir.
/// Gaz kademesi (0 = fren, 1-3) Makinist'te; gücü kazan basıncı belirler.
/// </summary>
[DefaultExecutionOrder(-200)] // tren önce hareket eder, sonra üstündekiler taşınır
public class TrainController : NetworkBehaviour
{
    public const int MaxNotch = 3;

    public static TrainController Instance { get; private set; }

    [Header("Hız (m/s)")]
    public float maxSpeed = 18f;          // ~65 km/sa
    public float acceleration = 1.5f;
    public float brakeDeceleration = 3f;

    /// <summary>Güçlü Fren geliştirmesiyle birlikte gerçek fren ivmesi.</summary>
    public float EffectiveBrake => brakeDeceleration * (Supplies.Has(UpgradeType.GucluFren) ? 1.5f : 1f) * WeatherSystem.BrakeMul;   // yağmurda kaygan ray
    public float coastDeceleration = 0.6f;

    [Header("İstasyon")]
    [Tooltip("İstasyon merkezine bu kadar metre yakın durursan 'istasyondasın' sayılır.")]
    public float stationTolerance = 30f;

    public readonly NetworkVariable<float> Speed = new NetworkVariable<float>();
    public readonly NetworkVariable<float> Distance = new NetworkVariable<float>();
    public readonly NetworkVariable<int> Notch = new NetworkVariable<int>();
    public readonly NetworkVariable<TrainState> State = new NetworkVariable<TrainState>();

    /// <summary>Sunucuda son korna zamanı (botlar kalkışı önceden sezsin diye).</summary>
    public float LastHornTime { get; private set; } = -999f;

    float localDistance;

    public static float CurrentDistance => Instance != null ? Instance.localDistance : MenuDrive.Running ? MenuDrive.Distance : 0f;
    /// <summary>Tren güvenli bölgede duruyor mu (sis durur, yaratık gelmez).</summary>
    public static bool AtSafeZone => Instance != null && Instance.IsSpawned && Instance.IsAtStation(out var s) && s.safeZone;

    public static float CurrentSpeed => Instance != null && Instance.IsSpawned ? Instance.Speed.Value : MenuDrive.Running ? MenuDrive.Speed : 0f;

    public static string NotchName(int n)
    {
        switch (n)
        {
            case 0: return "Fren";
            case 1: return "Yavaş";
            case 2: return "Orta";
            default: return "Tam yol";
        }
    }

    public override void OnNetworkSpawn()
    {
        Instance = this;
        localDistance = Distance.Value;
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
        if (TrainBody.Instance != null) TrainBody.Instance.MoveTo(0f); // menüye / yeni maça başlangıçta dön
    }

    void Update()
    {
        if (!IsSpawned) return;
        Simulate(Time.deltaTime);
        if (TrainBody.Instance != null) TrainBody.Instance.MoveTo(localDistance);
    }

    void Simulate(float dt)
    {

        if (IsServer)
        {
            if (!RoleManager.IsPlaying)
            {
                // Oyun bittiyse tren yavaşça durur
                var rm = RoleManager.Instance;
                if (rm != null && rm.Phase.Value == GamePhase.Bitti && Speed.Value > 0f)
                {
                    Speed.Value = Mathf.MoveTowards(Speed.Value, 0f, EffectiveBrake * dt);
                    Distance.Value += Speed.Value * dt;
                }
                localDistance = Distance.Value;
                return;
            }

            var boiler = Boiler.Instance;
            float pf = boiler != null ? boiler.PowerFactor : 1f;
            int n = Notch.Value;
            float s = Speed.Value;
            float target = maxSpeed * (n / (float)MaxNotch) * pf * RandomEvents.TrainSpeedMul * WeatherSystem.SpeedMul;   // fırtınada rüzgâr, karda yavaş

            if (n == 0) s = Mathf.MoveTowards(s, 0f, EffectiveBrake * dt);
            else if (target > s) s = Mathf.MoveTowards(s, target, acceleration * Mathf.Max(0.25f, pf) * WeatherSystem.AccelMul * dt);
            else s = Mathf.MoveTowards(s, target, coastDeceleration * dt);

            Speed.Value = s;
            Distance.Value += s * dt;
            localDistance = Distance.Value;

            TrainState st;
            if (s < 0.05f) st = n > 0 && pf > 0.05f ? TrainState.Hizlaniyor : TrainState.Durdu;
            else if (n == 0) st = TrainState.Frenliyor;
            else if (s < target - 0.1f) st = TrainState.Hizlaniyor;
            else if (s > target + 0.1f) st = TrainState.Yavasliyor;
            else st = TrainState.Seyir;
            if (State.Value != st) State.Value = st;
        }
        else
        {
            localDistance += Speed.Value * dt;
            float err = Distance.Value - localDistance;
            if (Mathf.Abs(err) > 8f) localDistance = Distance.Value;
            else localDistance += err * Mathf.Min(1f, 3f * dt);
        }
    }

    // ---------------- Sunucu işlemleri (oyuncu + bot) ----------------

    public void SetNotch(int n)
    {
        if (!IsServer) return;
        n = Mathf.Clamp(n, 0, MaxNotch);
        if (Notch.Value != n) Notch.Value = n;
    }

    /// <summary>Enkaz: treni tam bu mesafede durdur.</summary>
    public void ForceStopAt(float distance)
    {
        if (!IsServer) return;
        Distance.Value = distance;
        localDistance = distance;
        Speed.Value = 0f;
        Notch.Value = 0;
    }

    /// <summary>Yanlış makas vb.: anında dur.</summary>
    public void EmergencyStop()
    {
        if (!IsServer) return;
        Speed.Value = 0f;
        Notch.Value = 0;
    }

    public void Horn()
    {
        if (!IsServer || Time.time - LastHornTime < 2f) return;
        LastHornTime = Time.time;
        RunStats.Add(PlayerRole.Makinist, RunStats.Stat.Horn);
        RoleManager.Instance?.Announce("KORNA! Tren kalkıyor — herkes trene!");
    }

    // ---------------- Makinist RPC'leri ----------------

    [Rpc(SendTo.Server)]
    public void ChangeNotchRpc(int delta, RpcParams rpcParams = default)
    {
        if (!RoleManager.CanAct(rpcParams.Receive.SenderClientId, PlayerRole.Makinist)) return;
        SetNotch(Notch.Value + delta);
    }

    [Rpc(SendTo.Server)]
    public void HornRpc(RpcParams rpcParams = default)
    {
        if (RoleManager.CanAct(rpcParams.Receive.SenderClientId, PlayerRole.Makinist)) Horn();
    }

    public bool IsAtStation(out Station station)
    {
        station = WorldScroller.Instance != null ? WorldScroller.Instance.NearestStation(localDistance) : null;
        return station != null
               && CurrentSpeed < 0.1f
               && Mathf.Abs(station.distance - localDistance) < stationTolerance;
    }
}
