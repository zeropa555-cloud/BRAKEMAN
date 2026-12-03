// ============================================================================
// BRAKEMAN: Son Sefer · SiteFire.cs
// Mekanik: Yanan köy / enkaz ateşi: alev, duman, titreyen ışık; uzaktan söner.
// Neden:   Atmosfer için; performans nedeniyle mesafeye göre kapanır.
// ============================================================================

using UnityEngine;

/// <summary>
/// Yanan Köy / enkaz ateşi: alev + duman + titreyen ışık (görsel). Boyutu (scale) prefabda elle ayarlanabilir.
/// Dünya kaydığı için parçacıklar yerel uzayda kalır. Kamera uzaktaysa (120 m+) söner, yaklaşınca yanar.
/// </summary>
public class SiteFire : MonoBehaviour
{
    [Range(0.3f, 3f)] public float size = 1f;
    public bool smokeOnly;
    ParticleSystem flame, smoke, sparks;
    Light glow;
    float seed, baseI;
    bool built, on;

    void OnEnable() { seed = Random.value * 100f; }

    void Build()
    {
        var fx = TrainFx.Instance;
        if (fx == null) return;
        built = true;
        float s = size;
        if (!smokeOnly)
        {
            flame = fx.Emitter("Flame", transform, Vector3.zero, fx.GlowMat, 26f * s, new Vector2(0.5f, 1.0f), new Vector2(0.8f, 1.8f) * s,
                new Vector2(0.6f, 1.3f) * s, new Color(1f, 0.55f, 0.15f, 0.9f), new Color(1f, 0.3f, 0.05f, 0.8f), -0.15f, 12f);
            Local(flame, 0.5f * s);
            sparks = fx.Emitter("Embers", transform, Vector3.up * 0.4f * s, fx.GlowMat, 6f * s, new Vector2(1f, 2.2f), new Vector2(1.5f, 3f),
                new Vector2(0.04f, 0.09f), new Color(1f, 0.6f, 0.2f, 1f), new Color(1f, 0.35f, 0.1f, 1f), -0.05f, 25f);
            Local(sparks, 0.3f);
            var lgo = new GameObject("FireLight");
            lgo.transform.SetParent(transform, false);
            lgo.transform.localPosition = Vector3.up * 1.0f * s;
            glow = lgo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.55f, 0.22f);
            glow.range = 9f * s;
            glow.intensity = baseI = 2.2f * Mathf.Sqrt(s);
            glow.shadows = LightShadows.None;
        }
        smoke = fx.Emitter("Smoke", transform, Vector3.up * (smokeOnly ? 0.3f : 1.4f) * s, fx.SoftMat, 7f * s, new Vector2(4f, 7f), new Vector2(1.2f, 2.2f),
            new Vector2(1.6f, 2.8f) * s, new Color(0.13f, 0.12f, 0.11f, 0.55f), new Color(0.22f, 0.2f, 0.19f, 0.45f), -0.04f, 10f);
        Local(smoke, 0.6f * s);
    }

    static void Local(ParticleSystem ps, float radius)
    {
        var m = ps.main;
        m.simulationSpace = ParticleSystemSimulationSpace.Local;
        m.maxParticles = 120;
        var sh = ps.shape;
        sh.radius = radius;
    }

    void Update()
    {
        var cam = Camera.main;
        bool near = cam != null && (cam.transform.position - transform.position).sqrMagnitude < 120f * 120f;
        if (near && !built) Build();
        if (!built) return;
        if (near != on)
        {
            on = near;
            foreach (var ps in new[] { flame, smoke, sparks })
                if (ps != null) { if (on) ps.Play(); else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
            if (glow != null) glow.enabled = on;
        }
        if (on && glow != null)
            glow.intensity = baseI * (0.75f + 0.35f * Mathf.PerlinNoise(seed, Time.time * 6f));
    }
}
