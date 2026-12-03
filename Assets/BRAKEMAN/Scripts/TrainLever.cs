// ============================================================================
// BRAKEMAN: Son Sefer · TrainLever.cs
// Mekanik: Gaz kolu (Makinist): [E] kademe artır, [Q] azalt (0 = fren).
// Neden:   Makinistin hızı kontrol ettiği fiziksel nokta.
// ============================================================================

using UnityEngine;

/// <summary>Lokomotif kabinindeki gaz kolu (Makinist). [E] kademe artır, [Q] azalt (0 = fren).</summary>
public class TrainLever : Interactable
{
    public static TrainLever Instance { get; private set; }

    public Transform handle;
    [Tooltip("Botun kolu kullanırken durduğu nokta.")]
    public Transform botStand;
    public float brakeAngle = 35f;
    public float fullAngle = -35f;

    float current;
    int lastNotch = -1;

    void Awake()
    {
        Instance = this;
        current = brakeAngle;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public override string GetPrompt(PlayerController player)
    {
        var tc = TrainController.Instance;
        if (tc == null) return null;
        string head = $"Gaz kolu: {TrainController.NotchName(tc.Notch.Value)}";
        string block = RoleManager.BlockReason(PlayerRole.Makinist);
        if (block != null) return head + "  " + block;
        return head + "    [E] Gaz +    [Q] Gaz −";
    }

    public override void Interact(PlayerController player)
    {
        var tc = TrainController.Instance;
        if (tc != null) tc.ChangeNotchRpc(+1);
    }

    public override void InteractSecondary(PlayerController player)
    {
        var tc = TrainController.Instance;
        if (tc != null) tc.ChangeNotchRpc(-1);
    }

    void Update()
    {
        var tc = TrainController.Instance;
        int notch = tc != null ? tc.Notch.Value : 0;
        if (notch != lastNotch && lastNotch >= 0) GameAudio.Play("lever", transform.position, 0.8f);
        lastNotch = notch;
        float t = notch / (float)TrainController.MaxNotch;
        float target = Mathf.Lerp(brakeAngle, fullAngle, t);
        current = Mathf.MoveTowards(current, target, 200f * Time.deltaTime);
        if (handle != null) handle.localRotation = Quaternion.Euler(current, 0f, 0f);
    }
}
