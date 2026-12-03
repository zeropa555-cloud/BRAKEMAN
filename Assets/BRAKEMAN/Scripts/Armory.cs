// ============================================================================
// BRAKEMAN: Son Sefer · Armory.cs
// Mekanik: Nişancının tüfeği: şarjör, yedek mermi, ateş ve doldurma; atış sunucuda hesaplanır.
// Neden:   Hile ve senkron hatasını önlemek için hasar sunucuda; oyuncuya anında tepki yerelde.
// ============================================================================

using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Nişancının tüfeği: şarjör, yedek mermi, ateş ve doldurma. Atış sunucuda hesaplanır.
/// </summary>
public class Armory : NetworkBehaviour
{
    public static Armory Instance { get; private set; }

    public int magSize = 6;
    /// <summary>Geliştirmelerle birlikte gerçek değerler (tüfek atölyede güçlenir).</summary>
    public int MagSize => magSize + (Supplies.Has(UpgradeType.UzunSarjor) ? 4 : 0);
    public float Damage => damage * (Supplies.Has(UpgradeType.NamluFreni) ? 1.45f : 1f);
    public float FireInterval => fireInterval * (Supplies.Has(UpgradeType.NamluFreni) ? 0.8f : 1f);
    public float Range => range + (Supplies.Has(UpgradeType.Durbun) ? 50f : 0f);
    public float ReloadTime => reloadTime * (Supplies.Has(UpgradeType.UzunSarjor) ? 0.75f : 1f);
    public int startReserve = 24;
    public int maxReserve = 48;
    public int crateAmount = 12;
    public float damage = 15f;
    public float fireInterval = 0.35f;
    public float reloadTime = 1.8f;
    public float range = 90f;

    public readonly NetworkVariable<int> Mag = new NetworkVariable<int>(6);
    public readonly NetworkVariable<int> Reserve = new NetworkVariable<int>(24);
    public readonly NetworkVariable<float> ReloadLeft = new NetworkVariable<float>(0f);

    [Header("Mermi görüntüsü (Blender: ammo.py)")]
    public GameObject bulletModel;
    public GameObject casingModel;
    /// <summary>Doldururken eldeki fişek (kurşun + kovan birleşik görünüm için kurşun).</summary>
    public GameObject Bullet => bulletModel;

    [Header("Fişek")]
    public int maxFlares = 3;
    public float flareRadius = 30f;
    public float flarePause = 10f;
    public readonly NetworkVariable<int> Flares = new NetworkVariable<int>(3);

    [Header("Yakın dövüş (herkes)")]
    public float meleeDamage = 8f;
    public float meleeRange = 2.8f;
    public float meleeCooldown = 0.5f;
    readonly Dictionary<ulong, float> nextMelee = new Dictionary<ulong, float>();
    float nextFlare;

    float nextFire;

    public bool Reloading => ReloadLeft.Value > 0f;
    public bool CanFire => Mag.Value > 0 && !Reloading && Time.time >= nextFire;

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer)
        {
            Mag.Value = magSize;
            Reserve.Value = startReserve;
            ReloadLeft.Value = 0f;
            Flares.Value = maxFlares;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
    }

    float lastReload;

    void Update()
    {
        // Doldurma sesi (yerel Nişancı)
        if (ReloadLeft.Value > 0f && lastReload <= 0f && RoleManager.LocalRole == PlayerRole.Nisanci) GameAudio.Play2D("reload", 0.8f);
        lastReload = ReloadLeft.Value;

        if (!IsServer || !IsSpawned || ReloadLeft.Value <= 0f) return;
        float left = ReloadLeft.Value - Time.deltaTime;
        if (left <= 0f)
        {
            int take = Mathf.Min(MagSize - Mag.Value, Reserve.Value);
            Mag.Value += take;
            Reserve.Value -= take;
            ReloadLeft.Value = 0f;
        }
        else ReloadLeft.Value = left;
    }

    // ---------------- Sunucu işlemleri (oyuncu + bot) ----------------

    public bool Shoot(Vector3 origin, Vector3 dir)
    {
        if (!IsServer || !CanFire) return false;
        nextFire = Time.time + FireInterval;
        Mag.Value--;
        RunStats.Add(PlayerRole.Nisanci, RunStats.Stat.Shot);

        dir.Normalize();
        Vector3 end = origin + dir * Range;
        bool hitCreature = false;
        if (Physics.Raycast(origin, dir, out var hit, Range, ~0, QueryTriggerInteraction.Ignore))
        {
            end = hit.point;
            var c = hit.collider.GetComponentInParent<CreatureController>();
            if (c != null)
            {
                c.TakeDamage(Damage, PlayerRole.Nisanci);
                hitCreature = true;
            }
        }
        ShotFxRpc(TrainBody.ToLocal(origin), TrainBody.ToLocal(end), hitCreature);

        if (Mag.Value == 0) StartReload();
        return true;
    }

    public void StartReload()
    {
        if (!IsServer || Reloading || Mag.Value >= MagSize || Reserve.Value <= 0) return;
        ReloadLeft.Value = ReloadTime;
    }

    public bool TakeAmmo()
    {
        if (!IsServer) return false;
        bool any = false;
        if (Reserve.Value < maxReserve)
        {
            Reserve.Value = Mathf.Min(maxReserve, Reserve.Value + crateAmount);
            any = true;
        }
        if (Flares.Value < maxFlares)
        {
            Flares.Value++;
            any = true;
        }
        return any;
    }

    [Header("İşaret fişeği")]
    [Tooltip("Fişek atılınca yaratıklar ve sis bu kadar saniye yavaşlar.")]
    public float flareSlowSeconds = 15f;
    [Tooltip("Sis bu kadar metre geri itilir.")]
    public float flareFogPush = 35f;

    /// <summary>Bu noktanın üstünde trenin tavanı var mı (vagon / kabin içi)? Fişek sadece açıkta atılır.</summary>
    public static bool UnderRoof(Vector3 head)
    {
        var tb = TrainBody.Instance;
        int n = Physics.RaycastNonAlloc(head + Vector3.up * 0.05f, Vector3.up, roofBuf, 4f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = roofBuf[i].collider;
            if (c is CharacterController || c.GetComponentInParent<CreatureController>() != null) continue;
            if (tb == null || c.transform.IsChildOf(tb.transform)) return true;
        }
        return false;
    }
    static readonly RaycastHit[] roofBuf = new RaycastHit[8];

    /// <summary>
    /// İşaret fişeği (havaya): çevredeki yaratıklar sise kaçar, hepsi bir süre yavaşlar, sis geri itilir
    /// ve yavaşlar, bir süre yeni yaratık gelmez. Görüntüyü her bilgisayar kendisi çizer (FlareShot).
    /// </summary>
    public bool FireFlare(Vector3 origin, Vector3 dir)
    {
        if (!IsServer || Flares.Value <= 0 || Time.time < nextFlare) return false;
        nextFlare = Time.time + 2.5f;
        Flares.Value--;

        // her zaman havaya: yatay bileşen az
        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        dir = (flat.normalized * 0.32f + Vector3.up).normalized;

        int scared = 0;
        foreach (var c in CreatureController.All.ToArray())
        {
            if (c == null || !c.IsAlive || c.IsGiant.Value) continue;
            Vector3 cp = c.transform.position;
            float dist = new Vector2(cp.x - origin.x, cp.z - origin.z).magnitude;
            float radius = c.IsAttached.Value || c.IsInside.Value ? 14f : flareRadius + 10f;
            if (dist < radius) { c.Flee(); scared++; }
        }
        CreatureController.SlowUntil = Time.time + flareSlowSeconds;
        CreatureDirector.Instance?.Pause(flarePause);
        FogSystem.Instance?.Repel(flareFogPush, flareSlowSeconds);
        FlareFxRpc(TrainBody.ToLocal(origin), dir);
        RoleManager.Instance?.Announce(scared > 0
            ? $"Fişek! {scared} yaratık kaçtı — sis geriledi, hepsi {flareSlowSeconds:0} sn yavaş."
            : $"Fişek! Sis geriledi, yaratıklar {flareSlowSeconds:0} sn yavaş.");
        return true;
    }

    /// <summary>Yakın dövüş (yumruk) — eski çağrı, botlar için.</summary>
    public bool Melee(Vector3 origin, Vector3 dir, ulong who) => Melee(origin, dir, who, MeleeKind.Yumruk, 1f);

    static readonly Collider[] meleeBuf = new Collider[32];

    /// <summary>
    /// Yakın dövüş: rolün aleti (kürek geniş yay çizer, anahtar sersemletip söker, levye uzun...).
    /// power = dayanıklılığa göre vuruş gücü (0.3..1), istemci hesaplar.
    /// </summary>
    public bool Melee(Vector3 origin, Vector3 dir, ulong who, MeleeKind kind, float power)
    {
        if (!IsServer) return false;
        var st = MeleeStats.Of(kind);
        power = Mathf.Clamp(power, 0.3f, 1f);
        if (nextMelee.TryGetValue(who, out float t) && Time.time < t) return false;
        nextMelee[who] = Time.time + st.cooldown * 0.75f; // istemci zaten bekletiyor; gecikme payı
        dir = dir.normalized;

        var hits = new List<(CreatureController c, Vector3 p, float d)>();
        if (st.arc > 0f)
        {
            // geniş savuruş: önündeki yaydaki yaratıklar (en yakından)
            int n = Physics.OverlapSphereNonAlloc(origin, st.range + 0.6f, meleeBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = meleeBuf[i].GetComponentInParent<CreatureController>();
                if (c == null || !c.IsAlive) continue;
                bool dup = false;
                foreach (var h in hits) if (h.c == c) { dup = true; break; }
                if (dup) continue;
                Vector3 p = meleeBuf[i].ClosestPoint(origin);
                Vector3 to = p - origin;
                float d = to.magnitude;
                if (d > st.range) continue;
                Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up);
                if (d > 0.3f && Vector3.Angle(Vector3.ProjectOnPlane(dir, Vector3.up), flat) > st.arc * 0.5f) continue;
                hits.Add((c, p, d));
            }
            hits.Sort((a, b) => a.d.CompareTo(b.d));
            if (hits.Count > st.maxTargets) hits.RemoveRange(st.maxTargets, hits.Count - st.maxTargets);
        }
        else if (Physics.SphereCast(origin, 0.22f, dir, out var hit, st.range, ~0, QueryTriggerInteraction.Ignore))
        {
            var c = hit.collider.GetComponentInParent<CreatureController>();
            if (c != null && c.IsAlive) hits.Add((c, hit.point, hit.distance));
        }

        foreach (var h in hits)
        {
            h.c.TakeDamage(st.damage * power, RunStats.RoleOf(who));
            if (st.stun > 0f) h.c.Stun(st.stun * power);
            if (st.knockOff && power > 0.6f) h.c.KnockOff();
            SparkFxRpc(TrainBody.ToLocal(h.p));
        }
        return hits.Count > 0;
    }

    // ---------------- Oyuncu RPC'leri ----------------

    [Rpc(SendTo.Server)]
    public void FireRpc(Vector3 origin, Vector3 dir, RpcParams rpcParams = default)
    {
        origin = TrainBody.ToWorld(origin); // istemci trenin ekseninde gönderir (gecikmede tren ilerlemiş olur)
        ulong id = rpcParams.Receive.SenderClientId;
        if (!RoleManager.CanAct(id, PlayerRole.Nisanci)) return;
        var pc = PlayerController.FindByClient(id);
        if (pc == null || (pc.transform.position - origin).sqrMagnitude > 9f) return; // basit doğrulama
        Shoot(origin, dir);
    }

    [Rpc(SendTo.Server)]
    public void FlareRpc(Vector3 origin, Vector3 dir, RpcParams rpcParams = default)
    {
        origin = TrainBody.ToWorld(origin); // istemci trenin ekseninde gönderir (gecikmede tren ilerlemiş olur)
        ulong id = rpcParams.Receive.SenderClientId;
        if (!RoleManager.CanAct(id, PlayerRole.Nisanci)) return;
        var pc = PlayerController.FindByClient(id);
        if (pc == null || (pc.transform.position - origin).sqrMagnitude > 9f) return;
        if (UnderRoof(pc.transform.position + Vector3.up * 1.6f)) return;   // içeride fişek yok
        FireFlare(origin, dir);
    }

    [Rpc(SendTo.Server)]
    public void MeleeRpc(Vector3 origin, Vector3 dir, byte kind, float power, RpcParams rpcParams = default)
    {
        origin = TrainBody.ToWorld(origin); // istemci trenin ekseninde gönderir (gecikmede tren ilerlemiş olur)
        if (!RoleManager.IsPlaying) return;
        ulong id = rpcParams.Receive.SenderClientId;
        var pc = PlayerController.FindByClient(id);
        if (pc == null || (pc.transform.position - origin).sqrMagnitude > 9f) return;
        var k = (MeleeKind)kind;
        // sadece kendi rolünün aleti ya da yumruk
        var role = RoleManager.Instance != null ? RoleManager.Instance.RoleOf(id) : PlayerRole.None;
        if (k != MeleeKind.Yumruk && !(k == MeleeKind.Balta && Economy.HasAxe) && k != MeleeStats.ForRole(role, k == MeleeKind.SunguTufek)) k = MeleeKind.Yumruk;
        Melee(origin, dir, id, k, power);
    }

    [Rpc(SendTo.Everyone)]
    void FlareFxRpc(Vector3 localOrigin, Vector3 dir) => FlareShot.Launch(TrainBody.ToWorld(localOrigin), dir);

    [Rpc(SendTo.Everyone)]
    void SparkFxRpc(Vector3 localPoint) => ShotFx.Spark(TrainBody.ToWorld(localPoint));

    [Rpc(SendTo.Server)]
    public void ReloadRpc(RpcParams rpcParams = default)
    {
        if (RoleManager.CanAct(rpcParams.Receive.SenderClientId, PlayerRole.Nisanci)) StartReload();
    }

    [Rpc(SendTo.Server)]
    public void TakeAmmoRpc(RpcParams rpcParams = default)
    {
        if (RoleManager.CanAct(rpcParams.Receive.SenderClientId, PlayerRole.Nisanci)) TakeAmmo();
    }

    [Rpc(SendTo.Everyone)]
    void ShotFxRpc(Vector3 from, Vector3 to, bool hit)
    {
        ShotFx.Spawn(TrainBody.ToWorld(from), TrainBody.ToWorld(to), hit);
    }
}

/// <summary>Atış efekti: kısa iz çizgisi + namlu ışığı.</summary>
public static class ShotFx
{
    static Material tracerMat, hitMat;

    public static void Spawn(Vector3 from, Vector3 to, bool hit)
    {
        GameAudio.Play("gunshot", from);
        EnsureMaterials();
        Vector3 start = from + (to - from).normalized * 0.6f;
        // kendi atışın: iz tüfeğin namlusundan başlar; kovanı levye atar (PlayerController)
        bool localShot = false;
        var lpc = PlayerController.Local;
        if (lpc != null && lpc.playerCamera != null && (lpc.playerCamera.transform.position - from).sqrMagnitude < 0.6f
            && lpc.TryGetMuzzle(out var mz))
        {
            start = mz;
            localShot = true;
        }
        Vector3 delta = to - start;
        float len = delta.magnitude;
        var ar = Armory.Instance;
        if (len > 0.05f)
        {
            // uçan kurşun + kısa ışık izi (hedefe varınca kıvılcım)
            GameObject b;
            if (ar != null && ar.bulletModel != null) b = Object.Instantiate(ar.bulletModel);
            else
            {
                b = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                b.transform.localScale = new Vector3(0.012f, 0.02f, 0.012f);
            }
            foreach (var c in b.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var r in b.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            b.name = "Bullet";
            b.transform.position = start;
            b.transform.rotation = Quaternion.LookRotation(delta);
            if (ar != null && ar.bulletModel != null) b.transform.localScale = Vector3.one * 2.5f; // uçarken seçilsin
            var trail = b.AddComponent<TrailRenderer>();
            trail.sharedMaterial = tracerMat;
            trail.time = 0.06f;
            trail.startWidth = 0.022f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.05f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            RideTrain(b.transform);
            var fl = b.AddComponent<BulletFlight>();
            fl.targetLocal = b.transform.parent != null ? b.transform.parent.InverseTransformPoint(to) : to;
            fl.speed = 140f;
            fl.spark = hit;
            Object.Destroy(b, 2f);
        }

        // boş kovan sağa fırlar (başkalarının atışı; kendi atışında levye çekilince)
        Vector3 fwd = (to - from).sqrMagnitude > 0.001f ? (to - from).normalized : Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
        if (!localShot) EjectCasing(from + fwd * 0.35f + right * 0.14f - Vector3.up * 0.12f, right, fwd, 1.6f);

        var flash = new GameObject("MuzzleFlash");
        flash.transform.position = start;
        var l = flash.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 6f;
        l.intensity = 4f;
        l.color = new Color(1f, 0.8f, 0.45f);
        RideTrain(flash.transform);
        Object.Destroy(flash, 0.06f);
        SpawnHitOnly(to, hit, len);
    }

    static void SpawnHitOnly(Vector3 to, bool hit, float len)
    {
        if (hit && len <= 0.05f) Spark(to);
    }

    /// <summary>Boş kovan fırlat (sağa-yukarı, dönerek).</summary>
    public static void EjectCasing(Vector3 pos, Vector3 right, Vector3 fwd, float scale)
    {
        var ar = Armory.Instance;
        if (ar == null || ar.casingModel == null) return;
        var cs = Object.Instantiate(ar.casingModel);
        cs.name = "Casing";
        foreach (var c in cs.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
        foreach (var r in cs.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        cs.transform.position = pos;
        cs.transform.rotation = Quaternion.LookRotation(right) * Quaternion.Euler(Random.Range(-20f, 20f), 0f, 0f);
        cs.transform.localScale = Vector3.one * scale;
        RideTrain(cs.transform);
        var cf = cs.AddComponent<CasingFx>();
        Vector3 v = right * Random.Range(1.4f, 2.0f) + Vector3.up * Random.Range(1.6f, 2.2f) - fwd * 0.3f;
        cf.velocity = cs.transform.parent != null ? cs.transform.parent.InverseTransformVector(v) : v;
        cf.spin = new Vector3(Random.Range(600f, 1100f), Random.Range(-300f, 300f), 0f);
    }

    /// <summary>
    /// Atış izi / kıvılcım trenle birlikte gitsin: dünya sabit kalırsa hareket eden trende
    /// iz bir anda geriye kayıyor ve mermi nişan alınan yerden arkaya gidiyormuş gibi görünüyordu.
    /// </summary>
    static void RideTrain(Transform t)
    {
        var tb = TrainBody.Instance;
        if (tb != null) t.SetParent(tb.transform, true);
    }

    public static void Spark(Vector3 at)
    {
        GameAudio.Play("melee_hit", at);
        EnsureMaterials();
        var spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.Destroy(spark.GetComponent<Collider>());
        spark.transform.position = at;
        spark.transform.localScale = Vector3.one * 0.3f;
        spark.GetComponent<Renderer>().sharedMaterial = hitMat;
        RideTrain(spark.transform);
        Object.Destroy(spark, 0.12f);
    }

    /// <summary>Namlu parlaması (kısa, renkli ışık).</summary>
    public static void MuzzleFlash(Vector3 at, Color color, float intensity)
    {
        var go = new GameObject("MuzzleFlash");
        go.transform.position = at;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 8f;
        l.intensity = intensity;
        l.color = color;
        l.shadows = LightShadows.None;
        RideTrain(go.transform);
        go.AddComponent<FxLightFade>().duration = 0.15f;
    }

    public static void Flare(Vector3 at)
    {
        GameAudio.Play("flare", at);
        EnsureMaterials();
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.Destroy(go.GetComponent<Collider>());
        go.name = "Flare";
        go.transform.position = at;
        go.transform.localScale = Vector3.one * 0.35f;
        go.GetComponent<Renderer>().sharedMaterial = hitMat;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.25f, 0.15f);
        l.range = 28f;
        l.intensity = 6f;
        go.AddComponent<GroundDrift>();
        Object.Destroy(go, 12f);
    }

    static void EnsureMaterials()
    {
        if (tracerMat != null) return;
        Material src = null;
        var tb = TrainBody.Instance;
        if (tb != null)
        {
            var r = tb.GetComponentInChildren<Renderer>();
            if (r != null) src = r.sharedMaterial;
        }
        if (src == null) src = new Material(Shader.Find("Universal Render Pipeline/Lit"));

        tracerMat = new Material(src);
        tracerMat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.5f));
        tracerMat.EnableKeyword("_EMISSION");
        tracerMat.SetColor("_EmissionColor", new Color(4f, 3f, 1.5f));

        hitMat = new Material(src);
        hitMat.SetColor("_BaseColor", new Color(0.6f, 0.05f, 0.05f));
        hitMat.EnableKeyword("_EMISSION");
        hitMat.SetColor("_EmissionColor", new Color(2.5f, 0.2f, 0.1f));
    }
}

