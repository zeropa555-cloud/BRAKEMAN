// ============================================================================
// BRAKEMAN: Son Sefer · Economy.cs
// Mekanik: Takımın ortak kasası ve istasyon tüccarı: para yemek servisinden gelir, kömür, mermi,
//          fişek, hurda, parça alınır.
// Neden:   Mutfak, yağma ve savunmayı tek bir ekonomide birleştirmek için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

/// <summary>Tüccarda satılan mallar.</summary>
public enum ShopItem : byte
{
    Komur, Mermi, Fisek, Hurda, Nadir,
    ErzakCay, ErzakSandvic, ErzakMenemen, ErzakKofte,
    Durbun, UzunSarjor, NamluFreni, Balta,
    TaretKiti, TaretGelistirme
}

/// <summary>
/// Takımın ortak kasası (para) ve istasyon tüccarı. Para yemekli vagonda yolculara servis edilerek kazanılır;
/// tüccardan kömür, mermi, fişek, hurda, nadir parça, erzak, tüfek parçaları ve yangın baltası alınır.
/// TrainNet prefabında durur (sunucu yönetir).
/// </summary>
public class Economy : NetworkBehaviour
{
    public static Economy Instance { get; private set; }

    public int startMoney = 60;

    public readonly NetworkVariable<int> Money = new NetworkVariable<int>(60);
    /// <summary>Yangın baltası alındı: herkes kullanabilir.</summary>
    public readonly NetworkVariable<bool> Axe = new NetworkVariable<bool>();

    public static bool HasAxe => Instance != null && Instance.IsSpawned && Instance.Axe.Value;
    public static int Cash => Instance != null && Instance.IsSpawned ? Instance.Money.Value : 0;

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer) Money.Value = startMoney;
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Sunucu: kasaya para ekle ve herkese küçük bir bildirim göster.</summary>
    public void Earn(int amount, string why)
    {
        if (!IsServer || amount <= 0) return;
        Money.Value += amount;
        RunStats.Earned(amount);
        EarnFxRpc(amount, why);
    }

    [Rpc(SendTo.Everyone)]
    void EarnFxRpc(int amount, string why)
    {
        PlayerController.Local?.ShowNotice($"+{amount} para  ·  {why}", 2.6f);
        lastEarn = amount;
        lastEarnTime = Time.time;
    }

    /// <summary>Arayüz: son kazanılan para (parlama için).</summary>
    public static int lastEarn;
    public static float lastEarnTime = -10f;

    // ================= Tüccar =================

    public static readonly ShopItem[] All = (ShopItem[])System.Enum.GetValues(typeof(ShopItem));

    public static int Price(ShopItem i)
    {
        switch (i)
        {
            case ShopItem.Komur: return 25;
            case ShopItem.Mermi: return 20;
            case ShopItem.Fisek: return 30;
            case ShopItem.Hurda: return 30;
            case ShopItem.Nadir: return 70;
            case ShopItem.ErzakCay: return 10;
            case ShopItem.ErzakSandvic: return 20;
            case ShopItem.ErzakMenemen: return 22;
            case ShopItem.ErzakKofte: return 30;
            case ShopItem.Durbun: return 110;
            case ShopItem.UzunSarjor: return 90;
            case ShopItem.NamluFreni: return 130;
            case ShopItem.Balta: return 120;
            case ShopItem.TaretKiti: return 150;
            case ShopItem.TaretGelistirme: return 110;
        }
        return 999;
    }

    public static string Name(ShopItem i)
    {
        switch (i)
        {
            case ShopItem.Komur: return "Kömür ×10";
            case ShopItem.Mermi: return "Mermi ×12";
            case ShopItem.Fisek: return "İşaret fişeği";
            case ShopItem.Hurda: return "Hurda ×3";
            case ShopItem.Nadir: return "Nadir parça";
            case ShopItem.ErzakCay: return "Çay ×5";
            case ShopItem.ErzakSandvic: return "Ekmek + Peynir ×3";
            case ShopItem.ErzakMenemen: return "Yumurta ×4 + Sebze ×2";
            case ShopItem.ErzakKofte: return "Et ×3 + Ekmek ×2";
            case ShopItem.Durbun: return "Dürbün";
            case ShopItem.UzunSarjor: return "Uzun Şarjör";
            case ShopItem.NamluFreni: return "Namlu Freni";
            case ShopItem.Balta: return "Yangın Baltası";
            case ShopItem.TaretKiti: return "Taret Kiti";
            case ShopItem.TaretGelistirme: return "Taret Geliştirme";
        }
        return i.ToString();
    }

    public static string Desc(ShopItem i)
    {
        switch (i)
        {
            case ShopItem.Komur: return "Kömür sandığına 10 kürek.";
            case ShopItem.Mermi: return "Nişancı'nın yedek mermisine 12.";
            case ShopItem.Fisek: return "Bir işaret fişeği (en fazla 3 taşınır).";
            case ShopItem.Hurda: return "Vagon tamiri ve atölye için 3 hurda.";
            case ShopItem.Nadir: return "Atölye geliştirmeleri için.";
            case ShopItem.ErzakCay: return "Semaverde çay demlemek için.";
            case ShopItem.ErzakSandvic: return "Sandviç malzemesi.";
            case ShopItem.ErzakMenemen: return "Menemen malzemesi.";
            case ShopItem.ErzakKofte: return "Köfte malzemesi.";
            case ShopItem.Durbun: return "Tüfeğe dürbün (atölyedekiyle aynı).";
            case ShopItem.UzunSarjor: return "Şarjör 6 → 10 mermi.";
            case ShopItem.NamluFreni: return "Daha çok hasar, daha seri ateş.";
            case ShopItem.Balta: return "Yeni silah: herkes kullanır. X ile alet / balta / yumruk arası geç (Nişancı: 3).";
            case ShopItem.TaretKiti: return "Çatıya otomatik taret. Makasçı vagon çatısındaki taret yerine kurar.";
            case ShopItem.TaretGelistirme: return "Taret seviye +1: çift namlu → döner namlu + projektör. Makasçı takar (Q).";
        }
        return "";
    }

    public static string Icon(ShopItem i)
    {
        switch (i)
        {
            case ShopItem.Komur: return "coal";
            case ShopItem.Mermi: return "bullet";
            case ShopItem.Fisek: return "flare";
            case ShopItem.Hurda: return "scrap";
            case ShopItem.Nadir: return "gem";
            case ShopItem.Durbun: case ShopItem.UzunSarjor: case ShopItem.NamluFreni: return "crosshair";
            case ShopItem.Balta: return "wrench";
            case ShopItem.TaretKiti: case ShopItem.TaretGelistirme: return "turret";
            default: return "dish";
        }
    }

    /// <summary>Silahçının (silah tüccarı NPC) sattıkları; gerisi tüccarda.</summary>
    public static bool IsArms(ShopItem i)
    {
        switch (i)
        {
            case ShopItem.Mermi: case ShopItem.Fisek: case ShopItem.Durbun: case ShopItem.UzunSarjor: case ShopItem.NamluFreni:
            case ShopItem.Balta: case ShopItem.TaretKiti: case ShopItem.TaretGelistirme:
                return true;
        }
        return false;
    }

    /// <summary>Alınabilir mi (zaten varsa / dolmuşsa hayır).</summary>
    public static bool Available(ShopItem i)
    {
        switch (i)
        {
            case ShopItem.Durbun: return !Supplies.Has(UpgradeType.Durbun);
            case ShopItem.UzunSarjor: return !Supplies.Has(UpgradeType.UzunSarjor);
            case ShopItem.NamluFreni: return !Supplies.Has(UpgradeType.NamluFreni);
            case ShopItem.Balta: return !HasAxe;
            case ShopItem.Fisek: { var a = Armory.Instance; return a == null || a.Flares.Value < a.maxFlares; }
        }
        return true;
    }

    [Rpc(SendTo.Server)]
    public void BuyRpc(ShopItem item, RpcParams p = default)
    {
        if (!RoleManager.IsPlaying) return;
        var tc = TrainController.Instance;
        if (tc == null || !tc.IsAtStation(out _)) return;
        int price = Price(item);
        if (Money.Value < price || !Available(item)) return;
        Money.Value -= price;
        var k = Kitchen.Instance;
        switch (item)
        {
            case ShopItem.Komur: { var b = Boiler.Instance; if (b != null) b.CoalStock.Value += 10; break; }
            case ShopItem.Mermi: { var a = Armory.Instance; if (a != null) a.Reserve.Value = Mathf.Min(a.maxReserve + 24, a.Reserve.Value + 12); break; }
            case ShopItem.Fisek: { var a = Armory.Instance; if (a != null) a.Flares.Value++; break; }
            case ShopItem.Hurda: { var td = TrainDamage.Instance; if (td != null) td.Scrap.Value += 3; break; }
            case ShopItem.Nadir: { var s = Supplies.Instance; if (s != null) s.RareParts.Value++; break; }
            case ShopItem.ErzakCay: k?.AddStock(Ingredient.Cay, 5); break;
            case ShopItem.ErzakSandvic: k?.AddStock(Ingredient.Ekmek, 3); k?.AddStock(Ingredient.Peynir, 3); break;
            case ShopItem.ErzakMenemen: k?.AddStock(Ingredient.Yumurta, 4); k?.AddStock(Ingredient.Sebze, 2); break;
            case ShopItem.ErzakKofte: k?.AddStock(Ingredient.Et, 3); k?.AddStock(Ingredient.Ekmek, 2); break;
            case ShopItem.Durbun: Supplies.Instance?.GrantFree(UpgradeType.Durbun); break;
            case ShopItem.UzunSarjor: Supplies.Instance?.GrantFree(UpgradeType.UzunSarjor); break;
            case ShopItem.NamluFreni: Supplies.Instance?.GrantFree(UpgradeType.NamluFreni); break;
            case ShopItem.Balta: Axe.Value = true; break;
            case ShopItem.TaretKiti: { var t = TurretSystem.Instance; if (t != null) t.Kits.Value++; break; }
            case ShopItem.TaretGelistirme: { var t = TurretSystem.Instance; if (t != null) t.UpgradeKits.Value++; break; }
        }
        var pc = PlayerController.FindByClient(p.Receive.SenderClientId);
        string who = pc != null ? LootAssign.PlayerName(pc).Replace(" (sen)", "") : "Biri";
        RoleManager.Instance?.Announce($"{who} {(IsArms(item) ? "silahçıdan" : "tüccardan")} aldı: {Name(item)} (-{price} para)"
            + (item == ShopItem.TaretKiti ? " — Makasçı çatıya kursun" : item == ShopItem.TaretGelistirme ? " — Makasçı tarete taksın (Q)" : ""));
    }
}
