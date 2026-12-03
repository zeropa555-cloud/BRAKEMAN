// ============================================================================
// BRAKEMAN: Son Sefer · RifleParts.cs
// Mekanik: Tüfeğin takılabilir parçaları: Dürbün, Uzun Şarjör, Namlu Freni atölyede alınınca
//          görünür.
// Neden:   Geliştirmeleri silahın üstünde görünür kılmak için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Tüfeğin takılabilir parçaları: atölyede alınan geliştirmeye göre görünür olur.
/// Tüfek sade başlar (Rifle_Base); Dürbün / Uzun Şarjör / Namlu Freni alınınca parçası takılır.
/// Hem birinci şahıs (kameradaki) hem üçüncü şahıs (karakterin elindeki) tüfekte çalışır.
/// </summary>
public class RifleParts : MonoBehaviour
{
    GameObject scope, mag, brake;
    float check;

    void Awake()
    {
        scope = FindPart("Att_Scope");
        mag = FindPart("Att_Mag");
        brake = FindPart("Att_Brake");
        Apply();
    }

    GameObject FindPart(string n)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t.gameObject;
        return null;
    }

    void Update()
    {
        check -= Time.deltaTime;
        if (check > 0f) return;
        check = 0.5f;
        Apply();
    }

    void Apply()
    {
        Set(scope, Supplies.Has(UpgradeType.Durbun));
        Set(mag, Supplies.Has(UpgradeType.UzunSarjor));
        Set(brake, Supplies.Has(UpgradeType.NamluFreni));
    }

    static void Set(GameObject go, bool on)
    {
        if (go != null && go.activeSelf != on) go.SetActive(on);
    }
}
