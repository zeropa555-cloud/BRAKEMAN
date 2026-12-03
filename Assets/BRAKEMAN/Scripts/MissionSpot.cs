// ============================================================================
// BRAKEMAN: Son Sefer · MissionSpot.cs
// Mekanik: Gizli görev saklanma yerleri (vagon köşeleri, kapı yanları).
// Neden:   Görevleri sahnede belirli noktalara bağlamak; yerleri prefabda ayarlanır.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gizli görev saklanma yeri (vagonun içinde, köşede / kapı yanında). Sahne kurucu her vagona birkaç tane koyar;
/// yerlerini Train prefabında elle oynatabilirsin. Görev bu noktalardan 3 tanesine panzehir parçası
/// ya da kaçak paket koyar — sadece görev sahibi (Isırılmış takıma söylediyse herkes) görür.
/// </summary>
public class MissionSpot : Interactable
{
    public static readonly List<MissionSpot> All = new List<MissionSpot>();

    [Tooltip("Benzersiz numara (0-30). Sahne kurucu verir.")]
    public int id = -1;
    [Tooltip("Hangi vagonda (-1: üstteki Wagon'dan bulunur).")]
    public int wagonIndex = -1;
    public float holdTime = 0.9f;

    BoxCollider col;
    GameObject view;
    GameObject viewModel;
    Light glint;
    MissionKind shownKind;
    float progress, lastHold, sentAt;
    bool sent;

    public int WagonIndex
    {
        get
        {
            if (wagonIndex < 0)
            {
                var w = GetComponentInParent<Wagon>();
                wagonIndex = w != null ? w.index : 0;
            }
            return wagonIndex;
        }
    }

    void Awake()
    {
        col = GetComponent<BoxCollider>();
        if (col == null) col = gameObject.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(0.6f, 0.5f, 0.6f);
        col.center = new Vector3(0f, 0.25f, 0f);
        col.enabled = false;
        enabled = false;
        if (!All.Contains(this)) All.Add(this);   // bileşen kapalıyken de listede
    }

    void OnDestroy() => All.Remove(this);

    public void SetShown(bool on, MissionKind kind, GameObject model)
    {
        if (on && (view == null || viewModel != model || shownKind != kind))
        {
            if (view != null) Destroy(view);
            viewModel = model;
            shownKind = kind;
            if (model != null) view = Instantiate(model, transform, false);
            else
            {
                view = GameObject.CreatePrimitive(PrimitiveType.Cube);
                view.transform.SetParent(transform, false);
                view.transform.localScale = new Vector3(0.28f, 0.18f, 0.22f);
                view.transform.localPosition = new Vector3(0f, 0.09f, 0f);
                view.GetComponent<Renderer>().material.SetColor("_BaseColor",
                    kind == MissionKind.Isirilmis ? new Color(0.8f, 0.85f, 0.8f) : new Color(0.45f, 0.32f, 0.2f));
            }
            view.name = "MissionItem";
            foreach (var c in view.GetComponentsInChildren<Collider>(true)) Destroy(c);
            // karanlık vagonda seçilsin diye hafif bir parıltı
            glint = new GameObject("Glint").AddComponent<Light>();
            glint.transform.SetParent(view.transform, false);
            glint.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            glint.type = LightType.Point;
            glint.range = 1.1f;
            glint.shadows = LightShadows.None;
            glint.color = kind == MissionKind.Isirilmis ? new Color(0.55f, 1f, 0.45f) : new Color(1f, 0.75f, 0.4f);
        }
        if (view != null && view.activeSelf != on) view.SetActive(on);
        if (col != null) col.enabled = on;
        if (enabled != on) { enabled = on; progress = 0f; sent = false; }
        if (on && glint != null) glint.intensity = 0.35f + 0.25f * Mathf.Sin(Time.time * 3f + id);
    }

    public override string GetPrompt(PlayerController player)
    {
        var m = SecretMission.Instance;
        if (m == null) return null;
        bool pkg = shownKind == MissionKind.Kacakci;
        string name = pkg ? "Kaçak paket" : "Panzehir parçası";
        if (pkg && SecretMission.LocalCarry != MissionItem.Yok) return name + " — elin dolu, önce zulaya sakla";
        if (Time.time - lastHold < 0.15f) return $"{name} alınıyor... %{progress / holdTime * 100f:0}";
        return name + "    [E] basılı tut: al";
    }

    public override void Interact(PlayerController player) => InteractHold(player);

    public override void InteractHold(PlayerController player)
    {
        var m = SecretMission.Instance;
        if (m == null) return;
        if (sent && Time.time - sentAt > 1.5f) sent = false;   // sunucu reddettiyse tekrar dene
        if (sent) return;
        if (shownKind == MissionKind.Kacakci && SecretMission.LocalCarry != MissionItem.Yok) return;
        if (Time.time - lastHold > 0.2f) progress = 0f;
        lastHold = Time.time;
        progress += Time.deltaTime;
        if (progress >= holdTime)
        {
            sent = true;
            sentAt = Time.time;
            m.PickupRpc(id);
        }
    }
}
