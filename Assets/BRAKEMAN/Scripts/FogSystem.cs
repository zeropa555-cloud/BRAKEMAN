using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Treni kovalayan zehirli sis. Sabit (ama yavaşça artan) hızla ilerler.
/// Tren durdukça yaklaşır; trenin arkasına ulaşırsa en arkadaki sağlam vagonu yutar.
/// Sisin içinde kalan oyuncu ölür.
/// </summary>
public class FogSystem : NetworkBehaviour
{
    public static FogSystem Instance { get; private set; }

    [Header("Sis")]
    public float startGap = 220f;
    public float baseSpeed = 8f;
    public float speedGain = 3f;           // yolun sonunda +3 m/s
    public float finalDistance = 2800f;
    public float catchDamagePerSecond = 12f;

    [Header("Görsel")]
    public float clearDensity = 0.018f;
    public float thickDensity = 0.05f;

    /// <summary>Sisin ön cephesinin ray üzerindeki mutlak mesafesi.</summary>
    public readonly NetworkVariable<float> FogDistance = new NetworkVariable<float>(-220f);

    GameObject wall;
    bool caughtAnnounced;
    int lastBand;

    public float Speed => (baseSpeed + speedGain * Mathf.Clamp01(TrainController.CurrentDistance / finalDistance)) * (Time.time < slowUntil ? 0.4f : 1f) * RandomEvents.FogSpeedMul;

    float slowUntil, flareClear;

    /// <summary>Sunucu: işaret fişeği — sisi geri iter ve bir süre yavaşlatır.</summary>
    public void Repel(float meters, float seconds)
    {
        if (!IsServer) return;
        FogDistance.Value -= meters;
        slowUntil = Time.time + seconds;
    }

    /// <summary>Trenin arka ucunun mutlak mesafesi.</summary>
    public static float TrainRearDistance
    {
        get
        {
            var tb = TrainBody.Instance;
            return TrainController.CurrentDistance + (tb != null ? tb.rearZ : -43f);
        }
    }

    /// <summary>Sis ile trenin arkası arasındaki boşluk (m). Negatif = sis treni yuttu.</summary>
    public float Gap => TrainRearDistance - FogDistance.Value;

    /// <summary>Tren dursa sis kaç saniyede yetişir.</summary>
    public float SecondsIfStopped => Mathf.Max(0f, Gap) / Mathf.Max(0.1f, Speed);

    /// <summary>Sis cephesinin sahnedeki z konumu (tren sabit olduğu için).</summary>
    /// <summary>Sis cephesinin dünya z'si (dünya z = ray mesafesi).</summary>
    public float WorldZ => FogDistance.Value;

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer)
        {
            var tb = TrainBody.Instance;
            FogDistance.Value = (tb != null ? tb.rearZ : -43f) - startGap;
        }
        CreateWall();
    }

    public override void OnNetworkDespawn()
    {
        if (wall != null) Destroy(wall);
        RenderSettings.fogDensity = clearDensity;
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (!IsSpawned) return;

        // Görsel (herkes)
        if (wall != null) wall.transform.position = new Vector3(0f, 25f, WorldZ - 15f);
        float closeness = 1f - Mathf.Clamp01(Gap / 250f);
        float density = Mathf.Lerp(clearDensity, thickDensity, closeness * closeness) * (1f + 0.8f * RandomEvents.StormBlend);   // fırtınada görüş düşer
        // fişek ışığı sisi dağıtır (yumuşak geçiş)
        flareClear = Mathf.MoveTowards(flareClear, FlareShot.FogClear, Time.deltaTime * 0.8f);
        RenderSettings.fogDensity = Mathf.Lerp(density, clearDensity * 0.45f, flareClear * 0.85f);

        if (!IsServer || !RoleManager.IsPlaying) return;
        float dt = Time.deltaTime;

        // Güvenli bölgede sis durur (ve kimseye zarar vermez)
        if (TrainController.AtSafeZone || DevMode.Has(DevMode.FogFreeze)) return;

        float fog = FogDistance.Value + Speed * dt;
        // Sis trenin arkasından en fazla 30 m içeri girer
        fog = Mathf.Min(fog, TrainRearDistance + 30f);
        FogDistance.Value = fog;

        // Sis yaklaştıkça herkese uyarı (150 / 80 / 40 m)
        float g = Gap;
        int band = g < 40f ? 3 : g < 80f ? 2 : g < 150f ? 1 : 0;
        if (band > lastBand && g >= 0f)
            RoleManager.Instance?.Announce($"Sis {(band == 1 ? 150 : band == 2 ? 80 : 40)} m geride ve yaklaşıyor!");
        if (band > lastBand) lastBand = band;
        else if (band < lastBand && g > Threshold(lastBand) + 20f) lastBand = band; // belirgin uzaklaşınca sıfırla

        if (Gap < 0f)
        {
            if (!caughtAnnounced)
            {
                caughtAnnounced = true;
                RoleManager.Instance?.Announce("SİS TRENİ YAKALADI! Arka vagon yutuluyor — HIZLANIN!");
            }
            var td = TrainDamage.Instance;
            if (td != null)
            {
                for (int i = td.Hp.Count - 1; i >= 0; i--)
                {
                    if (!td.IsAlive(i)) continue;
                    td.Damage(i, catchDamagePerSecond * dt, ignoreArmor: true);
                    break;
                }
            }
        }
        else if (Gap > 40f) caughtAnnounced = false;
    }

    /// <summary>Sunum modu: sisi trenin arkasına, başlangıç mesafesine geri koy.</summary>
    public void DevReset()
    {
        if (!IsServer) return;
        FogDistance.Value = TrainRearDistance - startGap;
        lastBand = 0;
        caughtAnnounced = false;
    }

    static float Threshold(int band) => band == 1 ? 150f : band == 2 ? 80f : band == 3 ? 40f : 9999f;

    void CreateWall()
    {
        if (wall != null) return;
        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "FogWall";
        Destroy(wall.GetComponent<Collider>());
        wall.transform.localScale = new Vector3(400f, 60f, 30f);

        Material src = null;
        var tb = TrainBody.Instance;
        if (tb != null)
        {
            var r = tb.GetComponentInChildren<Renderer>();
            if (r != null) src = r.sharedMaterial;
        }
        var m = src != null ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", Color.black);
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 0f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", RenderSettings.fogColor * 1.15f);
        var rend = wall.GetComponent<Renderer>();
        rend.sharedMaterial = m;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
