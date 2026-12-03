// ============================================================================
// BRAKEMAN: Son Sefer · BulletFlight.cs
// Mekanik: Atış görseli: kurşun namludan hedefe ışık iziyle uçar.
// Neden:   Hasar sunucuda anında; bu sadece oyuncuya atışı göstermek için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Atış görseli: kurşun namludan çıkıp hedefe uçar (kısa ışık izi bırakır), varınca kaybolur.
/// Hasar zaten sunucuda anında hesaplanır; bu sadece görüntü. Trenle birlikte taşınır.
/// </summary>
public class BulletFlight : MonoBehaviour
{
    public Vector3 targetLocal;   // trenin ekseninde (ebeveyn tren) ya da dünyada
    public float speed = 140f;
    public bool spark;

    void Update()
    {
        Vector3 p = transform.localPosition;
        Vector3 to = targetLocal - p;
        float step = speed * Time.deltaTime;
        if (to.magnitude <= step)
        {
            transform.localPosition = targetLocal;
            if (spark) ShotFx.Spark(transform.position);
            var tr = GetComponentInChildren<TrailRenderer>();
            if (tr != null) { tr.transform.SetParent(transform.parent, true); tr.autodestruct = true; tr.emitting = false; }
            Destroy(gameObject);
            return;
        }
        transform.localPosition = p + to.normalized * step;
    }
}
