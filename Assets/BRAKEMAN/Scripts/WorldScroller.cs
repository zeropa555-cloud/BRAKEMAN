// ============================================================================
// BRAKEMAN: Son Sefer · WorldScroller.cs
// Mekanik: Ray parçalarını trenin etrafında döngüsel olarak öne taşır; istasyonlar kendi
//          mesafesinde durur.
// Neden:   Sonsuz gibi görünen bir yolu az sayıda objeyle çizmek için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Dünya sabit, tren ilerliyor (dünya z = kat edilen mesafe). Ray parçaları (tile)
/// trenin etrafında döngüsel olarak öne taşınır; istasyonlar kendi mesafelerinde durur.
/// Zemin kutusu kaplaması kaymasın diye 100 m'lik adımlarla trenin peşinden gelir.
/// </summary>
public class WorldScroller : MonoBehaviour
{
    public static WorldScroller Instance { get; private set; }

    public float tileLength = 40f;
    [Tooltip("Trenin arkasında kaç metre ray görünsün.")]
    public float tilesBehind = 240f;
    public Transform[] tiles;
    public Station[] stations;
    [Tooltip("Büyük zemin kutusu (trenin peşinden 100 m adımlarla gelir).")]
    public Transform ground;

    void Awake()
    {
        Instance = this;
        if (stations != null)
            for (int i = 0; i < stations.Length; i++)
                if (stations[i] != null) stations[i].index = i;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void LateUpdate()
    {
        float d = TrainController.CurrentDistance;

        if (tiles != null && tiles.Length > 0)
        {
            float span = tiles.Length * tileLength;
            for (int i = 0; i < tiles.Length; i++)
            {
                var t = tiles[i];
                if (t == null) continue;
                float z = Mathf.Repeat(i * tileLength - d + tilesBehind, span) - tilesBehind;
                t.localPosition = new Vector3(0f, 0f, z + d);
            }
        }

        if (ground != null)
        {
            var gp = ground.position;
            ground.position = new Vector3(gp.x, gp.y, Mathf.Round(d / 100f) * 100f);
        }

        if (stations != null)
        {
            foreach (var s in stations)
            {
                if (s == null) continue;
                s.transform.localPosition = new Vector3(0f, 0f, s.distance);
                bool on = s.Active; // seçilmemiş yan kol yerleşimi görünmez
                if (s.gameObject.activeSelf != on) s.gameObject.SetActive(on);
            }
        }
    }

    public Station NearestStation(float d)
    {
        Station best = null;
        float bestDiff = float.MaxValue;
        if (stations == null) return null;
        foreach (var s in stations)
        {
            if (s == null || !s.Active) continue;
            float diff = Mathf.Abs(s.distance - d);
            if (diff < bestDiff) { bestDiff = diff; best = s; }
        }
        return best;
    }

    /// <summary>Henüz geçilmemiş en yakın istasyon.</summary>
    public Station NextStation(float d, float tolerance = 30f)
    {
        Station best = null;
        if (stations == null) return null;
        foreach (var s in stations)
        {
            if (s == null || !s.Active || s.distance + tolerance < d) continue;
            if (best == null || s.distance < best.distance) best = s;
        }
        return best;
    }
}
