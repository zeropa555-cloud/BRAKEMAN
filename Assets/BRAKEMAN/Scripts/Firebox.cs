using UnityEngine;

/// <summary>Kazanın ocağı (Ateşçi). [E] elindeki kömürü at. Ateş arttıkça ışık parlar.</summary>
public class Firebox : Interactable
{
    public override float AssistAngle => 34f;
    public override float ProximityRadius => 2.0f;

    public static Firebox Instance { get; private set; }

    [Tooltip("Botun kömür atarken durduğu nokta.")]
    public Transform botStand;
    public Light fireLight;
    float lastFuel = -1f;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public override string GetPrompt(PlayerController player)
    {
        var b = Boiler.Instance;
        if (b == null) return null;
        string head = $"Ocak — ateş %{b.Fuel.Value:0}, basınç {b.Pressure.Value:0}";
        string block = RoleManager.BlockReason(PlayerRole.Atesci);
        if (block != null) return head + "  " + block;
        if (!b.CanShovel) return head + " — aşırı ısındı, bekle!";
        if (player.CarryingCoal.Value) return head + "    [E] Kömürü at";
        return head + "  (önce kutudan kömür al)";
    }

    public override void Interact(PlayerController player)
    {
        var b = Boiler.Instance;
        if (b != null && player.CarryingCoal.Value) b.ShovelRpc();
    }

    void Update()
    {
        if (fireLight == null) return;
        var b = Boiler.Instance;
        float fuel = b != null ? b.Fuel.Value : 40f;
        float flicker = 0.9f + Mathf.PerlinNoise(Time.time * 3f, 0f) * 0.2f;
        fireLight.intensity = (0.15f + fuel / Boiler.MaxFuel * 3f) * flicker;
        if (b != null && lastFuel >= 0f && fuel - lastFuel > 10f) GameAudio.Play("shovel", transform.position);
        lastFuel = fuel;
    }
}
