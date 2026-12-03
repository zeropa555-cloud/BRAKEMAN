// ============================================================================
// BRAKEMAN: Son Sefer · AmmoCrate.cs
// Mekanik: Mermi sandığı (Nişancı): [E] yedek mermi al.
// Neden:   Nişancının mermisini yönetmesi gereken bir kaynak döngüsü.
// ============================================================================

using UnityEngine;

/// <summary>Mermi sandığı (Nişancı) — 4. vagonun çatısında. [E] yedek mermi al.</summary>
public class AmmoCrate : Interactable
{
    public static AmmoCrate Instance { get; private set; }

    public Transform botStand;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public override string GetPrompt(PlayerController player)
    {
        var a = Armory.Instance;
        if (a == null) return null;
        string head = $"Mermi sandığı (yedek: {a.Reserve.Value}/{a.maxReserve})";
        string block = RoleManager.BlockReason(PlayerRole.Nisanci);
        if (block != null) return head + "  " + block;
        if (a.Reserve.Value >= a.maxReserve) return head + " — dolu";
        return head + "    [E] Mermi al";
    }

    public override void Interact(PlayerController player)
    {
        var a = Armory.Instance;
        if (a != null) a.TakeAmmoRpc();
    }
}
