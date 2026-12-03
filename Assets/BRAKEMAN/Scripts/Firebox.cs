// ============================================================================
// BRAKEMAN: Son Sefer · Firebox.cs
// Mekanik: Ocak kapağı: kömür atılınca açılıp kapanır; kadranlar ateş ve basıncı gösterir.
// Neden:   Ateşçinin işini görsel ve tatmin edici yapmak; durum herkeste ağdan senkron.
// ============================================================================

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

    // Ocak kapağı (Blender modelindeki "FireDoor"): kömür atılınca açılıp kapanır.
    // Kömürle yaklaşınca da önceden aralanır. Herkeste görünür (yakıt ağdan gelir).
    Transform door, needleFuel, needlePressure;
    Quaternion fuelBase, pressureBase;
    float fuelShown = -1f, pressureShown = -1f;
    bool doorSearched;
    float doorT, openUntil;

    void FindDoor()
    {
        doorSearched = true;
        var model = transform.parent != null ? transform.parent.Find("Model_Firebox") : null;
        if (model == null) return;
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "FireDoor") door = t;
            else if (t.name == "NeedleFuel") { needleFuel = t; fuelBase = t.localRotation; Label(t, "ATEŞ"); }
            else if (t.name == "NeedlePressure") { needlePressure = t; pressureBase = t.localRotation; Label(t, "BASINÇ"); }
        }
    }

    /// <summary>Kadranın alt yarısına küçük yazı.</summary>
    static void Label(Transform needle, string text)
    {
        var go = new GameObject("GaugeLabel");
        go.transform.SetParent(needle.parent, false);
        go.transform.localPosition = needle.localPosition + new Vector3(0f, -0.045f, -0.006f);
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontSize = 48;
        tm.characterSize = 0.0036f;
        tm.color = new Color(0.12f, 0.1f, 0.08f);
        var font = Resources.Load<Font>("Fonts/BebasNeue-Regular");
        if (font != null) { tm.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
    }

    /// <summary>Kadran ibresi: değer 0..1 → -135°..+135° (sol alttan sağ alta), yumuşak ve hafif titrek.</summary>
    static void SetNeedle(Transform n, Quaternion b, ref float shown, float t, float jitter, float seed)
    {
        if (n == null) return;
        t = Mathf.Clamp01(t);
        shown = shown < 0f ? t : Mathf.Lerp(shown, t, 1f - Mathf.Exp(-5f * Time.deltaTime));
        float wob = (Mathf.PerlinNoise(Time.time * 6f, seed) - 0.5f) * jitter;
        n.localRotation = b * Quaternion.Euler(0f, 0f, 135f - 270f * Mathf.Clamp01(shown + wob));
    }

    void Update()
    {
        var b = Boiler.Instance;
        float fuel = b != null ? b.Fuel.Value : 40f;
        bool thrown = b != null && lastFuel >= 0f && fuel - lastFuel > 10f;
        if (thrown)
        {
            GameAudio.Play("shovel", transform.position);
            openUntil = Time.time + 0.75f;
        }
        lastFuel = fuel;

        // Kapak
        if (!doorSearched) FindDoor();
        bool approach = false;
        var lp = PlayerController.Local;
        if (lp != null && lp.CarryingCoal.Value && (lp.transform.position - transform.position).sqrMagnitude < 2.2f * 2.2f) approach = true;
        bool open = Time.time < openUntil || approach;
        doorT = Mathf.MoveTowards(doorT, open ? 1f : 0f, Time.deltaTime * (open ? 4.5f : 2.5f));
        float e = doorT * doorT * (3f - 2f * doorT);
        if (door != null) door.localRotation = Quaternion.Euler(0f, 105f * e, 0f);

        // Kadranlar: sol = ateş (kömür), sağ = basınç (buhar)
        if (b != null)
        {
            SetNeedle(needleFuel, fuelBase, ref fuelShown, b.Fuel.Value / Boiler.MaxFuel, 0.01f, 1.3f);
            SetNeedle(needlePressure, pressureBase, ref pressureShown, b.Pressure.Value / 120f, 0.02f, 7.7f);
        }

        if (fireLight == null) return;
        float flicker = 0.9f + Mathf.PerlinNoise(Time.time * 3f, 0f) * 0.2f;
        fireLight.intensity = (0.15f + fuel / Boiler.MaxFuel * 3f) * flicker * (1f + e * 1.2f); // kapak açıkken alev odayı aydınlatır
    }
}
