// ============================================================================
// BRAKEMAN: Son Sefer · CreatureController.cs
// Mekanik: Sisten gelen yaratık: arkadan koşup vagona tutunur ve parçalar; sunucuda çalışır.
// Neden:   Vagonları savunma ihtiyacı yaratmak için.
// ============================================================================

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
    /// <summary>Pusudaki zombi oyuncuya vuruyor (animasyon için).</summary>
    public readonly NetworkVariable<bool> Striking = new NetworkVariable<bool>();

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

        // Yaratıklar trenin peşinde / üstünde: trenle birlikte taşınır (kaçarken taşınmaz, geride kalır).
        // Pusudaki zombi yere (yerleşime) aittir: taşınmaz.
        if (state != State.Fleeing && !isLurker)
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

        if (isLurker)
        {
            LurkerUpdate(dt, sdt);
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

    public void TakeDamage(float amount, PlayerRole by = PlayerRole.None, bool turret = false)
    {
        if (!IsServer || state == State.Dying) return;
        if (isLurker && !awake)
        {
            var p = FindPrey(40f, false);
            if (p != null) Wake(p);
        }
        float h = Health.Value - amount;
        if (h <= 0f) { RunStats.Kill(by, turret); Die(); }
        else Health.Value = h;
    }

    void Die()
    {
        if (state == State.Dying) return;
        if (IsServer && isLurker) Striking.Value = false;
        state = State.Dying;
        dieTimer = 0.6f;
        Health.Value = 0f;
        IsAttached.Value = false;
        IsInside.Value = false;
    }

    // =====================================================================
    // PUSUDAKİ ZOMBİ: yağma yerleşimindeki bir binanın içinde bekler. Biri içeri girer ya da çok yaklaşırsa
    // uyanır (hırlar), kapıdan geçerek kovalar, yetişince ısırır. Trene binene saldırmaz; tren gidince kaybolur.
    // =====================================================================
    bool isLurker, awake;
    public bool IsLurker => isLurker;
    /// <summary>Taret bunu hedef almasın: uyumuyor ya da hâlâ bir binanın içinde.</summary>
    public bool TurretIgnores => isLurker && (!awake || LootZone.EnclosedAt(transform.position) != null);
    PlayerController lurkTarget;
    Vector3 home;
    float scanT, lookT, idleYaw, strikeT, retargetT;
    const float LurkSpeed = 3.3f, BiteDamage = 26f, BiteEvery = 1.3f;

    /// <summary>Sunucu, Spawn'dan önce: pusudaki zombi yap.</summary>
    public void MakeLurker()
    {
        MakeZombie();
        isLurker = true;
        maxHealth = 55f;
        home = transform.position;
        idleYaw = transform.eulerAngles.y;
        scanT = Random.Range(0f, 0.3f);
    }

    /// <summary>Bu binada (bölgede) yaşayan pusudaki zombi var mı (botlar oraya girmesin).</summary>
    public static bool LurkerIn(LootZone z)
    {
        if (z == null) return false;
        foreach (var c in All)
            if (c != null && c.isLurker && c.IsAlive && z.Contains(c.transform.position)) return true;
        return false;
    }

    PlayerController FindPrey(float radius, bool dormant)
    {
        PlayerController best = null;
        float bd = radius;
        var myZone = dormant ? LootZone.EnclosedAt(transform.position) : null;
        foreach (var p in PlayerController.All)
        {
            if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
            Vector3 pp = p.transform.position;
            if (TrainBody.IsInTrainVolume(pp)) continue;          // trendekine ulaşamaz
            if (Mathf.Abs(pp.y - transform.position.y) > 2.5f) continue;
            Vector3 d = pp - transform.position; d.y = 0f;
            float dist = d.magnitude;
            if (dormant)
            {
                // uyurken: aynı binaya giren (10 m) ya da burnunun dibine gelen (4.5 m) uyandırır
                bool same = myZone != null && myZone.Contains(pp);
                if (!(dist < 4.5f || (same && dist < 10f))) continue;
            }
            if (dist < bd) { bd = dist; best = p; }
        }
        return best;
    }

    void Wake(PlayerController p)
    {
        awake = true;
        lurkTarget = p;
        strikeT = 0.6f;
        GrowlRpc();
        var z = LootZone.EnclosedAt(transform.position);
        if (z != null) RoleManager.Instance?.Announce($"{z.zoneName}: içeride zombi var!");
    }

    [Rpc(SendTo.Everyone)]
    void GrowlRpc() => GameAudio.Play("creature_growl", transform.position, 0.9f);

    void LurkerUpdate(float dt, float sdt)
    {
        // tren yerleşimden uzaklaştıysa kaybol
        var tb = TrainBody.Instance;
        if (tb != null && tb.RearWorldZ - transform.position.z > 90f) { NetworkObject.Despawn(true); return; }

        if (stunTimer > 0f)
        {
            stunTimer -= dt;
            if (Striking.Value) Striking.Value = false;
            return;
        }

        if (!awake)
        {
            // uyuklar: arada kafasını çevirir, yavaşça döner
            lookT -= dt;
            if (lookT <= 0f) { lookT = Random.Range(2.5f, 6f); idleYaw += Random.Range(-70f, 70f); }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, idleYaw, 0f), 40f * dt);
            scanT -= dt;
            if (scanT <= 0f)
            {
                scanT = 0.25f;
                var p = FindPrey(10f, true);
                if (p != null) Wake(p);
            }
            return;
        }

        // hedef: en yakın (trende olmayan) oyuncu
        retargetT -= dt;
        if (retargetT <= 0f || lurkTarget == null || lurkTarget.IsDead.Value || TrainBody.IsInTrainVolume(lurkTarget.transform.position))
        {
            retargetT = 0.6f;
            lurkTarget = FindPrey(30f, false);
        }
        if (lurkTarget == null)
        {
            if (Striking.Value) Striking.Value = false;
            return;   // kimse yok: olduğu yerde bekler (tren gidince kaybolur)
        }

        Vector3 tp = lurkTarget.transform.position;
        Vector3 flat = tp - transform.position; flat.y = 0f;
        if (flat.magnitude < 1.3f)
        {
            if (!Striking.Value) Striking.Value = true;
            if (flat.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 10f * dt);
            strikeT -= sdt;
            if (strikeT <= 0f)
            {
                strikeT = BiteEvery;
                lurkTarget.ZombieHitRpc(BiteDamage, transform.position);
            }
            return;
        }
        if (Striking.Value) Striking.Value = false;
        strikeT = Mathf.Min(strikeT, 0.45f);

        Vector3 wp = LurkWaypoint(transform.position, tp);
        Vector3 to = wp - transform.position; to.y = 0f;
        float dist = to.magnitude;
        if (dist > 0.01f)
        {
            Vector3 dir = to / dist;
            transform.position += dir * Mathf.Min(LurkSpeed * Slow * dt, dist);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 8f * dt);
        }
        // yerleşimin zemini düz (avlu / bina tabanı / peron aynı yükseklikte)
        var pos = transform.position;
        transform.position = new Vector3(pos.x, home.y, pos.z);
    }

    /// <summary>Duvarın içinden geçme: binadan kapıdan çık / gir (botların yol mantığıyla aynı).</summary>
    static Vector3 LurkWaypoint(Vector3 p, Vector3 t)
    {
        var zp = LootZone.EnclosedAt(p);
        var zt = LootZone.EnclosedAt(t);
        if (zp != zt)
        {
            if (zp != null)
            {
                Vector3 lp = zp.transform.InverseTransformPoint(p);
                return Mathf.Abs(lp.z) > 0.45f && lp.x > -zp.size.x * 0.5f + 0.5f ? zp.DoorInside : zp.DoorOutside;
            }
            if (zt != null)
            {
                Vector3 lp = zt.transform.InverseTransformPoint(p);
                return Mathf.Abs(lp.z) > 0.45f || lp.x < -zt.size.x * 0.5f - 1.3f ? zt.DoorOutside : zt.DoorInside;
            }
        }
        return t;
    }
}
