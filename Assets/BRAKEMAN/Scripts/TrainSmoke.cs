// ============================================================================
// BRAKEMAN: Son Sefer · TrainSmoke.cs
// Mekanik: Baca dumanı: tekerlekle aynı ritimde 'çuf çuf' topaklar; hız ve basınca göre değişir.
// Neden:   Trenin durumunu dumandan okunabilir yapmak; ağ trafiği yok.
// ============================================================================

using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Lokomotif bacası dumanı (her bilgisayarda yerel görüntü, ağ trafiği yok).
///  - Tren giderken tekerlekle aynı ritimde "çuf çuf" topaklar fırlar; hızlandıkça sıklaşır, basınç arttıkça yükselir.
///  - Ateşçi ocağa kömür atınca bacadan kapkara, kalın bir duman bulutu ve korlar çıkar, sonra yavaşça griye döner.
///  - Ateş sönmüşse (yakıt yok) bacadan sadece ince bir tüten kalır; dururken hafif hafif tüter.
/// Duman topakları Blender'da yapıldı (Tools/Blender/smoke.py → Art/Models/Fx/Fx_Smoke.fbx).
/// Bacanın ağzını "stack" ile (Locomotive/SmokeStack) elle ayarlayabilirsin.
/// </summary>
public class TrainSmoke : MonoBehaviour
{
    [Tooltip("Baca ağzı (duman buradan çıkar). Yeri elle ayarlanabilir.")]
    public Transform stack;
    [Tooltip("Blender duman topakları (Smoke_Puff_A/B/C).")]
    public Mesh[] puffMeshes;
    [Range(0.2f, 2f)] public float thickness = 1f;
    [Tooltip("Tekerleğin bir turunda kaç 'çuf' (gerçek buharlıda 4).")]
    public float chuffsPerTurn = 4f;
    public float wheelCircumference = 4.4f;
    /// <summary>0 ve üstü: trenin hızı yerine bu kullanılır (intro'daki dekor tren için).</summary>
    [HideInInspector] public float speedOverride = -1f;

    ParticleSystem puffs, wisps, embers;
    float lastFuel = -1f, burst, chuffT, idleT;

    void Start()
    {
        if (stack == null) stack = transform;
        puffs = MakePuffs();
        wisps = MakeWisps();
        embers = MakeEmbers();
    }

    // ------------------------------------------------------------------ parçacık sistemleri
    static Material litSmoke;
    static Material LitSmoke
    {
        get
        {
            if (litSmoke != null) return litSmoke;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Lit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            litSmoke = new Material(sh);
            litSmoke.SetColor("_BaseColor", Color.white);
            litSmoke.SetFloat("_Surface", 1f);
            litSmoke.SetFloat("_Blend", 0f);
            litSmoke.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            litSmoke.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            litSmoke.SetFloat("_ZWrite", 0f);
            litSmoke.SetFloat("_Smoothness", 0f);
            litSmoke.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            litSmoke.renderQueue = (int)RenderQueue.Transparent;
            return litSmoke;
        }
    }

    ParticleSystem NewSystem(string name, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(stack, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // tren ilerler, duman arkada kalır
        main.maxParticles = max;
        var em = ps.emission;
        em.rateOverTime = 0f;                                         // hepsini kod yayar (ritimli)
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    ParticleSystem MakePuffs()
    {
        var ps = NewSystem("Smoke_Puffs", 260);
        var main = ps.main;
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var rot = ps.rotationOverLifetime;
        rot.enabled = true; rot.separateAxes = true;
        rot.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f); rot.y = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f); rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.25f, 1f), new Keyframe(1f, 2.6f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.85f, 0.88f), 1f) },
                  new[] { new GradientAlphaKey(0.0f, 0f), new GradientAlphaKey(0.92f, 0.06f), new GradientAlphaKey(0.55f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var vel = ps.limitVelocityOverLifetime;
        vel.enabled = true; vel.limit = 2.5f; vel.dampen = 0.08f;       // fırlar, sonra yavaşlayıp süzülür
        var noise = ps.noise;
        noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.35f; noise.scrollSpeed = 0.2f;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = LitSmoke;
        if (puffMeshes != null && puffMeshes.Length > 0 && puffMeshes[0] != null)
        {
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.SetMeshes(puffMeshes);
        }
        ps.Play();
        return ps;
    }

    ParticleSystem MakeWisps()
    {
        var ps = NewSystem("Smoke_Wisps", 200);
        var main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 2.4f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.5f, 0.12f), new GradientAlphaKey(0.25f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var noise = ps.noise;
        noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.4f;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = TrainFx.Instance != null ? TrainFx.Instance.SoftMat : LitSmoke;
        ps.Play();
        return ps;
    }

    ParticleSystem MakeEmbers()
    {
        var ps = NewSystem("Smoke_Embers", 160);
        var main = ps.main;
        main.gravityModifier = 0.25f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var noise = ps.noise;
        noise.enabled = true; noise.strength = 1.2f; noise.frequency = 1.5f;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = TrainFx.Instance != null ? TrainFx.Instance.GlowMat : LitSmoke;
        ps.Play();
        return ps;
    }

    // ------------------------------------------------------------------ her kare
    void Update()
    {
        if (puffs == null) return;
        float dt = Time.deltaTime;
        var b = Boiler.Instance;
        bool live = b != null && b.IsSpawned;
        float fuel01 = live ? Mathf.Clamp01(b.Fuel.Value / Boiler.MaxFuel) : 0.4f;
        float power = live ? b.PowerFactor : 0.3f;
        bool fireOut = live && b.Fuel.Value <= 0.01f;

        // Ateşçi kömür attı: kara bulut + kor
        if (live)
        {
            float f = b.Fuel.Value;
            if (lastFuel >= 0f && f > lastFuel + 5f) FireBurst();
            lastFuel = f;
        }
        burst = Mathf.MoveTowards(burst, 0f, dt / 5f);

        float speed = speedOverride >= 0f ? speedOverride : Mathf.Abs(TrainController.CurrentSpeed);
        // renk: taze kömürle kapkara, sonra kurşuni, ateş zayıfsa açık gri
        float dark = Mathf.Clamp01(0.25f + burst * 0.75f + power * 0.15f);

        if (speed > 0.4f && !fireOut)
        {
            float rate = Mathf.Clamp(speed / wheelCircumference * chuffsPerTurn, 0.8f, 9f);
            chuffT -= dt * rate;
            if (chuffT <= 0f)
            {
                chuffT += 1f;
                int n = Random.value < 0.4f + burst * 0.5f ? 2 : 1;
                for (int i = 0; i < n; i++) EmitPuff(dark, 3.5f + power * 4f + burst * 2f, 0.9f + power * 0.5f + burst * 0.6f, speed);
                EmitWisp(dark, 2.5f + power * 2f, speed);
                if (Random.value < 0.08f + burst * 0.5f) EmitEmbers(1 + (int)(burst * 3f));
            }
        }
        else
        {
            // dururken / ateş sönükken: yavaş tüten ince duman
            idleT -= dt * (fireOut ? 0.6f : 1.2f + fuel01 * 1.5f + burst * 4f);
            if (idleT <= 0f)
            {
                idleT += 1f;
                if (fireOut) EmitWisp(0.15f, 0.8f, 0f);
                else { EmitPuff(dark, 1.4f + power, 0.6f + burst * 0.5f, 0f); EmitWisp(dark, 1.2f, 0f); }
            }
        }
    }

    public void FireBurst()
    {
        burst = 1f;
        for (int i = 0; i < 6; i++) EmitPuff(1f, Random.Range(4f, 7f), Random.Range(1.1f, 1.6f), TrainController.CurrentSpeed);
        EmitEmbers(18);
    }

    Color SmokeColor(float dark)
    {
        float v = Mathf.Lerp(0.78f, 0.12f, dark) + Random.Range(-0.04f, 0.04f);
        return new Color(v, v, v * 1.02f, 1f);
    }

    void EmitPuff(float dark, float upSpeed, float size, float trainSpeed)
    {
        var ep = new ParticleSystem.EmitParams();
        ep.position = stack.position + Random.insideUnitSphere * 0.12f;
        // dünyada süzülür: tren ilerledikçe arkada kalır; azıcık rüzgar (geriye ve yana)
        ep.velocity = Vector3.up * upSpeed + new Vector3(Random.Range(-0.4f, 0.4f), 0f, -0.8f - trainSpeed * 0.12f);
        ep.startSize = size * thickness * Random.Range(0.8f, 1.2f);
        ep.startLifetime = Random.Range(3.2f, 4.8f) * Mathf.Lerp(1f, 1.4f, dark);
        ep.startColor = SmokeColor(dark);
        puffs.Emit(ep, 1);
    }

    void EmitWisp(float dark, float upSpeed, float trainSpeed)
    {
        var ep = new ParticleSystem.EmitParams();
        ep.position = stack.position + Random.insideUnitSphere * 0.1f;
        ep.velocity = Vector3.up * upSpeed + new Vector3(Random.Range(-0.3f, 0.3f), 0f, -0.6f - trainSpeed * 0.1f);
        ep.startSize = Random.Range(1.0f, 1.6f) * thickness;
        ep.startLifetime = Random.Range(2.5f, 4f);
        var c = SmokeColor(dark * 0.8f); c.a = 0.8f;
        ep.startColor = c;
        wisps.Emit(ep, 1);
    }

    void EmitEmbers(int n)
    {
        for (int i = 0; i < n; i++)
        {
            var ep = new ParticleSystem.EmitParams();
            ep.position = stack.position + Random.insideUnitSphere * 0.08f;
            ep.velocity = Vector3.up * Random.Range(3f, 7f) + Random.insideUnitSphere * 1.2f;
            ep.startSize = Random.Range(0.04f, 0.1f);
            ep.startLifetime = Random.Range(0.8f, 1.8f);
            ep.startColor = new Color(1f, Random.Range(0.45f, 0.75f), 0.15f, 1f);
            embers.Emit(ep, 1);
        }
    }
}
