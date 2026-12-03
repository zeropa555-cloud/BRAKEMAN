// ============================================================================
// BRAKEMAN: Son Sefer · TrainFx.cs
// Mekanik: Tren efektleri: vagon koparken kıvılcım ve parlama, fırlayan parçalar, ekran sarsıntısı.
// Neden:   Vagon kaybını dramatik bir an yapmak için; her bilgisayarda yerel.
// ============================================================================

using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tren efektleri (her bilgisayarda yerel): vagon koparken bağlantıda patlayan kıvılcım + parlama,
/// fırlayan kırık parçalar (Blender: fx.py), ekran sarsıntısı; kopan vagonun tekerleklerinden kıvılcım.
/// Train prefabının kökünde durur; modelleri sahne kurucu atar.
/// </summary>
public class TrainFx : MonoBehaviour
{
    public static TrainFx Instance { get; private set; }

    [Header("Blender: fx.py")]
    public Mesh sparkMesh;
    public Material sparkMaterial;
    public GameObject[] debris;

    [Header("Kopma")]
    public int sparkBurst = 160;
    public int debrisCount = 10;
    public float flashIntensity = 14f;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    Material SparkMat
    {
        get
        {
            if (sparkMaterial == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                sparkMaterial = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
                sparkMaterial.SetColor("_BaseColor", new Color(3f, 3f, 3f, 1f));
            }
            return sparkMaterial;
        }
    }

    /// <summary>Vagon bağlantısı koptu: kıvılcım, parlama, parçalar, ses, sarsıntı.</summary>
    public void CouplingBreak(Vector3 point, Vector3 back)
    {
        GameAudio.Play("crash", point, 1f);

        // parlama: beyaz-turuncu, titreyerek söner (iki dalga)
        Flash(point, flashIntensity, 16f, 0.45f);
        Flash(point + Vector3.up * 0.3f, flashIntensity * 0.5f, 9f, 0.9f);

        // kıvılcım patlaması (yere düşüp seker)
        var ps = MakeSparks("Fx_CouplingSparks", point, null, false);
        var em = ps.emission;
        em.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)sparkBurst),
            new ParticleSystem.Burst(0.07f, (short)(sparkBurst / 2)),
            new ParticleSystem.Burst(0.18f, (short)(sparkBurst / 4)),
        });
        ps.Play();
        Destroy(ps.gameObject, 3f);

        // kırık parçalar fırlar
        for (int i = 0; i < debrisCount; i++) SpawnDebris(point, back);

        // yakındakilerin ekranı sarsılır
        var lp = PlayerController.Local;
        if (lp != null)
        {
            float d = Vector3.Distance(lp.transform.position, point);
            float amt = Mathf.Lerp(1f, 0.15f, Mathf.InverseLerp(6f, 45f, d));
            lp.AddShake(amt);
        }
    }

    /// <summary>Kopan vagonun tekerlek kıvılcımı (dönen tekerlek rayı sürterken). Durdurmak için emission'ı kapat.</summary>
    public ParticleSystem WheelSparks(Transform wagon, Vector3 localPos)
    {
        var ps = MakeSparks("Fx_WheelSparks", wagon.TransformPoint(localPos), wagon, true);
        var main = ps.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
        var em = ps.emission;
        em.rateOverTime = 90f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 35f;
        sh.radius = 0.1f;
        ps.transform.localRotation = Quaternion.Euler(-20f, 180f, 0f);   // geriye ve hafif yukarı saçılır
        ps.Play();
        return ps;
    }

    /// <summary>Renkli kıvılcım patlaması (fişek, vb.).</summary>
    public void Burst(Vector3 pos, int count, Color c0, Color c1, float speed, float life, float gravity)
    {
        var ps = MakeSparks("Fx_Burst", pos, null, false);
        var main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.35f, speed);
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
        main.gravityModifier = gravity;
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
        var coll = ps.collision;
        coll.enabled = false;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        ps.Play();
        Destroy(ps.gameObject, life + 1f);
    }

    Material smokeMat;
    /// <summary>Yarı saydam duman/iz malzemesi (parçacık shader'ı, alfa karışım).</summary>
    public Material SmokeMat
    {
        get
        {
            if (smokeMat == null)
            {
                smokeMat = new Material(SparkMat);
                smokeMat.SetColor("_BaseColor", Color.white);
                smokeMat.SetFloat("_Surface", 1f);
                smokeMat.SetFloat("_Blend", 0f);
                smokeMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                smokeMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                smokeMat.SetFloat("_ZWrite", 0f);
                smokeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                smokeMat.renderQueue = (int)RenderQueue.Transparent;
            }
            return smokeMat;
        }
    }

    public Material Spark => SparkMat;

    static Texture2D softTex;
    /// <summary>Yumuşak yuvarlak leke (parçacıklar kare görünmesin).</summary>
    static Texture2D SoftTex
    {
        get
        {
            if (softTex != null) return softTex;
            const int N = 64;
            softTex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            softTex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            softTex.SetPixels32(px);
            softTex.Apply();
            return softTex;
        }
    }

    Material softMat, glowMat;
    /// <summary>Yumuşak yarı saydam parçacık (duman, buhar, yağmur).</summary>
    public Material SoftMat
    {
        get
        {
            if (softMat == null)
            {
                softMat = new Material(SmokeMat);
                softMat.SetTexture("_BaseMap", SoftTex);
            }
            return softMat;
        }
    }

    /// <summary>Yumuşak, ışık gibi parlayan (toplamalı) parçacık — alev.</summary>
    public Material GlowMat
    {
        get
        {
            if (glowMat == null)
            {
                glowMat = new Material(SmokeMat);
                glowMat.SetTexture("_BaseMap", SoftTex);
                glowMat.SetFloat("_Blend", 2f);
                glowMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                glowMat.SetFloat("_DstBlend", (float)BlendMode.One);
                glowMat.SetColor("_BaseColor", new Color(2f, 2f, 2f, 1f));
            }
            return glowMat;
        }
    }

    /// <summary>Sürekli yayan yumuşak parçacık sistemi (alev, duman, buhar).</summary>
    public ParticleSystem Emitter(string name, Transform parent, Vector3 localPos, Material mat, float rate,
                                  Vector2 life, Vector2 speed, Vector2 size, Color c0, Color c1, float gravity, float spread)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = spread;
        sh.radius = 0.15f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.6f)));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    ParticleSystem MakeSparks(string name, Vector3 pos, Transform parent, bool loop)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = loop ? 1f : 0.5f;
        main.loop = loop;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 11f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.gravityModifier = 1.3f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.55f), new Color(1f, 0.5f, 0.12f));

        var em = ps.emission;
        em.rateOverTime = 0f;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.15f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.15f), 0.4f), new GradientColorKey(new Color(0.7f, 0.12f, 0.03f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.15f)));

        var coll = ps.collision;
        coll.enabled = true;
        coll.type = ParticleSystemCollisionType.World;
        coll.quality = ParticleSystemCollisionQuality.Medium;
        coll.bounce = 0.35f;
        coll.dampen = 0.45f;
        coll.lifetimeLoss = 0.25f;
        coll.radiusScale = 0.2f;

        var r = go.GetComponent<ParticleSystemRenderer>();
        if (sparkMesh != null)
        {
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = sparkMesh;
            r.alignment = ParticleSystemRenderSpace.Velocity;   // iğne uçuş yönüne bakar
        }
        else
        {
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.lengthScale = 3f;
        }
        r.sharedMaterial = SparkMat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    void Flash(Vector3 pos, float intensity, float range, float duration)
    {
        var go = new GameObject("Fx_Flash");
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.78f, 0.45f);
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        var f = go.AddComponent<FxLightFade>();
        f.duration = duration;
    }

    void SpawnDebris(Vector3 point, Vector3 back)
    {
        GameObject go;
        if (debris != null && debris.Length > 0)
        {
            var src = debris[Random.Range(0, debris.Length)];
            if (src == null) return;
            go = Instantiate(src);
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.localScale = Vector3.one * Random.Range(0.05f, 0.12f);
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().material.SetColor("_BaseColor", new Color(0.15f, 0.14f, 0.13f));
        }
        go.name = "Fx_Debris";
        go.transform.position = point + Random.insideUnitSphere * 0.25f;
        go.transform.rotation = Random.rotation;
        foreach (var rr in go.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = ShadowCastingMode.Off;

        // çarpışma kutusu: görüntünün sınırları kadar
        var rend = go.GetComponentInChildren<Renderer>();
        var bc = go.AddComponent<BoxCollider>();
        if (rend != null)
        {
            var b = rend.bounds;
            bc.center = go.transform.InverseTransformPoint(b.center);
            Vector3 ls = go.transform.lossyScale;
            var mf = rend.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && rend.transform == go.transform)
            {
                bc.center = mf.sharedMesh.bounds.center;
                bc.size = Vector3.Max(mf.sharedMesh.bounds.size, Vector3.one * 0.02f);
            }
            else bc.size = Vector3.one * Mathf.Max(0.04f, b.extents.magnitude / Mathf.Max(0.001f, ls.x));
        }

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 2f;
        Vector3 side = Vector3.right * Random.Range(-3.5f, 3.5f);
        rb.linearVelocity = back * Random.Range(1f, 4f) + side + Vector3.up * Random.Range(2f, 5.5f);
        rb.angularVelocity = Random.insideUnitSphere * 14f;
        Destroy(go, 6f);
    }
}
