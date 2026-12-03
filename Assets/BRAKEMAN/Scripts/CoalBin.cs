// ============================================================================
// BRAKEMAN: Son Sefer · CoalBin.cs
// Mekanik: Lokomotif kabinindeki kömür kutusu (Ateşçi): [E] kürekle kömür al.
// Neden:   Ateşçinin temel döngüsü: kömür al → ocağa at → basıncı koru.
// ============================================================================

using UnityEngine;

/// <summary>Lokomotif kabinindeki kömür kutusu (Ateşçi). [E] kürekle kömür al.</summary>
public class CoalBin : Interactable
{
    public static CoalBin Instance { get; private set; }

    [Tooltip("Botun kömür alırken durduğu nokta.")]
    public Transform botStand;

    void Awake() => Instance = this;

    public override float AssistAngle => 38f; // kabinde kömürlüğe aşağı yukarı bakmak yeter
    public override float ProximityRadius => 2.4f; // sandığın her yerinden E

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public override string GetPrompt(PlayerController player)
    {
        var b = Boiler.Instance;
        if (b == null) return null;
        string head = $"Kömür kutusu (kalan: {b.CoalStock.Value})";
        string block = RoleManager.BlockReason(PlayerRole.Atesci);
        if (block != null) return head + "  " + block;
        if (player.CarryingCoal.Value) return head + " — elin dolu, ocağa at";
        if (b.CoalStock.Value <= 0) return "Kömür bitti!";
        return head + "    [E] Kürekle al";
    }

    public override void Interact(PlayerController player)
    {
        var b = Boiler.Instance;
        if (b != null && !player.CarryingCoal.Value && player.CarryDish.Value == 0) b.TakeCoalRpc();
    }
}
