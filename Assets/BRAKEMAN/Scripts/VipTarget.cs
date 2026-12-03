// ============================================================================
// BRAKEMAN: Son Sefer · VipTarget.cs
// Mekanik: VIP yolcu: görev sahibi istediğini [E] ile verir.
// Neden:   VIP görevinin hedefini belirlemek için.
// ============================================================================

using UnityEngine;

/// <summary>
/// VIP yolcuya çalışma anında eklenir: görev sahibi istediğini [E] ile verir.
/// Takıma söylendiyse diğerleri de görür ama servis sadece görev sahibinden kabul edilir.
/// </summary>
public class VipTarget : Interactable
{
    CapsuleCollider col;
    float sentAt;
    public Transform Head { get; private set; }

    void Awake()
    {
        col = gameObject.AddComponent<CapsuleCollider>();
        col.isTrigger = true;
        col.center = new Vector3(0f, 0.45f, 0f);
        col.radius = 0.35f;
        col.height = 1.2f;
        col.enabled = false;
        enabled = false;
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == "Head") { Head = t; break; }
    }

    public void SetUsable(bool on)
    {
        if (col != null && col.enabled != on) col.enabled = on;
        if (enabled != on) enabled = on;
    }

    public override string GetPrompt(PlayerController player)
    {
        var m = SecretMission.Instance;
        if (m == null) return null;
        int sat = Mathf.RoundToInt(m.Satisfaction.Value);
        if (SecretMission.LocalKind != MissionKind.Koruyucu)
        {
            var rm = RoleManager.Instance;
            var r = rm != null ? rm.RoleOf(m.Holder.Value) : PlayerRole.None;
            return $"VIP yolcu (memnuniyet %{sat}) — sadece {(r != PlayerRole.None ? RoleInfo.Name(r) : "görevliden")} servis alır";
        }
        var need = m.VipNeed.Value;
        var carry = m.Carry.Value;
        if (need == MissionItem.Yok) return $"VIP yolcu — memnuniyet %{sat}";
        if (carry == MissionItem.Yok) return $"VIP yolcu — {SecretMission.ItemName(need)} istiyor (büfeden hazırla)";
        if (carry != need) return $"VIP: \"Bunu değil, {SecretMission.ItemName(need)} istiyorum!\"";
        return $"VIP yolcu    [E] {SecretMission.ItemName(need)} ver";
    }

    public override void Interact(PlayerController player)
    {
        var m = SecretMission.Instance;
        if (m == null || SecretMission.LocalKind != MissionKind.Koruyucu || m.Carry.Value == MissionItem.Yok) return;
        if (Time.time - sentAt < 0.8f) return;
        sentAt = Time.time;
        m.ServeRpc();
    }
}
