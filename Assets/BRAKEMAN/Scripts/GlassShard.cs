// ============================================================================
// BRAKEMAN: Son Sefer · GlassShard.cs
// Mekanik: Uçuşan cam kırığı: düşer, döner, kaybolur (trenin ekseninde).
// Neden:   Fizik motoru kullanmadan hareket eden trende doğru davranan efekt için.
// ============================================================================

using UnityEngine;

/// <summary>Uçuşan cam kırığı: düşer, döner, kaybolur (trenin ekseninde hareket eder).</summary>
public class GlassShard : MonoBehaviour
{
    public Vector3 velocity;
    float life = 1.4f;
    Vector3 spin;

    void Start() => spin = Random.insideUnitSphere * 540f;

    void Update()
    {
        float dt = Time.deltaTime;
        velocity += Physics.gravity * dt;
        transform.localPosition += (transform.parent != null ? transform.parent.InverseTransformVector(velocity) : velocity) * dt;
        transform.Rotate(spin * dt, Space.Self);
        life -= dt;
        if (life < 0.4f) transform.localScale *= 1f - dt * 2.5f;
        if (life <= 0f) Destroy(gameObject);
    }
}
