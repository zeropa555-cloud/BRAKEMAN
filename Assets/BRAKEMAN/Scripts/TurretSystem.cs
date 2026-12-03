// ============================================================================
// BRAKEMAN: Son Sefer · TurretSystem.cs
// Mekanik: Çatı taretleri: silahçıdan alınan kitle kurulur, geliştirilir; yaratıklara kendiliğinden
//          ateş eder.
// Neden:   Takım büyüdükçe savunmayı ölçeklemek ve paraya bir kullanım alanı vermek için.
// ============================================================================

using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Bir vagon çatısındaki taretin durumu (seviye 0 = yok).</summary>
public struct TurretState : INetworkSerializable, IEquatable<TurretState>
{
    public byte level;
    public float hp;
    public ulong target;   // hedef yaratığın NetworkObjectId'si (0 = yok)

    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref level); s.SerializeValue(ref hp); s.SerializeValue(ref target);
    }

    public bool Equals(TurretState o) => level == o.level && hp == o.hp && target == o.target;
}

/// <summary>
/// Çatı taretleri. Silahçıdan "taret kiti" alınır, Makasçı vagon çatısındaki taret yerine kurar (E basılı tut),
/// "geliştirme kiti" ile seviyesini yükseltir (Q). Taret yaratıklara kendiliğinden ateş eder; her atışta ve
/// vagonuna tutunan yaratıklardan yıpranır, bozulursa durur — Ateşçi ya da Makasçı tamir eder (E basılı tut).
///  Seviye 1: tek namlu · Seviye 2: çift namlu (daha uzun menzil) · Seviye 3: döner çok namlu + projektör
/// Vagon yıkılır / koparsa taret de gider. TrainNet prefabında durur (sunucu yönetir).
/// </summary>
[GenerateSerializationForType(typeof(TurretState))]
public class TurretSystem : NetworkBehaviour
{
    public static TurretSystem Instance { get; private set; }

    [Header("Modeller (Blender: turret.py)")]
    public GameObject baseModel;
    public GameObject headL1, headL2, headL3, spinL3;

    public const int MaxLevel = 3;
    public const float MaxHp = 100f;

    public NetworkList<TurretState> Turrets = new NetworkList<TurretState>();
    public readonly NetworkVariable<int> Kits = new NetworkVariable<int>();
    public readonly NetworkVariable<int> UpgradeKits = new NetworkVariable<int>();

    float[] fireTimer = new float[0];
    bool[] warnedBroken = new bool[0];

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer)
        {
            Turrets.Clear();
            for (int i = 0; i < TrainDamage.WagonCount; i++) Turrets.Add(new TurretState { level = 0, hp = MaxHp, target = 0 });
            Kits.Value = 0;
            UpgradeKits.Value = 0;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
        ClearVisuals();
    }

    // ================= seviyelere göre =================
    public static float Range(int lv) => lv >= 3 ? 30f : lv == 2 ? 26f : 21f;
    public static float Interval(int lv) => lv >= 3 ? 0.14f : lv == 2 ? 0.42f : 0.75f;
    public static float Damage(int lv) => lv >= 3 ? 4.5f : lv == 2 ? 8f : 7f;
    public static float Wear(int lv) => lv >= 3 ? 0.18f : lv == 2 ? 0.35f : 0.45f;
    public static string LevelName(int lv) => lv >= 3 ? "Döner namlu" : lv == 2 ? "Çift namlu" : "Tek namlu";

    public TurretState Get(int i) => i >= 0 && i < Turrets.Count ? Turrets[i] : default;

    static bool CanRepairRole(PlayerRole r) => r == PlayerRole.Atesci || r == PlayerRole.Makasci;

    // ================= Sunucu =================

    void Update()
    {
        UpdateLocal();
        if (!IsServer || !IsSpawned || !RoleManager.IsPlaying) return;
        int n = Turrets.Count;
        if (fireTimer.Length != n) { fireTimer = new float[n]; warnedBroken = new bool[n]; }
        var td = TrainDamage.Instance;
        float dt = Time.deltaTime;

        for (int i = 0; i < n; i++)
        {
            var s = Turrets[i];
            if (s.level == 0) continue;
            var mount = TurretMount.ForWagon(i);
            if (mount == null || (td != null && !td.IsAlive(i)))
            {
                // vagon gitti: taret de gitti
                Turrets[i] = new TurretState { level = 0, hp = MaxHp, target = 0 };
                continue;
            }

            // vagonuna tutunan yaratıklar tareti hırpalar
            float hp = s.hp;
            foreach (var c in CreatureController.All)
                if (c != null && c.IsAlive && c.IsAttached.Value && c.TargetWagon == i) hp -= 1.2f * dt;

            ulong target = 0;
            if (hp > 0f)
            {
                CreatureController best = null;
                float bestScore = float.MaxValue;
                Vector3 mp = mount.transform.position + Vector3.up * 0.5f;
                float range = Range(s.level);
                foreach (var c in CreatureController.All)
                {
                    if (c == null || !c.IsAlive || !c.IsSpawned || c.TurretIgnores) continue;   // binadaki pusu zombisi oyuncuların işi
                    float d = Vector3.Distance(c.transform.position, mp);
                    if (d > range) continue;
                    // önce kendi vagonuna tutunan, sonra en yakın
                    float score = d - (c.IsAttached.Value && c.TargetWagon == i ? 20f : 0f) - (c.IsGiant.Value ? 5f : 0f);
                    if (score < bestScore) { bestScore = score; best = c; }
                }
                if (best != null)
                {
                    target = best.NetworkObjectId;
                    fireTimer[i] -= dt;
                    if (fireTimer[i] <= 0f)
                    {
                        fireTimer[i] = Interval(s.level);
                        Vector3 aim = best.transform.position + Vector3.up * (best.IsGiant.Value ? 1.6f : 0.8f);
                        best.TakeDamage(Damage(s.level), PlayerRole.None, true);
                        hp -= Wear(s.level);
                        ShotRpc(i, TrainBody.ToLocal(aim));
                    }
                }
            }

            if (hp <= 0f && !warnedBroken[i])
            {
                warnedBroken[i] = true;
                RoleManager.Instance?.Announce($"{i + 1}. vagonun tareti bozuldu! Ateşçi ya da Makasçı tamir etsin.");
            }
            if (hp > 30f) warnedBroken[i] = false;

            hp = Mathf.Clamp(hp, 0f, MaxHp);
            if (Mathf.Abs(hp - s.hp) > 0.01f || target != s.target)
                Turrets[i] = new TurretState { level = s.level, hp = hp, target = target };
        }
    }

    // ---------------- istekler ----------------

    bool Near(ulong client, int mount, out PlayerController pc)
    {
        pc = PlayerController.FindByClient(client);
        var m = TurretMount.ForWagon(mount);
        return pc != null && m != null && (pc.transform.position - m.transform.position).sqrMagnitude < 4f * 4f;
    }

    [Rpc(SendTo.Server)]
    public void InstallRpc(int mount, RpcParams p = default)
    {
        ulong id = p.Receive.SenderClientId;
        if (!RoleManager.CanAct(id, PlayerRole.Makasci) || !Near(id, mount, out _)) return;
        Install(mount);
    }

    [Rpc(SendTo.Server)]
    public void UpgradeRpc(int mount, RpcParams p = default)
    {
        ulong id = p.Receive.SenderClientId;
        if (!RoleManager.CanAct(id, PlayerRole.Makasci) || !Near(id, mount, out _)) return;
        Upgrade(mount);
    }

    [Rpc(SendTo.Server)]
    public void RepairRpc(int mount, float seconds, RpcParams p = default)
    {
        ulong id = p.Receive.SenderClientId;
        var rm = RoleManager.Instance;
        if (rm == null || !RoleManager.IsPlaying || !CanRepairRole(rm.RoleOf(id)) || !Near(id, mount, out _)) return;
        Repair(mount, Mathf.Clamp(seconds, 0f, 0.5f));
    }

    /// <summary>Sunucu (bot da kullanır).</summary>
    public bool Install(int mount)
    {
        if (!IsServer || mount < 0 || mount >= Turrets.Count || Kits.Value <= 0 || Turrets[mount].level != 0) return false;
        var td = TrainDamage.Instance;
        if (td != null && !td.IsAlive(mount)) return false;
        Kits.Value--;
        Turrets[mount] = new TurretState { level = 1, hp = MaxHp, target = 0 };
        RoleManager.Instance?.Announce($"{mount + 1}. vagonun çatısına taret kuruldu!");
        return true;
    }

    public bool Upgrade(int mount)
    {
        if (!IsServer || mount < 0 || mount >= Turrets.Count || UpgradeKits.Value <= 0) return false;
        var s = Turrets[mount];
        if (s.level == 0 || s.level >= MaxLevel) return false;
        UpgradeKits.Value--;
        Turrets[mount] = new TurretState { level = (byte)(s.level + 1), hp = MaxHp, target = s.target };
        RoleManager.Instance?.Announce($"{mount + 1}. vagonun tareti geliştirildi: {LevelName(s.level + 1)}!");
        return true;
    }

    public void Repair(int mount, float seconds)
    {
        if (!IsServer || mount < 0 || mount >= Turrets.Count) return;
        var s = Turrets[mount];
        if (s.level == 0 || s.hp >= MaxHp) return;
        s.hp = Mathf.Min(MaxHp, s.hp + 22f * seconds);   // ~4.5 sn'de baştan sona
        Turrets[mount] = s;
    }

    [Rpc(SendTo.Everyone)]
    void ShotRpc(int mount, Vector3 localAim)
    {
        var v = mount >= 0 && mount < views.Length ? views[mount] : null;
        if (v == null || v.head == null) return;
        Vector3 aim = TrainBody.ToWorld(localAim);
        int lv = Get(mount).level;
        Vector3 muzzle;
        if (lv >= 3) muzzle = v.head.TransformPoint(new Vector3(0f, 0.17f, 1.0f));
        else if (lv == 2) { v.alt = !v.alt; muzzle = v.head.TransformPoint(new Vector3(v.alt ? 0.09f : -0.09f, 0.15f, 0.9f)); }
        else muzzle = v.head.TransformPoint(new Vector3(0f, 0.15f, 0.85f));
        ShotFx.Spawn(muzzle, aim, true);
        v.kick = 1f;
        v.spinSpeed = 1f;
    }

    // ================= Yerel görüntü =================

    class View
    {
        public int level = -1;
        public GameObject baseGo;
        public Transform head, spin;
        public float yaw, pitch, kick, spinSpeed;
        public bool alt;
        public ParticleSystem smoke;
        public Light lamp;
    }

    View[] views = new View[0];

    GameObject Head(int lv) => lv >= 3 ? headL3 : lv == 2 ? headL2 : headL1;

    void UpdateLocal()
    {
        if (!IsSpawned) return;
        int n = Turrets.Count;
        if (views.Length != n) { ClearVisuals(); views = new View[n]; for (int i = 0; i < n; i++) views[i] = new View(); }
        bool playing = RoleManager.IsPlaying;
        float dt = Time.deltaTime;

        for (int i = 0; i < n; i++)
        {
            var mount = TurretMount.ForWagon(i);
            var s = Turrets[i];
            var v = views[i];
            int lv = playing && mount != null ? s.level : 0;
            if (lv != v.level) Rebuild(v, mount, lv);
            if (lv == 0 || v.head == null) continue;

            bool broken = s.hp <= 0f;
            // hedefe dön (yoksa geriye, sise bak)
            float wantYaw = 180f, wantPitch = 6f;
            if (!broken && s.target != 0 && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(s.target, out var no) && no != null)
            {
                Vector3 to = no.transform.position + Vector3.up * 0.8f - v.head.parent.position;
                Vector3 local = v.head.parent.InverseTransformDirection(to);
                wantYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                wantPitch = -Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            }
            if (broken) wantPitch = 22f;   // bozuk: namlu aşağı sarkar
            float turn = lv >= 3 ? 260f : lv == 2 ? 200f : 150f;
            v.yaw = Mathf.MoveTowardsAngle(v.yaw, wantYaw, turn * dt);
            v.pitch = Mathf.MoveTowards(v.pitch, Mathf.Clamp(wantPitch, -35f, 25f), turn * 0.6f * dt);
            v.kick = Mathf.MoveTowards(v.kick, 0f, dt * 8f);
            v.head.localRotation = Quaternion.Euler(v.pitch - v.kick * 3f, v.yaw, 0f);
            v.head.localPosition = new Vector3(0f, 0.36f, 0f) - v.head.localRotation * Vector3.forward * (v.kick * 0.04f);
            if (v.spin != null)
            {
                v.spinSpeed = Mathf.MoveTowards(v.spinSpeed, 0f, dt * 1.2f);
                v.spin.Rotate(0f, 0f, 1400f * v.spinSpeed * dt, Space.Self);
            }
            if (v.smoke != null) { var em = v.smoke.emission; em.rateOverTime = broken ? 14f : s.hp < 35f ? 4f : 0f; }
            if (v.lamp != null) v.lamp.enabled = !broken;
        }
    }

    void Rebuild(View v, TurretMount mount, int lv)
    {
        if (v.baseGo != null) Destroy(v.baseGo);
        v.baseGo = null; v.head = null; v.spin = null; v.smoke = null; v.lamp = null;
        v.level = lv;
        if (lv == 0 || mount == null) return;
        var root = new GameObject("Turret");
        root.transform.SetParent(mount.transform, false);
        v.baseGo = root;
        Make(baseModel, root.transform, Vector3.zero, PrimitiveType.Cylinder, new Vector3(0.9f, 0.18f, 0.9f));
        var pivot = new GameObject("Head").transform;
        pivot.SetParent(root.transform, false);
        pivot.localPosition = new Vector3(0f, 0.36f, 0f);
        Make(Head(lv), pivot, Vector3.zero, PrimitiveType.Cube, new Vector3(0.35f, 0.25f, 0.5f));
        v.head = pivot;
        v.yaw = 180f;
        if (lv >= 3)
        {
            var sp = new GameObject("Spin").transform;
            sp.SetParent(pivot, false);
            sp.localPosition = new Vector3(0f, 0.17f, 0.3f);
            Make(spinL3, sp, Vector3.zero, PrimitiveType.Cylinder, new Vector3(0.12f, 0.35f, 0.12f));
            v.spin = sp;
            var lg = new GameObject("Searchlight").transform;
            lg.SetParent(pivot, false);
            lg.localPosition = new Vector3(-0.3f, 0.42f, 0.3f);
            v.lamp = lg.gameObject.AddComponent<Light>();
            v.lamp.type = LightType.Spot;
            v.lamp.spotAngle = 35f;
            v.lamp.range = 30f;
            v.lamp.intensity = 6f;
            v.lamp.color = new Color(1f, 0.93f, 0.75f);
            v.lamp.shadows = LightShadows.None;
        }
        var fx = TrainFx.Instance;
        if (fx != null)
        {
            v.smoke = fx.Emitter("Smoke", pivot, new Vector3(0f, 0.35f, 0f), fx.SoftMat, 0f, new Vector2(1.2f, 2.2f), new Vector2(0.4f, 0.9f),
                                 new Vector2(0.25f, 0.5f), new Color(0.15f, 0.15f, 0.15f, 0.6f), new Color(0.3f, 0.3f, 0.3f, 0.4f), -0.05f, 15f);
            v.smoke.transform.localRotation = Quaternion.LookRotation(Vector3.up);
        }
    }

    static void Make(GameObject model, Transform parent, Vector3 pos, PrimitiveType fallback, Vector3 fallbackScale)
    {
        GameObject g;
        if (model != null) g = Instantiate(model, parent, false);
        else
        {
            g = GameObject.CreatePrimitive(fallback);
            g.transform.SetParent(parent, false);
            g.transform.localScale = fallbackScale;
            g.GetComponent<Renderer>().material.SetColor("_BaseColor", new Color(0.15f, 0.17f, 0.12f));
        }
        g.transform.localPosition = pos;
        foreach (var c in g.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.On;
    }

    void ClearVisuals()
    {
        foreach (var v in views) if (v != null && v.baseGo != null) Destroy(v.baseGo);
    }
}
