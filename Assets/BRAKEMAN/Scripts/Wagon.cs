// ============================================================================
// BRAKEMAN: Son Sefer · Wagon.cs
// Mekanik: Yolcu vagonu görsel tarafı: yıkılınca ışıklar söner, yolcular kaybolur, koparsa geride
//          kalır.
// Neden:   Hasarın oyuncuya net görünmesi için; can TrainDamage'da tutulur.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

public enum WagonType
{
    Doktor,   // geride kalan / ölen oyuncu geri gelir
    Tamirci,  // vagonlar yavaşça kendini onarır
    Gozcu,    // saldırı ve sis önceden haber verilir
    Silahci,  // nişancının mermisi yavaşça yenilenir
    Madenci   // kömür daha uzun yanar
}

/// <summary>
/// Yolcu vagonu (görsel taraf). Canı TrainDamage'da tutulur; burası sadece sonucu gösterir:
/// yıkılınca ışıklar söner ve yolcular kaybolur, koparsa vagon geride kalıp kaybolur.
/// </summary>
public class Wagon : MonoBehaviour
{
    public WagonType type;
    public int index;
    public bool attached = true;

    public static string TypeName(WagonType t)
    {
        switch (t)
        {
            case WagonType.Doktor: return "Doktor";
            case WagonType.Tamirci: return "Tamirci";
            case WagonType.Gozcu: return "Gözcü";
            case WagonType.Silahci: return "Silahçı";
            case WagonType.Madenci: return "Madenci";
            default: return t.ToString();
        }
    }

    TrainDamage tracked;
    bool ruinedApplied, detaching, hidden;
    float detachStartDistance, detachTime, detachSpeed, half = 6f, swaySide = 1f;
    Quaternion baseRot;
    readonly List<ParticleSystem> wheelSparks = new List<ParticleSystem>();
    const float RollDecel = 2.2f;   // kopan vagon yavaşlayarak geride kalır (m/sn²)

    Vector3 basePos;
    readonly List<Transform> extras = new List<Transform>();   // önündeki bağlantı / arka platform
    readonly List<Vector3> extrasBase = new List<Vector3>();
    Light[] lights;
    bool[] lightOn, rendOn, colOn;
    Renderer[] renderers;
    Collider[] colliders;
    readonly List<GameObject> passengers = new List<GameObject>();

    /// <summary>Oturan yolcular (prefabdaki sırayla; her bilgisayarda aynı).</summary>
    public IReadOnlyList<GameObject> Passengers
    {
        get
        {
            if (passengers.Count == 0)
                foreach (Transform c in transform)
                    if (c.name.StartsWith("Passenger")) passengers.Add(c.gameObject);
            return passengers;
        }
    }

    void Start()
    {
        DiningCar.NoPropShadows(transform, "Model_Seat");   // koltuklar: yemekli vagondaki eşyalarla aynı gölge sorunu
        basePos = transform.localPosition;
        baseRot = transform.localRotation;
        var floor = transform.Find("Floor");
        if (floor != null) half = floor.localScale.z / 2f;
        float front = basePos.z + half, rear = basePos.z - half;

        if (transform.parent != null)
        {
            foreach (Transform sib in transform.parent)
            {
                if (sib == transform) continue;
                float z = sib.localPosition.z;
                bool coupling = sib.name.StartsWith("Coupling") && z > front && z < front + 2f;
                bool rearPlat = sib.name.StartsWith("RearPlatform") && z < rear && z > rear - 2f;
                if (coupling || rearPlat)
                {
                    extras.Add(sib);
                    extrasBase.Add(sib.localPosition);
                }
            }
        }

        var lightList = new List<Light>();
        var rendList = new List<Renderer>();
        var colList = new List<Collider>();
        lightList.AddRange(GetComponentsInChildren<Light>(true));
        rendList.AddRange(GetComponentsInChildren<Renderer>(true));
        colList.AddRange(GetComponentsInChildren<Collider>(true));
        foreach (var e in extras)
        {
            lightList.AddRange(e.GetComponentsInChildren<Light>(true));
            rendList.AddRange(e.GetComponentsInChildren<Renderer>(true));
            colList.AddRange(e.GetComponentsInChildren<Collider>(true));
        }
        lights = lightList.ToArray();
        renderers = rendList.ToArray();
        colliders = colList.ToArray();
        // Başlangıçtaki açık/kapalı durumları: Blender gövdesi gelince eski kutuların görüntüsü kapatıldı,
        // bazı çarpışmalar da kapalı. Sıfırlarken hepsini "açık" yapmak eski kutuları geri getiriyordu
        // (yeni modelle üst üste binip titreyen yüzeyler, sıraların içinde tahta kutu...).
        lightOn = System.Array.ConvertAll(lights, l => l != null && l.enabled);
        rendOn = System.Array.ConvertAll(renderers, r => r != null && r.enabled);
        colOn = System.Array.ConvertAll(colliders, c => c != null && c.enabled);

        if (passengers.Count == 0)
            foreach (Transform c in transform)
                if (c.name.StartsWith("Passenger")) passengers.Add(c.gameObject);
    }

    void Update()
    {
        var td = TrainDamage.Instance;
        if (td != tracked)
        {
            tracked = td;
            ResetVisual();
        }
        if (td == null || !td.IsSpawned || td.Hp.Count <= index) return;

        if (!ruinedApplied && td.IsRuined(index))
        {
            ruinedApplied = true;
            foreach (var l in lights) if (l != null) l.enabled = false;
            foreach (var p in passengers) if (p != null) p.SetActive(false);
        }

        if (!detaching && !td.IsAttached(index))
        {
            detaching = true;
            attached = false;
            detachStartDistance = TrainController.CurrentDistance;
            detachTime = Time.time;
            detachSpeed = TrainController.CurrentSpeed;
            swaySide = (index % 2 == 0) ? 1f : -1f;
            OnDetach();
            BreakFx(td);
        }

        if (detaching && !hidden)
        {
            // vagon kendi hızıyla yuvarlanmaya devam eder, frenlenerek geride kalır
            float t = Time.time - detachTime;
            float v0 = Mathf.Max(0f, detachSpeed);
            float tStop = v0 / RollDecel;
            float tc = Mathf.Min(t, tStop);
            float rolled = v0 * tc - 0.5f * RollDecel * tc * tc;
            float back = Mathf.Max(TrainController.CurrentDistance - detachStartDistance - rolled + 0.5f, 0.5f + t * 0.4f);
            transform.localPosition = basePos + Vector3.back * back;

            // sallantı: kopunca sağa sola yalpalar, sönümlenir; biraz da yana yatar (raydan çıkıyor gibi)
            float damp = Mathf.Exp(-t * 0.6f);
            float roll = Mathf.Sin(t * 6.5f) * 6f * damp + Mathf.Min(t * 1.4f, 4f) * swaySide;
            float pitch = Mathf.Sin(t * 4.1f + 1f) * 1.4f * damp;
            float yaw = Mathf.Min(t * 0.7f, 2.5f) * swaySide;
            transform.localRotation = baseRot * Quaternion.Euler(pitch, yaw, roll);

            // tekerlek kıvılcımı vagon yavaşladıkça azalır
            float k = tStop > 0.01f ? Mathf.Clamp01(1f - t / tStop) : 0f;
            foreach (var ps in wheelSparks)
            {
                if (ps == null) continue;
                var em = ps.emission;
                em.rateOverTime = 90f * k;
            }
            for (int i = 0; i < extras.Count; i++)
                extras[i].localPosition = extrasBase[i] + Vector3.back * back;
            if (back > 250f)
            {
                hidden = true;
                foreach (var ps in wheelSparks) if (ps != null) Destroy(ps.gameObject);
                wheelSparks.Clear();
                foreach (var r in renderers) if (r != null) r.enabled = false;
            }
        }
    }

    void OnDetach()
    {
        foreach (var c in colliders) if (c != null) c.enabled = false;

        // İçindeki yerel oyuncu son anda atlasın
        var local = PlayerController.Local;
        if (local != null)
        {
            Vector3 p = local.transform.position;
            Vector3 w = transform.position;
            if (Mathf.Abs(p.x) < 2.2f && Mathf.Abs(p.z - w.z) < 7.6f)
            {
                local.RespawnOnTrain();
                local.ShowNotice("Vagon koptu! Son anda öne atladın.");
            }
        }
    }

    /// <summary>Kopma anı: bağlantıda kıvılcım + parlama + parçalar, tekerleklerden kıvılcım.</summary>
    void BreakFx(TrainDamage td)
    {
        var fx = TrainFx.Instance;
        if (fx == null) return;
        // birlikte kopan arka vagonlarda patlama tekrar etmesin: sadece öndeki sağlam vagondan ayrılan
        bool frontHeld = index == 0 || td.IsAttached(index - 1);
        if (frontHeld)
        {
            Vector3 point = transform.TransformPoint(new Vector3(0f, 0.85f, half + 0.75f));
            fx.CouplingBreak(point, -transform.forward);
        }
        if (detachSpeed > 0.5f)
        {
            float bz = Mathf.Max(1f, half - 2f);
            wheelSparks.Add(fx.WheelSparks(transform, new Vector3(0.75f, 0.45f, bz)));
            wheelSparks.Add(fx.WheelSparks(transform, new Vector3(-0.75f, 0.45f, -bz)));
        }
    }

    void ResetVisual()
    {
        ruinedApplied = detaching = hidden = false;
        attached = true;
        transform.localPosition = basePos;
        if (baseRot != new Quaternion(0f, 0f, 0f, 0f)) transform.localRotation = baseRot;
        foreach (var ps in wheelSparks) if (ps != null) Destroy(ps.gameObject);
        wheelSparks.Clear();
        for (int i = 0; i < extras.Count; i++) extras[i].localPosition = extrasBase[i];
        if (lights != null) for (int i = 0; i < lights.Length; i++) if (lights[i] != null) lights[i].enabled = lightOn[i];
        if (renderers != null) for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null) renderers[i].enabled = rendOn[i];
        if (colliders != null) for (int i = 0; i < colliders.Length; i++) if (colliders[i] != null) colliders[i].enabled = colOn[i];
        foreach (var p in passengers) if (p != null) p.SetActive(true);
    }
}
