// ============================================================================
// BRAKEMAN: Son Sefer · MenuDrive.cs
// Mekanik: Canlı menü arka planı: menüdeyken tren gerçekten yol alır.
// Neden:   Menüde oyunun hissini doğrudan göstermek için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

/// <summary>
/// CANLI MENÜ ARKA PLANI: ana menüdeyken (ağ kapalı) tren gerçekten yol alır — raylar, duraklar ve
/// yağma köyleri yanından akar, bacadan duman çıkar. TrainController yokken mesafe / hız buradan gelir.
/// Oyun kurulunca (TrainNet doğunca) durur, tren başlangıca döner.
/// GameBootstrap kendiliğinden ekler.
/// </summary>
[DefaultExecutionOrder(-210)]
public class MenuDrive : MonoBehaviour
{
    public static bool Running { get; private set; }
    public static float Distance { get; private set; }
    public static float Speed { get; private set; }
    /// <summary>Tur başa sardı (kamera ışınlansın diye) — kare sayısı.</summary>
    public static int LoopFrame { get; private set; } = -1;

    public float cruise = 7.5f;
    public float accel = 0.5f;
    public float loopAt = 2550f;

    void Update()
    {
        var nm = NetworkManager.Singleton;
        bool menu = nm == null || !nm.IsListening;
        if (!menu)
        {
            if (Running) { Running = false; Speed = 0f; Distance = 0f; }
            return;
        }
        if (!Running)
        {
            Running = true;
            Distance = Random.Range(0f, 300f);
            Speed = cruise;
            LoopFrame = Time.frameCount;
        }

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        Speed = Mathf.MoveTowards(Speed, cruise, accel * dt);
        Distance += Speed * dt;
        if (Distance > loopAt)
        {
            Distance = 0f;
            LoopFrame = Time.frameCount;
        }
        if (TrainBody.Instance != null) TrainBody.Instance.MoveTo(Distance);
    }
}
