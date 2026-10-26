using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Sisten gelen yaratık. Arkadan koşarak bir vagonun yanına yetişir, sıçrayıp tutunur
/// ve vagonu parçalar. Sunucuda çalışır; ölene kadar o vagonu hırpalar.
/// </summary>
public enum CreatureKind : byte { Kurt, Zombi }

public class CreatureController : NetworkBehaviour
{
    public static readonly List<CreatureController> All = new List<CreatureController>();

    enum State { Approach, Leap, Attached, Entering, Inside, Fleeing, Dying }

    public float maxHealth = 30f;
    public float runSpeed = 7.5f;
    public float damagePerSecond = 5f;
    public float leapTime = 0.5f;
    [Tooltip("Tutunduktan kaç sn sonra camdan içeri dalar (min-max).")]
    public Vector2 breakInTime = new Vector2(8f, 14f);
    [Tooltip("İçerideyken hasar çarpanı.")]
    public float insideDamageMultiplier = 2f;

    public readonly NetworkVariable<float> Health = new NetworkVariable<float>(30f);
    public readonly NetworkVariable<bool> IsAttached = new NetworkVariable<bool>();
    public readonly NetworkVariable<bool> IsInside = new NetworkVariable<bool>();
    public readonly NetworkVariable<bool> IsGiant = new NetworkVariable<bool>();
    /// <summary>Kurt koşar ve sıçrar; zombi daha yavaş ama dayanıklı, camı çabuk kırıp içeri girer.</summary>
    public readonly NetworkVariable<CreatureKind> Kind = new NetworkVariable<CreatureKind>();
    public bool IsZombie => Kind.Value == CreatureKind.Zombi;

    public const float GiantScale = 2.2f;

    /// <summary>Sunucu: işaret fişeği atılınca bu zamana kadar bütün yaratıklar yavaş (koşu, sıçrama, hasar yarı).</summary>
    public static float SlowUntil;
    static float Slow => Time.time < SlowUntil ? 0.5f : 1f;

    State state = State.Approach;
    int targetWagon = -1;
    float side = 1f;
    float attachZOffset;
    Vector3 leapFrom;
    float leapT;
    float dieTimer;
    float breakInTimer;
    float fleeTimer;

    public bool IsAlive => Health.Value > 0f;
    public int TargetWagon => targetWagon;

    /// <summary>Sunucu, Spawn'dan önce çağırır.</summary>
    public void Init(int wagon, float sideSign)
    {
        targetWagon = wagon;
        side = Mathf.Sign(sideSign);
        attachZOffset = Random.Range(-4f, 4f);
    }

    /// <summary>Sunucu, Spawn'dan önce: tavandan (tünelde) doğrudan vagona atlar.</summary>
    public void InitFromAbove(int wagon, float sideSign)
    {
        Init(wagon, sideSign);
        state = State.Leap;
        leapFrom = transform.position;
        leapT = 0f;
    }

    /// <summary>Sunucu, Spawn'dan önce: dev yaratık yap.</summary>
    public void MakeGiant()
    {
        pendingGiant = true;
        maxHealth = 220f;
        damagePerSecond = 9f;
        runSpeed = 6.5f;
        breakInTime = new Vector2(9999f, 9999f); // içeri sığmaz
    }

    /// <summary>Fişek: kaç ve kaybol.</summary>
    public void Flee()
    {
        if (!IsServer || state == State.Dying || state == State.Fleeing) return;
        state = State.Fleeing;
        fleeTimer = 3f;
        IsAttached.Value = false;
        IsInside.Value = false;
    }

    bool pendingGiant, pendingZombie;

    /// <summary>Sunucu, Spawn'dan önce: zombi yap.</summary>
    public void MakeZombie()
    {
        pendingZombie = true;
        maxHealth = 45f;
        runSpeed = 5.8f;
        damagePerSecond = 4f;
        leapTime = 0.7f;
        breakInTime = new Vector2(4f, 7f);   // camı hemen kırar
        insideDamageMultiplier = 2.5f;
    }
    bool sfxAttached, sfxDead;

    public override void OnNetworkSpawn()
    {
        All.Add(this);
        if (IsServer)
        {
            if (pendingGiant) IsGiant.Value = true;
            if (pendingZombie) Kind.Value = CreatureKind.Zombi;
            Health.Value = maxHealth;
        }
        ApplyKindShape();
        Kind.OnValueChanged += (_, __) => ApplyKindShape();
        GameAudio.Play("creature_growl", transform.position, IsGiant.Value || pendingGiant ? 1f : 0.6f);
        if (IsGiant.Value) transform.localScale = Vector3.one * GiantScale;
    }

    public override void OnNetworkDespawn()
    {
        All.Remove(this);
    }

    /// <summary>Zombi dik durur: çarpışma kapsülü dikey olsun (mermiler doğru yere isabet etsin).</summary>
    void ApplyKindShape()
    {
        var col = GetComponent<CapsuleCollider>();
        if (col == null) return;
        if (IsZombie)
        {
            col.direction = 1;
            col.center = new Vector3(0f, 0.92f, 0f);
            col.radius = 0.38f;
            col.height = 1.85f;
        }
    }

    void Update()
    {
        // Sesler (her bilgisayarda)
        if (IsSpawned)
        {
            if (IsAttached.Value && !sfxAttached) GameAudio.Play("creature_screech", transform.position, 0.9f);
            sfxAttached = IsAttached.Value;
            if (Health.Value <= 0f && !sfxDead) { sfxDead = true; GameAudio.Play("creature_death", transform.position); }
        }

        // Her bilgisayarda: ölünce küçülerek kaybol
        if (Health.Value <= 0f)
            transform.localScale = Vector3.MoveTowards(transform.localScale, Vector3.zero, 2.5f * Time.deltaTime);
        else if (IsGiant.Value && transform.localScale.x < GiantScale - 0.01f)
            transform.localScale = Vector3.one * GiantScale;

        if (!IsServer || !IsSpawned) return;
        float dt = Time.deltaTime;
        float sdt = dt * Slow;   // fişek ışığında ağırlaşırlar

        // Yaratıklar trenin peşinde / üstünde: trenle birlikte taşınır (kaçarken taşınmaz, geride kalır)
        if (state != State.Fleeing)
        {
            transform.position += new Vector3(0f, 0f, TrainBody.DeltaZ);
            leapFrom.z += TrainBody.DeltaZ; // sıçrama başlangıcı da trenle gitsin
        }

        if (state == State.Dying)
        {
            dieTimer -= dt;
            if (dieTimer <= 0f) NetworkObject.Despawn(true);
            return;
        }

        if (state == State.Fleeing)
        {
            // Dışarı ve geriye, sisin içine kaç
            Vector3 away = new Vector3(side * 1f, 0f, -1.2f).normalized;
            transform.position += away * runSpeed * 1.4f * dt;
            transform.position = new Vector3(transform.position.x, Mathf.MoveTowards(transform.position.y, 0f, 6f * dt), transform.position.z);
            transform.rotation = Quaternion.LookRotation(away);
            fleeTimer -= dt;
            if (fleeTimer <= 0f) NetworkObject.Despawn(true);
            return;
        }

        var td = TrainDamage.Instance;
        var tb = TrainBody.Instance;
        if (td == null || tb == null || tb.wagons == null)
        {
            Die();
            return;
        }

        // Hedef vagon gittiyse başka bir vagona geç
        if (!td.IsAlive(targetWagon))
        {
            int next = CreatureDirector.PickWagon(td, this);
            if (next < 0) { Die(); return; }
            targetWagon = next;
            attachZOffset = Random.Range(-4f, 4f);
            if (state == State.Attached || state == State.Inside || state == State.Entering)
            {
                state = State.Leap;
                leapFrom = transform.position;
                leapT = 0f;
                IsAttached.Value = false;
                IsInside.Value = false;
            }
        }

        float wagonZ = tb.wagons[targetWagon].transform.position.z;
        Vector3 attachPoint = IsGiant.Value
            ? new Vector3(side * 2.45f, 0.9f, wagonZ + Mathf.Clamp(attachZOffset, -3f, 3f))
            : IsZombie
                ? new Vector3(side * 1.8f, 0.95f, wagonZ + attachZOffset)   // pencereye asılı, kafası camda
                : new Vector3(side * 1.68f, 2.2f, wagonZ + attachZOffset);
        Vector3 insidePoint = new Vector3(side * 0.25f, 1.2f, wagonZ + Mathf.Clamp(attachZOffset, -4.3f, 4.3f));

        // sersemken: tutunuyorsa/içerideyse yerinde kalır ama zarar vermez, koşuyorsa durur
        if (stunTimer > 0f)
        {
            stunTimer -= dt;
            if (state == State.Attached) transform.position = attachPoint;
            else if (state == State.Inside) transform.position = insidePoint;
            if (state == State.Approach || state == State.Attached || state == State.Inside) return;
        }

        switch (state)
        {
            case State.Approach:
            {
                Vector3 ground = new Vector3(side * 3.2f, 0f, attachPoint.z);
                Vector3 to = ground - transform.position;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist < 1.2f)
                {
                    state = State.Leap;
                    leapFrom = transform.position;
                    leapT = 0f;
                    break;
                }
                Vector3 dir = to / dist;
                float speed = runSpeed * (Supplies.Has(UpgradeType.Projektor) ? 0.75f : 1f) * Slow;
                transform.position += dir * Mathf.Min(speed * dt, dist);
                transform.position = new Vector3(transform.position.x, 0f, transform.position.z);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 8f * dt);
                break;
            }
            case State.Leap:
            {
                leapT += sdt / leapTime;
                float t = Mathf.Clamp01(leapT);
                transform.position = Vector3.Lerp(leapFrom, attachPoint, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * (IsZombie ? 0.6f : 1.5f);
                Vector3 look = attachPoint - leapFrom; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
                if (t >= 1f)
                {
                    state = State.Attached;
                    IsAttached.Value = true;
                    breakInTimer = Random.Range(breakInTime.x, breakInTime.y);
                }
                break;
            }
            case State.Attached:
            {
                transform.position = attachPoint;
                transform.rotation = Quaternion.LookRotation(new Vector3(-side, 0f, 0f));
                td.Damage(targetWagon, damagePerSecond * sdt);

                breakInTimer -= sdt;
                if (breakInTimer <= 0f)
                {
                    state = State.Entering; // camı kırıp içeri dal
                    leapFrom = transform.position;
                    leapT = 0f;
                }
                break;
            }
            case State.Entering:
            {
                leapT += dt / 0.6f;
                float t = Mathf.Clamp01(leapT);
                transform.position = Vector3.Lerp(leapFrom, insidePoint, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.4f;
                transform.rotation = Quaternion.LookRotation(new Vector3(-side, 0f, 0f));
                if (t >= 1f)
                {
                    state = State.Inside;
                    IsInside.Value = true;
                    RoleManager.Instance?.Announce($"Yaratık {targetWagon + 1}. vagona girdi! İçeriden vurun!");
                }
                break;
            }
            case State.Inside:
            {
                transform.position = insidePoint;
                td.Damage(targetWagon, damagePerSecond * insideDamageMultiplier * sdt);
                break;
            }
        }
    }

    float stunTimer;

    /// <summary>Sersemlet: bir süre vagona zarar veremez, camı kıramaz.</summary>
    public void Stun(float seconds)
    {
        if (!IsServer || state == State.Dying) return;
        stunTimer = Mathf.Max(stunTimer, seconds);
    }

    /// <summary>Vagona tutunan yaratığı söküp yere atar (dev olan sökülmez, içeridekini etkilemez).</summary>
    public void KnockOff()
    {
        if (!IsServer || IsGiant.Value || state != State.Attached) return;
        state = State.Approach;
        IsAttached.Value = false;
        transform.position = new Vector3(side * 3.6f, 0f, transform.position.z - 1.5f);
        stunTimer = Mathf.Max(stunTimer, 0.8f);
    }

    public void TakeDamage(float amount)
    {
        if (!IsServer || state == State.Dying) return;
        float h = Health.Value - amount;
        if (h <= 0f) Die();
        else Health.Value = h;
    }

    void Die()
    {
        if (state == State.Dying) return;
        state = State.Dying;
        dieTimer = 0.6f;
        Health.Value = 0f;
        IsAttached.Value = false;
        IsInside.Value = false;
    }
}
