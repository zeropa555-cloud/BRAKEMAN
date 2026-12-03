// ============================================================================
// BRAKEMAN: Son Sefer · SteamLeak.cs
// Mekanik: Olay: kabinde patlayan buhar borusu; [E] basılı tut, bezle sar (Makinist iki kat hızlı).
// Neden:   Basınç kaybıyla Makinist'i zorlayan bir acil durum.
// ============================================================================

using UnityEngine;

/// <summary>
/// Rastgele olay: kabinde patlayan buhar borusu. Beyaz buhar fışkırır, basınç düşer.
/// [E] basılı tut: bezle sar (Makinist iki kat hızlı). RandomEvents oluşturur/yok eder.
/// </summary>
public class SteamLeak : Interactable
{
    public static SteamLeak Instance { get; private set; }

    float lastHold, sendAcc;
    ParticleSystem jet;
    Light hissGlow;

    public override float AssistAngle => 30f;

    public static SteamLeak Create()
    {
        var valve = FindAnyObjectByType<SteamValve>();
        Transform parent = valve != null ? valve.transform.parent : (TrainLever.Instance != null ? TrainLever.Instance.transform.parent : null);
        if (parent == null) return null;
        var go = new GameObject("SteamLeak");
        go.transform.SetParent(parent, false);
        Vector3 basePos = valve != null ? valve.transform.localPosition : new Vector3(-0.9f, 2.7f, -2.3f);
        go.transform.localPosition = basePos + new Vector3(0.5f, 0.35f, -0.05f);
        var col = go.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(0.5f, 0.4f, 0.5f);
        return go.AddComponent<SteamLeak>();
    }

    void Awake() => Instance = this;

    void Start()
    {
        var fx = TrainFx.Instance;
        if (fx != null)
        {
            // kabinin içine doğru, hafif yukarı fışkıran buhar
            jet = fx.Emitter("Steam", transform, Vector3.zero, fx.SoftMat, 60f, new Vector2(0.5f, 1.1f), new Vector2(3f, 5f),
                             new Vector2(0.15f, 0.35f), new Color(0.95f, 0.95f, 0.95f, 0.75f), new Color(0.8f, 0.82f, 0.85f, 0.55f), -0.15f, 12f);
            jet.transform.localRotation = Quaternion.LookRotation(new Vector3(0.3f, 0.25f, -1f));
        }
        GameAudio.Play("steam_vent", transform.position, 1f);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        var ev = RandomEvents.Instance;
        if (jet != null && ev != null)
        {
            var em = jet.emission;
            em.rateOverTime = Mathf.Lerp(60f, 8f, ev.Progress.Value);   // sarıldıkça azalır
        }
    }

    public override string GetPrompt(PlayerController player)
    {
        var ev = RandomEvents.Instance;
        if (ev == null) return null;
        string p = $"%{ev.Progress.Value * 100f:0}";
        if (Time.time - lastHold < 0.15f) return $"Boru sarılıyor... {p}";
        return $"Patlak buhar borusu ({p})    [E] basılı tut: sar";
    }

    public override void Interact(PlayerController player) => InteractHold(player);

    public override void InteractHold(PlayerController player)
    {
        var ev = RandomEvents.Instance;
        if (ev == null) return;
        lastHold = Time.time;
        sendAcc += Time.deltaTime;
        if (sendAcc >= 0.25f)
        {
            ev.FixLeakRpc(sendAcc);
            sendAcc = 0f;
        }
    }
}
