// ============================================================================
// BRAKEMAN: Son Sefer · DebrisPile.cs
// Mekanik: Rayda enkaz: herkes [E] basılı tutarak temizler, kalabalık daha hızlı.
// Neden:   Treni durmaya zorlayan ve takımı birlikte çalıştıran bir olay.
// ============================================================================

using UnityEngine;

/// <summary>Rayda enkaz. Herkes temizleyebilir: [E] basılı tut. Birden çok kişi daha hızlı temizler.</summary>
public class DebrisPile : Interactable
{
    public int debrisNumber;
    float nextTick;

    bool IsCurrent
    {
        get
        {
            var ev = EventDirector.Instance;
            return ev != null && ev.DebrisCleared.Value == debrisNumber;
        }
    }

    public override string GetPrompt(PlayerController player)
    {
        var ev = EventDirector.Instance;
        if (ev == null || !IsCurrent) return null;
        if (!RoleManager.IsPlaying) return "Enkaz  (oyun başlamadı)";
        return $"Enkaz — %{ev.ClearProgress.Value * 100f:0} temizlendi    [E] basılı tut: temizle";
    }

    public override void Interact(PlayerController player) => InteractHold(player);

    public override void InteractHold(PlayerController player)
    {
        if (!IsCurrent || Time.time < nextTick) return;
        nextTick = Time.time + 0.25f;
        EventDirector.Instance.ClearRpc(transform.position);
    }
}
