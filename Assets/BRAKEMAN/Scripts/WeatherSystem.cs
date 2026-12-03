// ============================================================================
// BRAKEMAN: Son Sefer · WeatherSystem.cs
// Mekanik: Hava durumu: yol boyunca açık, yağmur, kar, pus bölümleri; herkeste aynı, önceden
//          duyurulur.
// Neden:   Yağmurda kaygan ray, pusta kısa görüş gibi rollere etki eden çeşitlilik için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum WeatherType : byte { Acik, Yagmur, Kar, Pus }

/// <summary>
/// HAVA DURUMU: yol boyunca 350-600 m'lik bölümler — açık, yağmur, kar, pus. Herkeste aynı (seferin tohumu +
/// trenin kat ettiği yol, RoleManager.WeatherSeed). Yeni hava 150 m önceden duyurulur, yumuşakça geçer.
///  · Yağmur: raylar kaygan — fren %40 zayıf, kalkış yavaş. Yağmur sesi, ıslak karanlık.
///  · Kar: kazan %35 fazla kömür yakar, tren %15 yavaş. Kar taneleri, zemin beyazlar, rüzgâr.
///  · Pus: görüş çok düşük (sis yoğun), yaratıklar fark edilmeden yaklaşır.
/// Sunum panelinden (F9 → Sunum araçları) hava elle seçilebilir. GameBootstrap kendiliğinden ekler.
/// </summary>
public class WeatherSystem : MonoBehaviour
{
    public static WeatherSystem Instance { get; private set; }

    public static readonly string[] Names = { "Açık", "Yağmur", "Kar", "Pus" };
    public static readonly string[] Effects =
    {
        "",
        "raylar kaygan, fren zayıf",
        "kazan çok yakar, tren yavaş",
        "görüş çok az",
    };

    /// <summary>Şu anki hava (hedef) ve yumuşak geçiş oranları (0..1).</summary>
    public static WeatherType Current { get; private set; }
    public static float Rain { get; private set; }
    public static float Snow { get; private set; }
    public static float Haze { get; private set; }

    // ---- oynanış çarpanları (sunucu kullanır; herkeste aynı hesaplanır)
    public static float BrakeMul => 1f - 0.4f * Rain;
    public static float AccelMul => 1f - 0.15f * Rain - 0.1f * Snow;
    public static float SpeedMul => 1f - 0.15f * Snow;
    public static float CoalMul => 1f + 0.35f * Snow;
    // ---- görüntü çarpanları
    public static float DensityMul => 1f + 0.35f * Rain + 0.25f * Snow + 1.1f * Haze;
    public static float AmbMul => 1f - 0.22f * Rain + 0.12f * Snow - 0.08f * Haze;
    public static float SunMul => 1f - 0.4f * Rain - 0.2f * Snow - 0.3f * Haze;
    public static Color FogTint(Color fog) =>
        Color.Lerp(Color.Lerp(Color.Lerp(fog, fog * 0.8f + new Color(0.02f, 0.03f, 0.05f), Rain * 0.6f),
            fog * 0.7f + new Color(0.18f, 0.19f, 0.22f), Snow * 0.6f), fog * 0.6f + new Color(0.12f, 0.12f, 0.11f), Haze * 0.5f);

    struct Seg { public float start; public WeatherType type; }
    readonly List<Seg> segs = new List<Seg>();
    int builtSeed = int.MinValue;
    WeatherType announced = WeatherType.Acik;
    int forecastSeg = -1, announcedSeg = 0;

    ParticleSystem rainPs, snowPs;
    AudioSource rainAudio, windAudio;
    Renderer groundR;
    Material groundMat;
    Color groundBase;

    public static void Ensure(GameObject host)
    {
        if (Instance == null) host.AddComponent<WeatherSystem>();
    }

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Build(int seed)
    {
        builtSeed = seed;
        segs.Clear();
        var rng = new System.Random(seed);
        segs.Add(new Seg { start = -1000f, type = WeatherType.Acik });   // ilk 300 m açık (öğrenme)
        float d = 300f;
        var last = WeatherType.Acik;
        while (d < 4000f)
        {
            WeatherType t;
            do
            {
                double r = rng.NextDouble();
                t = r < 0.3 ? WeatherType.Acik : r < 0.6 ? WeatherType.Yagmur : r < 0.82 ? WeatherType.Kar : WeatherType.Pus;
            } while (t == last);
            segs.Add(new Seg { start = d, type = t });
            last = t;
            d += 350f + (float)rng.NextDouble() * 250f;
        }
    }

    int SegAt(float d)
    {
        int i = 0;
        while (i < segs.Count - 1 && segs[i + 1].start <= d) i++;
        return i;
    }

    void Update()
    {
        var rm = RoleManager.Instance;
        bool live = rm != null && rm.IsSpawned && rm.Phase.Value != GamePhase.Lobby && !MenuDrive.Running;
        WeatherType want = WeatherType.Acik;
        float dist = TrainController.CurrentDistance;
        if (live)
        {
            if (rm.WeatherSeed.Value != builtSeed) { Build(rm.WeatherSeed.Value); announcedSeg = 0; forecastSeg = -1; announced = WeatherType.Acik; }
            int si = SegAt(dist);
            want = rm.WeatherForce.Value >= 0 ? (WeatherType)rm.WeatherForce.Value : segs[si].type;
            if (rm.IsServer && rm.Phase.Value == GamePhase.Playing) Announcements(rm, si, dist, want);
        }
        Current = want;

        float dt = Time.deltaTime, k = dt / 6f;   // ~6 sn'de geçiş
        Rain = Mathf.MoveTowards(Rain, want == WeatherType.Yagmur ? 1f : 0f, k);
        Snow = Mathf.MoveTowards(Snow, want == WeatherType.Kar ? 1f : 0f, k);
        Haze = Mathf.MoveTowards(Haze, want == WeatherType.Pus ? 1f : 0f, k);
        UpdateVisuals(dt);
    }

    /// <summary>Sunucu: hava değişince ve yeni hava 150 m kala duyuru.</summary>
    void Announcements(RoleManager rm, int si, float dist, WeatherType now)
    {
        if (rm.WeatherForce.Value >= 0)
        {
            if (now != announced) { announced = now; rm.Announce($"Hava: {Names[(int)now]}{(Effects[(int)now] != "" ? " — " + Effects[(int)now] : "")}."); }
            return;
        }
        if (si != announcedSeg)
        {
            announcedSeg = si;
            if (now != announced)
            {
                announced = now;
                rm.Announce(now == WeatherType.Yagmur ? "YAĞMUR BAŞLADI — raylar kaygan: frene erken basın, kalkış yavaş!"
                    : now == WeatherType.Kar ? "KAR BAŞLADI — kazan daha çok kömür yakıyor, tren yavaşladı. Ateşçi, kürek başına!"
                    : now == WeatherType.Pus ? "PUS ÇÖKTÜ — görüş çok az. Yaratıklar fark edilmeden yaklaşabilir, gözler açık!"
                    : "Hava açtı. Raylar kuru, görüş iyi.");
            }
        }
        if (si + 1 < segs.Count && forecastSeg != si + 1 && segs[si + 1].start - dist < 150f && segs[si + 1].type != now)
        {
            forecastSeg = si + 1;
            var t = segs[si + 1].type;
            rm.Announce($"Gözcü: 150 m ileride {(t == WeatherType.Acik ? "hava açıyor" : Names[(int)t].ToLowerInvariant() + " var")}.");
        }
    }

    // ================= görüntü / ses (herkes) =================
    void UpdateVisuals(float dt)
    {
        var lp = PlayerController.Local;
        var camT = Camera.main != null ? Camera.main.transform : lp != null && lp.playerCamera != null ? lp.playerCamera.transform : null;
        bool inside = camT != null && Armory.UnderRoof(camT.position);
        float stormHide = 1f - RandomEvents.StormBlend;   // fırtınanın kendi yağmuru var

        // yağmur
        float r = Rain * stormHide;
        if (r > 0.001f && camT != null)
        {
            if (rainPs == null) rainPs = MakeFall("WeatherRain", true);
            rainPs.transform.position = camT.position + Vector3.up * 7f + camT.forward * 4f;
            var em = rainPs.emission; em.rateOverTime = 1500f * r;
            rainPs.GetComponent<ParticleSystemRenderer>().enabled = !inside;
        }
        else if (rainPs != null) { Destroy(rainPs.gameObject); rainPs = null; }

        // kar
        if (Snow > 0.001f && camT != null)
        {
            if (snowPs == null) snowPs = MakeFall("WeatherSnow", false);
            snowPs.transform.position = camT.position + Vector3.up * 6f + camT.forward * 3f;
            var em = snowPs.emission; em.rateOverTime = 700f * Snow;
            snowPs.GetComponent<ParticleSystemRenderer>().enabled = !inside;
        }
        else if (snowPs != null) { Destroy(snowPs.gameObject); snowPs = null; }

        // sesler
        if (rainAudio == null)
        {
            rainAudio = MakeLoop("rain_loop");
            windAudio = MakeLoop("wind_loop");
        }
        float vol = GameSettings.Volume;
        if (rainAudio != null) rainAudio.volume = Mathf.MoveTowards(rainAudio.volume, r * (inside ? 0.25f : 0.5f) * vol, dt);
        if (windAudio != null) windAudio.volume = Mathf.MoveTowards(windAudio.volume, Snow * (inside ? 0.12f : 0.3f) * vol, dt);

        // karda zemin beyazlar
        if (groundR == null)
        {
            var ws = WorldScroller.Instance;
            if (ws != null && ws.ground != null && (groundR = ws.ground.GetComponent<Renderer>()) != null)
            {
                groundMat = groundR.material;   // örnek (asset değişmesin)
                groundBase = groundMat.HasProperty("_BaseColor") ? groundMat.GetColor("_BaseColor") : Color.white;
            }
        }
        if (groundMat != null && groundMat.HasProperty("_BaseColor"))
            groundMat.SetColor("_BaseColor", Color.Lerp(groundBase, new Color(0.9f, 0.92f, 0.96f) * 1.6f, Snow * 0.7f));
    }

    AudioSource MakeLoop(string clip)
    {
        var c = Resources.Load<AudioClip>("Sounds/" + clip);
        if (c == null) return null;
        var a = gameObject.AddComponent<AudioSource>();
        a.clip = c; a.loop = true; a.volume = 0f; a.spatialBlend = 0f; a.playOnAwake = false;
        a.Play();
        return a;
    }

    ParticleSystem MakeFall(string name, bool rain)
    {
        var go = new GameObject(name);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = false;
        main.startLifetime = rain ? 0.7f : 4.5f;
        main.startSpeed = 0f;
        main.startSize = rain ? new ParticleSystem.MinMaxCurve(0.012f, 0.025f) : new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
        main.startColor = rain ? new Color(0.7f, 0.76f, 0.88f, 0.3f) : new Color(0.95f, 0.96f, 1f, 0.85f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = rain ? 3000 : 4000;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(rain ? 34f : 30f, 1f, rain ? 34f : 30f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        if (rain)
        {
            vel.x = new ParticleSystem.MinMaxCurve(-1.5f, -0.5f);
            vel.y = new ParticleSystem.MinMaxCurve(-19f, -15f);
            vel.z = new ParticleSystem.MinMaxCurve(-4f, -3f);
        }
        else
        {
            vel.x = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.6f, -1f);
            vel.z = new ParticleSystem.MinMaxCurve(-3.5f, -2f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.4f;
        }
        var em = ps.emission; em.rateOverTime = 0f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = rain ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        if (rain) { r.velocityScale = 0.035f; r.lengthScale = 1f; }
        r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        var fx = TrainFx.Instance;
        if (fx != null) r.sharedMaterial = fx.SoftMat;
        ps.Play();
        return ps;
    }

    /// <summary>Arayüz: "YAĞMUR · raylar kaygan" (açıkta boş).</summary>
    public static string HudText()
    {
        int c = (int)Current;
        return c == 0 ? "" : Names[c].ToUpperInvariant() + "  ·  " + Effects[c];
    }
}
