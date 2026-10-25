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

        bool working = false, dead = false, carry = false;
        int punch = lastPunch, shoot = lastShoot;
        if (pc != null && pc.IsSpawned)
        {
            working = pc.IsWorking.Value;
            dead = pc.IsDead.Value;
            carry = pc.CarryingCoal.Value;
            punch = pc.PunchCount.Value;
            shoot = pc.ShootCount.Value;
        }
        else if (bot != null && bot.IsSpawned)
        {
            working = bot.Working.Value;
            carry = bot.Carrying.Value;
            shoot = bot.ShootCount.Value;
            punch = bot.PunchCount.Value;
        }
        if (punch != lastPunch) { lastPunch = punch; SetTriggerSafe(animator, "Punch"); }
        if (shoot != lastShoot) { lastShoot = shoot; SetTriggerSafe(animator, "Shoot"); }
        animator.SetBool("Working", working && speed < 0.6f);
        animator.SetBool("Dead", dead);
        animator.SetBool("Carry", carry);
    }
}
