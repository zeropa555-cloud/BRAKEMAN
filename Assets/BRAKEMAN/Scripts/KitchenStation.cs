// ============================================================================
// BRAKEMAN: Son Sefer · KitchenStation.cs
// Mekanik: Mutfak tezgahları: Semaver (çay), Tahta (sandviç), Ocak (menemen / köfte), Erzak dolabı.
// Neden:   Aşçının farklı mini oyunlarını fiziksel noktalara bağlamak için.
// ============================================================================

using UnityEngine;

public enum KitchenStationType { Ocak, Tahta, Semaver, Erzak }

/// <summary>
/// Mutfak tezgahları (yemekli vagon). Sadece Aşçı pişirir:
///  Semaver [E] çay · Tahta [E] sandviç · Ocak [E] menemen / [Q] köfte · Erzak dolabı: stok.
/// [E] mini oyunu açar (GameUI); bitince sonuç sunucuya gider, tabak servis tezgahına çıkar.
/// </summary>
public class KitchenStation : Interactable
{
    public KitchenStationType type;

    public override float AssistAngle => 28f;
    public override float ProximityRadius => 1.6f;

    string Line(Kitchen k, Dish d, string key)
    {
        if (k.CanCook(d)) return $"[{key}] {Kitchen.DishName(d)}";
        return $"[{key}] {Kitchen.DishName(d)} <color={UiKit.DangerHex}>({k.MissingText(d)} yok)</color>";
    }

    public override string GetPrompt(PlayerController player)
    {
        var k = Kitchen.Instance;
        if (k == null) return null;
        string head = type == KitchenStationType.Ocak ? "Ocak" : type == KitchenStationType.Tahta ? "Kesme tahtası"
                    : type == KitchenStationType.Semaver ? "Semaver" : "Erzak dolabı";
        if (type == KitchenStationType.Erzak) return head + "    " + k.PantryLine();
        string block = RoleManager.BlockReason(PlayerRole.Asci);
        if (block != null) return head + "  " + block;
        if (player.CarryDish.Value != 0) return head + " — elin dolu, tabağı bırak";
        switch (type)
        {
            case KitchenStationType.Semaver: return head + "    " + Line(k, Dish.Cay, "E");
            case KitchenStationType.Tahta: return head + "    " + Line(k, Dish.Sandvic, "E");
            default: return head + "    " + Line(k, Dish.Menemen, "E") + "   " + Line(k, Dish.Kofte, "Q");
        }
    }

    void Begin(Dish d)
    {
        var k = Kitchen.Instance;
        if (k == null || RoleManager.BlockReason(PlayerRole.Asci) != null) return;
        if (PlayerController.Local != null && PlayerController.Local.CarryDish.Value != 0) return;
        if (!k.CanCook(d)) { PlayerController.Local?.ShowNotice($"Erzak yetmiyor: {k.MissingText(d)} — tüccardan al", 2.5f); return; }
        GameUI.StartCooking(d);
    }

    public override void Interact(PlayerController player)
    {
        switch (type)
        {
            case KitchenStationType.Semaver: Begin(Dish.Cay); break;
            case KitchenStationType.Tahta: Begin(Dish.Sandvic); break;
            case KitchenStationType.Ocak: Begin(Dish.Menemen); break;
        }
    }

    public override void InteractSecondary(PlayerController player)
    {
        if (type == KitchenStationType.Ocak) Begin(Dish.Kofte);
    }
}
