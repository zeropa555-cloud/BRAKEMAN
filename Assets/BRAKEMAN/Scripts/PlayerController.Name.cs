// ============================================================================
// BRAKEMAN: Son Sefer · PlayerController.Name.cs
// Mekanik: Oyuncu takma adı ve rengi: menüde girilir, ağdan herkese gider.
// Neden:   Oyuncuları birbirinden ayırt edebilmek için.
// ============================================================================

using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>Oyuncu takma adı (menüde girilir, ağ üzerinden herkese gider).</summary>
public partial class PlayerController
{
    public readonly NetworkVariable<FixedString32Bytes> Nick = new NetworkVariable<FixedString32Bytes>(default,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    /// <summary>Takma ad (girilmediyse boş).</summary>
    public string NickName => Nick.Value.ToString().Trim();

    /// <summary>Oyuncunun rengi (gövde rengiyle aynı; harita okları da bunu kullanır).</summary>
    public static Color ColorOf(ulong clientId) => PlayerColors[(int)(clientId % (ulong)PlayerColors.Length)];

    /// <summary>Kafa üstü etiketi: ad (büyük) + rol (turuncu, küçük).</summary>
    string NameTagText()
    {
        var rm = RoleManager.Instance;
        var r = rm != null ? rm.RoleOf(OwnerClientId) : PlayerRole.None;
        string n = NickName != "" ? NickName : $"Oyuncu {OwnerClientId + 1}";
        return r != PlayerRole.None
            ? $"<size=34><color=#FFA83D>{UiKit.Up(RoleInfo.Name(r))}</color></size>\n{n}"
            : n;
    }
}
