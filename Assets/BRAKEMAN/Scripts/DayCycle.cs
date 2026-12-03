// ============================================================================
// BRAKEMAN: Son Sefer · DayCycle.cs
// Mekanik: Gün döngüsü: sefer gece başlar, tren ilerledikçe şafak söker, Son Durak'ta gün doğar.
// Neden:   İlerlemeyi gökyüzünden hissettirmek; umut temasını görselleştirmek için.
// ============================================================================

using UnityEngine;

/// <summary>
/// GÜN DÖNGÜSÜ: sefer gecenin ortasında başlar; tren ilerledikçe gece koyulaşır, sonra lacivert bir alacakaranlık,
/// turuncu şafak ve Son Durak'a varırken gün doğumu. Herkeste aynı (trenin kat ettiği yola bağlı).
/// Sunum modunda bir ışık seçilirse (şafak / gündüz / kızıl sis) döngü durur; "Gece" seçilince devam eder.
/// GameBootstrap kendiliğinden ekler.
/// </summary>
public class DayCycle : MonoBehaviour
{
    /// <summary>0 = başlangıç (gece), 1 = Son Durak (gün doğumu).</summary>
    public static float Progress { get; private set; }
    public static string PhaseName =>
        Progress < 0.55f ? "Gece" : Progress < 0.75f ? "Alacakaranlık" : Progress < 0.92f ? "Şafak" : "Gün doğumu";

    struct Key { public float t; public Color amb, fog, sun; public float sunI; public Vector3 rot; }
    static Key[] keys;
    bool active;
    string lastPhase;
    float next;

    public static void Ensure(GameObject host)
    {
        if (host.GetComponent<DayCycle>() == null) host.AddComponent<DayCycle>();
    }

    static void BuildKeys()
    {
        DevMode.Night(out var amb, out var fog, out var sunC, out var sunI, out var rot);
        var r0 = rot.eulerAngles;
        keys = new[]
        {
            new Key { t = 0.00f, amb = amb, fog = fog, sun = sunC, sunI = sunI, rot = r0 },
            new Key { t = 0.45f, amb = amb * 0.8f, fog = fog * 0.85f, sun = sunC, sunI = sunI * 0.85f, rot = r0 + new Vector3(8f, 25f, 0f) },
            new Key { t = 0.68f, amb = new Color(0.08f, 0.09f, 0.14f), fog = new Color(0.13f, 0.15f, 0.21f), sun = new Color(0.5f, 0.6f, 0.95f), sunI = 0.3f, rot = new Vector3(6f, -60f, 0f) },
            new Key { t = 0.84f, amb = new Color(0.18f, 0.14f, 0.14f), fog = new Color(0.36f, 0.27f, 0.25f), sun = new Color(1f, 0.55f, 0.32f), sunI = 0.75f, rot = new Vector3(5f, -66f, 0f) },
            new Key { t = 1.00f, amb = new Color(0.3f, 0.27f, 0.25f), fog = new Color(0.52f, 0.44f, 0.38f), sun = new Color(1f, 0.78f, 0.55f), sunI = 1.15f, rot = new Vector3(16f, -62f, 0f) },
        };
    }

    void Update()
    {
        var rm = RoleManager.Instance;
        bool run = rm != null && rm.IsSpawned && rm.Phase.Value != GamePhase.Lobby && DevMode.Look == 0;
        if (!run)
        {
            if (active)
            {
                active = false;
                Progress = 0f;
                lastPhase = null;
                if (DevMode.Look == 0) DevMode.ApplyLook(0);   // menüye / lobiye dönünce gece
            }
            return;
        }
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.1f;
        if (keys == null) BuildKeys();
        active = true;

        float end = 2800f;
        var ws = WorldScroller.Instance;
        if (ws != null && ws.stations != null && ws.stations.Length > 0 && ws.stations[ws.stations.Length - 1] != null)
            end = ws.stations[ws.stations.Length - 1].distance;
        float p = Mathf.Clamp01(TrainController.CurrentDistance / Mathf.Max(100f, end));
        Progress = p;

        // evre değişince kısa bir duyuru (ilk evre hariç)
        string ph = PhaseName;
        if (lastPhase != null && ph != lastPhase && PlayerController.Local != null)
            PlayerController.Local.ShowNotice(ph == "Alacakaranlık" ? "Gökyüzü lacivertleşiyor… gece bitmek üzere."
                : ph == "Şafak" ? "ŞAFAK SÖKÜYOR — Son Durak yakın!" : "Gün doğdu. Son Durak ufukta!", 4f);
        lastPhase = ph;

        int i = 0;
        while (i < keys.Length - 2 && p > keys[i + 1].t) i++;
        var a = keys[i]; var b = keys[i + 1];
        float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.t, b.t, p));
        DevMode.ApplyLight(Color.Lerp(a.amb, b.amb, k) * WeatherSystem.AmbMul, WeatherSystem.FogTint(Color.Lerp(a.fog, b.fog, k)), Color.Lerp(a.sun, b.sun, k),
            Mathf.Lerp(a.sunI, b.sunI, k) * WeatherSystem.SunMul, Quaternion.Slerp(Quaternion.Euler(a.rot), Quaternion.Euler(b.rot), k));
    }
}
