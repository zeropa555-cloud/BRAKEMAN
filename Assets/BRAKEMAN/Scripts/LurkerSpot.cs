// ============================================================================
// BRAKEMAN: Son Sefer · LurkerSpot.cs
// Mekanik: Yağma yerleşiminde pusu noktası: tren varınca şansa göre bir zombi bekler.
// Neden:   Yağmaya risk eklemek için; yeri ve şansı prefabda ayarlanır.
// ============================================================================

using UnityEngine;

/// <summary>
/// Yağma yerleşiminde bir binanın içindeki pusu noktası. Tren yerleşime varınca burada (şansa göre)
/// bir zombi bekler; yaklaşan oyuncuyu kovalar. Yerini / yönünü / şansını prefabda elle ayarlayabilirsin.
/// </summary>
public class LurkerSpot : MonoBehaviour
{
    [Range(0f, 1f)] [Tooltip("Bu noktada zombi olma ihtimali (sefer ilerledikçe biraz artar).")]
    public float chance = 0.8f;

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.4f, 0.9f, 0.3f, 0.8f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.9f, 0.45f);
        Gizmos.DrawLine(transform.position + Vector3.up * 0.9f, transform.position + Vector3.up * 0.9f + transform.forward * 0.8f);
    }
}
