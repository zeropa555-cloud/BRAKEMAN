// ============================================================================
// BRAKEMAN: Son Sefer · CasingFx.cs
// Mekanik: Boş kovan: fırlar, döner, vagona çarpıp seker.
// Neden:   Atışa ağırlık katmak; fizik motoru kullanmadan trende kaymasın diye.
// ============================================================================

using UnityEngine;

/// <summary>
/// Boş kovan: tüfeğin yanından fırlar, dönerek düşer, yere/vagona çarpıp seker ve bir süre sonra kaybolur.
/// Fizik motoru kullanmaz (hareket eden trende kaymasın diye trenin ekseninde basit hesap).
/// </summary>
public class CasingFx : MonoBehaviour
{
    public Vector3 velocity;      // ebeveynin (trenin) ekseninde
    public Vector3 spin;
    float life = 4f;
    int bounces;
    bool resting;

    void Update()
    {
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { Destroy(gameObject); return; }
        if (life < 0.5f) transform.localScale *= 1f - dt * 4f;
        if (resting) return;

        velocity += Vector3.down * 9.8f * dt;
        Vector3 move = velocity * dt;
        Vector3 wp = transform.position;
        Vector3 wmove = transform.parent != null ? transform.parent.TransformVector(move) : move;
        if (Physics.Raycast(wp, wmove.normalized, out var hit, wmove.magnitude + 0.01f, ~0, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<PlayerController>() == null)
        {
            transform.position = hit.point + hit.normal * 0.006f;
            Vector3 n = transform.parent != null ? transform.parent.InverseTransformDirection(hit.normal) : hit.normal;
            velocity = Vector3.Reflect(velocity, n) * 0.35f;
            spin *= 0.4f;
            bounces++;
            if (bounces == 1) GameAudio.Play("casing", transform.position, 0.35f);
            if (bounces >= 3 || velocity.magnitude < 0.4f) resting = true;
            return;
        }
        transform.localPosition += move;
        transform.Rotate(spin * dt, Space.Self);
    }
}
