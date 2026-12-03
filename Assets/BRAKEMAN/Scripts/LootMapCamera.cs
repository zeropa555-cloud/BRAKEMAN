// ============================================================================
// BRAKEMAN: Son Sefer · LootMapCamera.cs
// Mekanik: Yağma haritası kamerası: yerleşimi tepeden birkaç saniyede bir küçük pikselli dokuya
//          çeker.
// Neden:   Canlı mini haritayı ucuza üretmek için (Minecraft haritası gibi).
// ============================================================================

using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// YAĞMA HARİTASI kamerası: yağma noktasına varınca yerleşimi tepeden (sis kapalı, ışık açık) birkaç saniyede bir
/// küçük, pikselli bir dokuya çeker (Minecraft haritası gibi). Hareketli şeyler (oyuncular, botlar, sandık sayıları)
/// haritanın üstüne arayüzde canlı çizilir (GameUI.LootMap).
/// Harita yönü: yukarı = raydan yerleşime (+x), sağ = trenin geldiği yön (-z).
/// </summary>
public class LootMapCamera : MonoBehaviour
{
    public static LootMapCamera Instance { get; private set; }

    public static Station Current { get; private set; }
    public static RenderTexture Texture { get; private set; }
    /// <summary>Haritanın kapsadığı dünya alanı.</summary>
    public static float XMin, XMax, ZMin, ZMax;
    public static bool Ready => Texture != null && Current != null && rendered;

    const float PixelSize = 0.42f;    // metre / piksel (iri piksel = Minecraft havası)
    const float Refresh = 3f;

    Camera cam;
    float nextRender;
    bool renderingNow;
    static bool rendered;
    bool fogWas; Color ambWas; AmbientMode ambModeWas;

    public static void Ensure(GameObject host)
    {
        if (Instance == null) host.AddComponent<LootMapCamera>();
    }

    void Awake()
    {
        Instance = this;
        var go = new GameObject("LootMapCamera");
        go.transform.SetParent(transform, false);
        cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.16f, 0.15f, 0.12f);
        cam.nearClipPlane = 1f;
        cam.farClipPlane = 400f;
        cam.cullingMask = ~(1 << 5);   // UI katmanı hariç
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.enabled = false;
        RenderPipelineManager.beginCameraRendering += OnBegin;
        RenderPipelineManager.endCameraRendering += OnEnd;
    }

    void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= OnBegin;
        RenderPipelineManager.endCameraRendering -= OnEnd;
        if (Texture != null) { Texture.Release(); Destroy(Texture); Texture = null; }
        if (Instance == this) Instance = null;
    }

    void LateUpdate()
    {
        var st = LootAssign.CurrentLootStation;
        if (st != Current)
        {
            Current = st;
            rendered = false;
            if (st != null) Setup(st);
        }
        if (renderingNow) { renderingNow = false; cam.enabled = false; }   // tek kare çekildi
        if (Current == null) return;
        if (Time.unscaledTime >= nextRender)
        {
            nextRender = Time.unscaledTime + Refresh;
            cam.enabled = true;          // bu karede bir kez çizer
            renderingNow = true;
        }
    }

    /// <summary>Yerleşimin kapladığı alanı bul, kamerayı ve dokuyu ona göre kur.</summary>
    void Setup(Station st)
    {
        var b = new Bounds(st.transform.position + new Vector3(20f, 0f, 0f), new Vector3(30f, 4f, 80f));
        foreach (var r in st.GetComponentsInChildren<Renderer>())
            if (r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer) && !(r.GetComponent<TextMesh>() != null))
                b.Encapsulate(r.bounds);
        XMin = Mathf.Max(b.min.x, -12f) - 6f; XMax = Mathf.Min(b.max.x, 140f) + 6f;
        float zc = st.transform.position.z;
        ZMin = Mathf.Max(b.min.z, zc - 115f) - 6f; ZMax = Mathf.Min(b.max.z, zc + 115f) + 6f;

        float xs = XMax - XMin, zs = ZMax - ZMin;
        int w = Mathf.Clamp(Mathf.RoundToInt(zs / PixelSize), 64, 1024);
        int h = Mathf.Clamp(Mathf.RoundToInt(xs / PixelSize), 64, 1024);
        if (Texture == null || Texture.width != w || Texture.height != h)
        {
            if (Texture != null) { Texture.Release(); Destroy(Texture); }
            Texture = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, name = "LootMap" };
            Texture.Create();
        }
        cam.targetTexture = Texture;
        cam.orthographicSize = xs * 0.5f;
        cam.aspect = zs / xs;
        // tepeden aşağı bakar; ekranın yukarısı +x (yerleşim), sağı -z
        cam.transform.SetPositionAndRotation(new Vector3((XMin + XMax) * 0.5f, 180f, (ZMin + ZMax) * 0.5f),
            Quaternion.LookRotation(Vector3.down, Vector3.right));
        nextRender = 0f;
    }

    void OnBegin(ScriptableRenderContext ctx, Camera c)
    {
        if (c != cam) return;
        fogWas = RenderSettings.fog; ambWas = RenderSettings.ambientLight; ambModeWas = RenderSettings.ambientMode;
        RenderSettings.fog = false;                                   // tepeden bakınca sis her şeyi yutmasın
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.62f, 0.6f, 0.56f);  // gece de okunabilir harita
    }

    void OnEnd(ScriptableRenderContext ctx, Camera c)
    {
        if (c != cam) return;
        RenderSettings.fog = fogWas; RenderSettings.ambientLight = ambWas; RenderSettings.ambientMode = ambModeWas;
        rendered = true;
    }

    /// <summary>Dünya noktası → harita UV (0..1). Yukarı = +x, sağ = -z.</summary>
    public static Vector2 ToUV(Vector3 w) =>
        new Vector2((ZMax - w.z) / Mathf.Max(1f, ZMax - ZMin), (w.x - XMin) / Mathf.Max(1f, XMax - XMin));

    /// <summary>Dünya yönü (bakış) → haritada açı (derece, sağ = 0, saat yönü tersi).</summary>
    public static float ToMapAngle(Vector3 forward) => Mathf.Atan2(forward.x, -forward.z) * Mathf.Rad2Deg;

    /// <summary>Dünyada metre → haritada UV oranı (x: z ekseni boyu, y: x ekseni boyu).</summary>
    public static Vector2 MetersToUV(float meters) =>
        new Vector2(meters / Mathf.Max(1f, ZMax - ZMin), meters / Mathf.Max(1f, XMax - XMin));
}
