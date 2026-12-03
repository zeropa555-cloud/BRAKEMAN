// ============================================================================
// BRAKEMAN: Son Sefer · Interactable.cs
// Mekanik: Etkileşilebilir nesnelerin temel sınıfı: yakınlık alanı ve bakış açısı toleransı.
// Neden:   Tüm [E] etkileşimlerini aynı kurallarla çalıştırmak; büyük nesnelere kolay erişim.
// ============================================================================

using UnityEngine;

/// <summary>E tuşuyla etkileşime girilebilen her şeyin temeli.</summary>
public abstract class Interactable : MonoBehaviour
{
    public abstract string GetPrompt(PlayerController player);
    public abstract void Interact(PlayerController player);

    /// <summary>Nişan yardımının genişliği (derece). Büyük, sık kullanılan şeylerde (kömürlük, ocak) geniş tutulur.</summary>
    public virtual float AssistAngle => 0f;

    /// <summary>
    /// Yakınlık alanı (metre). 0'dan büyükse: oyuncu bu kadar yakındayken ve aşağı yukarı ona bakarken
    /// arada ne olursa olsun seçilir (kömürlük gibi büyük, her yerinden E basılabilmesi gereken şeyler).
    /// </summary>
    public virtual float ProximityRadius => 0f;

    public static readonly System.Collections.Generic.List<Interactable> Proximity = new System.Collections.Generic.List<Interactable>();

    protected virtual void OnEnable() { if (ProximityRadius > 0f) Proximity.Add(this); }
    protected virtual void OnDisable() { Proximity.Remove(this); }

    /// <summary>Q tuşu (isteğe bağlı).</summary>
    public virtual void InteractSecondary(PlayerController player)
    {
    }

    /// <summary>E basılı tutulduğu sürece her kare çağrılır (isteğe bağlı).</summary>
    public virtual void InteractHold(PlayerController player)
    {
    }
}
