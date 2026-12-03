// ============================================================================
// BRAKEMAN: Son Sefer · BrakemanNetwork.cs
// Mekanik: Bağlantı: LAN'da IP ile (port 7777), online'da Unity Relay katılım koduyla.
// Neden:   Hem aynı ağda hem farklı internetlerden oynanabilmesi için.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

/// <summary>
/// Bağlantı yöneticisi:
///  - LAN: aynı ağda IP ile (port 7777)
///  - Online: Unity Relay üzerinden katılım koduyla
/// </summary>
public class BrakemanNetwork : MonoBehaviour
{
    public const int MaxPlayers = 5;

    public static BrakemanNetwork Instance { get; private set; }

    public ushort port = 7777;

    public string Status { get; private set; } = "";
    public string JoinInfo { get; private set; } = "";
    public bool Busy { get; private set; }
    public bool IsOnline { get; private set; }

    ISession session;

    NetworkManager NM => NetworkManager.Singleton;
    UnityTransport Transport => NM != null ? NM.GetComponent<UnityTransport>() : null;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (NM == null)
        {
            Status = "Sahnede NetworkManager yok! (BRAKEMAN > Sahneyi Kur)";
            return;
        }
        NM.NetworkConfig.ConnectionApproval = true;
        NM.ConnectionApprovalCallback = Approve;
        NM.OnClientDisconnectCallback += OnClientDisconnect;
        NM.OnTransportFailure += OnTransportFailure;
    }

    void OnDestroy()
    {
        if (NM != null)
        {
            NM.ConnectionApprovalCallback = null;
            NM.OnClientDisconnectCallback -= OnClientDisconnect;
            NM.OnTransportFailure -= OnTransportFailure;
        }
        if (Instance == this) Instance = null;
    }

    void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        bool full = NM.ConnectedClientsIds.Count >= MaxPlayers;
        response.Approved = !full;
        response.CreatePlayerObject = !full;
        response.Pending = false;
        if (full) response.Reason = "Oyun dolu (en fazla 4 oyuncu).";
    }

    void OnClientDisconnect(ulong clientId)
    {
        if (NM == null || NM.IsServer) return;
        if (clientId != NM.LocalClientId) return;
        Status = string.IsNullOrEmpty(NM.DisconnectReason) ? "Bağlantı koptu / sunucuya ulaşılamadı." : NM.DisconnectReason;
        JoinInfo = "";
        IsOnline = false;
        session = null;
    }

    void OnTransportFailure()
    {
        Status = "Ağ hatası oluştu.";
    }

    bool CanStart()
    {
        if (NM == null) { Status = "NetworkManager bulunamadı."; return false; }
        if (Busy || NM.IsListening) return false;
        return true;
    }

    // ================= LAN =================

    public void HostLan()
    {
        if (!CanStart()) return;
        IsOnline = false;
        Transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
        if (NM.StartHost())
        {
            JoinInfo = $"LAN IP: {GetLocalIPs()}  (port {port})";
            Status = "LAN sunucusu kuruldu.";
        }
        else
        {
            Status = $"Sunucu kurulamadı (port {port} kullanımda olabilir).";
        }
    }

    public void JoinLan(string ip)
    {
        if (!CanStart()) return;
        ip = string.IsNullOrWhiteSpace(ip) ? "127.0.0.1" : ip.Trim();
        IsOnline = false;
        Transport.SetConnectionData(ip, port);
        if (NM.StartClient())
        {
            Status = $"Bağlanılıyor: {ip} ...";
            JoinInfo = $"LAN: {ip}";
        }
        else
        {
            Status = "Bağlantı başlatılamadı.";
        }
    }

    // ================= ONLINE (Relay) =================

    public async void HostOnline()
    {
        if (!CanStart()) return;
        Busy = true;
        Status = "Online oturum açılıyor...";
        try
        {
            await EnsureServices();
            var options = new SessionOptions
            {
                MaxPlayers = MaxPlayers,
                IsPrivate = true
            }.WithRelayNetwork();
            session = await MultiplayerService.Instance.CreateSessionAsync(options);
            IsOnline = true;
            JoinInfo = $"Katılım kodu: {session.Code}";
            Status = "Online oturum hazır.";
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Status = "Online kurulamadı: " + e.Message + "\n(Proje Unity Cloud'a bağlı mı? Edit > Project Settings > Services)";
            session = null;
        }
        finally
        {
            Busy = false;
        }
    }

    public async void JoinOnline(string code)
    {
        if (!CanStart()) return;
        if (string.IsNullOrWhiteSpace(code)) { Status = "Katılım kodunu yaz."; return; }
        Busy = true;
        Status = "Oturuma katılınıyor...";
        try
        {
            await EnsureServices();
            session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
            IsOnline = true;
            JoinInfo = $"Katılım kodu: {session.Code}";
            Status = "Online oturuma katıldın.";
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Status = "Katılamadın: " + e.Message;
            session = null;
        }
        finally
        {
            Busy = false;
        }
    }

    static async Task EnsureServices()
    {
        if (UnityServices.State == ServicesInitializationState.Uninitialized)
        {
            var options = new InitializationOptions();
            // Aynı bilgisayarda birden fazla oyun penceresi test edilebilsin diye her açılışta ayrı profil
            options.SetProfile("brk" + UnityEngine.Random.Range(0, 99999999));
            await UnityServices.InitializeAsync(options);
        }
        while (UnityServices.State == ServicesInitializationState.Initializing)
            await Task.Yield();

        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    // ================= Çıkış =================

    public async void Leave()
    {
        var s = session;
        session = null;
        JoinInfo = "";
        IsOnline = false;
        try
        {
            if (s != null) await s.LeaveAsync();
        }
        catch (Exception e)
        {
            Debug.LogWarning(e);
        }
        if (NM != null && NM.IsListening) NM.Shutdown();
        Status = "Bağlantı kesildi.";
    }

    static string GetLocalIPs()
    {
        var list = new List<string>();
        try
        {
            foreach (var a in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                if (a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                    list.Add(a.ToString());
        }
        catch (Exception)
        {
            // yoksay
        }
        return list.Count > 0 ? string.Join(" / ", list) : "127.0.0.1";
    }
}
