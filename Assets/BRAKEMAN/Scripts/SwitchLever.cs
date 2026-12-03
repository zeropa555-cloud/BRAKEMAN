// ============================================================================
// BRAKEMAN: Son Sefer · SwitchLever.cs
// Mekanik: Makas kolu (Makasçı): [E] SOL / SAĞ.
// Neden:   Makasçının kararını uyguladığı fiziksel nokta.
// ============================================================================

using UnityEngine;

/// <summary>Makas kolu (Makasçı) — lokomotif ile 1. vagon arasında. [E] SOL / SAĞ.</summary>
public class SwitchLever : Interactable
{
    public static SwitchLever Instance { get; private set; }

    public Transform handle;
    public Transform botStand;

    float current;
    int lastSetting = -1;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public override string GetPrompt(PlayerController player)
    {
        var ss = SwitchSystem.Instance;
        if (ss == null) return null;
        string head = $"Makas kolu: {SwitchSystem.BranchName(ss.Setting.Value)}";
        if (ss.HasNext(out float jd, out _, out _))
            head += $" (sıradaki makas {Mathf.Max(0f, jd - TrainController.CurrentDistance):0} m)";
        string block = RoleManager.BlockReason(PlayerRole.Makasci);
        if (block != null) return head + "  " + block;
        return head + "    [E] Makası çevir";
    }

    public override void Interact(PlayerController player)
    {
        var ss = SwitchSystem.Instance;
        if (ss != null) ss.ToggleRpc();
    }

    void Update()
    {
        var ss = SwitchSystem.Instance;
        int setting = ss != null ? (int)ss.Setting.Value : -1;
        if (setting != lastSetting && lastSetting >= 0 && setting >= 0) GameAudio.Play("lever", transform.position, 0.8f);
        lastSetting = setting;
        float target = ss != null && ss.Setting.Value == Branch.Sag ? -30f : 30f;
        current = Mathf.MoveTowards(current, target, 250f * Time.deltaTime);
        if (handle != null) handle.localRotation = Quaternion.Euler(0f, 0f, current);
    }
}
