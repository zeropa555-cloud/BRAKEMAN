// ============================================================================
// BRAKEMAN: Son Sefer · ShopStall.cs
// Mekanik: İstasyon tüccar tezgahı: [E] dükkanı açar (tren dururken).
// Neden:   Alışverişi istasyondaki durma süresine bağlamak için.
// ============================================================================

using UnityEngine;

/// <summary>İstasyondaki tüccar tezgahı. [E] dükkanı açar (tren istasyonda dururken). Para takımın ortak kasası.</summary>
public class ShopStall : Interactable
{
    [Tooltip("Silahçı (silah tüccarı NPC): cephane, tüfek parçaları, balta, taret. Değilse tüccar: kömür, hurda, erzak.")]
    public bool arms;

    public override float AssistAngle => 25f;

    public override string GetPrompt(PlayerController player)
    {
        if (Economy.Instance == null) return null;
        string n = arms ? "Silahçı" : "Tüccar";
        if (!RoleManager.IsPlaying) return n + "  (oyun başlamadı)";
        var tc = TrainController.Instance;
        if (tc == null || !tc.IsAtStation(out _)) return n + "  (tren istasyonda durmalı)";
        return $"{n} ({Economy.Cash} para)    [E] alışveriş";
    }

    public override void Interact(PlayerController player)
    {
        var tc = TrainController.Instance;
        if (tc != null && tc.IsAtStation(out _)) GameUI.OpenShop(arms);
    }
}
