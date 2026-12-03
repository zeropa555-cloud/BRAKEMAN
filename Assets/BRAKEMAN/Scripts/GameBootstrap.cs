// ============================================================================
// BRAKEMAN: Son Sefer · GameBootstrap.cs
// Mekanik: Sunucu açılınca trenin ağ beynini (TrainNet) oluşturur, menü kamerasını yönetir.
// Neden:   Ağ nesnelerinin doğru sırayla oluşması için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Sunucu açılınca TrainNet'i (trenin ağ beyni) oluşturur, menü kamerasını yönetir.
/// </summary>
public class GameBootstrap : MonoBehaviour
{
    public static GameBootstrap Instance { get; private set; }

    public GameObject trainNetPrefab;
    public Camera menuCamera;

    NetworkManager nm;

    void Awake()
    {
        Instance = this;
        Application.runInBackground = true;
        GameAudio.Ensure();
        if (GetComponent<MenuDrive>() == null) gameObject.AddComponent<MenuDrive>();   // canlı menü arka planı
        RadioChatter.Ensure(gameObject);                                              // telsiz anonsları
        LootMapCamera.Ensure(gameObject);                                             // yağma haritası (tepeden)
        DayCycle.Ensure(gameObject);
        LootSites.Ensure(gameObject);
        WeatherSystem.Ensure(gameObject);                                             // yağmur / kar / pus                                                 // rastgele yağma yerleşimleri                                                  // gece → şafak → gün doğumu
    }

    void Start()
    {
        nm = NetworkManager.Singleton;
        if (nm == null)
        {
            Debug.LogError("[BRAKEMAN] NetworkManager yok. Menüden BRAKEMAN > 1 - Sahneyi Kur çalıştır.");
            return;
        }
        nm.OnServerStarted += OnServerStarted;
        nm.OnClientStopped += OnClientStopped;
        PlayerController.LocalSpawned += OnLocalSpawned;
        PlayerController.LocalDespawned += OnLocalDespawned;
        SetMenuCamera(true);
    }

    void OnDestroy()
    {
        if (nm != null)
        {
            nm.OnServerStarted -= OnServerStarted;
            nm.OnClientStopped -= OnClientStopped;
        }
        PlayerController.LocalSpawned -= OnLocalSpawned;
        PlayerController.LocalDespawned -= OnLocalDespawned;
        if (Instance == this) Instance = null;
    }

    void OnServerStarted() => SpawnTrainNet();

    void SpawnTrainNet()
    {
        if (trainNetPrefab == null)
        {
            Debug.LogError("[BRAKEMAN] trainNetPrefab atanmamış.");
            return;
        }
        var go = Instantiate(trainNetPrefab);
        go.GetComponent<NetworkObject>().Spawn(true);
    }

    /// <summary>Sunucu: maçı sıfırla (yaratıklar, botlar, tren durumu) ve lobiye dön.</summary>
    public void RestartMatch()
    {
        if (nm == null || !nm.IsServer) return;

        foreach (var c in CreatureController.All.ToArray())
            if (c != null && c.IsSpawned) c.NetworkObject.Despawn(true);

        foreach (var b in FindObjectsByType<BotController>())
            if (b.IsSpawned) b.NetworkObject.Despawn(true);

        foreach (var p in PlayerController.All)
            if (p != null && p.IsSpawned) p.CarryingCoal.Value = false;

        var tc = TrainController.Instance;
        if (tc != null && tc.IsSpawned) tc.NetworkObject.Despawn(true);

        SpawnTrainNet();
    }

    void OnClientStopped(bool wasHost) => SetMenuCamera(true);
    void OnLocalSpawned(PlayerController p) => SetMenuCamera(false);
    void OnLocalDespawned(PlayerController p) => SetMenuCamera(true);

    void SetMenuCamera(bool on)
    {
        if (menuCamera != null) menuCamera.gameObject.SetActive(on);
    }
}
