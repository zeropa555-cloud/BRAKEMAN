// ============================================================================
// BRAKEMAN: Son Sefer · EventDirector.cs
// Mekanik: Yol olayları: rastgele (ama herkeste aynı) mesafelere enkaz ve tünel yerleştirir.
// Neden:   Yolculuğu tekdüze olmaktan çıkarmak; aynı tohumla herkeste aynı olay.
// ============================================================================

using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public enum TrackEventType : byte
{
    Enkaz,   // rayda enkaz: dur, in, temizle
    Tunel    // karanlık tünel: ışık azalır, yaratıklar tavandan iner
}

/// <summary>
/// Yol olayları. Rastgele (ama herkeste aynı) mesafelere enkaz ve tünel yerleştirir.
///  - Enkaz: tren önünde durmazsa çarpar (hıza göre hasar). Enkaz temizlenene kadar tren geçemez.
///  - Tünel: tren girince karanlık çöker ve yaratıklar tavandan vagonlara atlar.
/// </summary>
public class EventDirector : NetworkBehaviour
{
    public struct TrackEvent
    {
        public TrackEventType type;
        public float distance;
        public float length;
    }

    public static EventDirector Instance { get; private set; }

    [Header("Dizilim")]
    public float firstEvent = 350f;
    public float minGap = 250f;
    public float maxGap = 420f;
    public float endDistance = 2650f;
    public float clearance = 90f;
    public Vector2 tunnelLength = new Vector2(120f, 200f);

    [Header("Enkaz")]
    public float debrisClearSeconds = 8f;
    public float crashDamagePerSpeed = 1.2f;
    public float safeBumpSpeed = 3f;

    [Header("Tünel")]
    public int tunnelAmbushBase = 2;

    public readonly NetworkVariable<int> Seed = new NetworkVariable<int>();
    public readonly NetworkVariable<int> DebrisCleared = new NetworkVariable<int>();
    public readonly NetworkVariable<float> ClearProgress = new NetworkVariable<float>();

    public readonly List<TrackEvent> Events = new List<TrackEvent>();
    readonly List<int> debrisEvents = new List<int>();   // Events içindeki enkaz indeksleri (sırayla)

    // Sunucu durumu
    int tunnelsTriggered;
    bool debrisWarned;

    // Görsel (herkes)
    GameObject visualRoot;
    readonly List<Transform> visuals = new List<Transform>();
    Material rockMat, darkMat;
    Color baseAmbient;
    float baseSun = -1f;
    float darkness;

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer) Seed.Value = Random.Range(1, int.MaxValue);
        Seed.OnValueChanged += OnSeedChanged;
        Generate(Seed.Value);
    }

    public override void OnNetworkDespawn()
    {
        Seed.OnValueChanged -= OnSeedChanged;
        if (visualRoot != null) Destroy(visualRoot);
        RestoreLight();
        if (Instance == this) Instance = null;
    }

    void OnSeedChanged(int _, int now) => Generate(now);

    // =====================================================================
    void Generate(int seed)
    {
        Events.Clear();
        debrisEvents.Clear();
        var rng = new System.Random(seed ^ 0x5bd1e995);
        var ws = WorldScroller.Instance;
        var ss = SwitchSystem.Instance;

        float d = firstEvent;
        while (d < endDistance)
        {
            var type = rng.NextDouble() < 0.55 ? TrackEventType.Enkaz : TrackEventType.Tunel;
            float len = type == TrackEventType.Tunel
                ? tunnelLength.x + (float)rng.NextDouble() * (tunnelLength.y - tunnelLength.x)
                : 0f;
            float gap = minGap + (float)rng.NextDouble() * (maxGap - minGap);

            bool blocked = false;
            if (ws != null && ws.stations != null)
                foreach (var s in ws.stations)
                    if (s != null && s.distance > d - clearance - 60f && s.distance < d + len + clearance + 60f) blocked = true;
            if (ss != null)
                foreach (float j in ss.Distances)
                    if (j > d - clearance && j < d + len + clearance) blocked = true;

            if (!blocked)
            {
                if (type == TrackEventType.Enkaz) debrisEvents.Add(Events.Count);
                Events.Add(new TrackEvent { type = type, distance = d, length = len });
            }
            d += len + gap;
        }
        BuildVisuals();
    }

    // ================= Sorgular =================

    /// <summary>Sıradaki temizlenmemiş enkaz.</summary>
    public bool NextDebris(out float distance, out int number)
    {
        number = DebrisCleared.Value;
        if (number < debrisEvents.Count)
        {
            distance = Events[debrisEvents[number]].distance;
            return true;
        }
        distance = 0f;
        return false;
    }

    static float FrontZ => TrainBody.Instance != null ? TrainBody.Instance.frontZ : 40f;
    static float RearZ => TrainBody.Instance != null ? TrainBody.Instance.rearZ : -43f;

    /// <summary>Trenin enkaz yüzünden durmak zorunda kaldığı mesafe.</summary>
    public bool BlockDistance(out float trainDistance)
    {
        if (NextDebris(out float D, out _))
        {
            trainDistance = D - FrontZ - 0.5f;
            return true;
        }
        trainDistance = 0f;
        return false;
    }

    /// <summary>Tren enkazın önünde durmuş mu?</summary>
    public bool IsBlocked
    {
        get
        {
            return BlockDistance(out float b) && TrainController.CurrentDistance > b - 6f
                   && TrainController.CurrentSpeed < 0.2f;
        }
    }

    public bool InTunnel(float d)
    {
        float front = d + FrontZ, rear = d + RearZ;
        foreach (var e in Events)
            if (e.type == TrackEventType.Tunel && front > e.distance && rear < e.distance + e.length) return true;
        return false;
    }

    /// <summary>Enkazın sahnedeki konumu.</summary>
    public Vector3 DebrisWorldPos(float D) => new Vector3(0f, 0f, D + 1.2f);

    // ================= Sunucu =================

    void Update()
    {
        UpdateVisuals();
        if (!IsServer || !IsSpawned || !RoleManager.IsPlaying) return;

        var tc = TrainController.Instance;
        if (tc == null) return;
        float d = tc.Distance.Value;

        // Enkaz: geçilemez
        if (BlockDistance(out float block))
        {
            if (!debrisWarned && block - d < 250f && Supplies.BonusActive(WagonType.Gozcu))
            {
                debrisWarned = true;
                RoleManager.Instance?.Announce($"Gözcü: {block - d:0} m ileride RAYDA ENKAZ! Makinist fren!");
            }
            if (d > block)
            {
                float speed = tc.Speed.Value;
                if (speed > safeBumpSpeed)
                {
                    float dmg = speed * crashDamagePerSpeed;
                    TrainDamage.Instance?.DamageAll(dmg);
                    RoleManager.Instance?.Announce($"ENKAZA ÇARPTIK! Bütün vagonlar hasar aldı. İnip enkazı temizleyin!");
                }
                else RoleManager.Instance?.Announce("Tren enkazın önünde durdu. İnip temizleyin ([E] basılı tut)!");
                tc.ForceStopAt(block);
            }
        }

        // Tünel: girişte tavandan saldırı
        int tunnelIndex = 0;
        foreach (var e in Events)
        {
            if (e.type != TrackEventType.Tunel) continue;
            if (tunnelIndex == tunnelsTriggered && d + FrontZ > e.distance)
            {
                tunnelsTriggered++;
                float progress = Mathf.Clamp01(d / 2800f);
                int count = tunnelAmbushBase + Mathf.RoundToInt(progress * 2f);
                if (!DevMode.Has(DevMode.NoCreatures))   // sunum modu: yaratık gelmesin
                {
                    CreatureDirector.Instance?.SpawnFromAbove(count);
                    RoleManager.Instance?.Announce("KARANLIK TÜNEL! Yaratıklar tavandan iniyor — fenerleri açın!");
                }
            }
            tunnelIndex++;
        }
    }

    /// <summary>Sunum modu: tren ışınlandı — geride kalan enkaz temizlenmiş, tüneller geçilmiş sayılır.</summary>
    public void DevSkipTo(float d)
    {
        if (!IsServer) return;
        int cleared = 0;
        foreach (int idx in debrisEvents)
        {
            if (Events[idx].distance - FrontZ - 0.5f < d + 1f) cleared++;
            else break;
        }
        DebrisCleared.Value = cleared;
        ClearProgress.Value = 0f;
        debrisWarned = false;
        int tunnels = 0;
        foreach (var e in Events)
            if (e.type == TrackEventType.Tunel && e.distance < d + FrontZ) tunnels++;
        tunnelsTriggered = tunnels;
    }

    public void AddClear(float amount)
    {
        if (!IsServer || !NextDebris(out _, out _)) return;
        float p = ClearProgress.Value + amount;
        if (p >= 1f)
        {
            ClearProgress.Value = 0f;
            DebrisCleared.Value++;
            debrisWarned = false;
            RoleManager.Instance?.Announce("Enkaz temizlendi! Herkes trene, yola devam!");
        }
        else ClearProgress.Value = p;
    }

    [Rpc(SendTo.Server)]
    public void ClearRpc(Vector3 debrisPos, RpcParams rpcParams = default)
    {
        if (!RoleManager.IsPlaying) return;
        var pc = PlayerController.FindByClient(rpcParams.Receive.SenderClientId);
        if (pc == null || (pc.transform.position - debrisPos).sqrMagnitude > 25f) return;
        AddClear(0.25f / debrisClearSeconds);
    }

    // ================= Görsel =================

    void BuildVisuals()
    {
        if (visualRoot != null) Destroy(visualRoot);
        visuals.Clear();
        visualRoot = new GameObject("TrackEvents");
        EnsureMaterials();

        int debrisNo = 0;
        for (int i = 0; i < Events.Count; i++)
        {
            var e = Events[i];
            var root = new GameObject($"{e.type}_{i}").transform;
            root.SetParent(visualRoot.transform, false);

            if (e.type == TrackEventType.Enkaz)
            {
                var pile = new GameObject("Pile").transform;
                pile.SetParent(root, false);
                Prim(PrimitiveType.Cube, pile, new Vector3(-0.6f, 0.5f, 0.6f), Quaternion.Euler(10f, 25f, 5f), new Vector3(1.6f, 1.0f, 1.2f), rockMat, true);
                Prim(PrimitiveType.Cube, pile, new Vector3(0.8f, 0.4f, 1.2f), Quaternion.Euler(-8f, 50f, 12f), new Vector3(1.2f, 0.8f, 1.1f), rockMat, true);
                Prim(PrimitiveType.Cylinder, pile, new Vector3(0f, 0.6f, 1.8f), Quaternion.Euler(0f, 70f, 85f), new Vector3(0.45f, 2.4f, 0.45f), darkMat, true);
                Prim(PrimitiveType.Cube, pile, new Vector3(0.1f, 1.1f, 0.9f), Quaternion.Euler(20f, 10f, 30f), new Vector3(0.8f, 0.6f, 0.7f), rockMat, true);
                var dp = pile.gameObject.AddComponent<DebrisPile>();
                dp.debrisNumber = debrisNo++;
            }
            else
            {
                float L = e.length;
                Prim(PrimitiveType.Cube, root, new Vector3(-4.8f, 3.6f, L / 2f), Quaternion.identity, new Vector3(1.2f, 7.2f, L), darkMat, false);
                Prim(PrimitiveType.Cube, root, new Vector3(4.8f, 3.6f, L / 2f), Quaternion.identity, new Vector3(1.2f, 7.2f, L), darkMat, false);
                Prim(PrimitiveType.Cube, root, new Vector3(0f, 7.8f, L / 2f), Quaternion.identity, new Vector3(10.8f, 1.2f, L), darkMat, false);
                // Giriş / çıkış çerçeveleri
                foreach (float z in new[] { 0f, L })
                {
                    Prim(PrimitiveType.Cube, root, new Vector3(-6f, 4.5f, z), Quaternion.identity, new Vector3(3f, 9f, 1.5f), rockMat, false);
                    Prim(PrimitiveType.Cube, root, new Vector3(6f, 4.5f, z), Quaternion.identity, new Vector3(3f, 9f, 1.5f), rockMat, false);
                    Prim(PrimitiveType.Cube, root, new Vector3(0f, 9.2f, z), Quaternion.identity, new Vector3(15f, 2.5f, 1.5f), rockMat, false);
                }
            }
            visuals.Add(root);
        }
    }

    void UpdateVisuals()
    {
        float d = TrainController.CurrentDistance;
        int cleared = DebrisCleared.Value;
        int debrisNo = 0;
        for (int i = 0; i < visuals.Count && i < Events.Count; i++)
        {
            var e = Events[i];
            float z = e.distance - d;
            bool show = z + e.length > -150f && z < 450f;
            if (e.type == TrackEventType.Enkaz)
            {
                if (debrisNo < cleared) show = false;
                if (show && debrisNo == cleared)
                {
                    float s = Mathf.Lerp(1f, 0.25f, ClearProgress.Value);
                    visuals[i].localScale = new Vector3(1f, s, 1f);
                }
                debrisNo++;
                z += 1.2f;
            }
            if (visuals[i].gameObject.activeSelf != show) visuals[i].gameObject.SetActive(show);
            if (show) visuals[i].position = new Vector3(0f, 0f, z + d); // dünya sabit
        }

        // Tünelde karanlık
        bool inTunnel = InTunnel(d);
        darkness = Mathf.MoveTowards(darkness, inTunnel ? 1f : 0f, Time.deltaTime * 1.5f);
        var sun = RenderSettings.sun;
        if (baseSun < 0f)
        {
            baseAmbient = RenderSettings.ambientLight;
            baseSun = sun != null ? sun.intensity : 0.35f;
        }
        RenderSettings.ambientLight = Color.Lerp(baseAmbient, baseAmbient * 0.15f, darkness);
        if (sun != null) sun.intensity = Mathf.Lerp(baseSun, 0.01f, darkness);
    }

    /// <summary>Tünel kararmasının döndüğü temel ışık (sunum modu ışık seçimi).</summary>
    public Color? BaseAmbient => baseSun >= 0f ? baseAmbient : (Color?)null;
    public float BaseSun => baseSun;
    /// <summary>Tünel kararması 0..1 (gün döngüsü tünelde ışığı ezmesin).</summary>
    public float Darkness => darkness;

    public void DevSetBaseLight(Color ambient, float sun)
    {
        baseAmbient = ambient;
        baseSun = sun;
    }

    void RestoreLight()
    {
        if (baseSun < 0f) return;
        RenderSettings.ambientLight = baseAmbient;
        if (RenderSettings.sun != null) RenderSettings.sun.intensity = baseSun;
    }

    void EnsureMaterials()
    {
        if (rockMat != null) return;
        Material src = null;
        var tb = TrainBody.Instance;
        if (tb != null)
        {
            var r = tb.GetComponentInChildren<Renderer>();
            if (r != null) src = r.sharedMaterial;
        }
        if (src == null) src = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        rockMat = new Material(src);
        rockMat.SetColor("_BaseColor", new Color(0.24f, 0.23f, 0.22f));
        rockMat.SetFloat("_Metallic", 0f);
        darkMat = new Material(src);
        darkMat.SetColor("_BaseColor", new Color(0.1f, 0.095f, 0.09f));
        darkMat.SetFloat("_Metallic", 0f);
    }

    static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material m, bool collider)
    {
        var go = GameObject.CreatePrimitive(type);
        if (!collider) Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }
}
