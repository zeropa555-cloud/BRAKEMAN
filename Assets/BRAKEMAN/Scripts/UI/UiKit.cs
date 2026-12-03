// ============================================================================
// BRAKEMAN: Son Sefer · UiKit.cs
// Mekanik: BRAKEMAN arayüz kiti: tema renkleri, yazı tipleri (Bebas Neue + Barlow Condensed),
//          9-dilimli sprite'lar ve kurma yardımcıları.
// Neden:   Tüm arayüzün tutarlı görünmesi ve kodla hızlı kurulması için.
// ============================================================================

using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// BRAKEMAN arayüz kiti: tema renkleri, yazı tipleri (Bebas Neue + Barlow Condensed),
/// Resources/UI'daki sprite'lar (kodla 9-dilimli) ve kodla arayüz kurma yardımcıları.
/// </summary>
public static class UiKit
{
    // ---------------- Tema ----------------
    public static readonly Color Bg = new Color(0.035f, 0.04f, 0.045f, 0.92f);
    public static readonly Color BgSoft = new Color(0.07f, 0.075f, 0.08f, 0.88f);
    public static readonly Color Card = new Color(0.085f, 0.085f, 0.09f, 0.96f);
    public static readonly Color Line = new Color(1f, 1f, 1f, 0.08f);
    public static readonly Color Accent = new Color(1f, 0.66f, 0.24f);      // pas turuncusu / kehribar
    public static readonly Color AccentDim = new Color(1f, 0.66f, 0.24f, 0.35f);
    public static readonly Color Danger = new Color(1f, 0.30f, 0.24f);
    public static readonly Color Good = new Color(0.58f, 0.86f, 0.42f);
    public static readonly Color Cold = new Color(0.50f, 0.72f, 1f);
    public static readonly Color Ink = new Color(0.93f, 0.91f, 0.87f);
    public static readonly Color Muted = new Color(0.66f, 0.63f, 0.58f);
    public static readonly Color Faint = new Color(1f, 1f, 1f, 0.35f);

    public const string AccentHex = "#FFA83D";
    public const string DangerHex = "#FF4D3D";
    public const string GoodHex = "#94DB6B";
    public const string MutedHex = "#A8A194";

    static readonly CultureInfo Tr = new CultureInfo("tr-TR");
    /// <summary>Türkçe büyük harf (i → İ).</summary>
    public static string Up(string s) => string.IsNullOrEmpty(s) ? s : s.ToUpper(Tr);

    // ---------------- Yazı tipleri ----------------
    static Font display, body, bold;
    public static Font Head => display != null ? display : display = LoadFont("Fonts/BebasNeue-Regular");
    public static Font Body => body != null ? body : body = LoadFont("Fonts/BarlowCondensed-Medium");
    public static Font Bold => bold != null ? bold : bold = LoadFont("Fonts/BarlowCondensed-SemiBold");

    static Font LoadFont(string path)
    {
        var f = Resources.Load<Font>(path);
        return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    // ---------------- Sprite'lar ----------------
    static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

    /// <summary>Resources/UI/name.png → sprite (border > 0 ise 9-dilim).</summary>
    public static Sprite Spr(string name, float border = 0f)
    {
        string key = name + "|" + border;
        if (sprites.TryGetValue(key, out var s) && s != null) return s;
        var tex = Resources.Load<Texture2D>("UI/" + name);
        if (tex == null) return null;
        tex.wrapMode = name == "grain" || name == "stripes" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        s.name = name;
        sprites[key] = s;
        return s;
    }

    public static Sprite Icon(string name) => Spr("Icons/" + name);

    public static Sprite Panel => Spr("panel", 14);
    public static Sprite Outline => Spr("outline", 14);
    public static Sprite Cut => Spr("cut", 18);
    public static Sprite CutOutline => Spr("cut_outline", 18);
    public static Sprite Pill => Spr("pill", 15);
    public static Sprite PillOutline => Spr("pill_outline", 15);

    // ---------------- Kurulum yardımcıları ----------------
    public static RectTransform Node(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    /// <summary>Tek çapa noktası, pivot ile konum + boyut.</summary>
    public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Center(this RectTransform rt, Vector2 pos, Vector2 size)
        => rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);

    /// <summary>Ebeveyni kenarlardan pay bırakarak doldur.</summary>
    public static RectTransform Fill(this RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
        return rt;
    }

    public static Image Img(Transform parent, string name, Sprite sprite, Color color, bool raycast = false)
    {
        var rt = Node(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = raycast;
        if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
        return img;
    }

    /// <summary>Kenarlıklı kart / panel (kesik köşeli).</summary>
    public static RectTransform CardPanel(Transform parent, string name, Color fill, Color? outline = null, bool cut = true)
    {
        var bg = Img(parent, name, cut ? Cut : Panel, fill, true);
        if (outline.HasValue)
        {
            var o = Img(bg.transform, "Outline", cut ? CutOutline : Outline, outline.Value);
            o.rectTransform.Fill();
        }
        return bg.rectTransform;
    }

    public static Text Label(Transform parent, string name, string text, Font font, int size, Color color,
                             TextAnchor align = TextAnchor.MiddleLeft, bool shadow = true)
    {
        var rt = Node(name, parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.lineSpacing = 0.95f;
        if (shadow)
        {
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
        }
        return t;
    }

    public static Image IconImg(Transform parent, string icon, Color color, float size)
    {
        var img = Img(parent, "Icon_" + icon, Icon(icon), color);
        img.preserveAspect = true;
        img.rectTransform.sizeDelta = new Vector2(size, size);
        return img;
    }

    // ---------------- Bar (yuvarlak uçlu, doluluk anchor ile) ----------------
    public class Bar
    {
        public RectTransform root;
        public Image back, fill;
        public RectTransform marker;

        public void Set(float t, Color c)
        {
            t = Mathf.Clamp01(t);
            fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.001f, t), 1f);
            fill.enabled = t > 0.005f;
            fill.color = c;
        }

        /// <summary>Çubuğun üstünde 0..1 konumunda ince işaret (ör. tehlike sınırı).</summary>
        public void Mark(float t, Color c)
        {
            if (marker == null)
            {
                var m = Img(root, "Marker", null, c);
                marker = m.rectTransform;
                marker.anchorMin = new Vector2(t, -0.35f);
                marker.anchorMax = new Vector2(t, 1.35f);
                marker.sizeDelta = new Vector2(3f, 0f);
            }
            marker.anchorMin = new Vector2(t, -0.35f);
            marker.anchorMax = new Vector2(t, 1.35f);
            marker.GetComponent<Image>().color = c;
        }
    }

    public static Bar MakeBar(Transform parent, string name, Vector2 size)
    {
        var b = new Bar();
        b.back = Img(parent, name, Pill, new Color(1f, 1f, 1f, 0.08f));
        b.root = b.back.rectTransform;
        b.root.sizeDelta = size;
        b.fill = Img(b.root, "Fill", Pill, Accent);
        var f = b.fill.rectTransform;
        f.anchorMin = Vector2.zero;
        f.anchorMax = new Vector2(0.5f, 1f);
        f.pivot = new Vector2(0f, 0.5f);
        f.offsetMin = f.offsetMax = Vector2.zero;
        return b;
    }

    // ---------------- Düğmeler ----------------
    public enum BtnStyle { Primary, Secondary, Menu, Danger }

    public static UiButton Btn(Transform parent, string label, string icon, BtnStyle style, Vector2 size, UnityAction onClick, int fontSize = 0)
    {
        var rt = Node("Btn_" + label, parent);
        rt.sizeDelta = size;
        var bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = style == BtnStyle.Menu ? null : Cut;
        bg.type = Image.Type.Sliced;
        bg.raycastTarget = true;

        Image outline = null;
        if (style != BtnStyle.Menu)
        {
            outline = Img(rt, "Outline", CutOutline, Color.white);
            outline.rectTransform.Fill();
        }

        Image accentBar = null;
        if (style == BtnStyle.Menu)
        {
            accentBar = Img(rt, "Bar", null, Accent);
            accentBar.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, size.y * 0.62f));
        }

        Image iconImg = null;
        float iconSize = style == BtnStyle.Menu ? size.y * 0.5f : size.y * 0.46f;
        float textLeft = style == BtnStyle.Menu ? 26f : 0f;
        if (!string.IsNullOrEmpty(icon))
        {
            iconImg = IconImg(rt, icon, Color.white, iconSize);
            if (style == BtnStyle.Menu)
            {
                iconImg.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(iconSize, iconSize));
                textLeft = 26f + iconSize + 16f;
            }
        }

        int fs = fontSize > 0 ? fontSize : style == BtnStyle.Menu ? Mathf.RoundToInt(size.y * 0.78f) : Mathf.RoundToInt(size.y * 0.5f);
        var txt = Label(rt, "Label", Up(label), Head, fs, Color.white,
            style == BtnStyle.Menu ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, style == BtnStyle.Menu);
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        if (style == BtnStyle.Menu) txt.rectTransform.Fill(textLeft, 0, 0, 0);
        else if (iconImg != null)
        {
            // ikon + yazı ortada yan yana
            float tw = txt.preferredWidth;
            float total = iconSize + 12f + tw;
            iconImg.rectTransform.Center(new Vector2(-total / 2f + iconSize / 2f, 0f), new Vector2(iconSize, iconSize));
            txt.rectTransform.Center(new Vector2(-total / 2f + iconSize + 12f + tw / 2f, 2f), new Vector2(tw + 4f, size.y));
        }
        else txt.rectTransform.Fill(0, 0, 0, -3); // Bebas biraz yukarıda durur

        var btn = rt.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = bg;
        if (onClick != null) btn.onClick.AddListener(onClick);
        // tıklama sesi: büyük turuncu düğme (OYUNU BAŞLAT vb.) piyano akoru, kırmızı (çık/ayrıl) yumuşak tık, diğerleri şalter "klak"
        string sfx = style == BtnStyle.Primary ? "ui_confirm" : style == BtnStyle.Danger ? "ui_back" : "ui_click";
        float vol = style == BtnStyle.Primary ? 0.55f : 0.45f;
        btn.onClick.AddListener(() => GameAudio.Play2D(sfx, vol));

        var ui = rt.gameObject.AddComponent<UiButton>();
        ui.Setup(btn, style, bg, outline, txt, iconImg, accentBar);
        return ui;
    }

    // ---------------- Giriş alanı ----------------
    public static InputField Field(Transform parent, string placeholder, Vector2 size)
    {
        var rt = Node("Input", parent);
        rt.sizeDelta = size;
        var bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = Cut;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.02f, 0.022f, 0.025f, 0.95f);
        var o = Img(rt, "Outline", CutOutline, new Color(1f, 1f, 1f, 0.18f));
        o.rectTransform.Fill();

        var text = Label(rt, "Text", "", Bold, Mathf.RoundToInt(size.y * 0.46f), Ink, TextAnchor.MiddleLeft, false);
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.rectTransform.Fill(18, 0, 18, 0);
        var ph = Label(rt, "Placeholder", placeholder, Body, Mathf.RoundToInt(size.y * 0.42f), new Color(1f, 1f, 1f, 0.32f), TextAnchor.MiddleLeft, false);
        ph.rectTransform.Fill(18, 0, 18, 0);

        var field = rt.gameObject.AddComponent<InputField>();
        field.targetGraphic = bg;
        field.textComponent = text;
        field.placeholder = ph;
        field.caretColor = Accent;
        field.selectionColor = AccentDim;
        field.customCaretColor = true;
        return field;
    }

    // ---------------- Kaydırıcı ----------------
    public static Slider MakeSlider(Transform parent, Vector2 size, float min, float max, float value, UnityAction<float> onChange)
    {
        var rt = Node("Slider", parent);
        rt.sizeDelta = size;

        var back = Img(rt, "Back", Pill, new Color(1f, 1f, 1f, 0.1f));
        back.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        back.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        back.rectTransform.sizeDelta = new Vector2(0f, 10f);

        var fillArea = Node("FillArea", rt);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.sizeDelta = new Vector2(0f, 10f);
        var fill = Img(fillArea, "Fill", Pill, Accent);
        fill.rectTransform.sizeDelta = Vector2.zero;

        var handleArea = Node("HandleArea", rt);
        handleArea.Fill(10, 0, 10, 0);
        var handle = Img(handleArea, "Handle", Panel, Color.white, true);
        handle.rectTransform.sizeDelta = new Vector2(22f, 30f);

        var s = rt.gameObject.AddComponent<Slider>();
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = min;
        s.maxValue = max;
        s.value = value;
        var cb = s.colors;
        cb.normalColor = Ink;
        cb.highlightedColor = Accent;
        cb.pressedColor = Accent;
        cb.selectedColor = Ink;
        s.colors = cb;
        if (onChange != null) s.onValueChanged.AddListener(onChange);
        return s;
    }

    /// <summary>Bebas Neue başlık + altında kısa turuncu çizgi.</summary>
    public static Text Heading(Transform parent, string text, int size, Vector2 anchor, Vector2 pivot, Vector2 pos, float width)
    {
        var t = Label(parent, "Heading", Up(text), Head, size, Ink, pivot.x < 0.25f ? TextAnchor.UpperLeft : TextAnchor.UpperCenter);
        t.rectTransform.Place(anchor, pivot, pos, new Vector2(width, size * 1.05f));
        var bar = Img(t.transform, "Underline", null, Accent);
        float w = Mathf.Min(90f, width * 0.3f);
        bar.rectTransform.Place(new Vector2(pivot.x < 0.25f ? 0f : 0.5f, 0f), new Vector2(pivot.x < 0.25f ? 0f : 0.5f, 1f),
            new Vector2(0f, -4f), new Vector2(w, 4f));
        return t;
    }
}
