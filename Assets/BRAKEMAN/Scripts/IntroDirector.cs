// ============================================================================
// BRAKEMAN: Son Sefer · IntroDirector.cs
// Mekanik: Açılış sahnesi: 'Son Durak' telsizi, madenlerden yükselen sis, peronda bekleyenler,
//          depodaki tren; tuşla geçilir.
// Neden:   Oyunun hikâyesini ve amacını menüden önce sinematik olarak vermek için.
// ============================================================================

using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// AÇILIŞ SAHNESİ (intro). Oyun açılınca menüden önce oynar; BOŞLUK / ESC / ENTER / tık ile geçilir.
/// Hikâye: "Son Durak" telsizi → madenlerden yükselen gri sis → peronda bekleyenler → depoda uyanan yaşlı lokomotif
/// → ekip → kalkış → sis duvarından kaçış → BRAKEMAN · SON SEFER.
/// Ses bandı tek parça (Resources/Intro/intro_audio: müzik + efekt + İngilizce seslendirme), altyazı Türkçe.
/// Set (Prefabs/IntroSet) haritanın uzağında durur; çekim noktaları (Shot1..7 / From, To, Look) elle ayarlanabilir.
/// En başta altın at-ejderha LOGO animasyonu oynar (Resources/Intro/logo_intro video + logo_audio; Blender: logo_anim.py).
/// </summary>
public class IntroDirector : MonoBehaviour
{
    public static bool Playing { get; private set; }

    [Tooltip("Oyun açılınca otomatik oynasın (editörde hızlı test için kapatabilirsin).")]
    public bool playOnStart = true;

    [Header("Set")]
    public Transform content;            // setin görünen kısmı (intro bitince kapanır)
    public Transform[] shots;            // her çekimde From / To / (Look) çocukları
    public Transform propTrain;          // kalkan tren (z ekseninde ilerler)
    public Transform trainLook;          // kameranın takip ettiği nokta (lokomotif önü)
    public TrainSmoke smoke;
    public Light fireLight;
    public Light[] flickerLights;
    public Animator fireman;
    public Transform[] crew;             // yürüyen ekip (Shot5)
    public Transform[] walkers;          // peronda yaklaşan zombiler (Shot3)
    public Transform townFog, platformFog, fogWall;

    // zaman çizelgesi (intro_score.py ile aynı)
    static readonly float[] ShotStart = { 0f, 10f, 20f, 30f, 42f, 52f, 62f };
    static readonly float[] ShotEnd = { 10f, 20f, 30f, 42f, 52f, 62f, 77f };
    static readonly float[] ShotFov = { 38f, 50f, 46f, 55f, 48f, 52f, 45f };
    const float End = 77f, TitleAt = 69.2f, TrainStart = 53.2f, Accel = 0.55f, MaxV = 9f, FireAt = 35.8f;
    static readonly (float t, float len, bool radio, string tr)[] Subs =
    {
        (1.5f, 7.6f, true, "...bunu duyan varsa... burası Son Durak. Tekrarlıyorum... burası Son Durak. Hâlâ buradayız."),
        (10.8f, 7.8f, false, "O sonbahar madenlerden yükseldi. Gri bir sis. Ağır... sabırlı. Hiç durmadı."),
        (20.8f, 6.4f, false, "Neye dokunduysa onu aldı. Önce köpekler geri döndü. Sonra... insanlar."),
        (30.8f, 9.2f, false, "Yollar artık yok. Elimizde sadece raylar kaldı. Bir de hâlâ koşmayı hatırlayan yaşlı bir lokomotif."),
        (42.8f, 8.2f, false, "Bir makinist. Bir ateşçi. Bir makasçı. Bir nişancı. Ve bizi doyuracak biri."),
        (54.0f, 6.9f, true, "...sis güneye ilerliyor. Uzun süre durmayın. Ve ne olursa olsun... ateşin sönmesine izin vermeyin."),
        (63.0f, 4.3f, false, "Ateşi canlı tutun. Ve arkanıza bakmayın."),
    };

    Camera cam;
    AudioSource audioSrc;
    Canvas canvas;
    Image black, barTop, barBottom;
    Text sub, title, subtitle, hint;
    float t;
    bool skipping, finished, fired;
    Vector3 trainHome, fogWallHome;
    Vector3[] crewHome, walkerHome;
    ParticleSystem[] fogPs;
    float fogDensityBase;
    Color fogColorBase;
    bool fogWas;

    bool logoPhase;

    static bool SkipPressed()
    {
        var kb = Keyboard.current; var ms = Mouse.current;
        return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
               || (ms != null && ms.leftButton.wasPressedThisFrame);
    }

    /// <summary>Altın logo videosu (VARKHUN): RenderTexture → tam ekran UI; bitince / geçilince kararır, intro başlar.</summary>
    IEnumerator PlayLogo()
    {
        var clip = Resources.Load<VideoClip>("Intro/logo_intro");
        if (clip == null) { Debug.LogWarning("[BRAKEMAN] Logo videosu yok: Resources/Intro/logo_intro"); yield break; }
        int maskWas = cam.cullingMask;
        Color bgWas = cam.backgroundColor;
        cam.cullingMask = 0;                    // logo sırasında set görünmesin
        cam.backgroundColor = Color.black;

        // tam ekran siyah perde + video görüntüsü (en üstte)
        var cgo = new GameObject("LogoCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        var lc = cgo.GetComponent<Canvas>();
        lc.renderMode = RenderMode.ScreenSpaceOverlay;
        lc.sortingOrder = 900;
        var sc = cgo.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;
        var group = cgo.GetComponent<CanvasGroup>();
        var bgo = new GameObject("Black", typeof(RectTransform), typeof(Image));
        bgo.transform.SetParent(cgo.transform, false);
        var brt = (RectTransform)bgo.transform; brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
        bgo.GetComponent<Image>().color = Color.black;
        var rt = new RenderTexture((int)clip.width, (int)clip.height, 0);
        var igo = new GameObject("Video", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        igo.transform.SetParent(cgo.transform, false);
        var raw = igo.GetComponent<RawImage>();
        raw.texture = rt;
        raw.color = new Color(1f, 1f, 1f, 0f);
        var fit = igo.GetComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = (float)clip.width / Mathf.Max(1, (int)clip.height);

        var vp = cgo.AddComponent<VideoPlayer>();
        vp.playOnAwake = false;
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.targetTexture = rt;
        vp.audioOutputMode = VideoAudioOutputMode.None;
        vp.isLooping = false;
        vp.skipOnDrop = true;
        vp.clip = clip;
        bool failed = false;
        vp.errorReceived += (_, msg) => { failed = true; Debug.LogWarning("[BRAKEMAN] Logo videosu oynatılamadı: " + msg); };
        vp.Prepare();
        for (float w = 0f; !vp.isPrepared && !failed && w < 6f; w += Time.unscaledDeltaTime) yield return null;

        AudioSource la = null;
        if (vp.isPrepared && !failed)
        {
            var aud = Resources.Load<AudioClip>("Intro/logo_audio");
            vp.Play();
            // ilk kare gelene kadar bekle (siyah), sonra ses ile birlikte başlat
            for (float w = 0f; vp.frame < 1 && w < 2f; w += Time.unscaledDeltaTime) yield return null;
            if (aud != null)
            {
                la = cam.gameObject.AddComponent<AudioSource>();
                la.clip = aud; la.spatialBlend = 0f; la.volume = 1f;
                la.Play();
            }
            raw.color = Color.white;
            float len = (float)clip.length, tt = 0f;
            bool skipped = false;
            while (tt < len && !failed)
            {
                tt += Time.unscaledDeltaTime;
                if (tt > 0.4f && SkipPressed()) { skipped = true; break; }
                raw.color = new Color(1f, 1f, 1f, Mathf.Clamp01((len - tt) / 0.8f));   // sonda siyaha kararır
                if (!vp.isPlaying && tt > 1f) break;
                yield return null;
            }
            if (skipped)
            {
                float a0 = raw.color.a, v0 = la != null ? la.volume : 0f;
                for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / 0.35f)
                {
                    raw.color = new Color(1f, 1f, 1f, Mathf.Lerp(a0, 0f, k));
                    if (la != null) la.volume = Mathf.Lerp(v0, 0f, k);
                    yield return null;
                }
                if (la != null) Destroy(la);
            }
            else if (la != null) Destroy(la, 2.2f);   // ateşin çıtırtısı biraz sürsün
        }
        vp.Stop();
        for (float w = 0f; w < 0.35f; w += Time.unscaledDeltaTime) yield return null;   // kısa siyah nefes
        Destroy(cgo);
        rt.Release(); Destroy(rt);
        cam.cullingMask = maskWas;
        cam.backgroundColor = bgWas;
    }

    static IntroDirector inst;
    bool homesSaved;

    /// <summary>Ana menüden introyu yeniden oynat.</summary>
    public static bool CanReplay => inst != null && !Playing && inst.content != null;

    public static void Replay()
    {
        if (!CanReplay) return;
        inst.Restart();
    }

    void Restart()
    {
        // önceki oynatmanın taşıdığı şeyleri yerine koy
        if (homesSaved)
        {
            if (propTrain != null) propTrain.localPosition = trainHome;
            if (fogWall != null) fogWall.localPosition = fogWallHome;
            if (crew != null && crewHome != null) for (int i = 0; i < crew.Length; i++) if (crew[i] != null) crew[i].localPosition = crewHome[i];
            if (walkers != null && walkerHome != null) for (int i = 0; i < walkers.Length; i++) if (walkers[i] != null) walkers[i].localPosition = walkerHome[i];
        }
        if (fogPs != null) foreach (var ps in fogPs) if (ps != null) Destroy(ps.gameObject);
        fogPs = null;
        finished = false;
        skipping = false;
        fired = false;
        t = 0f;
        enabled = true;
        StartCoroutine(Begin());
    }

    void Awake() => inst = this;

    void Start()
    {
        if (content != null) content.gameObject.SetActive(false);
        if (!playOnStart || Application.isBatchMode) { enabled = false; return; }
        StartCoroutine(Begin());
    }

    IEnumerator Begin()
    {
        yield return null;   // GameBootstrap / GameUI açılış ayarlarını bitirsin
        Playing = true;
        if (content != null) content.gameObject.SetActive(true);
        GameUI.SetHidden(true);
        GameAudio.SuppressMusic = true;
        var gb = GameBootstrap.Instance;
        if (gb != null && gb.menuCamera != null) gb.menuCamera.gameObject.SetActive(false);

        var cgo = new GameObject("IntroCamera");
        cam = cgo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = RenderSettings.fogColor;
        cam.farClipPlane = 900f;
        cam.nearClipPlane = 0.05f;
        cgo.AddComponent<AudioListener>();
        cgo.tag = "MainCamera";

        // ---- önce logo
        logoPhase = true;
        yield return PlayLogo();
        logoPhase = false;

        fogWas = RenderSettings.fog;
        fogDensityBase = RenderSettings.fogDensity;
        fogColorBase = RenderSettings.fogColor;

        var clip = Resources.Load<AudioClip>("Intro/intro_audio");
        audioSrc = cgo.AddComponent<AudioSource>();
        audioSrc.clip = clip;
        audioSrc.spatialBlend = 0f;
        audioSrc.volume = 1f;
        if (clip != null) audioSrc.Play();

        if (!homesSaved)
        {
            homesSaved = true;
            if (propTrain != null) trainHome = propTrain.localPosition;
            if (fogWall != null) fogWallHome = fogWall.localPosition;
            if (crew != null) { crewHome = new Vector3[crew.Length]; for (int i = 0; i < crew.Length; i++) if (crew[i] != null) crewHome[i] = crew[i].localPosition; }
            if (walkers != null) { walkerHome = new Vector3[walkers.Length]; for (int i = 0; i < walkers.Length; i++) if (walkers[i] != null) walkerHome[i] = walkers[i].localPosition; }
        }
        BuildFog();
        BuildUi();
        t = 0f;
    }

    // ------------------------------------------------------------------ sis parçacıkları
    void BuildFog()
    {
        var mat = TrainFx.Instance != null ? TrainFx.Instance.SoftMat : null;
        fogPs = new[]
        {
            FogBank(townFog, mat, new Vector3(50f, 4f, 90f), 9f, 22f, 0.10f, 60),
            FogBank(platformFog, mat, new Vector3(30f, 4f, 50f), 8f, 20f, 0.13f, 60),
            FogBank(fogWall, mat, new Vector3(40f, 14f, 10f), 14f, 26f, 0.85f, 90),
        };
    }

    ParticleSystem FogBank(Transform at, Material mat, Vector3 box, float minSize, float maxSize, float alpha, float rate)
    {
        if (at == null || mat == null) return null;
        var go = new GameObject("Fog_" + at.name);
        go.transform.SetParent(at, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = false; main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var c = Color.Lerp(RenderSettings.fogColor, new Color(0.62f, 0.64f, 0.66f), 0.6f); c.a = alpha;
        main.startColor = c;
        main.maxParticles = 600;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = rate;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }

    // ------------------------------------------------------------------ arayüz
    void BuildUi()
    {
        var cgo = new GameObject("IntroCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var sc = cgo.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;
        var head = Resources.Load<Font>("Fonts/BebasNeue-Regular");
        var body = Resources.Load<Font>("Fonts/BarlowCondensed-Medium");

        barTop = Rect(cgo.transform, "BarTop", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -120), new Vector2(0, 0), Color.black);
        barBottom = Rect(cgo.transform, "BarBottom", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 120), Color.black);
        sub = Txt(cgo.transform, "Sub", body, 40, TextAnchor.MiddleCenter, new Vector2(0.08f, 0f), new Vector2(0.92f, 0f), new Vector2(0, 8), new Vector2(0, 116));
        title = Txt(cgo.transform, "Title", head, 230, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -40), new Vector2(0, 230));
        title.text = "BRAKEMAN";
        subtitle = Txt(cgo.transform, "Subtitle", head, 64, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -130), new Vector2(0, -50));
        subtitle.text = "SON SEFER";
        subtitle.color = new Color(1f, 0.66f, 0.24f, 0f);
        title.color = new Color(1f, 1f, 1f, 0f);
        hint = Txt(cgo.transform, "Hint", body, 26, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-520, -110), new Vector2(-40, -20));
        hint.text = "BOŞLUK / ESC  ·  GEÇ";
        hint.color = new Color(1f, 1f, 1f, 0f);
        black = Rect(cgo.transform, "Black", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.black);
    }

    static Image Rect(Transform p, string n, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax, Color c)
    {
        var go = new GameObject(n, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(p, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = amin; rt.anchorMax = amax; rt.offsetMin = omin; rt.offsetMax = omax;
        var im = go.GetComponent<Image>(); im.color = c; im.raycastTarget = false;
        return im;
    }

    static Text Txt(Transform p, string n, Font f, int size, TextAnchor a, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
    {
        var go = new GameObject(n, typeof(RectTransform), typeof(Text), typeof(Shadow));
        go.transform.SetParent(p, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = amin; rt.anchorMax = amax; rt.offsetMin = omin; rt.offsetMax = omax;
        var tx = go.GetComponent<Text>();
        tx.font = f; tx.fontSize = size; tx.alignment = a; tx.color = Color.white; tx.raycastTarget = false;
        tx.horizontalOverflow = HorizontalWrapMode.Wrap; tx.verticalOverflow = VerticalWrapMode.Overflow;
        var sh = go.GetComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.85f); sh.effectDistance = new Vector2(2, -2);
        return tx;
    }

    // ------------------------------------------------------------------ her kare
    void Update()
    {
        if (!Playing || cam == null || logoPhase) return;
        float dt = Time.deltaTime;
        // ses ile birebir zaman (kare atlamalarında kaymasın)
        if (audioSrc != null && audioSrc.clip != null && audioSrc.isPlaying) t = audioSrc.time;
        else t += dt;

        var kb = Keyboard.current; var ms = Mouse.current;
        bool skip = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                    || (ms != null && ms.leftButton.wasPressedThisFrame && t > 1f);
        if (skip && !skipping) { skipping = true; StartCoroutine(Finish(0.7f)); }
        if (!skipping && t >= End - 0.05f) { skipping = true; StartCoroutine(Finish(0.01f)); }

        UpdateCamera();
        UpdateWorld(dt);
        UpdateUi();
    }

    int ShotAt(float time)
    {
        for (int i = ShotStart.Length - 1; i >= 0; i--) if (time >= ShotStart[i]) return i;
        return 0;
    }

    void UpdateCamera()
    {
        int s = ShotAt(t);
        if (shots == null || s >= shots.Length || shots[s] == null) return;
        var shot = shots[s];
        var from = shot.Find("From"); var to = shot.Find("To"); var look = shot.Find("Look");
        float k = Mathf.InverseLerp(ShotStart[s], ShotEnd[s], t);
        float e = k * k * (3f - 2f * k);
        Vector3 pos = from != null && to != null ? Vector3.Lerp(from.position, to.position, e) : shot.position;
        // el kamerası gibi hafif nefes
        pos += new Vector3(Mathf.PerlinNoise(t * 0.25f, 1.3f) - 0.5f, Mathf.PerlinNoise(2.1f, t * 0.25f) - 0.5f, 0f) * 0.06f;
        cam.transform.position = pos;
        Vector3 target;
        if ((s == 5 || s == 6) && trainLook != null) target = trainLook.position + (s == 6 ? new Vector3(0f, 0f, -14f) : Vector3.zero);
        else if (look != null) target = look.position;
        else target = pos + (to != null ? to.forward : shot.forward);
        var want = Quaternion.LookRotation(target - pos);
        cam.transform.rotation = (s == 5 || s == 6) && t - ShotStart[s] > 0.05f ? Quaternion.Slerp(cam.transform.rotation, want, 3f * Time.deltaTime) : want;
        cam.fieldOfView = ShotFov[Mathf.Min(s, ShotFov.Length - 1)];
    }

    void UpdateWorld(float dt)
    {
        // kalkan tren
        if (propTrain != null)
        {
            float tt = Mathf.Max(0f, t - TrainStart);
            float tMax = MaxV / Accel;
            float d = tt < tMax ? 0.5f * Accel * tt * tt : 0.5f * Accel * tMax * tMax + MaxV * (tt - tMax);
            propTrain.localPosition = trainHome + new Vector3(0f, 0f, d);
            if (smoke != null) smoke.speedOverride = t >= TrainStart ? Mathf.Min(MaxV, Accel * tt) : 0f;
        }
        // ocak harlaması
        if (fireLight != null)
        {
            float flare = t >= FireAt ? Mathf.Exp(-(t - FireAt) * 0.9f) : 0f;
            fireLight.intensity = 0.8f + Mathf.PerlinNoise(t * 6f, 0.3f) * 0.6f + flare * 7f;
        }
        if (!fired && t >= FireAt) { fired = true; if (smoke != null) smoke.FireBurst(); }
        if (fireman != null) fireman.SetBool("Working", t > 31f && t < 36.5f);
        // titreyen lambalar
        if (flickerLights != null)
            for (int fi = 0; fi < flickerLights.Length; fi++)
                if (flickerLights[fi] != null) flickerLights[fi].enabled = Mathf.PerlinNoise(t * 9f, fi * 3.7f + 0.5f) > 0.32f;
        // yürüyen ekip (Shot5): kameraya doğru
        if (crew != null && crewHome != null)
            for (int i = 0; i < crew.Length; i++)
            {
                if (crew[i] == null) continue;
                float w = Mathf.Clamp(t - 41.5f, 0f, 11f);
                crew[i].localPosition = crewHome[i] + new Vector3(0f, 0f, w * 1.25f);
                var an = crew[i].GetComponentInChildren<Animator>();
                if (an != null) { an.SetFloat("Speed", t > 41.5f && t < 52.5f ? 1.6f : 0f); an.SetFloat("MoveMul", 1f); }
            }
        // peronda yaklaşan zombiler (Shot3)
        if (walkers != null && walkerHome != null)
            for (int i = 0; i < walkers.Length; i++)
            {
                if (walkers[i] == null) continue;
                float w = Mathf.Clamp(t - 20f, 0f, 10f);
                walkers[i].localPosition = walkerHome[i] + walkers[i].forward * (w * (0.35f + 0.1f * i));
                var an = walkers[i].GetComponentInChildren<Animator>();
                if (an != null) { an.SetFloat("Speed", t > 20f && t < 30f ? 0.9f : 0f); an.SetFloat("MoveMul", 1f); }
            }
        // sis duvarı treni kovalar: tren kalkınca depoyu yutarak ilerler
        if (fogWall != null)
            fogWall.localPosition = fogWallHome + new Vector3(0f, 0f, Mathf.Max(0f, t - 55f) * 3.6f);
        RenderSettings.fogDensity = Mathf.Lerp(fogDensityBase, fogDensityBase * 1.6f, Mathf.InverseLerp(10f, 25f, t) * (1f - Mathf.InverseLerp(30f, 34f, t)));
    }

    void UpdateUi()
    {
        // kararma: açılış, çekim geçişleri, kapanış
        float a = 0f;
        a = Mathf.Max(a, 1f - Mathf.InverseLerp(0f, 2.2f, t));
        foreach (var st in ShotStart)
        {
            if (st <= 0f) continue;
            float d = Mathf.Abs(t - st);
            if (d < 0.45f) a = Mathf.Max(a, 1f - d / 0.45f);
        }
        if (t > 73.5f) a = Mathf.Max(a, Mathf.InverseLerp(73.5f, 76.5f, t));
        if (!skipping || black.color.a < a) black.color = new Color(0, 0, 0, a);

        // altyazı
        string s = ""; bool radio = false;
        foreach (var x in Subs)
            if (t >= x.t && t <= x.t + x.len + 0.4f) { s = x.tr; radio = x.radio; }
        sub.text = s;
        sub.fontStyle = radio ? FontStyle.Italic : FontStyle.Normal;
        sub.color = radio ? new Color(0.78f, 0.88f, 1f, 1f) : new Color(1f, 0.97f, 0.9f, 1f);

        // başlık
        float ta = Mathf.InverseLerp(TitleAt, TitleAt + 2.2f, t) * (1f - Mathf.InverseLerp(74.5f, 76.5f, t));
        title.color = new Color(1f, 1f, 1f, ta);
        subtitle.color = new Color(1f, 0.66f, 0.24f, Mathf.InverseLerp(TitleAt + 1f, TitleAt + 3f, t) * (1f - Mathf.InverseLerp(74.5f, 76.5f, t)));
        title.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.06f, 1f, ta);
        hint.color = new Color(1f, 1f, 1f, Mathf.InverseLerp(1.5f, 3f, t) * 0.55f * (t < TitleAt ? 1f : 0f));
    }

    IEnumerator Finish(float fadeSeconds)
    {
        float a0 = black != null ? black.color.a : 1f;
        float v0 = audioSrc != null ? audioSrc.volume : 0f;
        for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeSeconds))
        {
            if (black != null) black.color = new Color(0, 0, 0, Mathf.Lerp(a0, 1f, k));
            if (audioSrc != null) audioSrc.volume = Mathf.Lerp(v0, 0f, k);
            yield return null;
        }
        Cleanup();
    }

    void Cleanup()
    {
        if (finished) return;
        finished = true;
        Playing = false;
        RenderSettings.fogDensity = fogDensityBase;
        RenderSettings.fogColor = fogColorBase;
        RenderSettings.fog = fogWas;
        if (cam != null) Destroy(cam.gameObject);
        if (canvas != null) Destroy(canvas.gameObject);
        if (content != null) content.gameObject.SetActive(false);
        var gb = GameBootstrap.Instance;
        if (gb != null && gb.menuCamera != null) gb.menuCamera.gameObject.SetActive(true);
        GameUI.SetHidden(false);
        GameAudio.SuppressMusic = false;
        enabled = false;
    }

    void OnDisable()
    {
        if (Playing && !finished) Cleanup();
    }
}
