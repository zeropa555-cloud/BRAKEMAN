// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.Radio.cs
// Mekanik: Telsiz göstergesi: konuşurken kırmızı ışık yanar.
// Neden:   Telsiz anonslarının kimden geldiğini görsel olarak belli etmek için.
// ============================================================================

using UnityEngine;
using UnityEngine.UI;
using static UiKit;

/// <summary>GameUI: telsiz altyazısı (alt ortada, "TELSİZ · SON DURAK" başlığıyla). Bkz. RadioChatter.</summary>
public partial class GameUI
{
    CanvasGroup radioGroup;
    Text radioText;
    Image radioDot;
    float radioA;

    void BuildRadioSub(Transform hud)
    {
        var card = CardPanel(hud, "Radio", new Color(0.02f, 0.03f, 0.04f, 0.86f), new Color(0.5f, 0.72f, 1f, 0.35f));
        card.Place(BC, BC, new Vector2(0f, 232f), new Vector2(980f, 84f));
        radioGroup = card.gameObject.AddComponent<CanvasGroup>();
        radioGroup.alpha = 0f;
        radioGroup.blocksRaycasts = false;
        radioDot = Img(card, "Dot", Pill, new Color(1f, 0.3f, 0.24f));
        radioDot.rectTransform.Place(TL, TL, new Vector2(20f, -14f), new Vector2(12f, 12f));
        var k = Label(card, "Kicker", "TELSİZ  ·  SON DURAK", Bold, 16, Cold);
        k.rectTransform.Place(TL, TL, new Vector2(40f, -8f), new Vector2(400f, 22f));
        radioText = Label(card, "Text", "", Body, 24, new Color(0.82f, 0.9f, 1f), TextAnchor.MiddleCenter);
        radioText.fontStyle = FontStyle.Italic;
        radioText.rectTransform.Fill(24f, 6f, 24f, 26f);
    }

    void UpdateRadioSub()
    {
        if (radioGroup == null) return;
        bool on = RadioChatter.Talking;
        if (on) radioText.text = RadioChatter.Subtitle;
        radioA = Mathf.MoveTowards(radioA, on ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        radioGroup.alpha = radioA;
        // konuşurken kırmızı ışık yanıp söner
        radioDot.color = new Color(1f, 0.3f, 0.24f, 0.4f + 0.6f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)));
    }
}
