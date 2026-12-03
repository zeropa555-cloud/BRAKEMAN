// ============================================================================
// BRAKEMAN: Son Sefer · LootCrate.cs
// Mekanik: Ganimet sandığı: [E] basılı tut (1.2 sn); bölge türüne göre içerik.
// Neden:   Yağmayı kısa ama riskli bir etkileşim yapmak için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// İstasyondaki ganimet sandığı. Herkes açabilir: [E] basılı tut (1.2 sn).
/// Türü belliyse (yerleşim bölgeleri) hep aynı şeyi verir; karışıksa rastgele.
/// </summary>
public class LootCrate : Interactable
{
    public static readonly List<LootCrate> All = new List<LootCrate>();

    public bool rare;
    public LootKind kind = LootKind.Karisik;
    public LootKind Kind => kind == LootKind.Karisik && rare ? LootKind.Nadir : kind;
    public float openTime = 1.2f;

    [HideInInspector] public int crateIndex;
    Station station;
    float progress;
    float lastHold;
    bool sent;
    bool looks; // ezilmiş görünüm uygulandı mı
    Vector3 baseScale;
    Supplies tracked;

    public int Id => (station != null ? station.index : 0) * 100 + crateIndex;
    public Station Station => station;
    public bool IsLooted => Supplies.Instance != null && Supplies.Instance.IsLooted(Id);

    /// <summary>Botun açarken durduğu nokta (trene bakan taraf, platform üstü).</summary>
    public Vector3 StandPoint
    {
        get
        {
            Vector3 p = transform.position;
            return new Vector3(p.x - 0.9f, 1.02f, p.z);
        }
    }

    void Awake()
    {
        station = GetComponentInParent<Station>();
        baseScale = transform.localScale;
    }

    protected override void OnEnable() { base.OnEnable(); All.Add(this); }
    protected override void OnDisable() { base.OnDisable(); All.Remove(this); }

    public static LootCrate NearestUnlooted(Station st, Vector3 from, float maxDist)
    {
        LootCrate best = null;
        float bestD = maxDist * maxDist;
        foreach (var c in All)
        {
            if (c == null || c.station != st || c.IsLooted) continue;
            float d = (c.transform.position - from).sqrMagnitude;
            if (d < bestD) { bestD = d; best = c; }
        }
        return best;
    }

    public override string GetPrompt(PlayerController player)
    {
        if (Supplies.Instance == null) return null;
        string name = CrateName(Kind);
        if (IsLooted) return name + " (boş)";
        if (!RoleManager.IsPlaying) return name + "  (oyun başlamadı)";
        if (Time.time - lastHold < 0.15f) return $"{name} açılıyor... %{progress / openTime * 100f:0}";
        return name + "    [E] basılı tut: aç";
    }

    public override void Interact(PlayerController player) => InteractHold(player);

    public override void InteractHold(PlayerController player)
    {
        if (IsLooted || sent || Supplies.Instance == null || !RoleManager.IsPlaying) return;
        if (Time.time - lastHold > 0.2f) progress = 0f;
        lastHold = Time.time;
        progress += Time.deltaTime;
        if (progress >= openTime)
        {
            sent = true;
            Supplies.Instance.LootRpc(Id, (byte)Kind, transform.position);
        }
    }

    public static string CrateName(LootKind k)
    {
        switch (k)
        {
            case LootKind.Komur: return "Kömür sandığı";
            case LootKind.Hurda: return "Hurda yığını";
            case LootKind.Mermi: return "Cephane sandığı";
            case LootKind.Nadir: return "Metal sandık";
            default: return "Sandık";
        }
    }

    void Update()
    {
        var s = Supplies.Instance;
        if (s != tracked)
        {
            tracked = s;
            sent = false;
            looks = false;
            progress = 0f;
            transform.localScale = baseScale;
        }
        if (!looks && IsLooted)
        {
            looks = true;
            var lp = PlayerController.Local;
            if (lp != null && (lp.transform.position - transform.position).sqrMagnitude < 900f)
                GameAudio.Play("crate_open", transform.position);
            transform.localScale = new Vector3(baseScale.x, baseScale.y * 0.35f, baseScale.z);
        }
    }
}
