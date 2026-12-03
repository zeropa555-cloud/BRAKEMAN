// ============================================================================
// BRAKEMAN: Son Sefer · MeleeWeapons.cs
// Mekanik: Yakın dövüş: yorgunken vuruş zayıflar (dayanıklılık bedeli).
// Neden:   Yakın dövüşü sınırsız spam yerine zamanlama gerektiren bir seçenek yapmak için.
// ============================================================================

using UnityEngine;

/// <summary>Yakın dövüş silahları: her rolün işine uygun bir aleti var, yumruk yedekte.</summary>
public enum MeleeKind : byte
{
    Yumruk,
    Kurek,       // Ateşçi: kömür küreği — geniş savuruş, birden çok yaratık
    Anahtar,     // Makinist: İngiliz anahtarı — ağır tek vuruş, sersemletir, tutunanı söker
    Levye,       // Makasçı: makas levyesi — en uzun menzil, iter
    Sungu,       // Nişancı: elde süngü — hızlı, ucuz
    SunguTufek,  // Nişancı: tüfeğe takılı süngü — uzun, güçlü dürtme
    Tava,        // Aşçı: döküm tava — sersemleten "bonk"
    Balta        // Herkes (tüccardan alınınca): yangın baltası — en ağır vuruş
}

public struct MeleeStats
{
    public float damage, range, cooldown, staminaCost;
    /// <summary>0 = tek hedef (nişan), &gt;0 = önündeki yayın açısı (derece).</summary>
    public float arc;
    public int maxTargets;
    public float stun;        // sersemletme süresi (sn)
    public bool knockOff;     // vagona tutunanı söküp atar
    public string name;

    public static MeleeStats Of(MeleeKind k)
    {
        switch (k)
        {
            case MeleeKind.Kurek:      return new MeleeStats { name = "Kömür Küreği",     damage = 16f, range = 2.7f, cooldown = 0.85f, staminaCost = 22f, arc = 75f, maxTargets = 3 };
            case MeleeKind.Anahtar:    return new MeleeStats { name = "İngiliz Anahtarı", damage = 26f, range = 2.3f, cooldown = 1.0f,  staminaCost = 26f, maxTargets = 1, stun = 1.4f, knockOff = true };
            case MeleeKind.Levye:      return new MeleeStats { name = "Makas Levyesi",    damage = 14f, range = 3.4f, cooldown = 0.65f, staminaCost = 16f, maxTargets = 1, knockOff = true };
            case MeleeKind.Sungu:      return new MeleeStats { name = "Süngü",            damage = 11f, range = 2.0f, cooldown = 0.35f, staminaCost = 9f,  maxTargets = 1 };
            case MeleeKind.SunguTufek: return new MeleeStats { name = "Tüfekte Süngü",    damage = 24f, range = 3.1f, cooldown = 0.8f,  staminaCost = 20f, maxTargets = 1, stun = 0.5f };
            case MeleeKind.Tava:       return new MeleeStats { name = "Döküm Tava",       damage = 15f, range = 2.3f, cooldown = 0.6f,  staminaCost = 14f, maxTargets = 1, stun = 1.0f };
            case MeleeKind.Balta:      return new MeleeStats { name = "Yangın Baltası",   damage = 32f, range = 2.6f, cooldown = 0.95f, staminaCost = 25f, maxTargets = 2, arc = 50f, knockOff = true };
            default:                   return new MeleeStats { name = "Yumruk",           damage = 8f,  range = 2.4f, cooldown = 0.45f, staminaCost = 7f,  maxTargets = 1 };
        }
    }

    /// <summary>Rolün aleti (Nişancı'nınki süngü; takılıysa tüfekle dürter).</summary>
    public static MeleeKind ForRole(PlayerRole r, bool bayonetOnRifle = false)
    {
        switch (r)
        {
            case PlayerRole.Atesci: return MeleeKind.Kurek;
            case PlayerRole.Makinist: return MeleeKind.Anahtar;
            case PlayerRole.Makasci: return MeleeKind.Levye;
            case PlayerRole.Nisanci: return bayonetOnRifle ? MeleeKind.SunguTufek : MeleeKind.Sungu;
            case PlayerRole.Asci: return MeleeKind.Tava;
            default: return MeleeKind.Yumruk;
        }
    }

    /// <summary>Rolün dayanıklılığı (stamina): Ateşçi en dayanıklısı, Nişancı en hafifi.</summary>
    public static float MaxStamina(PlayerRole r)
    {
        switch (r)
        {
            case PlayerRole.Atesci: return 125f;
            case PlayerRole.Makinist: return 110f;
            case PlayerRole.Makasci: return 105f;
            case PlayerRole.Nisanci: return 90f;
            case PlayerRole.Asci: return 100f;
            default: return 100f;
        }
    }

    /// <summary>
    /// Yorgunken vuruş zayıflar: dayanıklılık bedeli karşılanıyorsa tam güç, değilse
    /// kalan dayanıklılık oranında (en az %35). Ayrıca dayanıklılık yarının altındaysa biraz düşer.
    /// </summary>
    public static float Power(float stamina, float max, float cost)
    {
        float afford = cost <= 0f ? 1f : Mathf.Clamp01(stamina / cost);
        float p = Mathf.Lerp(0.35f, 1f, afford);
        float fatigue = Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(stamina / (max * 0.5f)));
        return Mathf.Clamp(p * fatigue, 0.3f, 1f);
    }
}
