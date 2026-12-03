// ============================================================================
// BRAKEMAN: Son Sefer · GameSettings.cs
// Mekanik: Oyuncu ayarları: ses, fare hassasiyeti, görüş açısı, kalite, tam ekran (PlayerPrefs).
// Neden:   Farklı bilgisayarlarda rahat oynanabilmesi için.
// ============================================================================

using UnityEngine;

/// <summary>Oyuncu ayarları (PlayerPrefs'te saklanır): ses, fare hassasiyeti, görüş açısı, kalite, tam ekran.</summary>
public static class GameSettings
{
    public static float Volume = 0.8f;
    public static float Sensitivity = 0.1f;
    public static float Fov = 75f;
    public static int Quality = -1;      // -1 = projenin varsayılanı
    public static bool Fullscreen = true;
    /// <summary>Oyuncunun takma adı (boş = "Oyuncu N").</summary>
    public static string PlayerName = "";
    /// <summary>Telsiz anonsları (İngilizce ses + Türkçe altyazı).</summary>
    public static bool RadioOn = true;
    public const int NameMax = 14;
    static bool loaded;

    public static void SetName(string n)
    {
        PlayerName = CleanName(n);
        PlayerPrefs.SetString("brk_name", PlayerName);
        PlayerPrefs.Save();
    }

    /// <summary>Boşlukları kırp, en fazla 14 harf ve ağ için 29 bayta sığsın (Türkçe harfler 2 bayt).</summary>
    public static string CleanName(string n)
    {
        if (string.IsNullOrWhiteSpace(n)) return "";
        n = n.Trim().Replace("\n", " ").Replace("<", "").Replace(">", "");
        if (n.Length > NameMax) n = n.Substring(0, NameMax);
        while (n.Length > 0 && System.Text.Encoding.UTF8.GetByteCount(n) > 29) n = n.Substring(0, n.Length - 1);
        return n;
    }

    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        Volume = PlayerPrefs.GetFloat("brk_volume", 0.8f);
        Sensitivity = PlayerPrefs.GetFloat("brk_sens", 0.1f);
        Fov = PlayerPrefs.GetFloat("brk_fov", 75f);
        Quality = PlayerPrefs.GetInt("brk_quality", -1);
        Fullscreen = PlayerPrefs.GetInt("brk_full", Screen.fullScreen ? 1 : 0) == 1;
        PlayerName = CleanName(PlayerPrefs.GetString("brk_name", ""));
        RadioOn = PlayerPrefs.GetInt("brk_radio", 1) == 1;
        ApplyGlobal();
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat("brk_volume", Volume);
        PlayerPrefs.SetFloat("brk_sens", Sensitivity);
        PlayerPrefs.SetFloat("brk_fov", Fov);
        PlayerPrefs.SetInt("brk_quality", Quality);
        PlayerPrefs.SetInt("brk_full", Fullscreen ? 1 : 0);
        PlayerPrefs.SetInt("brk_radio", RadioOn ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void ApplyGlobal()
    {
        AudioListener.volume = Volume;
        if (Quality >= 0 && Quality < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != Quality)
            QualitySettings.SetQualityLevel(Quality, true);
#if !UNITY_EDITOR
        if (Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;
#endif
    }

    /// <summary>Her kare: yerel oyuncuya hassasiyet ve görüş açısı.</summary>
    public static void ApplyToPlayer()
    {
        var pc = PlayerController.Local;
        if (pc == null) return;
        pc.mouseSensitivity = Sensitivity;
        if (pc.playerCamera != null && !pc.Zooming && !Mathf.Approximately(pc.playerCamera.fieldOfView, Fov))
            pc.playerCamera.fieldOfView = Fov;
    }
}
