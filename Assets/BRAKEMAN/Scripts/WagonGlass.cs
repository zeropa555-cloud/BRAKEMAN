// ============================================================================
// BRAKEMAN: Son Sefer · WagonGlass.cs
// Mekanik: Vagonun camlarını canına göre kırar, tamirde geri takar; herkeste aynı sonuç.
// Neden:   Hasarı ağdan ekstra veri göndermeden görselleştirmek için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Vagonun camlarını canına göre kırar / tamirde geri takar. Herkeste aynı sonuç çıkar
/// (can ağdan senkron, eşikler vagon numarasına göre sabit). Yaratık bir camın önüne
/// tutununca ya da içeri dalınca o cam hemen kırılır ve tam tamire kadar kırık kalır.
/// </summary>
[RequireComponent(typeof(Wagon))]
public class WagonGlass : MonoBehaviour
{
    WindowPane[] panes;
    Wagon wagon;
    bool initialized;

    void Start()
    {
        wagon = GetComponent<Wagon>();
        panes = GetComponentsInChildren<WindowPane>(true);
        // Eşikler: camlar canın 90..15 arasında sırayla kırılır (sıra herkeste aynı)
        var rng = new System.Random(1000 + wagon.index * 17);
        for (int i = panes.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (panes[i], panes[j]) = (panes[j], panes[i]);
        }
        for (int i = 0; i < panes.Length; i++)
            panes[i].breakBelowHp = Mathf.Lerp(90f, 15f, panes.Length > 1 ? (float)i / (panes.Length - 1) : 0f);
    }

    void Update()
    {
        if (panes == null || panes.Length == 0) return;
        var td = TrainDamage.Instance;
        if (td == null || !td.IsSpawned || wagon.index >= td.Hp.Count)
        {
            // maç yok: camlar sağlam
            foreach (var p in panes) if (p.Broken) p.SetBroken(false, false);
            initialized = false;
            return;
        }

        float hp = td.HpOf(wagon.index);
        bool fx = initialized; // oyuna sonradan katılınca kırılma sesi patlamasın

        // Yaratık camın önünde / içeride → en yakın cam kırılır
        foreach (var c in CreatureController.All)
        {
            if (c == null || !c.IsAlive || c.TargetWagon != wagon.index) continue;
            if (!c.IsAttached.Value && !c.IsInside.Value) continue;
            var p = Nearest(c.transform.position);
            if (p != null && !p.Broken) { p.Forced = true; p.SetBroken(true, fx); }
        }

        foreach (var p in panes)
        {
            if (p.Forced)
            {
                if (hp >= 97f) p.SetBroken(false, false); // tam tamir: cam yenilendi
                continue;
            }
            if (!p.Broken && hp < p.breakBelowHp) p.SetBroken(true, fx);
            else if (p.Broken && hp >= p.breakBelowHp + 12f) p.SetBroken(false, false);
        }
        initialized = true;
    }

    WindowPane Nearest(Vector3 pos)
    {
        WindowPane best = null;
        float bd = 4f * 4f; // en fazla 4 m
        foreach (var p in panes)
        {
            float d = (p.transform.position - pos).sqrMagnitude;
            if (d < bd) { bd = d; best = p; }
        }
        return best;
    }
}
