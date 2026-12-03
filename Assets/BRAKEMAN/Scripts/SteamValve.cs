// ============================================================================
// BRAKEMAN: Son Sefer · SteamValve.cs
// Mekanik: Buhar tahliye valfi (Makinist): [E] basıncı düşürür.
// Neden:   Aşırı basınca karşı Makinist'e bir müdahale yolu vermek için.
// ============================================================================

using UnityEngine;

/// <summary>Buhar tahliye valfi (Makinist). [E] basıncı düşürür.</summary>
public class SteamValve : Interactable
{
    public Transform wheel;
    float spin;

    public override string GetPrompt(PlayerController player)
    {
        var b = Boiler.Instance;
        if (b == null) return null;
        string head = $"Buhar valfi (basınç {b.Pressure.Value:0})";
        string block = RoleManager.BlockReason(PlayerRole.Makinist);
        if (block != null) return head + "  " + block;
        return head + "    [E] Buhar tahliye et";
    }

    public override void Interact(PlayerController player)
    {
        var b = Boiler.Instance;
        if (b == null) return;
        b.VentRpc();
        spin = 0.6f;
    }

    float lastPressure = -1f;

    void Update()
    {
        var bo = Boiler.Instance;
        if (bo != null)
        {
            float p = bo.Pressure.Value;
            if (lastPressure >= 0f && lastPressure - p > 15f) GameAudio.Play("steam_vent", transform.position);
            lastPressure = p;
        }
        if (spin <= 0f || wheel == null) return;
        spin -= Time.deltaTime;
        wheel.Rotate(0f, 600f * Time.deltaTime, 0f, Space.Self);
    }
}
