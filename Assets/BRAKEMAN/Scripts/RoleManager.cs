using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Lobi, rol sahipliği ve botlar. TrainNet prefabının üstünde durur (sunucu yönetir).
/// Boş kalan rollere bot gelir; oyun sırasında biri çıkarsa yerine bot geçer,
/// biri girerse bir botun rolünü devralır.
/// </summary>
public class RoleManager : NetworkBehaviour
{
    public const ulong Empty = ulong.MaxValue;
    public const ulong BotOwner = ulong.MaxValue - 1;

    public static RoleManager Instance { get; private set; }

    public GameObject botPrefab;

    public readonly NetworkVariable<GamePhase> Phase = new NetworkVariable<GamePhase>(GamePhase.Lobby);
    public readonly NetworkVariable<bool> Won = new NetworkVariable<bool>();
    public readonly NetworkVariable<int> FinalSaved = new NetworkVariable<int>();

    readonly NetworkVariable<ulong> makinist = new NetworkVariable<ulong>(Empty);
    readonly NetworkVariable<ulong> atesci = new NetworkVariable<ulong>(Empty);
    readonly NetworkVariable<ulong> makasci = new NetworkVariable<ulong>(Empty);
    readonly NetworkVariable<ulong> nisanci = new NetworkVariable<ulong>(Empty);
    readonly NetworkVariable<ulong> asci = new NetworkVariable<ulong>(Empty);

    readonly Dictionary<PlayerRole, BotController> bots = new Dictionary<PlayerRole, BotController>();

    // ---------------- Sorgular ----------------

    NetworkVariable<ulong> Slot(PlayerRole r)
    {
        switch (r)
        {
            case PlayerRole.Makinist: return makinist;
            case PlayerRole.Atesci: return atesci;
            case PlayerRole.Makasci: return makasci;
            case PlayerRole.Nisanci: return nisanci;
            case PlayerRole.Asci: return asci;
            default: return null;
        }
    }

    public ulong OwnerOf(PlayerRole r)
    {
        var s = Slot(r);
        return s != null ? s.Value : Empty;
    }

    public PlayerRole RoleOf(ulong clientId)
    {
        foreach (var r in RoleInfo.All)
            if (OwnerOf(r) == clientId) return r;
        return PlayerRole.None;
    }

    public static bool IsPlaying => Instance != null && Instance.IsSpawned && Instance.Phase.Value == GamePhase.Playing;

    public static PlayerRole LocalRole
    {
        get
        {
            var nm = NetworkManager.Singleton;
            if (Instance == null || nm == null) return PlayerRole.None;
            return Instance.RoleOf(nm.LocalClientId);
        }
    }

    /// <summary>Sunucuda: bu istemci bu rolün işini yapabilir mi?</summary>
    public static bool CanAct(ulong clientId, PlayerRole role)
    {
        return IsPlaying && Instance.OwnerOf(role) == clientId;
    }

    /// <summary>İstemcide: yerel oyuncu bunu yapamıyorsa nedeni, yapabiliyorsa null.</summary>
    public static string BlockReason(PlayerRole role)
    {
        if (Instance == null) return "(bekleniyor)";
        if (!IsPlaying) return "(oyun başlamadı)";
        if (LocalRole != role) return $"({RoleInfo.Name(role)} görevi)";
        return null;
    }

    public static string OwnerLabel(ulong owner)
    {
        if (owner == Empty) return "Boş — bot gelecek";
        if (owner == BotOwner) return "BOT";
        var nm = NetworkManager.Singleton;
        string s = $"Oyuncu {owner + 1}";
        if (nm != null && owner == nm.LocalClientId) s += " (Sen)";
        return s;
    }

    // ---------------- Yaşam döngüsü ----------------

    /// <summary>Her yeni maçta (TrainNet doğunca) artar.</summary>
    public static int MatchNumber { get; private set; }

    public override void OnNetworkSpawn()
    {
        Instance = this;
        MatchNumber++;
        if (IsServer)
        {
            NetworkManager.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && NetworkManager != null)
        {
            NetworkManager.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }
        if (Instance == this) Instance = null;
    }

    // ---------------- Lobi ----------------

    [Rpc(SendTo.Server)]
    public void RequestRoleRpc(PlayerRole role, RpcParams rpcParams = default)
    {
        if (Phase.Value != GamePhase.Lobby) return;
        var slot = Slot(role);
        if (slot == null) return;

        ulong id = rpcParams.Receive.SenderClientId;
        var current = RoleOf(id);
        if (current == role)
        {
            slot.Value = Empty; // aynı role tıkladı: bırak
            return;
        }
        if (slot.Value != Empty) return; // dolu
        if (current != PlayerRole.None) Slot(current).Value = Empty;
        slot.Value = id;
    }

    [Rpc(SendTo.Server)]
    public void StartGameRpc(RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId) return; // sadece host
        if (Phase.Value != GamePhase.Lobby) return;

        foreach (var r in RoleInfo.All)
            if (OwnerOf(r) == Empty) SpawnBot(r);

        Phase.Value = GamePhase.Playing;
        Announce("Yolculuk başladı! Makinist treni kaldırsın.");
        SecretMission.Instance?.Assign();   // birine gizli görev
    }

    // ---------------- Oyun sonu ----------------

    void Update()
    {
        if (!IsServer || !IsSpawned || Phase.Value != GamePhase.Playing) return;
        var tc = TrainController.Instance;
        var ws = WorldScroller.Instance;
        if (tc == null || ws == null || ws.stations == null) return;
        if (!tc.IsAtStation(out var st)) return;
        foreach (var s in ws.stations)
            if (s != null && s.distance > st.distance) return; // son durak değil
        EndGame(true);
    }

    public void EndGame(bool won)
    {
        if (!IsServer || Phase.Value != GamePhase.Playing) return;
        var td = TrainDamage.Instance;
        var sm = SecretMission.Instance;
        if (sm != null) sm.OnGameEnd();
        FinalSaved.Value = (td != null ? td.SavedPassengers : 0) + (sm != null ? sm.BonusSaved.Value : 0);
        Won.Value = won;
        Phase.Value = GamePhase.Bitti;
        Announce(won ? "SON DURAĞA ULAŞTINIZ!" : "BÜTÜN VAGONLAR KAYBEDİLDİ!");
    }

    [Rpc(SendTo.Server)]
    public void RestartRpc(RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId) return;
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.RestartMatch();
    }

    // ---------------- Oyun sırasında giriş / çıkış ----------------

    void OnClientConnected(ulong id)
    {
        if (!IsSpawned || Phase.Value != GamePhase.Playing) return;
        foreach (var r in RoleInfo.All)
        {
            if (OwnerOf(r) != BotOwner) continue;
            DespawnBot(r);
            Slot(r).Value = id;
            Announce($"Oyuncu {id + 1} katıldı ve {RoleInfo.Name(r)} rolünü bottan devraldı.");
            return;
        }
    }

    void OnClientDisconnected(ulong id)
    {
        if (!IsSpawned) return;
        var r = RoleOf(id);
        if (r == PlayerRole.None) return;
        Slot(r).Value = Empty;
        if (Phase.Value == GamePhase.Playing)
        {
            SpawnBot(r);
            Announce($"Oyuncu {id + 1} ayrıldı, {RoleInfo.Name(r)} rolünü bot aldı.");
        }
    }

    // ---------------- Botlar ----------------

    void SpawnBot(PlayerRole r)
    {
        if (botPrefab == null)
        {
            Debug.LogError("[BRAKEMAN] RoleManager.botPrefab atanmamış. BRAKEMAN > 1 - Sahneyi Kur çalıştır.");
            return;
        }
        TrainPosts.Get(r, out var pos, out var rot);
        var go = Instantiate(botPrefab, pos, rot);
        var bot = go.GetComponent<BotController>();
        bot.pendingRole = r;
        go.GetComponent<NetworkObject>().Spawn(true);
        bots[r] = bot;
        Slot(r).Value = BotOwner;
    }

    void DespawnBot(PlayerRole r)
    {
        if (bots.TryGetValue(r, out var bot) && bot != null && bot.IsSpawned)
            bot.NetworkObject.Despawn(true);
        bots.Remove(r);
    }

    // ---------------- Duyuru ----------------

    public void Announce(string message)
    {
        if (IsServer && IsSpawned) AnnounceRpc(message);
    }

    [Rpc(SendTo.Everyone)]
    void AnnounceRpc(string message)
    {
        var p = PlayerController.Local;
        // Kazan duyuruları sadece kazanla uğraşanlara yazı olarak çıkar (ses herkese)
        bool boilerMsg = message.StartsWith("Basınç") || message.StartsWith("KAZAN");
        var r = LocalRole;
        bool show = !boilerMsg || r == PlayerRole.Makinist || r == PlayerRole.Atesci;
        if (p != null && show) p.ShowNotice(message, 4.5f);
        GameAudio.OnAnnounce(message);
    }

    /// <summary>Güvenli bölgede kaç insan oyuncu "hazır" dedi.</summary>
    public static int ReadyCount(out int humans)
    {
        humans = 0;
        int ready = 0;
        foreach (var p in PlayerController.All)
        {
            if (p == null || !p.IsSpawned) continue;
            humans++;
            if (p.IsReady.Value) ready++;
        }
        return ready;
    }

    /// <summary>Sunucuda: bütün insan oyuncular trenin üstünde/içinde mi?</summary>
    public static bool AllHumansAboard()
    {
        var nm = NetworkManager.Singleton;
        var tb = TrainBody.Instance;
        if (nm == null || tb == null) return true;
        foreach (var c in nm.ConnectedClientsList)
        {
            if (c.PlayerObject == null) continue;
            var pc = c.PlayerObject.GetComponent<PlayerController>();
            if (pc != null && pc.IsDead.Value) continue; // ölüler zaten trende doğacak
            if (!IsAboard(c.PlayerObject.transform.position)) return false;
        }
        return true;
    }

    /// <summary>Oyuncular + botlar trende mi?</summary>
    public static bool EveryoneAboard()
    {
        if (!AllHumansAboard()) return false;
        foreach (var b in FindObjectsByType<BotController>())
            if (b.IsSpawned && !IsAboard(b.transform.position)) return false;
        return true;
    }

    public static bool IsAboard(Vector3 p)
    {
        var tb = TrainBody.Instance;
        if (tb == null) return true;
        float lz = p.z - tb.transform.position.z; // trenin ekseninde
        return Mathf.Abs(p.x) < 1.72f && p.y > 0.9f && lz > tb.rearZ - 0.5f && lz < tb.frontZ;
    }
}
