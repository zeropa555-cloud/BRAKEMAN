// ============================================================================
// BRAKEMAN: Son Sefer · HornCord.cs
// Mekanik: Korna ipi (Makinist): herkese 'tren kalkıyor' uyarısı gider.
// Neden:   İstasyonda dağılan takıma trene dönme zamanını bildirmek için.
// ============================================================================

using UnityEngine;

/// <summary>Korna ipi (Makinist). Herkese "tren kalkıyor" uyarısı gider.</summary>
public class HornCord : Interactable
{
    public override string GetPrompt(PlayerController player)
    {
        string block = RoleManager.BlockReason(PlayerRole.Makinist);
        return block != null ? "Korna ipi  " + block : "Korna ipi    [E] Korna çal";
    }

    public override void Interact(PlayerController player)
    {
        var tc = TrainController.Instance;
        if (tc != null) tc.HornRpc();
    }
}
