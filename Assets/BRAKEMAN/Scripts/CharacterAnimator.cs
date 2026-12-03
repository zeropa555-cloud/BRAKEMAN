// ============================================================================
// BRAKEMAN: Son Sefer · CharacterAnimator.cs
// Mekanik: Oyuncu / bot görünümü ve animasyonu: her rolün kendi karakter modeli var (Makinist işçi,
//          Ateşçi kel adam, Makasçı işçi kadın, Nişancı asker).
// Neden:   Rolleri uzaktan tanınabilir yapmak için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Oyuncu / bot görünümü ve animasyonu. Her rolün kendi karakter modeli var
/// (Makinist işçi, Ateşçi kel adam, Makasçı işçi kadın, Nişancı asker; rolsüz = sivil).
/// Rol değişince doğru model açılır. Hız konum değişiminden hesaplanır (ağdaki herkes için çalışır).
/// </summary>
public class CharacterAnimator : MonoBehaviour
{
    [Tooltip("PlayerRole sırasıyla: None, Makinist, Atesci, Makasci, Nisanci")]
    public GameObject[] roleModels = new GameObject[5];
    public Animator animator;

    PlayerController pc;
    BotController bot;
    Vector3 lastPos;
    float speed;
    int lastPunch, lastShoot;
    int activeRole = -1;

    void Awake()
    {
        pc = GetComponent<PlayerController>();
        bot = GetComponent<BotController>();
        lastPos = transform.position;
    }

    PlayerRole CurrentRole()
    {
        if (bot != null) return bot.IsSpawned ? bot.Role.Value : PlayerRole.None;
        if (pc != null && pc.IsSpawned && RoleManager.Instance != null && RoleManager.Instance.IsSpawned)
            return RoleManager.Instance.RoleOf(pc.OwnerClientId);
        return PlayerRole.None;
    }

    void ShowRole(int r)
    {
        if (roleModels == null || roleModels.Length == 0) return;
        if (r < 0 || r >= roleModels.Length || roleModels[r] == null) r = 0;
        if (r == activeRole) return;
        activeRole = r;
        for (int i = 0; i < roleModels.Length; i++)
            if (roleModels[i] != null) roleModels[i].SetActive(i == r);
        if (roleModels[r] != null) animator = roleModels[r].GetComponentInChildren<Animator>(true);
    }

    static void SetTriggerSafe(Animator a, string name)
    {
        foreach (var p in a.parameters) if (p.name == name) { a.SetTrigger(name); return; }
    }

    void Update()
    {
        ShowRole((int)CurrentRole());
        if (animator == null || animator.runtimeAnimatorController == null || !animator.isActiveAndEnabled) return;

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 d = transform.position - lastPos;
        lastPos = transform.position;
        d.y = 0f;
        if (TrainBody.IsInTrainVolume(transform.position)) d.z -= TrainBody.DeltaZ; // trenle taşınma yürüme sayılmasın
        float v = d.magnitude / dt;
        if (v > 20f) v = 0f; // ışınlanma
        speed = Mathf.Lerp(speed, v, 6f * dt);
        animator.SetFloat("Speed", speed < 0.15f ? 0f : speed, 0.12f, dt);
        // koşu animasyonunun hızından hızlı gidiyorsa animasyonu da hızlandır (ayak kayması olmasın)
        animator.SetFloat("MoveMul", Mathf.Clamp(speed / 5f, 1f, 1.6f));

        bool working = false, dead = false, carry = false, crouch = false;
        int punch = lastPunch, shoot = lastShoot;
        if (pc != null && pc.IsSpawned)
        {
            working = pc.IsWorking.Value;
            dead = pc.IsDead.Value;
            carry = pc.CarryingCoal.Value || pc.CarryDish.Value != 0;
            crouch = pc.Crouching.Value;
            punch = pc.PunchCount.Value;
            shoot = pc.ShootCount.Value;
        }
        else if (bot != null && bot.IsSpawned)
        {
            working = bot.Working.Value;
            carry = bot.Carrying.Value || bot.CarryDish.Value != 0;
            shoot = bot.ShootCount.Value;
            punch = bot.PunchCount.Value;
        }
        if (punch != lastPunch) { lastPunch = punch; SetTriggerSafe(animator, "Punch"); }
        if (shoot != lastShoot) { lastShoot = shoot; SetTriggerSafe(animator, "Shoot"); }
        animator.SetBool("Working", working && speed < 0.6f);
        animator.SetBool("Dead", dead);
        animator.SetBool("Carry", carry);
        if (paramAnim != animator)
        {   // eski kontrolcüde "Crouch" yoksa uyarı yağmasın
            paramAnim = animator; hasCrouch = false;
            foreach (var p in animator.parameters) if (p.name == "Crouch") hasCrouch = true;
        }
        if (hasCrouch) animator.SetBool("Crouch", crouch && !dead);
    }

    Animator paramAnim;
    bool hasCrouch;

    // ---------------- Merdiven: tırmanma pozu (kodla) ----------------
    // Animasyon setinde tırmanma klibi yok: o anki duruşun üstüne kollar yukarıda, sırayla uzanır,
    // bacaklar basamaklara adım atar. Ayaklar IK kemiği olduğu için baldırla birlikte taşınır.
    GameObject climbModel;
    Transform uaL, uaR, laL, laR, ulL, ulR, llL, llR, ftL, ftR;
    float climbPhase, lastY, climbBlend;

    static Transform FindIn(Transform r, string n)
    {
        foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    static void Rot(Transform t, Vector3 axis, float deg)
    {
        if (t != null) t.rotation = Quaternion.AngleAxis(deg, axis) * t.rotation;
    }

    void LateUpdate()
    {
        bool climbing = false;
        if (pc != null && pc.IsSpawned) climbing = pc.Climbing.Value;
        else if (bot != null && bot.IsSpawned) climbing = bot.IsClimbing.Value;
        climbBlend = Mathf.MoveTowards(climbBlend, climbing ? 1f : 0f, Time.deltaTime * 6f);
        float dy = transform.position.y - lastY;
        lastY = transform.position.y;
        if (climbBlend <= 0.001f || activeRole < 0 || roleModels == null || activeRole >= roleModels.Length) return;
        var m = roleModels[activeRole];
        if (m == null) return;
        if (m != climbModel)
        {
            climbModel = m;
            var r = m.transform;
            uaL = FindIn(r, "UpperArm.L"); uaR = FindIn(r, "UpperArm.R");
            laL = FindIn(r, "LowerArm.L"); laR = FindIn(r, "LowerArm.R");
            ulL = FindIn(r, "UpperLeg.L"); ulR = FindIn(r, "UpperLeg.R");
            llL = FindIn(r, "LowerLeg.L"); llR = FindIn(r, "LowerLeg.R");
            ftL = FindIn(r, "Foot.L"); ftR = FindIn(r, "Foot.R");
        }
        if (Mathf.Abs(dy) < 0.5f) climbPhase += dy * 7f;            // tırmandıkça döngü ilerler
        float a = Mathf.Sin(climbPhase), b = -a, k = climbBlend;
        Vector3 right = transform.right;

        // ayak hedeflerinin baldıra göre yeri (kıvırmadan önce)
        bool fl = ftL != null && llL != null && !ftL.IsChildOf(llL), fr = ftR != null && llR != null && !ftR.IsChildOf(llR);
        Vector3 offL = fl ? llL.InverseTransformPoint(ftL.position) : Vector3.zero, offR = fr ? llR.InverseTransformPoint(ftR.position) : Vector3.zero;
        Quaternion rotL = fl ? Quaternion.Inverse(llL.rotation) * ftL.rotation : Quaternion.identity;
        Quaternion rotR = fr ? Quaternion.Inverse(llR.rotation) * ftR.rotation : Quaternion.identity;

        // kollar: öne-yukarı uzanır, sırayla bir üst basamağa
        Rot(uaL, right, -(140f + 22f * a) * k); Rot(laL, right, -(20f + 18f * b) * k);
        Rot(uaR, right, -(140f + 22f * b) * k); Rot(laR, right, -(20f + 18f * a) * k);
        // bacaklar: sırayla diz kaldırır
        float sl = Mathf.Max(0f, b), sr = Mathf.Max(0f, a);
        Rot(ulL, right, -(15f + 45f * sl) * k); Rot(llL, right, (20f + 55f * sl) * k);
        Rot(ulR, right, -(15f + 45f * sr) * k); Rot(llR, right, (20f + 55f * sr) * k);
        if (fl) ftL.SetPositionAndRotation(llL.TransformPoint(offL), llL.rotation * rotL);
        if (fr) ftR.SetPositionAndRotation(llR.TransformPoint(offR), llR.rotation * rotR);
    }
}
