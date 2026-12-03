// ============================================================================
// BRAKEMAN: Son Sefer · UiButton.cs
// Mekanik: Düğme görünümü: üstüne gelince yumuşak renk geçişi, kayan turuncu çizgi.
// Neden:   Menüyü canlı ve tutarlı yapmak için.
// ============================================================================

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Düğme görünümü: üstüne gelince / basınca yumuşak renk geçişi, menü düğmesinde kayan turuncu çizgi.</summary>
public class UiButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public Button button;
    public UiKit.BtnStyle style;
    public Image bg, outline, icon, accentBar;
    public Text label;

    /// <summary>Seçili (ör. lobide benim rolüm) — vurgulu kalır.</summary>
    public bool Selected { get; set; }

    bool hover, down;
    float h; // 0..1 vurgu
    Vector3 baseScale = Vector3.one;
    Vector2 labelBase;

    public void Setup(Button b, UiKit.BtnStyle s, Image bgImg, Image outlineImg, Text txt, Image ic, Image bar)
    {
        button = b; style = s; bg = bgImg; outline = outlineImg; label = txt; icon = ic; accentBar = bar;
        if (label != null) labelBase = label.rectTransform.anchoredPosition;
        Apply(true);
    }

    public bool Interactable
    {
        get => button != null && button.interactable;
        set { if (button != null) button.interactable = value; }
    }

    public string Text
    {
        set { if (label != null) label.text = UiKit.Up(value); }
    }

    public void OnPointerEnter(PointerEventData e)
    {
        hover = true;
        if (Interactable) GameAudio.Play2D("ui_hover", 0.3f);
    }
    public void OnPointerExit(PointerEventData e) { hover = false; down = false; }
    public void OnPointerDown(PointerEventData e) { down = true; }
    public void OnPointerUp(PointerEventData e) { down = false; }

    void OnDisable() { hover = down = false; h = Selected ? 1f : 0f; Apply(true); }

    void Update() => Apply(false);

    void Apply(bool instant)
    {
        if (button == null) return;
        bool on = button.interactable;
        float target = on && (hover || Selected) ? 1f : 0f;
        h = instant ? target : Mathf.MoveTowards(h, target, Time.unscaledDeltaTime * 7f);
        float press = on && down ? 1f : 0f;

        Color txt = UiKit.Ink, fill, line;
        switch (style)
        {
            case UiKit.BtnStyle.Primary:
                fill = Color.Lerp(UiKit.Accent, new Color(1f, 0.78f, 0.45f), h);
                fill = Color.Lerp(fill, new Color(0.8f, 0.48f, 0.15f), press);
                line = new Color(1f, 0.9f, 0.7f, 0.4f + 0.4f * h);
                txt = new Color(0.08f, 0.06f, 0.04f);
                break;
            case UiKit.BtnStyle.Danger:
                fill = Color.Lerp(new Color(0.22f, 0.07f, 0.06f, 0.95f), new Color(0.45f, 0.11f, 0.08f, 1f), h);
                line = Color.Lerp(new Color(1f, 0.3f, 0.24f, 0.45f), UiKit.Danger, h);
                break;
            case UiKit.BtnStyle.Menu:
                fill = new Color(1f, 0.66f, 0.24f, 0.10f * h);
                line = Color.clear;
                txt = Color.Lerp(UiKit.Ink, UiKit.Accent, h);
                break;
            default: // Secondary
                fill = Color.Lerp(new Color(0.09f, 0.09f, 0.095f, 0.94f), new Color(0.2f, 0.14f, 0.08f, 0.97f), h);
                fill = Color.Lerp(fill, new Color(0.3f, 0.19f, 0.08f, 1f), press);
                line = Color.Lerp(new Color(1f, 1f, 1f, 0.16f), UiKit.Accent, h);
                txt = Color.Lerp(UiKit.Ink, Color.white, h);
                break;
        }
        if (!on)
        {
            fill = new Color(fill.r * 0.4f, fill.g * 0.4f, fill.b * 0.4f, fill.a * 0.7f);
            line = new Color(1f, 1f, 1f, 0.06f);
            txt = new Color(1f, 1f, 1f, 0.3f);
        }

        if (bg != null) bg.color = fill;
        if (outline != null) outline.color = line;
        if (label != null) label.color = txt;
        if (icon != null) icon.color = txt;
        if (accentBar != null)
        {
            accentBar.color = new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, h);
            var rt = accentBar.rectTransform;
            rt.anchoredPosition = new Vector2(-14f + 14f * h, 0f);
        }
        if (style == UiKit.BtnStyle.Menu && label != null)
            label.rectTransform.anchoredPosition = labelBase + new Vector2(10f * h, 0f);
        transform.localScale = baseScale * (1f - 0.03f * press);
    }
}
