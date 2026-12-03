// ============================================================================
// BRAKEMAN: Son Sefer · WagonFire.cs
// Mekanik: Olay: vagonda yangın büyür; [E] basılı tut, kumla söndür (herkes).
// Neden:   Takımın rolünü bırakıp yardıma koşmasını gerektiren bir an.
// ============================================================================

using UnityEngine;

/// <summary>
/// Rastgele olay: vagonda yangın. Alev + duman + titreyen turuncu ışık; ateş büyüdükçe hepsi büyür.
/// [E] basılı tut: kumla söndür (herkes). RandomEvents oluşturur.
/// </summary>
public class WagonFire : Interactable
{
    public static WagonFire Instance { get; private set; }
    public int wagonIndex;

    ParticleSystem flames, smoke, embers;
    Light glow;
    float intensity, lastHold, sendAcc, seed;
    bool dying;

    public override float AssistAngle => 35f;
    public override float ProximityRadius => 2.2f;

    public static WagonFire Create(int wagon, float z)
    {
        var tb = TrainBody.Instance;
        if (tb == null || tb.wagons == null) return null;
        Wagon w = null;
        foreach (var x in tb.wagons) if (x != null && x.index == wagon) w = x;
        if (w == null) return null;
        var go = new GameObject("WagonFire");
        go.transform.SetParent(w.transform, false);
        go.transform.localPosition = new Vector3(z > 0f ? 0.85f : -0.85f, 1.25f, z);   // sıraların arasında, yerde
        var col = go.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(1.2f, 1.4f, 1.6f);
        col.center = new Vector3(0f, 0.6f, 0f);
        var f = go.AddComponent<WagonFire>();
        f.wagonIndex = wagon;
        return f;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Instance = this;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        seed = Random.value * 10f;
        var fx = TrainFx.Instance;
        if (fx != null)
        {
            flames = fx.Emitter("Flames", transform, new Vector3(0f, 0.05f, 0f), fx.GlowMat, 45f, new Vector2(0.4f, 0.8f), new Vector2(0.6f, 1.4f),
                                new Vector2(0.25f, 0.5f), new Color(1f, 0.55f, 0.12f, 1f), new Color(1f, 0.25f, 0.05f, 1f), -0.25f, 18f);
            flames.transform.localRotation = Quaternion.LookRotation(Vector3.up);
            var fsh = flames.shape; fsh.radius = 0.4f;
            smoke = fx.Emitter("Smoke", transform, new Vector3(0f, 0.8f, 0f), fx.SoftMat, 14f, new Vector2(1.8f, 3f), new Vector2(0.5f, 1f),
                               new Vector2(0.5f, 0.9f), new Color(0.12f, 0.11f, 0.1f, 0.7f), new Color(0.25f, 0.24f, 0.22f, 0.5f), -0.05f, 25f);
            smoke.transform.localRotation = Quaternion.LookRotation(Vector3.up);
            embers = fx.Emitter("Embers", transform, new Vector3(0f, 0.3f, 0f), fx.Spark, 10f, new Vector2(0.8f, 1.6f), new Vector2(1f, 2.5f),
                                new Vector2(0.03f, 0.06f), new Color(1f, 0.7f, 0.3f), new Color(1f, 0.4f, 0.1f), -0.1f, 30f);
            embers.transform.localRotation = Quaternion.LookRotation(Vector3.up);
        }
        var lg = new GameObject("FireLight");
        lg.transform.SetParent(transform, false);
        lg.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        glow = lg.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.5f, 0.18f);
        glow.range = 7f;
        glow.shadows = LightShadows.None;
    }

    public void SetIntensity(float v) => intensity = v;

    /// <summary>Söndü: alev durur, duman biraz daha tüter, sonra silinir.</summary>
    public void Extinguish()
    {
        dying = true;
        intensity = 0f;
        if (flames != null) { var e = flames.emission; e.rateOverTime = 0f; }
        if (embers != null) { var e = embers.emission; e.rateOverTime = 0f; }
        if (smoke != null) { var e = smoke.emission; e.rateOverTime = 6f; }
        var c = GetComponent<Collider>();
        if (c != null) c.enabled = false;
        enabled = false;
        if (glow != null) glow.enabled = false;
        Destroy(gameObject, 4f);
    }

    void Update()
    {
        if (dying) return;
        float k = Mathf.Clamp01(intensity);
        if (flames != null) { var e = flames.emission; e.rateOverTime = Mathf.Lerp(15f, 90f, k); var m = flames.main; m.startSizeMultiplier = Mathf.Lerp(0.6f, 1.4f, k); }
        if (smoke != null) { var e = smoke.emission; e.rateOverTime = Mathf.Lerp(5f, 22f, k); }
        if (embers != null) { var e = embers.emission; e.rateOverTime = Mathf.Lerp(3f, 18f, k); }
        if (glow != null)
            glow.intensity = Mathf.Lerp(1.5f, 5f, k) * (0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 7f, seed));
    }

    public override string GetPrompt(PlayerController player)
    {
        string p = $"ateş %{intensity * 100f:0}";
        if (Time.time - lastHold < 0.15f) return $"Kum atılıyor... {p}";
        return $"YANGIN ({p})    [E] basılı tut: kumla söndür";
    }

    public override void Interact(PlayerController player) => InteractHold(player);

    public override void InteractHold(PlayerController player)
    {
        var ev = RandomEvents.Instance;
        if (ev == null || dying) return;
        lastHold = Time.time;
        sendAcc += Time.deltaTime;
        if (sendAcc >= 0.25f)
        {
            ev.ExtinguishRpc(sendAcc);
            sendAcc = 0f;
        }
    }
}
