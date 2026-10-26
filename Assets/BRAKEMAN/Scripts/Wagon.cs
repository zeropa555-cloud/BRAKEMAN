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
    float detachStartDistance;

    Vector3 basePos;
    readonly List<Transform> extras = new List<Transform>();   // önündeki bağlantı / arka platform
    readonly List<Vector3> extrasBase = new List<Vector3>();
    Light[] lights;
    bool[] lightOn, rendOn, colOn;
    Renderer[] renderers;
    Collider[] colliders;
    readonly List<GameObject> passengers = new List<GameObject>();

    void Start()
    {
        basePos = transform.localPosition;
        float half = 6f;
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
            OnDetach();
        }

        if (detaching && !hidden)
        {
            float back = TrainController.CurrentDistance - detachStartDistance + 0.5f;
            transform.localPosition = basePos + Vector3.back * back;
            for (int i = 0; i < extras.Count; i++)
                extras[i].localPosition = extrasBase[i] + Vector3.back * back;
            if (back > 250f)
            {
                hidden = true;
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

    void ResetVisual()
    {
        ruinedApplied = detaching = hidden = false;
        attached = true;
        transform.localPosition = basePos;
        for (int i = 0; i < extras.Count; i++) extras[i].localPosition = extrasBase[i];
        if (lights != null) for (int i = 0; i < lights.Length; i++) if (lights[i] != null) lights[i].enabled = lightOn[i];
        if (renderers != null) for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null) renderers[i].enabled = rendOn[i];
        if (colliders != null) for (int i = 0; i < colliders.Length; i++) if (colliders[i] != null) colliders[i].enabled = colOn[i];
        foreach (var p in passengers) if (p != null) p.SetActive(true);
    }
}
