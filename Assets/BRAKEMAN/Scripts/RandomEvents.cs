// ============================================================================
// BRAKEMAN: Son Sefer · RandomEvents.cs
// Mekanik: Rastgele olaylar: fırtına, buhar kaçağı, vagon yangını gibi; her sefer farklı.
// Neden:   Rollerin rutinini bozup acil durumlarda takımı yeniden organize olmaya zorlamak için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

public enum RandomEventType : byte { Yok, Firtina, BuharKacagi, Yangin, SisKabarmasi }

/// <summary>
/// Rastgele olaylar (yolda, istasyon dışında, belli aralıklarla biri gelir — her sefer farklı):
///  - Fırtına: yağmur, şimşek (karanlıkta yaratıklar bir anlığına görünür), sis kalınlaşır, rüzgâr treni
///    yavaşlatır, bazen yıldırım bir vagona düşer.
///  - Buhar kaçağı: kabinde boru patlar, basınç hızla düşer. Biri [E] basılı tutup sarmalı (Makinist hızlı).
///  - Yangın: bir vagonda kömür kıvılcımından yangın çıkar, büyür, vagonu yakar. [E] basılı tutup söndürün.
///  - Sis kabarması: sis bir süre çok hızlı gelir — hızlanın!
/// TrainNet prefabında durur (sunucu yönetir). Görüntü her bilgisayarda yerel.
/// </summary>
public class RandomEvents : NetworkBehaviour
{
    public static RandomEvents Instance { get; private set; }

    [Header("Zamanlama")]
    public Vector2 firstEventAfter = new Vector2(70f, 110f);
    public Vector2 gapBetween = new Vector2(55f, 100f);

    [Header("Fırtına")]
    public float stormSeconds = 55f;
    public float stormSpeedMul = 0.85f;
    public float lightningDamage = 10f;

    [Header("Buhar kaçağı")]
    public float leakPressureDrain = 6f;
    public float leakFixSeconds = 5f;

    [Header("Yangın")]
    public float fireDamagePerSecond = 1.6f;
    public float fireGrowPerSecond = 0.02f;
    public float extinguishPerSecond = 0.3f;

    [Header("Sis kabarması")]
    public float surgeSeconds = 22f;
    public float surgeSpeedMul = 1.9f;

    public readonly NetworkVariable<RandomEventType> Current = new NetworkVariable<RandomEventType>();
    public readonly NetworkVariable<float> TimeLeft = new NetworkVariable<float>();
    public readonly NetworkVariable<float> Progress = new NetworkVariable<float>();      // kaçak tamiri 0..1
    public readonly NetworkVariable<float> FireIntensity = new NetworkVariable<float>();
    public readonly NetworkVariable<int> FireWagon = new NetworkVariable<int>(-1);
    public readonly NetworkVariable<float> FireZ = new NetworkVariable<float>();

    float nextAt = -1f, strikeAt = -1f, botHelpAt;
    RandomEventType last;

    public override void OnNetworkSpawn() => Instance = this;

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
        ClearVisuals();
    }

    // ================= Diğer sistemlerin sorduğu =================

    static bool Active(RandomEventType t) => Instance != null && Instance.IsSpawned && RoleManager.IsPlaying && Instance.Current.Value == t;

    /// <summary>Tren hızı çarpanı (fırtınada rüzgâr).</summary>
    public static float TrainSpeedMul => Active(RandomEventType.Firtina) ? Instance.stormSpeedMul : 1f;
    /// <summary>Sis hızı çarpanı (kabarma).</summary>
    public static float FogSpeedMul => Active(RandomEventType.SisKabarmasi) ? Instance.surgeSpeedMul : 1f;
    /// <summary>Kazandan saniyede kaçan basınç.</summary>
    public static float PressureDrain => Active(RandomEventType.BuharKacagi) ? Instance.leakPressureDrain : 0f;
    /// <summary>Fırtına görsel yoğunluğu (0..1, yumuşak).</summary>
    public static float StormBlend => Instance != null ? Instance.stormBlend : 0f;

    // ================= Sunucu =================

    void Update()
    {
        UpdateLocal();
        if (!IsServer || !IsSpawned) return;
        if (!RoleManager.IsPlaying)
        {
            if (Current.Value != RandomEventType.Yok) End();
            nextAt = -1f;
            return;
        }
        float dt = Time.deltaTime;
        if (nextAt < 0f) nextAt = Time.time + Random.Range(firstEventAfter.x, firstEventAfter.y);

        var tc = TrainController.Instance;
        bool atStation = tc != null && tc.IsAtStation(out _);

        switch (Current.Value)
        {
            case RandomEventType.Yok:
                if (Time.time >= nextAt && !atStation && TrainController.CurrentSpeed > 2f) Begin(Pick());
                break;

            case RandomEventType.Firtina:
                TimeLeft.Value -= dt;
                if (strikeAt > 0f && Time.time >= strikeAt) { strikeAt = -1f; LightningStrike(); }
                if (TimeLeft.Value <= 0f) { End(); RoleManager.Instance?.Announce("Fırtına dindi."); }
                break;

            case RandomEventType.SisKabarmasi:
                TimeLeft.Value -= dt;
                if (TimeLeft.Value <= 0f) { End(); RoleManager.Instance?.Announce("Sis yatıştı."); }
                break;

            case RandomEventType.BuharKacagi:
                // Makinist bot ise kendi sarar (yavaş)
                if (BotHas(PlayerRole.Makinist) && Time.time > botHelpAt) AddLeakFix(dt / (leakFixSeconds * 3f));
                break;

            case RandomEventType.Yangin:
            {
                var td = TrainDamage.Instance;
                int w = FireWagon.Value;
                if (td == null || !td.IsAlive(w)) { End(); break; }
                float f = Mathf.Min(1f, FireIntensity.Value + fireGrowPerSecond * dt);
                // botlar da kova taşır (yavaş)
                if (Time.time > botHelpAt) f -= BotCount() * 0.03f * dt;
                FireIntensity.Value = f;
                td.Damage(w, fireDamagePerSecond * f * dt, ignoreArmor: true);
                if (f <= 0f) { End(); RoleManager.Instance?.Announce($"{w + 1}. vagondaki yangın söndü!"); }
                break;
            }
        }
    }

    RandomEventType Pick()
    {
        var options = new System.Collections.Generic.List<RandomEventType>
            { RandomEventType.Firtina, RandomEventType.BuharKacagi, RandomEventType.Yangin, RandomEventType.SisKabarmasi };
        options.Remove(last);   // aynısı art arda gelmesin
        return options[Random.Range(0, options.Count)];
    }

    /// <summary>Sunum modu: bu olayı hemen başlat (süren olay biter).</summary>
    public void DevBegin(RandomEventType t)
    {
        if (!IsServer || !RoleManager.IsPlaying || t == RandomEventType.Yok) return;
        if (Current.Value != RandomEventType.Yok) End();
        Begin(t);
    }

    void Begin(RandomEventType t)
    {
        Current.Value = t;
        last = t;
        Progress.Value = 0f;
        botHelpAt = Time.time + 8f;
        switch (t)
        {
            case RandomEventType.Firtina:
                TimeLeft.Value = stormSeconds;
                strikeAt = Random.value < 0.6f ? Time.time + Random.Range(12f, stormSeconds - 10f) : -1f;
                RoleManager.Instance?.Announce("FIRTINA! Görüş azaldı, rüzgâr treni yavaşlatıyor — şimşekte etrafa bakın!");
                break;
            case RandomEventType.SisKabarmasi:
                TimeLeft.Value = surgeSeconds;
                RoleManager.Instance?.Announce("SİS KABARIYOR! Sis çok hızlı geliyor — tam gaz!");
                break;
            case RandomEventType.BuharKacagi:
                RoleManager.Instance?.Announce("BUHAR KAÇAĞI! Kabinde boru patladı, basınç düşüyor — borudan [E] basılı tutup sarın!");
                break;
            case RandomEventType.Yangin:
            {
                var td = TrainDamage.Instance;
                var options = new System.Collections.Generic.List<int>();
                if (td != null) for (int i = 0; i < td.Hp.Count; i++) if (td.IsAlive(i)) options.Add(i);
                if (options.Count == 0) { End(); return; }
                int w = options[Random.Range(0, options.Count)];
                FireWagon.Value = w;
                FireZ.Value = Random.Range(-3.5f, 3.5f);
                FireIntensity.Value = 0.3f;
                RoleManager.Instance?.Announce($"YANGIN! {w + 1}. vagon yanıyor — kumla söndürün ([E] basılı tut)!");
                break;
            }
        }
    }

    void End()
    {
        Current.Value = RandomEventType.Yok;
        TimeLeft.Value = 0f;
        FireWagon.Value = -1;
        FireIntensity.Value = 0f;
        Progress.Value = 0f;
        strikeAt = -1f;
        nextAt = Time.time + Random.Range(gapBetween.x, gapBetween.y);
    }

    static int BotCount()
    {
        var rm = RoleManager.Instance;
        if (rm == null) return 0;
        int n = 0;
        foreach (var r in RoleInfo.All) if (rm.OwnerOf(r) == RoleManager.BotOwner) n++;
        return Mathf.Min(n, 2);
    }

    static bool BotHas(PlayerRole r) => RoleManager.Instance != null && RoleManager.Instance.OwnerOf(r) == RoleManager.BotOwner;

    void LightningStrike()
    {
        var td = TrainDamage.Instance;
        var tb = TrainBody.Instance;
        if (td == null || tb == null || tb.wagons == null) return;
        var alive = new System.Collections.Generic.List<int>();
        for (int i = 0; i < td.Hp.Count; i++) if (td.IsAlive(i)) alive.Add(i);
        if (alive.Count == 0) return;
        int w = alive[Random.Range(0, alive.Count)];
        td.Damage(w, lightningDamage, ignoreArmor: true);
        Vector3 p = tb.wagons[w].transform.position + new Vector3(0f, 4f, Random.Range(-4f, 4f));
        StrikeFxRpc(TrainBody.ToLocal(p));
        RoleManager.Instance?.Announce($"YILDIRIM {w + 1}. vagona düştü!");
    }

    [Rpc(SendTo.Everyone)]
    void StrikeFxRpc(Vector3 local)
    {
        Vector3 p = TrainBody.ToWorld(local);
        lightningFlash = 1.4f;
        var fx = TrainFx.Instance;
        if (fx != null) fx.Burst(p, 120, new Color(0.75f, 0.85f, 1f), new Color(1f, 1f, 1f), 9f, 0.9f, 1.2f);
        var go = new GameObject("StrikeFlash");
        go.transform.position = p + Vector3.up * 2f;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(0.75f, 0.85f, 1f);
        l.range = 60f;
        l.intensity = 400f;
        l.shadows = LightShadows.None;
        go.AddComponent<FxLightFade>().duration = 0.5f;
        GameAudio.Play("crash", p, 1f);
        var lp = PlayerController.Local;
        if (lp != null) lp.AddShake(Mathf.Lerp(0.6f, 0.1f, Mathf.InverseLerp(5f, 50f, Vector3.Distance(lp.transform.position, p))));
    }

    // --- tamir / söndürme ---

    void AddLeakFix(float amount)
    {
        if (Current.Value != RandomEventType.BuharKacagi) return;
        Progress.Value = Mathf.Min(1f, Progress.Value + amount);
        if (Progress.Value >= 1f)
        {
            End();
            RoleManager.Instance?.Announce("Buhar kaçağı sarıldı!");
        }
    }

    [Rpc(SendTo.Server)]
    public void FixLeakRpc(float seconds, RpcParams p = default)
    {
        var pc = PlayerController.FindByClient(p.Receive.SenderClientId);
        var leak = SteamLeak.Instance;
        if (pc == null || leak == null || (pc.transform.position - leak.transform.position).sqrMagnitude > 16f) return;
        bool engineer = RoleManager.Instance != null && RoleManager.Instance.RoleOf(p.Receive.SenderClientId) == PlayerRole.Makinist;
        AddLeakFix(Mathf.Clamp(seconds, 0f, 0.5f) / leakFixSeconds * (engineer ? 2f : 1f));
    }

    [Rpc(SendTo.Server)]
    public void ExtinguishRpc(float seconds, RpcParams p = default)
    {
        if (Current.Value != RandomEventType.Yangin) return;
        var pc = PlayerController.FindByClient(p.Receive.SenderClientId);
        var fire = WagonFire.Instance;
        if (pc == null || fire == null || (pc.transform.position - fire.transform.position).sqrMagnitude > 16f) return;
        float f = FireIntensity.Value - extinguishPerSecond * Mathf.Clamp(seconds, 0f, 0.5f);
        FireIntensity.Value = Mathf.Max(0f, f);
        if (f <= 0f) { int w = FireWagon.Value; End(); RoleManager.Instance?.Announce($"{w + 1}. vagondaki yangın söndü!"); }
    }

    /// <summary>Uyarı şeridi metni (yoksa boş).</summary>
    public static string WarnText(out bool red)
    {
        red = true;
        var m = Instance;
        if (m == null || !m.IsSpawned || !RoleManager.IsPlaying) return "";
        switch (m.Current.Value)
        {
            case RandomEventType.Firtina: red = false; return $"Fırtına — görüş az, tren yavaş ({m.TimeLeft.Value:0} sn)";
            case RandomEventType.SisKabarmasi: return $"Sis kabarıyor! Hızlanın ({m.TimeLeft.Value:0} sn)";
            case RandomEventType.BuharKacagi: return $"Buhar kaçağı! Kabindeki boruyu sarın — %{m.Progress.Value * 100f:0}";
            case RandomEventType.Yangin: return $"{m.FireWagon.Value + 1}. vagon yanıyor! Söndürün — ateş %{m.FireIntensity.Value * 100f:0}";
        }
        return "";
    }

    // ================= Yerel görüntü =================

    float stormBlend, lightningFlash, nextLightning = -1f, thunderAt = -1f;
    ParticleSystem rain;
    Light lightning;
    SteamLeak leakObj;
    WagonFire fireObj;

    void UpdateLocal()
    {
        bool playing = IsSpawned && RoleManager.IsPlaying;
        var cur = playing ? Current.Value : RandomEventType.Yok;
        float dt = Time.deltaTime;

        // --- fırtına ---
        stormBlend = Mathf.MoveTowards(stormBlend, cur == RandomEventType.Firtina ? 1f : 0f, dt / 4f);
        var lp = PlayerController.Local;
        var cam = lp != null && lp.playerCamera != null ? lp.playerCamera.transform : null;
        if (stormBlend > 0.001f && cam != null)
        {
            if (rain == null) rain = MakeRain();
            rain.transform.position = cam.position + Vector3.up * 7f + cam.forward * 4f;
            bool inside = Armory.UnderRoof(cam.position);
            var em = rain.emission;
            em.rateOverTime = 2200f * stormBlend;
            var rr = rain.GetComponent<ParticleSystemRenderer>();
            rr.enabled = !inside;

            // şimşek: rastgele aralıklarla (çift parlama), gök gürültüsü biraz sonra
            if (nextLightning < 0f) nextLightning = Time.time + Random.Range(3f, 8f);
            if (cur == RandomEventType.Firtina && Time.time >= nextLightning)
            {
                nextLightning = Time.time + Random.Range(5f, 11f);
                lightningFlash = 1f;
                thunderAt = Time.time + Random.Range(0.6f, 2f);
            }
        }
        else if (rain != null && stormBlend <= 0.001f)
        {
            Destroy(rain.gameObject);
            rain = null;
            nextLightning = -1f;
        }
        if (thunderAt > 0f && Time.time >= thunderAt && cam != null)
        {
            thunderAt = -1f;
            GameAudio.Play("crash", cam.position + Vector3.up * 30f, 0.35f);
        }
        if (lightningFlash > 0f)
        {
            if (lightning == null)
            {
                var go = new GameObject("Lightning");
                lightning = go.AddComponent<Light>();
                lightning.type = LightType.Directional;
                lightning.color = new Color(0.7f, 0.8f, 1f);
                lightning.shadows = LightShadows.None;
                go.transform.rotation = Quaternion.Euler(60f, Random.Range(0f, 360f), 0f);
            }
            lightningFlash = Mathf.MoveTowards(lightningFlash, 0f, dt * 2.8f);
            // iki çakma: parlak - söner - tekrar parlar
            float f = lightningFlash;
            float flicker = f > 0.75f ? 1f : f > 0.6f ? 0.15f : f > 0.4f ? 0.8f : f * 1.2f;
            lightning.enabled = true;
            lightning.intensity = 2.2f * flicker;
        }
        else if (lightning != null && lightning.enabled) lightning.enabled = false;

        // --- buhar kaçağı: kabindeki boru ---
        bool leak = cur == RandomEventType.BuharKacagi;
        if (leak && leakObj == null) leakObj = SteamLeak.Create();
        else if (!leak && leakObj != null) { Destroy(leakObj.gameObject); leakObj = null; }

        // --- yangın ---
        bool fire = cur == RandomEventType.Yangin && FireWagon.Value >= 0;
        if (fire && (fireObj == null || fireObj.wagonIndex != FireWagon.Value)) { if (fireObj != null) Destroy(fireObj.gameObject); fireObj = WagonFire.Create(FireWagon.Value, FireZ.Value); }
        else if (!fire && fireObj != null) { fireObj.Extinguish(); fireObj = null; }
        if (fireObj != null) fireObj.SetIntensity(FireIntensity.Value);
    }

    ParticleSystem MakeRain()
    {
        var go = new GameObject("Rain");
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = 0.7f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.03f);
        main.startColor = new Color(0.72f, 0.78f, 0.9f, 0.35f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 4000;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(34f, 1f, 34f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-2f, -1f);
        vel.y = new ParticleSystem.MinMaxCurve(-20f, -16f);
        vel.z = new ParticleSystem.MinMaxCurve(-4f, -3f);   // trenin hızıyla geriye savrulur
        var em = ps.emission;
        em.rateOverTime = 0f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.035f;
        r.lengthScale = 1f;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        var fx = TrainFx.Instance;
        if (fx != null) r.sharedMaterial = fx.SoftMat;
        ps.Play();
        return ps;
    }

    void ClearVisuals()
    {
        if (rain != null) Destroy(rain.gameObject);
        if (lightning != null) Destroy(lightning.gameObject);
        if (leakObj != null) Destroy(leakObj.gameObject);
        if (fireObj != null) Destroy(fireObj.gameObject);
    }
}
