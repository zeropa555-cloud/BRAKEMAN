// ============================================================================
// BRAKEMAN: Son Sefer · TurretMount.cs
// Mekanik: Vagon çatısındaki taret yeri: Makasçı [E] kurar, [Q] geliştirir; tamir edilebilir.
// Neden:   Taretleri belirli noktalara bağlayıp level tasarımını kontrol etmek için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vagon çatısındaki taret yeri. Makasçı: [E] basılı tut kur (taret kiti gerekir), [Q] geliştir (geliştirme kiti).
/// Ateşçi / Makasçı: [E] basılı tut tamir. Taretin görüntüsü TurretSystem'de. Sahne kurucu her vagona koyar;
/// yerini Train prefabında elle oynatabilirsin.
/// </summary>
public class TurretMount : Interactable
{
    public static readonly List<TurretMount> All = new List<TurretMount>();

    public int wagonIndex;
    [Tooltip("Botun kurarken / tamir ederken durduğu yer (yoksa taretin yanı).")]
    public Transform botStand;

    float progress, lastHold, sendAcc;

    public override float AssistAngle => 30f;
    public override float ProximityRadius => 1.4f;

    void Awake()
    {
        if (!All.Contains(this)) All.Add(this);
        var c = GetComponent<Collider>();
        if (c == null)
        {
            var b = gameObject.AddComponent<BoxCollider>();
            b.isTrigger = true;
            b.size = new Vector3(1.0f, 0.9f, 1.0f);
            b.center = new Vector3(0f, 0.45f, 0f);
        }
    }

    void OnDestroy() => All.Remove(this);

    public static TurretMount ForWagon(int i)
    {
        foreach (var m in All) if (m != null && m.wagonIndex == i) return m;
        return null;
    }

    public Vector3 StandPoint => botStand != null ? botStand.position : transform.position + transform.right * 0.8f + Vector3.up * 0.02f;

    public override string GetPrompt(PlayerController player)
    {
        var ts = TurretSystem.Instance;
        if (ts == null || !RoleManager.IsPlaying) return null;
        var s = ts.Get(wagonIndex);
        var role = RoleManager.LocalRole;
        bool fitter = role == PlayerRole.Makasci;
        bool repairer = role == PlayerRole.Makasci || role == PlayerRole.Atesci;
        if (s.level == 0)
        {
            if (!fitter) return "Taret yeri  (Makasçı kurar)";
            if (ts.Kits.Value <= 0) return "Taret yeri — silahçıdan taret kiti alın";
            if (Time.time - lastHold < 0.15f) return $"Taret kuruluyor... %{progress / 2.5f * 100f:0}";
            return $"Taret yeri (kit: {ts.Kits.Value})    [E] basılı tut: kur";
        }
        string head = $"Taret · {TurretSystem.LevelName(s.level)} (Sv {s.level}) · %{s.hp:0}" + (s.hp <= 0f ? " BOZUK" : "");
        string line = head;
        if (repairer && s.hp < TurretSystem.MaxHp)
            line += Time.time - lastHold < 0.15f ? "    tamir ediliyor..." : "    [E] basılı tut: tamir";
        if (fitter && s.level < TurretSystem.MaxLevel)
            line += ts.UpgradeKits.Value > 0 ? $"    [Q] geliştir → Sv {s.level + 1}" : "    (geliştirme kiti yok)";
        if (!repairer && s.hp < TurretSystem.MaxHp) line += "  (Ateşçi / Makasçı tamir eder)";
        return line;
    }

    public override void Interact(PlayerController player) => InteractHold(player);

    public override void InteractHold(PlayerController player)
    {
        var ts = TurretSystem.Instance;
        if (ts == null || !RoleManager.IsPlaying) return;
        var s = ts.Get(wagonIndex);
        var role = RoleManager.LocalRole;
        if (Time.time - lastHold > 0.2f) { progress = 0f; sendAcc = 0f; }
        lastHold = Time.time;
        if (s.level == 0)
        {
            if (role != PlayerRole.Makasci || ts.Kits.Value <= 0) return;
            progress += Time.deltaTime;
            if (progress >= 2.5f) { progress = -999f; ts.InstallRpc(wagonIndex); }
            return;
        }
        if ((role == PlayerRole.Makasci || role == PlayerRole.Atesci) && s.hp < TurretSystem.MaxHp)
        {
            sendAcc += Time.deltaTime;
            if (sendAcc >= 0.25f) { ts.RepairRpc(wagonIndex, sendAcc); sendAcc = 0f; }
        }
    }

    public override void InteractSecondary(PlayerController player)
    {
        var ts = TurretSystem.Instance;
        if (ts == null || RoleManager.LocalRole != PlayerRole.Makasci) return;
        var s = ts.Get(wagonIndex);
        if (s.level > 0 && s.level < TurretSystem.MaxLevel && ts.UpgradeKits.Value > 0) ts.UpgradeRpc(wagonIndex);
    }
}
