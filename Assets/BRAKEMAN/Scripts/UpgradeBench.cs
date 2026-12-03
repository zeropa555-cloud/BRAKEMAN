// ============================================================================
// BRAKEMAN: Son Sefer · UpgradeBench.cs
// Mekanik: İstasyon atölye tezgahı: [E] geliştirme menüsünü açar.
// Neden:   Geliştirmeleri durma kararına bağlamak için.
// ============================================================================

using UnityEngine;

/// <summary>İstasyondaki atölye tezgahı. [E] geliştirme menüsünü açar (tren istasyondayken).</summary>
public class UpgradeBench : Interactable
{
    public override string GetPrompt(PlayerController player)
    {
        if (Supplies.Instance == null) return null;
        if (!RoleManager.IsPlaying) return "Atölye tezgahı  (oyun başlamadı)";
        var tc = TrainController.Instance;
        if (tc == null || !tc.IsAtStation(out _)) return "Atölye tezgahı  (tren istasyonda durmalı)";
        return "Atölye tezgahı    [E] Geliştirmeler";
    }

    public override void Interact(PlayerController player)
    {
        var tc = TrainController.Instance;
        if (tc != null && tc.IsAtStation(out _)) GameUI.OpenUpgrades();
    }
}
