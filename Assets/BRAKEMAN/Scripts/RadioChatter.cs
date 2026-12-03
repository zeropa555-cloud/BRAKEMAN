// ============================================================================
// BRAKEMAN: Son Sefer · RadioChatter.cs
// Mekanik: Telsiz anonsları: introdaki telsizci yolculuk boyunca önemli anlarda konuşur
//          (altyazılı).
// Neden:   Hikâyeyi oyun sırasında da sürdürmek ve olayları duyurmak için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// TELSİZ ANONSLARI: introdaki "Son Durak" telsizcisi yolculuk boyunca önemli anlarda konuşur
/// (İngilizce ses, Türkçe altyazı). Duyurulardan (RoleManager.Announce → GameAudio.OnAnnounce) tetiklenir;
/// güvenli bölgeye varış burada yakalanır. Aynı anons kısa sürede tekrarlanmaz, önemliler araya girer.
/// Sesler: Resources/Sounds/Radio/radio_*.ogg (Tools/Audio/radio_voice.py — Piper).
/// </summary>
public class RadioChatter : MonoBehaviour
{
    static RadioChatter inst;
    AudioSource src;

    /// <summary>Ekrandaki telsiz altyazısı (HUD gösterir).</summary>
    public static string Subtitle { get; private set; } = "";
    public static float SubtitleUntil { get; private set; }
    public static bool Talking => Time.time < SubtitleUntil;

    static readonly Dictionary<string, string> Tr = new Dictionary<string, string>
    {
        { "start", "Tren, burası Son Durak. Sizi duyuyoruz. Lokomotifi durdurmayın... ve herkesi eve getirin." },
        { "fog150", "Sis 150 metre arkanızda. Yavaşlamayın." },
        { "fog80", "Seksen metre. Yaklaşıyor. Daha çok kömür, daha çok hız!" },
        { "fog40", "Hemen arkanızda! Tam gaz, hemen!" },
        { "caught", "Son vagonu yakaladı! Herkes öne, çıkın oradan!" },
        { "loot", "İleride bir yerleşim var. Ne bulursanız alın... ama treni gözden kaçırmayın." },
        { "junction_loot", "Makas değişti. Ana hattan çıkıyorsunuz. Yavaşlayın." },
        { "junction_main", "Ana hatta devam. Güzel. Sürün." },
        { "derail", "Yanlış hat! Sıkı tutunun!" },
        { "debris_ahead", "İleride rayda enkaz var! Fren, fren!" },
        { "debris", "Hat kapalı. İnin ve temizleyin. Çabuk." },
        { "tunnel", "Tünele giriyorsunuz. Fenerleri açın... yukarıdan gelirler." },
        { "giant", "Arkanızdan büyük bir şey geliyor. Herkes arka vagona!" },
        { "storm", "Fırtına geliyor. Bir yere tutunun... şimşeklere dikkat." },
        { "surge", "Sis kabarıyor! Neyiniz varsa verin, sonuna kadar!" },
        { "leak", "Kabinde buhar kaçağı var. Basınç bitmeden o boruyu sarın." },
        { "fire", "Trende yangın! Kumu alın, söndürün!" },
        { "wagon_lost", "Bir vagonu kaybettik... Allah yardımcıları olsun." },
        { "overheat", "Kazan aşırı ısınıyor! Kömürü azaltın!" },
        { "lurkers", "O evlerde dikkatli olun. İçeride nefes alan bir şey var." },
        { "safe", "Güvenli bölgeye ulaştınız. Sis buraya giremez. Fırsat varken dinlenin." },
        { "win", "Tren... sizi görüyoruz. Son Durak'a hoş geldiniz. Başardınız." },
        { "lose", "Tren, duyuyor musunuz? ...Tren? ...Cevap verin..." },
    };

    // araya girebilen (önemli) anonslar
    static readonly HashSet<string> Urgent = new HashSet<string> { "fog40", "caught", "derail", "giant", "win", "lose", "fire" };

    readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    float busyUntil;
    bool wasSafe;
    float lastSafe = -999f;
    int matchSeen = -1;

    public static void Ensure(GameObject host)
    {
        if (inst == null) host.AddComponent<RadioChatter>();
    }

    void Awake()
    {
        inst = this;
        src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.volume = 0.95f;
        src.ignoreListenerPause = true;
    }

    void OnDestroy()
    {
        if (inst == this) inst = null;
    }

    /// <summary>GameAudio.OnAnnounce her duyuruda çağırır.</summary>
    public static void OnAnnounce(string m)
    {
        if (inst == null || string.IsNullOrEmpty(m)) return;
        string key = KeyFor(m);
        if (key != null) inst.Play(key);
    }

    static string KeyFor(string m)
    {
        if (m.StartsWith("Yolculuk başladı")) return "start";
        if (m.StartsWith("Sis 150")) return "fog150";
        if (m.StartsWith("Sis 80")) return "fog80";
        if (m.StartsWith("Sis 40")) return "fog40";
        if (m.StartsWith("SİS TRENİ YAKALADI")) return "caught";
        if (m.StartsWith("YAĞMA NOKTASI")) return "loot";
        if (m.StartsWith("Kavşak: yan kola")) return "junction_loot";
        if (m.StartsWith("Kavşak: ana hatta")) return "junction_main";
        if (m.StartsWith("YANLIŞ MAKAS")) return "derail";
        if (m.Contains("RAYDA ENKAZ")) return "debris_ahead";
        if (m.StartsWith("ENKAZA ÇARPTIK") || m.StartsWith("Tren enkazın önünde")) return "debris";
        if (m.StartsWith("KARANLIK TÜNEL")) return "tunnel";
        if (m.StartsWith("DEV YARATIK")) return "giant";
        if (m.StartsWith("FIRTINA")) return "storm";
        if (m.StartsWith("SİS KABARIYOR")) return "surge";
        if (m.StartsWith("BUHAR KAÇAĞI!")) return "leak";
        if (m.StartsWith("YANGIN!")) return "fire";
        if (m.Contains("yıkıldı!")) return "wagon_lost";
        if (m.StartsWith("KAZAN AŞIRI ISINDI")) return "overheat";
        if (m.Contains("binalardan hırıltılar")) return "lurkers";
        if (m.StartsWith("SON DURAĞA ULAŞTINIZ")) return "win";
        if (m.StartsWith("BÜTÜN VAGONLAR KAYBEDİLDİ")) return "lose";
        return null;
    }

    void Play(string key)
    {
        if (!GameSettings.RadioOn) return;
        bool urgent = Urgent.Contains(key);
        if (!urgent && key != "start" && !RoleManager.IsPlaying) return;
        float cool = key.StartsWith("fog") ? 25f : 40f;
        if (lastPlayed.TryGetValue(key, out float t) && Time.time - t < cool) return;
        if (Time.time < busyUntil && !urgent) return;   // başka anons sürüyor: önemsizse atla

        var clip = Resources.Load<AudioClip>("Sounds/Radio/radio_" + key);
        if (clip == null) return;
        lastPlayed[key] = Time.time;
        src.Stop();
        src.clip = clip;
        src.Play();
        Subtitle = Tr.TryGetValue(key, out var s) ? s : "";
        SubtitleUntil = Time.time + clip.length + 0.4f;
        busyUntil = Time.time + clip.length + 1.2f;
    }

    void Update()
    {
        // yeni maç: sayaçlar sıfırlansın
        if (matchSeen != RoleManager.MatchNumber)
        {
            matchSeen = RoleManager.MatchNumber;
            lastPlayed.Clear();
            wasSafe = false;
        }
        // oyundan çıkıldı (bağlantı kesildi): telsiz sussun
        if (RoleManager.Instance == null)
        {
            if (src.isPlaying) { src.Stop(); SubtitleUntil = 0f; }
            return;
        }
        if (!RoleManager.IsPlaying) return;

        // güvenli bölgeye varış
        bool safe = TrainController.AtSafeZone;
        if (safe && !wasSafe && Time.time - lastSafe > 20f)
        {
            lastSafe = Time.time;
            Play("safe");
        }
        wasSafe = safe;
    }
}
