// ============================================================================
// BRAKEMAN: Son Sefer · MeleeVisualTP.cs
// Mekanik: Üçüncü şahıs görünümde eldeki alet ve tüfeğe takılı süngü.
// Neden:   Diğer oyuncuların ne taşıdığını görmek için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Üçüncü şahıs: karakterin sağ elindeki alet (Melee_TP) ve tüfeğe takılı süngü (Bayonet_TP).
/// Alet kılıftaysa ya da kömür taşınıyorsa gizlenir; süngü sadece takılıyken görünür.
/// Oyuncu ve bot prefabında, kökte durur.
/// </summary>
public class MeleeVisualTP : MonoBehaviour
{
    CharacterAnimator ca;
    PlayerController pc;
    BotController bot;
    GameObject model;
    GameObject melee, bayonet, knife, rifle, axe;

    void Awake()
    {
        ca = GetComponent<CharacterAnimator>();
        pc = GetComponent<PlayerController>();
        bot = GetComponent<BotController>();
    }

    static GameObject Find(Transform r, string n)
    {
        foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t.gameObject;
        return null;
    }

    void LateUpdate()
    {
        GameObject active = null;
        if (ca != null && ca.roleModels != null)
            foreach (var m in ca.roleModels)
                if (m != null && m.activeInHierarchy) { active = m; break; }
        if (active != model)
        {
            model = active;
            melee = model != null ? Find(model.transform, "Melee_TP") : null;
            bayonet = model != null ? Find(model.transform, "Bayonet_TP") : null;
            knife = model != null ? Find(model.transform, "Knife_TP") : null;
            rifle = model != null ? Find(model.transform, "Rifle_TP") : null;
            axe = model != null ? Find(model.transform, "Axe_TP") : null;
        }

        bool holstered = false, carrying = false, bayo = false, knifeOut = false, climbing = false, axeOut = false;
        if (pc != null && pc.IsSpawned)
        {
            holstered = pc.Holstered.Value;
            carrying = pc.CarryingCoal.Value || pc.CarryDish.Value != 0;
            axeOut = pc.AxeOut.Value && Economy.HasAxe;
            bayo = pc.BayonetOn.Value;
            knifeOut = pc.KnifeOut.Value;
            climbing = pc.Climbing.Value;
        }
        else if (bot != null && bot.IsSpawned) { carrying = bot.Carrying.Value || bot.CarryDish.Value != 0; climbing = bot.IsClimbing.Value; }

        if (melee != null)
        {
            bool on = !holstered && !carrying && !climbing && !axeOut;
            if (melee.activeSelf != on) melee.SetActive(on);
        }
        if (bayonet != null && bayonet.activeSelf != bayo) bayonet.SetActive(bayo);
        bool kn = knifeOut && !climbing && !axeOut && !carrying, rf = !knifeOut && !climbing && !axeOut && !carrying;   // merdivende / tabakla iki el de boş
        bool ax = axeOut && !climbing && !carrying;
        if (axe != null && axe.activeSelf != ax) axe.SetActive(ax);
        if (knife != null && knife.activeSelf != kn) knife.SetActive(kn);
        if (rifle != null && rifle.activeSelf != rf) rifle.SetActive(rf);
    }
}
