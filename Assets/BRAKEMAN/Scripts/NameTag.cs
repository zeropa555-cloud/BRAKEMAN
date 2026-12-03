// ============================================================================
// BRAKEMAN: Son Sefer · NameTag.cs
// Mekanik: Oyuncuların kafasındaki ad etiketi (takma ad + rol).
// Neden:   Kim hangi rolde, bir bakışta görmek için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Başka oyuncuların kafasının üstündeki ad etiketi (takma ad + rol). Kameraya döner, ekranda hep aynı
/// küçük boyda kalır, çok yakında / uzakta gizlenir (bot etiketiyle aynı davranış).
/// </summary>
public class NameTag : MonoBehaviour
{
    TextMesh tm;
    MeshRenderer mr;
    System.Func<string> text;
    System.Func<bool> visible;
    float nextText;

    public static NameTag Attach(Transform owner, float height, System.Func<string> text, System.Func<bool> visible)
    {
        var go = new GameObject("NameTag");
        go.transform.SetParent(owner, false);
        go.transform.localPosition = new Vector3(0f, height, 0f);
        var tag = go.AddComponent<NameTag>();
        tag.text = text;
        tag.visible = visible;
        tag.tm = go.AddComponent<TextMesh>();
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tag.tm.font = font;
        tag.tm.richText = true;
        tag.tm.fontSize = 48;
        tag.tm.characterSize = 0.05f;
        tag.tm.anchor = TextAnchor.LowerCenter;
        tag.tm.alignment = TextAlignment.Center;
        tag.tm.color = new Color(0.95f, 0.93f, 0.88f);
        tag.mr = go.GetComponent<MeshRenderer>();
        tag.mr.sharedMaterial = font.material;
        tag.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return tag;
    }

    void LateUpdate()
    {
        if (Time.unscaledTime >= nextText && text != null)
        {
            nextText = Time.unscaledTime + 0.3f;
            tm.text = text();
        }
        var local = PlayerController.Local;
        Camera cam = Camera.main;
        if (cam == null && local != null) cam = local.playerCamera;
        if (cam == null) { mr.enabled = false; return; }

        Vector3 dir = transform.position - cam.transform.position;
        float dist = dir.magnitude;
        bool show = (visible == null || visible()) && dist > 2.2f && dist < 45f;
        if (mr.enabled != show) mr.enabled = show;
        if (!show) return;
        if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(dir);
        float s = Mathf.Clamp(dist * 0.11f, 0.3f, 4f);
        transform.localScale = new Vector3(s, s, s);
        var c = tm.color;
        tm.color = new Color(c.r, c.g, c.b, Mathf.Clamp01((dist - 2.2f) / 2f) * 0.9f);
    }
}
