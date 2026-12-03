// ============================================================================
// BRAKEMAN: Son Sefer · TrainPosts.cs
// Mekanik: Vagon çatısındaki önemli noktaların (mermi sandığı vb.) yerini bulur.
// Neden:   Sahne kurucu ve oyun kodu aynı noktaları kullansın diye.
// ============================================================================

using UnityEngine;

/// <summary>Her rolün trendeki görev noktası (bot doğma ve bekleme yeri).</summary>
public static class TrainPosts
{
    public const float RoofTop = 3.95f;   // vagon çatısının üstü (y)

    public static bool Get(PlayerRole role, out Vector3 pos, out Quaternion rot)
    {
        switch (role)
        {
            case PlayerRole.Makinist:
                var lever = TrainLever.Instance;
                if (lever != null) return FromStand(lever.botStand, lever.transform, out pos, out rot);
                break;
            case PlayerRole.Atesci:
                var coal = CoalBin.Instance;
                if (coal != null) return FromStand(coal.botStand, coal.transform, out pos, out rot);
                break;
            case PlayerRole.Makasci:
            {
                var w = AliveWagonNear(2);
                if (w != null)
                {
                    pos = w.transform.position + new Vector3(0f, 1.25f, 2.5f);
                    rot = Quaternion.identity;
                    return true;
                }
                break;
            }
            case PlayerRole.Asci:
            {
                var dc = DiningCar.Instance;
                if (dc != null)
                {
                    Transform st = dc.cookStand != null ? dc.cookStand : dc.transform;
                    pos = st.position;
                    if (dc.cookStand == null) pos.y = 1.25f;
                    rot = st.rotation;
                    return true;
                }
                break;
            }
            case PlayerRole.Nisanci:
            {
                // Mermi sandığının olduğu vagonun çatısı (yoksa ortadaki sağlam vagon)
                var crate = AmmoCrate.Instance;
                Wagon w = crate != null ? crate.GetComponentInParent<Wagon>() : null;
                var td = TrainDamage.Instance;
                if (w == null || (td != null && !td.IsAlive(w.index))) w = AliveWagonNear(3);
                if (w != null)
                {
                    pos = new Vector3(0f, RoofTop + 0.05f, w.transform.position.z + 3f);
                    rot = Quaternion.identity;
                    return true;
                }
                break;
            }
        }
        var tb = TrainBody.Instance;
        if (tb != null)
        {
            pos = tb.GetSpawn(0, out rot);
            return false;
        }
        pos = new Vector3(0f, 1.3f, 20f);
        rot = Quaternion.identity;
        return false;
    }

    public static bool GetFirebox(out Vector3 pos, out Quaternion rot)
    {
        var f = Firebox.Instance;
        if (f != null) return FromStand(f.botStand, f.transform, out pos, out rot);
        pos = Vector3.zero;
        rot = Quaternion.identity;
        return false;
    }

    /// <summary>Hedef indekse en yakın sağlam (yıkılmamış, kopmamış) vagon.</summary>
    public static Wagon AliveWagonNear(int preferred)
    {
        var tb = TrainBody.Instance;
        if (tb == null || tb.wagons == null) return null;
        var td = TrainDamage.Instance;
        Wagon best = null;
        int bestDiff = int.MaxValue;
        foreach (var w in tb.wagons)
        {
            if (w == null) continue;
            if (td != null && td.Hp.Count > w.index && !td.IsAlive(w.index)) continue;
            int diff = Mathf.Abs(w.index - preferred);
            if (diff < bestDiff) { bestDiff = diff; best = w; }
        }
        return best;
    }

    static bool FromStand(Transform stand, Transform target, out Vector3 pos, out Quaternion rot)
    {
        if (stand != null)
        {
            pos = stand.position;
            rot = stand.rotation;
            return true;
        }
        pos = target.position;
        pos.y = 1.25f;
        rot = Quaternion.identity;
        return true;
    }
}
