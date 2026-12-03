// ============================================================================
// BRAKEMAN: Son Sefer · GameAudio.cs
// Mekanik: Oyun sesleri: hıza göre değişen 'çuf çuf' döngüsü, sis ve rüzgar ambiyansı, tek seferlik
//          sesler.
// Neden:   Trenin durumunu sesle de okunabilir yapmak için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyunun sesleri (Resources/Sounds). Her bilgisayarda yerel çalar:
///  - Tren "çuf çuf" döngüsü (hıza göre perde/ses), sis/rüzgar ambiyansı
///  - Tek seferlik sesler: GameAudio.Play("gunshot", konum)
/// Duyurulardaki anahtar kelimelere göre korna / çarpışma / kazan sesi çalar.
/// </summary>
public class GameAudio : MonoBehaviour
{
    public static GameAudio Instance { get; private set; }

    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    AudioSource trainLoop, windLoop, ui, music;
    /// <summary>Menü müziğinin en yüksek sesi (Ayarlar'dan değiştirilebilir, kaydedilir).</summary>
    /// <summary>Intro oynarken menü müziği susar.</summary>
    public static bool SuppressMusic;
    static float musicVol = -1f;
    public static float MusicVolume
    {
        get { if (musicVol < 0f) musicVol = PlayerPrefs.GetFloat("brk_music", 0.55f); return musicVol; }
        set { musicVol = Mathf.Clamp01(value); PlayerPrefs.SetFloat("brk_music", musicVol); }
    }

    public static void Ensure()
    {
        if (Instance != null) return;
        var go = new GameObject("GameAudio");
        DontDestroyOnLoad(go);
        go.AddComponent<GameAudio>();
    }

    void Awake()
    {
        Instance = this;
        foreach (var c in Resources.LoadAll<AudioClip>("Sounds")) clips[c.name] = c;

        trainLoop = MakeSource("TrainLoop", Clip("train_loop"), true, 1f);
        trainLoop.minDistance = 6f;
        trainLoop.maxDistance = 140f;
        trainLoop.rolloffMode = AudioRolloffMode.Linear;

        windLoop = MakeSource("WindLoop", Clip("wind_loop"), true, 0f);
        ui = MakeSource("UI", null, false, 0f);
        ui.volume = 1f;          // MakeSource sesi 0 başlatıyor: PlayOneShot buna çarpıldığı için düğme sesleri hiç duyulmuyordu
        ui.ignoreListenerPause = true;
        music = MakeSource("MenuMusic", Clip("menu_music"), true, 0f);
        music.priority = 0;
    }

    AudioSource MakeSource(string name, AudioClip clip, bool loop, float spatial)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = loop;
        s.spatialBlend = spatial;
        s.playOnAwake = false;
        s.volume = 0f;
        if (clip != null && loop) s.Play();
        return s;
    }

    AudioClip Clip(string name) => clips.TryGetValue(name, out var c) ? c : null;

    void Update()
    {
        bool playing = RoleManager.Instance != null && RoleManager.Instance.Phase.Value != GamePhase.Lobby;
        float speed = TrainController.CurrentSpeed;
        float max = TrainController.Instance != null ? TrainController.Instance.maxSpeed : 18f;

        // Tren lokomotifin yanında
        var lever = TrainLever.Instance;
        if (lever != null) trainLoop.transform.position = lever.transform.position + Vector3.forward * 4f;
        float k = Mathf.Clamp01(speed / max);
        trainLoop.pitch = Mathf.Lerp(0.55f, 1.6f, k);
        trainLoop.volume = playing ? Mathf.Lerp(0.15f, 0.75f, k) : MenuDrive.Running && !SuppressMusic ? 0.32f : 0f;   // menüde uzaktan tren sesi

        // Rüzgar: hızla ve sis yaklaştıkça artar
        float fogClose = 0f;
        var fog = FogSystem.Instance;
        if (fog != null) fogClose = 1f - Mathf.Clamp01(fog.Gap / 200f);
        windLoop.volume = playing ? Mathf.Clamp01(0.08f + k * 0.25f + fogClose * 0.45f) : MenuDrive.Running && !SuppressMusic ? 0.12f : 0f;

        // Menü müziği: ana menü / lobi / sefer sonu ekranında çalar; oyun başlayınca yavaşça susar
        if (music != null && music.clip != null)
        {
            bool inGame = RoleManager.IsPlaying || SuppressMusic;
            float target = inGame ? 0f : MusicVolume;
            music.volume = Mathf.MoveTowards(music.volume, target, Time.unscaledDeltaTime * (inGame ? 0.25f : 0.15f));
            if (music.volume <= 0.001f && music.isPlaying && inGame) music.Pause();
            else if (!inGame && !music.isPlaying) music.UnPause();
            if (!music.isPlaying && !inGame) music.Play();
        }
    }

    // ================= Statik kısayollar =================

    /// <summary>Konumlu (3B) tek seferlik ses.</summary>
    public static void Play(string name, Vector3 position, float volume = 1f)
    {
        if (Instance == null) return;
        var c = Instance.Clip(name);
        if (c == null) return;
        var go = new GameObject("Sfx_" + name);
        go.transform.position = position;
        // trende çıkan ses trenle birlikte gitsin (korna, kürek, silah...)
        if (TrainBody.IsInTrainVolume(position) || position.y > 2.5f && TrainBody.IsInTrainVolume(position - Vector3.up * 2f))
            go.transform.SetParent(TrainBody.Instance.transform, true);
        var s = go.AddComponent<AudioSource>();
        s.clip = c;
        s.volume = volume;
        s.spatialBlend = 1f;
        s.minDistance = 3f;
        s.maxDistance = 90f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.pitch = Random.Range(0.94f, 1.06f);
        s.Play();
        Destroy(go, c.length / s.pitch + 0.1f);
    }

    /// <summary>Konumsuz (2B) tek seferlik ses.</summary>
    public static void Play2D(string name, float volume = 1f)
    {
        if (Instance == null) return;
        var c = Instance.Clip(name);
        if (c != null) Instance.ui.PlayOneShot(c, volume);
    }

    /// <summary>Duyurulara göre uygun sesi çal.</summary>
    public static void OnAnnounce(string message)
    {
        if (Instance == null || string.IsNullOrEmpty(message)) return;
        RadioChatter.OnAnnounce(message);   // önemli anlarda "Son Durak" telsizi konuşur
        var lever = TrainLever.Instance;
        Vector3 loco = lever != null ? lever.transform.position : Vector3.zero;

        if (message.StartsWith("KORNA")) Play("horn", loco + Vector3.up * 3f, 1f);
        else if (message.Contains("ÇARPTIK") || message.Contains("YANLIŞ MAKAS")) { Play2D("crash", 0.9f); }
        else if (message.Contains("AŞIRI ISINDI")) Play("boiler_overheat", loco, 1f);
        else if (message.Contains("DEV YARATIK") || message.Contains("TÜNEL")) { Play2D("creature_growl", 0.8f); Play2D("announce", 0.6f); }
        else Play2D("announce", 0.5f);
    }
}
