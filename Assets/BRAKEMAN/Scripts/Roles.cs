public enum PlayerRole : byte
{
    None,
    Makinist,
    Atesci,
    Makasci,
    Nisanci
}

public enum GamePhase : byte
{
    Lobby,
    Playing,
    Bitti
}

/// <summary>Rol isimleri, açıklamaları ve ipuçları.</summary>
public static class RoleInfo
{
    public static readonly PlayerRole[] All =
    {
        PlayerRole.Makinist, PlayerRole.Atesci, PlayerRole.Makasci, PlayerRole.Nisanci
    };

    public static bool Implemented(PlayerRole r) => r != PlayerRole.None;

    public static string Name(PlayerRole r)
    {
        switch (r)
        {
            case PlayerRole.Makinist: return "Makinist";
            case PlayerRole.Atesci: return "Ateşçi";
            case PlayerRole.Makasci: return "Makasçı";
            case PlayerRole.Nisanci: return "Nişancı";
            default: return "Rolsüz";
        }
    }

    public static string Description(PlayerRole r)
    {
        switch (r)
        {
            case PlayerRole.Makinist:
                return "Gaz kolu ve fren senin. İstasyonda doğru yerde dur, kalkarken korna çal. Basınç çok yükselirse buhar tahliye et.";
            case PlayerRole.Atesci:
                return "Kutudan kürekle kömür al, ocağa at. Basıncı 60-100 arasında tut. Fazla atarsan kazan aşırı ısınır.";
            case PlayerRole.Makasci:
                return "Haritayı tek sen görürsün: hangi hat kırık bilirsin. Makas kolunu çevirir, hurda ile vagon tamir edersin.";
            case PlayerRole.Nisanci:
                return "Trene tırmanan yaratıkları vurursun, sisin içine fişek atarsın.";
            default:
                return "";
        }
    }

    public static string Hint(PlayerRole r)
    {
        switch (r)
        {
            case PlayerRole.Makinist:
                return "Kabindeki sarı kol: [E] gaz +, [Q] gaz −. Kırmızı valf: buhar tahliye. Asılı ip: korna.";
            case PlayerRole.Atesci:
                return "Kömür kutusu → [E] al, ocak → [E] at. Basınç 60-100 arası ideal.";
            case PlayerRole.Makasci:
                return "Harita sağ altta. Makas kolu: lokomotif ile 1. vagon arası [E]. Tamir paneli: vagon içinde, [E] basılı tut.";
            case PlayerRole.Nisanci:
                return "Sol tık ateş, R doldur, G fişek (sadece açıkta). Çatıya merdivenle çık. Mermi sandığı 4. vagonun çatısında.";
            default:
                return "";
        }
    }
}
