// ============================================================================
// BRAKEMAN: Son Sefer · LootSites.cs
// Mekanik: Yağma noktası tipleri: her seferde asıl yerleşim ya da Yanan Köy, Askerî Tren Enkazı,
//          Sahra Hastanesi rastgele seçilir.
// Neden:   Her seferin farklı hissettirmesi için.
// ============================================================================

using UnityEngine;

/// <summary>
/// YAĞMA NOKTASI TİPLERİ: her seferde yağma duraklarının yerleşimi rastgele seçilir —
/// asıl yerleşim (köy / kasaba / garnizon) ya da Yanan Köy, Askerî Tren Enkazı, Sahra Hastanesi.
/// Kurucu seferi başlatırken seçer (RoleManager.Sites, durak başına 2 bit), herkes aynı yerleşimi açar.
/// Menüde ve lobide asıl yerleşimler görünür. GameBootstrap kendiliğinden ekler.
/// </summary>
public class LootSites : MonoBehaviour
{
    public static readonly string[] TypeNames = { "Asıl yerleşim", "Yanan Köy", "Askerî Tren Enkazı", "Sahra Hastanesi" };
    int applied = -1;

    public static void Ensure(GameObject host)
    {
        if (host.GetComponent<LootSites>() == null) host.AddComponent<LootSites>();
    }

    /// <summary>Kurucu: her yağma durağı için bir tip (yeni tipler aynı seferde tekrar etmez; ~%35 asıl yerleşim).</summary>
    public static int Roll()
    {
        var ws = WorldScroller.Instance;
        if (ws == null || ws.stations == null) return 0;
        var pool = new System.Collections.Generic.List<int> { 1, 2, 3 };
        int packed = 0, slot = 0;
        foreach (var st in ws.stations)
        {
            if (st == null || st.safeZone) continue;
            int v = 0;
            if (HasVariants(st) && pool.Count > 0 && Random.value > 0.35f)
            {
                int k = Random.Range(0, pool.Count);
                v = pool[k];
                pool.RemoveAt(k);
                if (!HasVariant(st, v)) v = 0;
            }
            packed |= (v & 3) << (slot * 2);
            if (++slot >= 15) break;
        }
        // hiç yeni tip çıkmadıysa birini zorla (her sefer en az bir sürpriz)
        if (packed == 0 && slot > 0)
        {
            int s = Random.Range(0, slot), v = Random.Range(1, 4);
            var st = LootStation(s);
            if (st != null && HasVariant(st, v)) packed |= v << (s * 2);
        }
        return packed;
    }

    static bool HasVariants(Station st) => st.GetComponentsInChildren<SiteVariant>(true).Length > 1;

    static bool HasVariant(Station st, int id)
    {
        foreach (var v in st.GetComponentsInChildren<SiteVariant>(true)) if (v.id == id) return true;
        return false;
    }

    static Station LootStation(int slot)
    {
        var ws = WorldScroller.Instance;
        if (ws == null || ws.stations == null) return null;
        int i = 0;
        foreach (var st in ws.stations)
        {
            if (st == null || st.safeZone) continue;
            if (i++ == slot) return st;
        }
        return null;
    }

    /// <summary>Açık yerleşimin varış notu (" ..." ya da boş).</summary>
    public static string Note(Station st)
    {
        if (st == null) return "";
        foreach (var v in st.GetComponentsInChildren<SiteVariant>(false))
            return string.IsNullOrEmpty(v.arrivalNote) ? "" : " " + v.arrivalNote;
        return "";
    }

    /// <summary>Bu durakta şu an açık olan yerleşim tipi.</summary>
    public static int TypeOf(Station st)
    {
        if (st == null) return 0;
        foreach (var v in st.GetComponentsInChildren<SiteVariant>(false)) return v.id;
        return 0;
    }

    void Update()
    {
        var rm = RoleManager.Instance;
        bool live = rm != null && rm.IsSpawned && rm.Phase.Value != GamePhase.Lobby && !MenuDrive.Running;
        int want = live ? rm.Sites.Value : 0;
        if (want == applied) return;
        if (Apply(want)) applied = want;
    }

    static bool Apply(int packed)
    {
        var ws = WorldScroller.Instance;
        if (ws == null || ws.stations == null) return false;
        int slot = 0;
        foreach (var st in ws.stations)
        {
            if (st == null || st.safeZone) continue;
            int v = (packed >> (slot * 2)) & 3;
            slot++;
            var vars = st.GetComponentsInChildren<SiteVariant>(true);
            if (vars.Length == 0) continue;
            bool found = false;
            foreach (var sv in vars) if (sv.id == v) found = true;
            if (!found) v = 0;
            if (string.IsNullOrEmpty(st.baseName)) st.baseName = st.stationName;
            foreach (var sv in vars)
            {
                bool on = sv.id == v;
                if (sv.gameObject.activeSelf != on) sv.gameObject.SetActive(on);
                if (on) st.stationName = sv.id == 0 || string.IsNullOrEmpty(sv.siteName) ? st.baseName : sv.siteName;
            }
        }
        return true;
    }
}
