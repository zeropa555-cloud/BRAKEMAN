// ============================================================================
// BRAKEMAN: Son Sefer · CreatureAnimator.cs
// Mekanik: Yaratık animasyonu: kurt koşar ve saldırır, zombi cama asılıp yumruk atar.
// Neden:   Farklı yaratık tiplerini okunabilir yapmak için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Yaratık görünümü ve animasyonu.
///  - Kurt: hızlandıkça koşu hızlanır, vagona tutununca saldırıyormuş gibi sarsılır.
///  - Zombi: yürür / koşar, cama asılınca ve içerideyken sürekli yumruk atar, ölünce yere düşer.
/// Tür ağdan gelir (CreatureController.Kind); doğru model burada açılır.
/// </summary>
public class CreatureAnimator : MonoBehaviour
{
    public Animator animator;
    public Transform model;

    [Header("Türler")]
    public GameObject wolfModel;
    public GameObject[] zombieModels;

    CreatureController creature;
    Vector3 lastPos;
    float speed;
    Quaternion baseRot;
    bool kindApplied, zombie;
    float punchTimer;

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        creature = GetComponent<CreatureController>();
        lastPos = transform.position;
        if (model != null) baseRot = model.localRotation;
        if (zombieModels != null)
            foreach (var z in zombieModels) if (z != null) z.SetActive(false);
    }

    void ApplyKind()
    {
        if (creature == null || !creature.IsSpawned) return;
        kindApplied = true;
        zombie = creature.IsZombie;
        if (!zombie || zombieModels == null || zombieModels.Length == 0) { zombie = false; return; }
        if (wolfModel != null) wolfModel.SetActive(false);
        int pick = (int)(creature.NetworkObjectId % (ulong)zombieModels.Length);
        for (int i = 0; i < zombieModels.Length; i++)
            if (zombieModels[i] != null) zombieModels[i].SetActive(i == pick);
        animator = zombieModels[pick] != null ? zombieModels[pick].GetComponentInChildren<Animator>(true) : null;
        model = null; // zombi sarsılmaz, animasyonla vurur
    }

    void Update()
    {
        if (!kindApplied || (creature != null && creature.IsSpawned && creature.IsZombie != zombie)) ApplyKind();

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 d = transform.position - lastPos;
        lastPos = transform.position;
        d.z -= TrainBody.DeltaZ; // trene göre hız (trenle taşınma koşu sayılmasın)
        d.y = 0f;
        float v = d.magnitude / dt;
        if (v > 40f) v = 0f;
        speed = Mathf.Lerp(speed, v, 8f * dt);

        bool spawned = creature != null && creature.IsSpawned;
        bool attached = spawned && creature.IsAttached.Value;
        bool inside = spawned && (creature.IsInside.Value || creature.Striking.Value);   // pusudaki zombi oyuncuyu ısırırken de vurur
        bool dead = spawned && !creature.IsAlive;

        if (animator == null || animator.runtimeAnimatorController == null) return;

        if (zombie)
        {
            animator.SetFloat("Speed", attached || inside ? 0f : speed);
            animator.SetFloat("MoveMul", Mathf.Clamp(speed / 5f, 1f, 1.6f));
            animator.SetBool("Dead", dead);
            if ((attached || inside) && !dead)
            {
                punchTimer -= dt;
                if (punchTimer <= 0f)
                {
                    punchTimer = Random.Range(0.55f, 0.9f);
                    animator.SetTrigger("Punch");
                }
            }
            return;
        }

        // Kurt
        animator.SetFloat("Speed", attached ? 1f : speed);
        animator.SetFloat("AnimSpeed", attached ? 2.5f : Mathf.Clamp(speed / 1.6f, 0.6f, 3.5f));
        if (model != null)
        {
            if (attached)
            {
                float t = Time.time * 18f;
                model.localRotation = baseRot * Quaternion.Euler(Mathf.Sin(t) * 8f, Mathf.Sin(t * 0.7f) * 6f, Mathf.Cos(t * 1.3f) * 5f);
            }
            else model.localRotation = Quaternion.Slerp(model.localRotation, baseRot, 10f * dt);
        }
    }
}
