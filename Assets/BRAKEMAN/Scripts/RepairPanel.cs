// ============================================================================
// BRAKEMAN: Son Sefer · RepairPanel.cs
// Mekanik: Vagon içindeki tamir paneli (Makasçı): [E] basılı tut, hurda harcayarak onar.
// Neden:   Hurda toplamayı ve tamiri birbirine bağlayan döngü.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

/// <summary>Her vagonun içindeki tamir paneli (Makasçı). [E] basılı tut: hurda harcayarak onar.</summary>
public class RepairPanel : Interactable
{
    public static readonly List<RepairPanel> All = new List<RepairPanel>();

    public int wagonIndex;
    public Transform botStand;

    float nextTick;

    protected override void OnEnable() { base.OnEnable(); All.Add(this); }
    protected override void OnDisable() { base.OnDisable(); All.Remove(this); }

    public static RepairPanel ForWagon(int index)
    {
        foreach (var p in All) if (p != null && p.wagonIndex == index) return p;
        return null;
    }

    public override string GetPrompt(PlayerController player)
    {
        var td = TrainDamage.Instance;
        if (td == null) return null;
        if (td.IsRuined(wagonIndex)) return $"{wagonIndex + 1}. vagon yıkıldı";
        string head = $"Tamir paneli — {wagonIndex + 1}. vagon %{td.HpOf(wagonIndex):0}";
        string block = RoleManager.BlockReason(PlayerRole.Makasci);
        if (block != null) return head + "  " + block;
        if (td.HpOf(wagonIndex) >= TrainDamage.MaxHp) return head + " (sağlam)";
        if (!td.CanRepair) return head + " — hurda kalmadı!";
        return head + $"    [E] basılı tut: tamir (hurda: {td.Scrap.Value})";
    }

    public override void Interact(PlayerController player) => InteractHold(player);

    public override void InteractHold(PlayerController player)
    {
        if (Time.time < nextTick) return;
        nextTick = Time.time + 0.25f;
        var td = TrainDamage.Instance;
        if (td != null) td.RepairRpc(wagonIndex);
    }
}
