// ============================================================================
// BRAKEMAN: Son Sefer · PhotoFx.cs
// Mekanik: Fotoğraf modu filtreleri: renk ayarı, kenar karartması, film greni, bulanıklık.
// Neden:   Oyuncuların paylaşılabilir görüntüler alması için.
// ============================================================================

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// FOTOĞRAF MODU filtreleri: kodla kurulan global bir URP Volume (sadece fotoğraf modunda açık).
/// Renk ayarı, kenar karartması, film greni, renk kayması ve (isteğe bağlı) arka plan bulanıklığı.
/// </summary>
public static class PhotoFx
{
    public static readonly string[] Names = { "Normal", "Sinematik", "Siyah-Beyaz", "Eski Fotoğraf", "Soğuk Sis", "Kâbus", "Canlı" };
    public static int Filter { get; private set; }
    public static bool Blur { get; private set; }

    static Volume vol;
    static ColorAdjustments ca;
    static Vignette vig;
    static FilmGrain grain;
    static ChromaticAberration chrom;
    static DepthOfField dof;

    static void Ensure()
    {
        if (vol != null) return;
        var go = new GameObject("PhotoFxVolume");
        Object.DontDestroyOnLoad(go);
        vol = go.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 1000f;
        vol.weight = 0f;
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        p.name = "PhotoFx";
        ca = p.Add<ColorAdjustments>(true);
        vig = p.Add<Vignette>(true);
        grain = p.Add<FilmGrain>(true);
        chrom = p.Add<ChromaticAberration>(true);
        dof = p.Add<DepthOfField>(true);
        dof.mode.value = DepthOfFieldMode.Bokeh;
        dof.focalLength.value = 60f;
        dof.aperture.value = 2.8f;
        vol.sharedProfile = p;
    }

    public static void SetActive(bool on)
    {
        Ensure();
        vol.weight = on ? 1f : 0f;
        vol.enabled = on;
        if (on) Apply(Filter);
    }

    public static void Next(int dir) => Apply((Filter + dir + Names.Length) % Names.Length);

    public static void ToggleBlur()
    {
        Blur = !Blur;
        Apply(Filter);
    }

    /// <summary>Odak uzaklığı (ekranın ortasına bakılan nesne).</summary>
    public static void Focus(float meters)
    {
        if (dof == null) return;
        dof.focusDistance.value = Mathf.Lerp(dof.focusDistance.value, Mathf.Clamp(meters, 0.5f, 200f), 0.25f);
    }

    public static void Apply(int f)
    {
        Ensure();
        Filter = Mathf.Clamp(f, 0, Names.Length - 1);
        // varsayılan (Normal)
        float exp = 0f, con = 0f, sat = 0f, vI = 0f, gI = 0f, chI = 0f;
        Color filt = Color.white, vCol = Color.black;
        var gType = FilmGrainLookup.Medium1;
        switch (Filter)
        {
            case 1: con = 18f; sat = -8f; filt = new Color(1f, 0.95f, 0.88f); vI = 0.36f; gI = 0.15f; break;            // sinematik
            case 2: con = 28f; sat = -100f; vI = 0.42f; gI = 0.38f; break;                                              // siyah-beyaz
            case 3: exp = 0.2f; con = -6f; sat = -100f; filt = new Color(1f, 0.84f, 0.6f); vI = 0.52f; gI = 0.7f; gType = FilmGrainLookup.Large01; break; // eski fotoğraf
            case 4: con = 12f; sat = -35f; filt = new Color(0.8f, 0.92f, 1.06f); vI = 0.3f; gI = 0.1f; break;           // soğuk sis
            case 5: con = 32f; sat = -45f; filt = new Color(1f, 0.55f, 0.5f); vI = 0.58f; vCol = new Color(0.18f, 0f, 0f); gI = 0.42f; chI = 0.7f; break; // kâbus
            case 6: exp = 0.25f; con = 14f; sat = 32f; vI = 0.18f; break;                                                // canlı
        }
        ca.postExposure.value = exp;
        ca.contrast.value = con;
        ca.saturation.value = sat;
        ca.colorFilter.value = filt;
        ca.hueShift.value = 0f;
        vig.intensity.value = vI;
        vig.color.value = vCol;
        vig.smoothness.value = 0.45f;
        grain.type.value = gType;
        grain.intensity.value = gI;
        grain.response.value = 0.8f;
        chrom.intensity.value = chI;
        dof.active = Blur;
    }
}
