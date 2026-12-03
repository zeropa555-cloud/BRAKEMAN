// ============================================================================
// BRAKEMAN: Son Sefer · LootZone.cs
// Mekanik: Yağma yerleşimindeki bölge (Kömür Deposu, Hurdalık, Cephanelik...); haritada görünür,
//          oyuncular kendini atar.
// Neden:   Takımın yağmada iş bölümü yapabilmesi için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

public enum LootKind : byte
{
    Karisik, // eski karışık sandık
    Komur,
    Hurda,
    Mermi,
    Nadir
}

/// <summary>
/// Yağma yerleşimindeki bir bölge (Kömür Deposu, Hurdalık, Cephanelik...).
/// İçindeki sandıklar bu bölgenin türünü verir. Haritada kutu olarak görünür,
/// oyuncular haritadan bölgeye kendini atar; atananlar bölge tabelasında yazar.
/// Yeri / boyutu Settlement prefabından elle ayarlanabilir, harita kendiliğinden uyar.
/// </summary>
public class LootZone : MonoBehaviour
{
    public static readonly List<LootZone> All = new List<LootZone>();

    public string zoneName = "Bölge";
    public LootKind kind = LootKind.Hurda;
    [Tooltip("Haritadaki kutu boyutu (x = raydan uzaklık yönü, y = ray boyunca), metre.")]
    public Vector2 size = new Vector2(7f, 8f);
    [Tooltip("Duvarlı bina: kapısı önde (raya bakan yüzün ortasında). Botlar kapıdan girip çıkar.")]
    public bool enclosed;

    /// <summary>Kapının hemen dışı / hemen içi (dünya).</summary>
    public Vector3 DoorOutside => transform.TransformPoint(new Vector3(-size.x * 0.5f - 1.0f, 0.05f, 0f));
    public Vector3 DoorInside => transform.TransformPoint(new Vector3(-size.x * 0.5f + 0.9f, 0.05f, 0f));

    public bool Contains(Vector3 world)
    {
        var l = transform.InverseTransformPoint(world);
        return Mathf.Abs(l.x) < size.x * 0.5f && Mathf.Abs(l.y - 1f) < 2.2f && Mathf.Abs(l.z) < size.y * 0.5f;
    }

    /// <summary>Bu noktayı içine alan duvarlı bina (yoksa null).</summary>
    public static LootZone EnclosedAt(Vector3 world)
    {
        foreach (var z in All)
            if (z != null && z.enclosed && z.Contains(world)) return z;
        return null;
    }

    [HideInInspector] public int index;
    public Station Station { get; private set; }
    readonly List<LootCrate> crates = new List<LootCrate>();
    TextMesh label;
    float refresh;

    public static string KindName(LootKind k)
    {
        switch (k)
        {
            case LootKind.Komur: return "kömür";
            case LootKind.Hurda: return "hurda";
            case LootKind.Mermi: return "mermi";
            case LootKind.Nadir: return "nadir parça";
            default: return "karışık";
        }
    }

    public static string KindIcon(LootKind k)
    {
        switch (k)
        {
            case LootKind.Komur: return "coal";
            case LootKind.Hurda: return "scrap";
            case LootKind.Mermi: return "bullet";
            case LootKind.Nadir: return "gem";
            default: return "wrench";
        }
    }

    public static Color KindColor(LootKind k)
    {
        switch (k)
        {
            case LootKind.Komur: return new Color(0.75f, 0.75f, 0.78f);
            case LootKind.Hurda: return new Color(1f, 0.66f, 0.24f);
            case LootKind.Mermi: return new Color(0.95f, 0.85f, 0.35f);
            case LootKind.Nadir: return new Color(0.55f, 0.85f, 1f);
            default: return Color.white;
        }
    }

    void Awake()
    {
        Station = GetComponentInParent<Station>();
        crates.AddRange(GetComponentsInChildren<LootCrate>(true));
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public int Total => crates.Count;
    public int Remaining
    {
        get
        {
            int n = 0;
            foreach (var c in crates) if (c != null && !c.IsLooted) n++;
            return n;
        }
    }

    /// <summary>Bu bölgede açılmamış en yakın sandık.</summary>
    public LootCrate NearestUnlooted(Vector3 from)
    {
        LootCrate best = null;
        float bd = float.MaxValue;
        foreach (var c in crates)
        {
            if (c == null || c.IsLooted) continue;
            float d = (c.transform.position - from).sqrMagnitude;
            if (d < bd) { bd = d; best = c; }
        }
        return best;
    }

    /// <summary>Bu istasyonun bölgeleri (haritadaki sırayla).</summary>
    public static List<LootZone> Of(Station st)
    {
        var list = new List<LootZone>();
        foreach (var z in All) if (z != null && z.Station == st) list.Add(z);
        list.Sort((a, b) => a.index.CompareTo(b.index));
        return list;
    }

    void Start()
    {
        // Tabela: raydan bakınca okunur
        var go = new GameObject("ZoneLabel");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(-size.x * 0.5f - 0.35f, enclosed ? 3.95f : 3.6f, 0f);
        go.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        label = go.AddComponent<TextMesh>();
        label.anchor = TextAnchor.LowerCenter;
        label.alignment = TextAlignment.Center;
        label.fontSize = 64;
        label.characterSize = 0.055f;
        label.richText = true;
        var font = Resources.Load<Font>("Fonts/BebasNeue-Regular");
        if (font != null) { label.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
        UpdateLabel();
    }

    void Update()
    {
        refresh -= Time.deltaTime;
        if (refresh > 0f) return;
        refresh = 0.4f;
        UpdateLabel();
    }

    void UpdateLabel()
    {
        if (label == null) return;
        string who = LootAssign.NamesFor(Station, index);
        int rem = Remaining;
        string head = $"{zoneName.ToUpper(new System.Globalization.CultureInfo("tr-TR"))}  ({rem}/{Total})";
        label.color = rem == 0 ? new Color(0.6f, 0.6f, 0.6f) : KindColor(kind);
        label.text = who != "" ? head + "\n<size=40>" + who + "</size>" : head;
    }
}

/// <summary>
/// Yağma noktasında kim nereye gidiyor. Oyuncu ve botlarda tutulur:
///  -1 = atanmamış, -2 = TRENİ KORUYOR, 0.. = bölge sırası (o istasyonun bölgeleri).
/// </summary>
public static class LootAssign
{
    public const int None = -1;
    public const int Guard = -2;

    /// <summary>Tren şu an hangi yağma noktasında duruyor (yoksa null).</summary>
    public static Station CurrentLootStation
    {
        get
        {
            var tc = TrainController.Instance;
            if (tc == null || !tc.IsSpawned || !tc.IsAtStation(out var st) || st.safeZone) return null;
            return st;
        }
    }

    public static string PlayerName(PlayerController p)
    {
        var rm = RoleManager.Instance;
        var r = rm != null ? rm.RoleOf(p.OwnerClientId) : PlayerRole.None;
        string nick = p.NickName;
        string n = nick != "" ? nick : r != PlayerRole.None ? RoleInfo.Name(r) : $"Oyuncu {p.OwnerClientId + 1}";
        return p.IsOwner ? n + " (sen)" : n;
    }

    public static string BotName(BotController b) => RoleInfo.Name(b.Role.Value) + " bot";

    /// <summary>Bu bölgeye (ya da Guard'a) atananların adları.</summary>
    public static string NamesFor(Station st, int slot)
    {
        if (st == null || CurrentLootStation != st) return "";
        string s = "";
        foreach (var p in PlayerController.All)
            if (p != null && p.Assign.Value == slot) s += (s == "" ? "" : ", ") + PlayerName(p);
        foreach (var b in BotController.All)
            if (b != null && b.Assign.Value == slot) s += (s == "" ? "" : ", ") + BotName(b);
        return s;
    }

    public static int GuardCount
    {
        get
        {
            int n = 0;
            foreach (var p in PlayerController.All) if (p != null && p.Assign.Value == Guard) n++;
            foreach (var b in BotController.All) if (b != null && b.Assign.Value == Guard) n++;
            return n;
        }
    }
}
