// ============================================================================
// BRAKEMAN: Son Sefer · VipBuffet.cs
// Mekanik: VIP büfesi: sadece VIP görevi olan oyuncu VIP'nin istediğini hazırlayabilir.
// Neden:   Gizli görevi trenin rutinine bağlamak için.
// ============================================================================

using UnityEngine;

/// <summary>
/// VIP büfesi (1. vagon): yemek, çay, battaniye. Herkes görür; sadece VIP görevi olan oyuncu
/// VIP'nin o an istediği şeyi hazırlayabilir ([E] basılı tut).
/// </summary>
public class VipBuffet : Interactable
{
    public static VipBuffet Instance { get; private set; }
    public float holdTime = 1.5f;

    float progress, lastHold, sentAt;
    bool sent;

    public override float AssistAngle => 25f;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    bool Mine(out SecretMission m)
    {
        m = SecretMission.Instance;
        return m != null && SecretMission.LocalKind == MissionKind.Koruyucu && m.Result.Value == MissionResult.Suruyor;
    }

    public override string GetPrompt(PlayerController player)
    {
        if (!Mine(out var m)) return "VIP Büfesi — kapalı";
        if (m.Carry.Value != MissionItem.Yok) return $"VIP Büfesi — elinde {SecretMission.ItemName(m.Carry.Value)} var, VIP'ye götür";
        if (m.VipNeed.Value == MissionItem.Yok) return "VIP Büfesi — VIP şu an bir şey istemiyor";
        string item = SecretMission.ItemName(m.VipNeed.Value);
        if (Time.time - lastHold < 0.15f) return $"{Cap(item)} hazırlanıyor... %{progress / holdTime * 100f:0}";
        return $"VIP Büfesi    [E] basılı tut: {item} hazırla";
    }

    static string Cap(string s) => s.Length > 0 ? char.ToUpper(s[0], new System.Globalization.CultureInfo("tr-TR")) + s.Substring(1) : s;

    public override void Interact(PlayerController player) => InteractHold(player);

    public override void InteractHold(PlayerController player)
    {
        if (!Mine(out var m) || m.Carry.Value != MissionItem.Yok || m.VipNeed.Value == MissionItem.Yok) return;
        if (sent && Time.time - sentAt > 1.5f) sent = false;
        if (sent) return;
        if (Time.time - lastHold > 0.2f) progress = 0f;
        lastHold = Time.time;
        progress += Time.deltaTime;
        if (progress >= holdTime)
        {
            sent = true;
            sentAt = Time.time;
            progress = 0f;
            m.PrepareRpc();
        }
    }
}
