// ============================================================================
// BRAKEMAN: Son Sefer · OrderTarget.cs
// Mekanik: Sipariş vermiş yolcu: elinde istediği yemek varsa [E] ile ver.
// Neden:   Servisin takımın herhangi biri tarafından yapılabilmesi için.
// ============================================================================

using UnityEngine;

/// <summary>Sipariş vermiş yolcu: elinde istediği yemek varsa [E] ile ver. Kitchen ekler / kaldırır.</summary>
public class OrderTarget : Interactable
{
    CapsuleCollider col;
    int passenger = -1;
    Dish dish;
    float left, total;
    public Transform Head { get; private set; }

    void Awake()
    {
        col = gameObject.AddComponent<CapsuleCollider>();
        col.isTrigger = true;
        col.center = new Vector3(0f, 0.45f, 0f);
        col.radius = 0.35f;
        col.height = 1.2f;
        col.enabled = false;
        enabled = false;
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == "Head") { Head = t; break; }
    }

    public void Set(int id, Dish d, float secondsLeft, float totalSeconds)
    {
        passenger = id; dish = d; left = secondsLeft; total = totalSeconds;
        if (!enabled) enabled = true;
        if (col != null && !col.enabled) col.enabled = true;
    }

    public void Clear()
    {
        passenger = -1;
        enabled = false;
        if (col != null) col.enabled = false;
    }

    public override string GetPrompt(PlayerController player)
    {
        if (passenger < 0) return null;
        string want = $"Yolcu {Kitchen.DishName(dish)} istiyor ({left:0} sn)";
        byte c = player.CarryDish.Value;
        if (c == 0) return want + " — Aşçı pişirsin, tezgahtan al";
        if (Kitchen.DishOf(c) != dish) return want + $" — elindeki {Kitchen.DishName(Kitchen.DishOf(c))}";
        return want + "    [E] ver";
    }

    public override void Interact(PlayerController player)
    {
        var k = Kitchen.Instance;
        if (k == null || passenger < 0 || player.CarryDish.Value == 0) return;
        if (Kitchen.DishOf(player.CarryDish.Value) != dish) return;
        k.ServeRpc(passenger);
    }
}
