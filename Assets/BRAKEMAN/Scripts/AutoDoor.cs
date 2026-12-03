// ============================================================================
// BRAKEMAN: Son Sefer · AutoDoor.cs
// Mekanik: Kendiliğinden açılan sürgülü kapı; sadece görsel.
// Neden:   Vagonlar arası geçişi akıcı yapmak için; kimseyi engellemez.
// ============================================================================

using UnityEngine;

/// <summary>
/// Kendiliğinden açılan sürgülü kapı (iki kanat). Oyuncu, bot ya da yaratık yaklaşınca açılır.
/// Sadece görsel: çarpışması yok, kimseyi engellemez. Herkeste yerel çalışır.
/// </summary>
public class AutoDoor : MonoBehaviour
{
    public Transform leftPanel, rightPanel;
    [Tooltip("Kanatların kayma ekseni (yerel).")]
    public Vector3 slideAxis = Vector3.forward;
    public float openDistance = 0.5f;
    public float triggerRadius = 2.3f;

    Vector3 leftBase, rightBase;
    float t, check;
    bool wantOpen, wasOpen;

    void Start()
    {
        if (leftPanel != null) leftBase = leftPanel.localPosition;
        if (rightPanel != null) rightBase = rightPanel.localPosition;
    }

    void Update()
    {
        check -= Time.deltaTime;
        if (check <= 0f)
        {
            check = 0.1f;
            wantOpen = AnyoneNear();
        }
        t = Mathf.MoveTowards(t, wantOpen ? 1f : 0f, Time.deltaTime * 3.5f);
        float e = t * t * (3f - 2f * t);
        if (leftPanel != null) leftPanel.localPosition = leftBase - slideAxis * openDistance * e;
        if (rightPanel != null) rightPanel.localPosition = rightBase + slideAxis * openDistance * e;

        if (wantOpen != wasOpen && Time.timeSinceLevelLoad > 2f)
            GameAudio.Play("lever", transform.position, 0.12f);
        wasOpen = wantOpen;
    }

    bool AnyoneNear()
    {
        Vector3 me = transform.position;
        float r2 = triggerRadius * triggerRadius;
        foreach (var cc in CharacterCollision.All)
            if (cc != null && (cc.transform.position + Vector3.up - me).sqrMagnitude < r2) return true;
        var local = PlayerController.Local;
        if (local != null && (local.transform.position + Vector3.up - me).sqrMagnitude < r2) return true;
        foreach (var c in CreatureController.All)
            if (c != null && c.IsAlive && (c.transform.position - me).sqrMagnitude < r2) return true;
        return false;
    }
}
