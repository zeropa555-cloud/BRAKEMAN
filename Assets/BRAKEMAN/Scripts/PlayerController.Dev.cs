// ============================================================================
// BRAKEMAN: Son Sefer · PlayerController.Dev.cs
// Mekanik: Sunum modu ağ köprüsü: komutları sadece kurucu gönderebilir.
// Neden:   Sunumda kurucunun oyunu yönetebilmesi için.
// ============================================================================

using Unity.Netcode;

/// <summary>Sunum modu ağ köprüsü (bkz. DevMode). Komutları sadece kurucu gönderebilir.</summary>
public partial class PlayerController
{
    /// <summary>Kurucu → sunucu: sunum modu komutu.</summary>
    [Rpc(SendTo.Server)]
    public void DevRpc(DevCmd cmd, int arg, RpcParams p = default)
    {
        if (p.Receive.SenderClientId != NetworkManager.ServerClientId) return;   // sadece kurucu
        DevMode.Run(cmd, arg);
    }

    /// <summary>Sunucu → herkes: açık sunum anahtarları (ölümsüzlük her oyuncunun kendi bilgisayarında işler).</summary>
    [Rpc(SendTo.ClientsAndHost)]
    public void DevFlagsRpc(int flags)
    {
        DevMode.Flags = flags;
    }

    /// <summary>Sunucu → herkes: ışık / hava (gece, şafak, gündüz, kızıl sis).</summary>
    [Rpc(SendTo.ClientsAndHost)]
    public void DevLookRpc(int look)
    {
        DevMode.ApplyLook(look);
    }

    /// <summary>Sunucu → sahibi: trene ışınlan.</summary>
    [Rpc(SendTo.Owner)]
    public void DevBoardRpc()
    {
        if (!IsDead.Value) RespawnOnTrain();
    }
}
