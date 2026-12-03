// ============================================================================
// BRAKEMAN: Son Sefer · Station.cs
// Mekanik: İstasyon: yağma noktası (sandıklar var, sis yaklaşmaya devam eder) ya da güvenli durak.
// Neden:   Durma kararını riskli yapmak: ne kadar kalırsan o kadar ganimet, o kadar sis.
// ============================================================================

using UnityEngine;

/// <summary>
/// İstasyon. "distance" = trenin ortası bu mesafedeyken istasyonun ortası trenin yanında olur.
/// İki tür durak var:
///  - Yağma noktası (safeZone = false): sandıklar var, sis yaklaşmaya devam eder (süre baskısı).
///  - Güvenli bölge (safeZone = true): sis durur, yaratık gelmez; ekip "hazır" deyip kalkana kadar beklenir.
///    Sandık yok, tezgahta geliştirme alınır.
/// </summary>
public class Station : MonoBehaviour
{
    public string stationName = "İstasyon";
    /// <summary>Asıl ad (yerleşim tipi değişince stationName değişir).</summary>
    [HideInInspector] public string baseName;
    public string BaseName => string.IsNullOrEmpty(baseName) ? stationName : baseName;
    public float distance = 450f;
    public float platformLength = 100f;
    [Tooltip("Güvenli bölge: sis durur, yaratık gelmez, ekip hazır olana kadar tren bekler.")]
    public bool safeZone;
    [Tooltip("Ana hatta değil, yan kolda: sadece Makasçı kavşakta bu kola saparsa uğranır.")]
    public bool optional;

    /// <summary>Tren buraya uğrayacak mı (yan koldaysa kavşakta seçilmiş olmalı).</summary>
    public bool Active => !optional || SwitchSystem.IsLootChosen(index) || MenuDrive.Running;   // menüde bütün köyler görünür

    /// <summary>WorldScroller.stations içindeki sırası (ganimet kimlikleri için).</summary>
    [HideInInspector] public int index;

    void Start()
    {
        int i = 0;
        foreach (var c in GetComponentsInChildren<LootCrate>(true)) c.crateIndex = i++;
        int z = 0;
        foreach (var lz in GetComponentsInChildren<LootZone>(true)) lz.index = z++;
        if (safeZone) MakeSafeZone();
        else if (z > 0)
        {
            // Yerleşim var: platformdaki karışık sandıklar ve istasyon binası kalkar (yerine yerleşim binaları)
            foreach (var c in GetComponentsInChildren<LootCrate>(true))
                if (c.GetComponentInParent<LootZone>() == null) c.gameObject.SetActive(false);
            foreach (var n in new[] { "Building", "BuildingRoof", "Door", "Window1", "Window2" })
            {
                var b = transform.Find(n);
                if (b != null) b.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>Güvenli bölge görünümü: sandıklar yok, kum torbası barikatlar, projektörler, tabela.</summary>
    void MakeSafeZone()
    {
        foreach (var c in GetComponentsInChildren<LootCrate>(true)) c.gameObject.SetActive(false);

        Material src = null;
        var plat = transform.Find("Platform");
        if (plat != null) src = plat.GetComponent<Renderer>()?.sharedMaterial;
        var bag = new Material(src != null ? src : new Material(Shader.Find("Universal Render Pipeline/Lit")));
        bag.SetColor("_BaseColor", new Color(0.42f, 0.38f, 0.3f));
        var dark = new Material(bag);
        dark.SetColor("_BaseColor", new Color(0.12f, 0.12f, 0.13f));
        var signMat = new Material(bag);
        signMat.SetColor("_BaseColor", new Color(0.1f, 0.35f, 0.15f));
        signMat.EnableKeyword("_EMISSION");
        signMat.SetColor("_EmissionColor", new Color(0.15f, 0.9f, 0.3f) * 1.5f);

        // Kum torbası barikatlar (peron uçları ve arka)
        foreach (float z in new[] { -46f, 46f })
            for (int row = 0; row < 3; row++)
                for (int k = 0; k < 5; k++)
                    Prim(PrimitiveType.Cube, new Vector3(2.6f + k * 1.1f + (row % 2) * 0.5f, 1.15f + row * 0.32f, z),
                        new Vector3(1.0f, 0.32f, 0.6f), bag, true);
        for (int k = 0; k < 8; k++)
            Prim(PrimitiveType.Cube, new Vector3(9.2f, 1.15f, -40f + k * 3f), new Vector3(0.6f, 0.34f, 2.8f), bag, true);

        // Projektörler (beyaz-yeşil güven ışığı)
        foreach (float z in new[] { -30f, 0f, 30f })
        {
            Prim(PrimitiveType.Cylinder, new Vector3(8.6f, 3.5f, z), new Vector3(0.18f, 2.5f, 0.18f), dark, false);
            Prim(PrimitiveType.Cube, new Vector3(8.4f, 6.1f, z), new Vector3(0.6f, 0.45f, 0.6f), dark, false);
            var lgo = new GameObject("SafeLight");
            lgo.transform.SetParent(transform, false);
            lgo.transform.localPosition = new Vector3(7.8f, 5.8f, z);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.8f, 1f, 0.85f);
            l.range = 22f;
            l.intensity = 2.6f;
            l.shadows = LightShadows.None;
        }

        // Tabela
        var board = Prim(PrimitiveType.Cube, new Vector3(7.6f, 4.6f, -8f), new Vector3(0.12f, 1.1f, 6f), signMat, false);
        var tgo = new GameObject("SafeSign");
        tgo.transform.SetParent(transform, false);
        tgo.transform.localPosition = new Vector3(7.5f, 4.6f, -8f);
        tgo.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        var tm = tgo.AddComponent<TextMesh>();
        tm.text = "GÜVENLİ BÖLGE";
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontSize = 64;
        tm.characterSize = 0.07f;
        tm.color = new Color(0.9f, 1f, 0.9f);
        var font = Resources.Load<Font>("Fonts/BebasNeue-Regular");
        if (font != null) { tm.font = font; tgo.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
        _ = board;
    }

    GameObject Prim(PrimitiveType type, Vector3 localPos, Vector3 scale, Material m, bool collider)
    {
        var go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Destroy(go.GetComponent<Collider>());
        return go;
    }
}
