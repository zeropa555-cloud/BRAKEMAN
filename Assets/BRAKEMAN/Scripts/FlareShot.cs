// ============================================================================
// BRAKEMAN: Son Sefer · FlareShot.cs
// Mekanik: İşaret fişeği: kırmızı fişek yükselir, patlar, paraşütle süzülerek etrafı aydınlatır.
// Neden:   Karanlıkta yaratıkları görmek ve takıma işaret vermek için.
// ============================================================================

using UnityEngine;

/// <summary>
/// İşaret fişeğinin görüntüsü (her bilgisayarda yerel): kırmızı fişek dumanlı izle havaya yükselir,
/// tepede patlar (parlama + kıvılcım), sonra paraşütle yavaşça süzülerek etrafı kırmızıya boyar.
/// Yanarken sisi dağıtır (FogSystem FogClear'a bakar). Trenin biraz gerisinde kalarak takip eder.
/// </summary>
public class FlareShot : MonoBehaviour
{
    // --- ayarlar (elle değiştirilebilir) ---
    public static float LaunchSpeed = 24f;      // m/sn
    public static float RiseGravity = 13f;      // yükselirken (tepe ~20 m)
    public static float HangSeconds = 16f;      // paraşütle süzülme
    public static float FallSpeed = 1.1f;       // m/sn
    public static float HangLight = 420f;       // ışık şiddeti (yükseklik çok, büyük olmalı)
    public static float HangRange = 85f;
    public static float FollowTrain = 0.85f;    // trenin hızının bu kadarıyla gelir (geride kalır ama kaybolmaz)

    enum Phase { Rise, Hang, Fade }
    Phase phase;
    Vector3 vel;
    float t, hangT, fadeT, swaySeed;
    Light glow;
    Transform core;
    TrailRenderer streak, smoke;
    static Material coreMat;

    // sis dağıtma: aktif fişeklerin en güçlüsü
    static int clearFrame = -10;
    static float clearValue;
    public static float FogClear => Time.frameCount - clearFrame <= 2 ? clearValue : 0f;

    public static void Launch(Vector3 origin, Vector3 dir)
    {
        var go = new GameObject("FlareShot");
        go.transform.position = origin + dir * 0.6f;
        var f = go.AddComponent<FlareShot>();
        f.vel = dir.normalized * LaunchSpeed;
        f.swaySeed = Random.value * 10f;
        GameAudio.Play("gunshot", origin, 0.55f);
    }

    void Start()
    {
        // parlayan çekirdek
        var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(c.GetComponent<Collider>());
        c.transform.SetParent(transform, false);
        c.transform.localScale = Vector3.one * 0.35f;
        if (coreMat == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            coreMat = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            coreMat.SetColor("_BaseColor", new Color(4f, 0.9f, 0.6f, 1f));
        }
        var cr = c.GetComponent<Renderer>();
        cr.sharedMaterial = coreMat;
        cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        core = c.transform;

        glow = gameObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.18f, 0.1f);
        glow.range = 22f;
        glow.intensity = 25f;
        glow.shadows = LightShadows.None;

        var fx = TrainFx.Instance;
        // parlak kırmızı çizgi (yükselirken)
        streak = gameObject.AddComponent<TrailRenderer>();
        streak.time = 0.5f;
        streak.startWidth = 0.22f;
        streak.endWidth = 0f;
        streak.minVertexDistance = 0.1f;
        streak.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (fx != null) streak.sharedMaterial = fx.Spark;
        streak.colorGradient = Grad(new Color(1f, 0.85f, 0.6f), new Color(0.9f, 0.1f, 0.05f), 1f, 1f);

        // uzun duman izi (havada asılı kalır)
        var sgo = new GameObject("Smoke");
        sgo.transform.SetParent(transform, false);
        smoke = sgo.AddComponent<TrailRenderer>();
        smoke.time = 7f;
        smoke.startWidth = 0.35f;
        smoke.endWidth = 2.2f;
        smoke.minVertexDistance = 0.3f;
        smoke.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (fx != null) smoke.sharedMaterial = fx.SmokeMat;
        smoke.colorGradient = Grad(new Color(0.75f, 0.35f, 0.32f), new Color(0.45f, 0.42f, 0.42f), 0.55f, 0f);
    }

    static Gradient Grad(Color a, Color b, float alphaA, float alphaB)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                  new[] { new GradientAlphaKey(alphaA, 0f), new GradientAlphaKey(alphaB, 1f) });
        return g;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;
        Vector3 p = transform.position;
        p.z += TrainBody.DeltaZ * FollowTrain;   // tren uzaklaşırken geride kalmasın

        float clear = 0f;
        switch (phase)
        {
            case Phase.Rise:
                vel += Vector3.down * RiseGravity * dt;
                p += vel * dt;
                if (vel.y <= 1.5f || t > 2.2f) Pop(p);
                break;

            case Phase.Hang:
                hangT += dt;
                // paraşütle süzülür, rüzgârda sallanır
                p += new Vector3(Mathf.Sin(hangT * 0.7f + swaySeed) * 0.5f, -FallSpeed, Mathf.Cos(hangT * 0.5f + swaySeed) * 0.3f) * dt;
                if (p.y < 1.5f) p.y = 1.5f;
                float flick = 0.82f + 0.18f * Mathf.PerlinNoise(Time.time * 9f, swaySeed);
                glow.intensity = HangLight * flick;
                core.localScale = Vector3.one * (0.45f + 0.08f * flick);
                clear = Mathf.Clamp01(hangT / 1.5f);
                if (hangT >= HangSeconds) phase = Phase.Fade;
                break;

            case Phase.Fade:
                fadeT += dt;
                float k = 1f - Mathf.Clamp01(fadeT / 2.5f);
                p += Vector3.down * FallSpeed * 1.5f * dt;
                glow.intensity = HangLight * k * k;
                core.localScale = Vector3.one * 0.45f * k;
                clear = k;
                if (fadeT >= 2.5f) { if (smoke != null) { smoke.transform.SetParent(null, true); Destroy(smoke.gameObject, smoke.time); } Destroy(gameObject); }
                break;
        }
        transform.position = p;

        if (clear > 0f)
        {
            if (Time.frameCount != clearFrame) { clearFrame = Time.frameCount; clearValue = 0f; }
            clearValue = Mathf.Max(clearValue, clear);
        }
    }

    void Pop(Vector3 at)
    {
        phase = Phase.Hang;
        GameAudio.Play("gunshot", at, 0.8f);
        // büyük parlama: bir an her yer kırmızı-beyaz
        var f = new GameObject("FlarePop");
        f.transform.position = at;
        var l = f.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.55f, 0.45f);
        l.range = 140f;
        l.intensity = 1600f;
        l.shadows = LightShadows.None;
        f.AddComponent<FxLightFade>().duration = 0.6f;
        TrainFx.Instance?.Burst(at, 140, new Color(1f, 0.35f, 0.25f), new Color(1f, 0.85f, 0.6f), 14f, 1.6f, 0.35f);

        glow.range = HangRange;
        streak.time = 0.25f;
        streak.startWidth = 0.35f;
        var lp = PlayerController.Local;
        if (lp != null && (lp.transform.position - at).sqrMagnitude < 60f * 60f) lp.AddShake(0.12f);
    }
}
