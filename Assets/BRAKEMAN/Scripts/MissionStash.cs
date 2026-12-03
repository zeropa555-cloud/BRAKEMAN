// ============================================================================
// BRAKEMAN: Son Sefer · MissionStash.cs
// Mekanik: Kaçakçının gizli bölmesi: herkes görür ama sadece görev sahibi kullanabilir; biri
//          bakıyorsa saklanamaz.
// Neden:   Gizli görevi riskli bir sosyal ana dönüştürmek için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Kaçakçının gizli bölmesi: vagon zemininde gevşek bir kapak. Herkes görür ama sıradan bir tahta;
/// sadece Kaçakçı görevi olan oyuncu kullanabilir. Paketi saklarken başka bir oyuncu bakıyorsa olmaz.
/// </summary>
public class MissionStash : Interactable
{
    public static MissionStash Instance { get; private set; }
    public float holdTime = 1.6f;

    Collider col;
    float progress, lastHold, sentAt;
    bool sent, usable;
    string witness;
    float witnessCheck;

    void Awake()
    {
        Instance = this;
        col = GetComponent<Collider>();
        if (col == null)
        {
            var b = gameObject.AddComponent<BoxCollider>();
            b.size = new Vector3(0.7f, 0.3f, 0.7f);
            b.center = new Vector3(0f, 0.15f, 0f);
            col = b;
        }
        col.isTrigger = true;
        col.enabled = false;
        enabled = false;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void SetUsable(bool on)
    {
        if (usable == on) return;
        usable = on;
        if (col != null) col.enabled = on;
        enabled = on;
        progress = 0f;
        sent = false;
    }

    public override string GetPrompt(PlayerController player)
    {
        var m = SecretMission.Instance;
        if (m == null) return null;
        if (SecretMission.LocalCarry != MissionItem.Paket) return $"Gizli bölme — önce bir paket bul ({m.Progress.Value}/{SecretMission.Pieces})";
        if (Time.time > witnessCheck)
        {
            witnessCheck = Time.time + 0.25f;
            SecretMission.Witnessed(transform.position, player.OwnerClientId, out witness);
        }
        if (witness != null) return $"Gizli bölme — {witness} bakıyor, bekle!";
        if (Time.time - lastHold < 0.15f) return $"Saklanıyor... %{progress / holdTime * 100f:0}";
        return "Gizli bölme    [E] basılı tut: paketi sakla";
    }

    public override void Interact(PlayerController player) => InteractHold(player);

    public override void InteractHold(PlayerController player)
    {
        var m = SecretMission.Instance;
        if (m == null || SecretMission.LocalCarry != MissionItem.Paket) return;
        if (sent && Time.time - sentAt > 1.5f) sent = false;
        if (sent) return;
        if (Time.time - lastHold > 0.2f) progress = 0f;
        lastHold = Time.time;
        progress += Time.deltaTime;
        if (progress >= holdTime)
        {
            sent = true;
            sentAt = Time.time;
            progress = 0f;
            m.StashRpc();
        }
    }
}
