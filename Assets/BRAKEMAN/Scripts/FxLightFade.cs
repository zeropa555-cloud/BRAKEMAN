// ============================================================================
// BRAKEMAN: Son Sefer · FxLightFade.cs
// Mekanik: Kısa parlama: ışık hızla söner, istenirse titreyerek.
// Neden:   Kopma ve kıvılcım efektlerinde tekrar kullanılan küçük yardımcı.
// ============================================================================

using UnityEngine;

/// <summary>Kısa parlama: ışık hızla söner (kopma, kıvılcım). İstenirse titreyerek.</summary>
public class FxLightFade : MonoBehaviour
{
    public float duration = 0.4f;
    public float flicker = 0.35f;
    Light l;
    float start, t;

    void Start()
    {
        l = GetComponent<Light>();
        if (l != null) start = l.intensity;
    }

    void Update()
    {
        t += Time.deltaTime;
        if (l == null) return;
        float k = 1f - Mathf.Clamp01(t / duration);
        float f = 1f - flicker + flicker * Mathf.PerlinNoise(Time.time * 40f, 0.3f);
        l.intensity = start * k * k * f;
        if (t >= duration) Destroy(gameObject);
    }
}
