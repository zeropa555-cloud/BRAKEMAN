// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.Weather.cs
// Mekanik: Hava durumu çipi: 'YAĞMUR · raylar kaygan, fren zayıf'.
// Neden:   Havanın oynanışa etkisini oyuncuya açıkça söylemek için.
// ============================================================================

using UnityEngine;
using UnityEngine.UI;
using static UiKit;

/// <summary>GameUI: hava durumu çipi (sol üst, rol kartının altında) — "YAĞMUR · raylar kaygan, fren zayıf".</summary>
public partial class GameUI
{
    GameObject weatherChip;
    Text weatherChipText;
    Image weatherChipBg;

    void BuildWeatherChip()
    {
        var hud = hudRoot.transform;
        weatherChipBg = Img(hud, "Weather", Pill, new Color(0.08f, 0.12f, 0.18f, 0.88f));
        weatherChipBg.rectTransform.Place(TL, TL, new Vector2(448f, -186f), new Vector2(360f, 32f));
        weatherChip = weatherChipBg.gameObject;
        var ic = IconImg(weatherChipBg.rectTransform, "fog", Cold, 18f);
        ic.rectTransform.Place(ML, ML, new Vector2(12f, 0f), new Vector2(18f, 18f));
        weatherChipText = Label(weatherChipBg.rectTransform, "Txt", "", Bold, 18, Ink);
        weatherChipText.rectTransform.Fill(38, 0, 8, 0);
        weatherChip.SetActive(false);
    }

    void UpdateWeatherChip()
    {
        if (weatherChip == null) return;
        string t = WeatherSystem.HudText();
        bool show = t != "";
        if (weatherChip.activeSelf != show) weatherChip.SetActive(show);
        if (!show) return;
        weatherChipText.text = t;
        var w = WeatherSystem.Current;
        weatherChipBg.color = w == WeatherType.Kar ? new Color(0.16f, 0.2f, 0.26f, 0.9f)
            : w == WeatherType.Pus ? new Color(0.14f, 0.14f, 0.13f, 0.9f) : new Color(0.08f, 0.12f, 0.18f, 0.88f);
    }
}
